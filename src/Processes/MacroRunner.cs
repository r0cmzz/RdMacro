using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Threading;
using RogueDemonMacros.Config;
using RogueDemonMacros.Core;
using RogueDemonMacros.Macros;

namespace RogueDemonMacros.Processes
{
    public enum MacroState { Off, Starting, Running, Stopping, Error }

    /// <summary>
    /// Runs ONE macro version as its own process and keeps track of it.
    /// AutoHotkey scripts run with the right AutoHotkey build (v1 or v2); the
    /// Speed AutoClicker exe runs as itself. All state changes are reported on
    /// the UI thread through <see cref="Changed"/>.
    /// </summary>
    public sealed class MacroRunner
    {
        // AutoHotkey's own tray-menu command for "Exit" (same id in v1 and v2).
        // Sending it lets the script run its OnExit code (Local D lets go of G there).
        private const int AHK_ID_FILE_EXIT = 65405;
        private const int StopTimeoutMs = 3000;
        private const int SettleMs = 700;           // alive this long = started fine
        private const int EarlyExitMs = 3000;       // dying sooner than this = failed to start

        public readonly MacroDefinition Def;
        private readonly AppConfig cfg;
        private readonly ChildProcessJob job;
        private readonly SynchronizationContext ui;

        private Process process;
        private StringBuilder stderr;
        private bool stopRequested;
        private Timer settleTimer;

        public MacroState State { get; private set; }
        public string Message { get; private set; }   // last error / notice, shown on the card
        public bool MessageIsError { get; private set; }
        public DateTime StartedAt { get; private set; }
        public int Pid { get; private set; }

        public event Action<MacroRunner> Changed;

        private readonly Core.ScriptVault vault;

        public MacroRunner(MacroDefinition def, AppConfig cfg, ChildProcessJob job, SynchronizationContext ui, Core.ScriptVault vault = null)
        {
            Def = def; this.cfg = cfg; this.job = job; this.ui = ui; this.vault = vault;
            State = MacroState.Off;
        }

        /// <summary>
        /// Where the script to run actually is. When it's embedded in the app and we have a vault, that is
        /// the app's own hidden copy (which the user can't see or double-click); otherwise the file on disk.
        /// </summary>
        private string ScriptPath()
        {
            if (Def.Embedded != null && vault != null && vault.Has(Def.Embedded))
                return vault.Extract(Def.Embedded, Def.FileName);
            return Def.FullPath(cfg);
        }

        public bool IsActive
        {
            get { return State == MacroState.Starting || State == MacroState.Running || State == MacroState.Stopping; }
        }

        public bool IsAutoHotkey { get { return Def.Kind != MacroKind.NativeExe; } }

        /// <summary>Can this version run on this PC at all? Null = yes, otherwise the reason.</summary>
        public string Availability()
        {
            if (IsAutoHotkey && !Def.Runtime.Found) return Def.Runtime.Problem;
            string path;
            try { path = ScriptPath(); }
            catch (Exception ex) { return "Couldn't prepare the macro: " + ex.Message; }
            if (!File.Exists(path)) return "The macro file is missing: " + path;
            return null;
        }

        /// <summary>Starts the macro. Returns null when it was started, otherwise the error.</summary>
        public string Start()
        {
            if (IsActive) return null;   // already running: never start a second copy

            string problem = Availability();
            if (problem != null) return Fail(problem);

            string path = ScriptPath();   // the app's own copy when the script is embedded
            var psi = new ProcessStartInfo
            {
                UseShellExecute = false,
                WorkingDirectory = Path.GetDirectoryName(path),
            };
            // Launch guard: a secret, new each time the app starts, handed to the macro two ways
            // (an argument and an environment variable). Each AutoHotkey macro checks it on the first
            // line and quits at once if it's missing, so double-clicking a macro file, or running a
            // copy of it outside the app, does nothing.
            psi.EnvironmentVariables["RDM_SESSION"] = cfg.SessionKey;
            if (IsAutoHotkey)
            {
                // /ErrorStdOut: a script error is sent to us instead of a popup, so the card can show it.
                psi.FileName = Def.Runtime.Path;
                psi.Arguments = "/ErrorStdOut=UTF-8 \"" + path + "\"" + (Def.Arguments.Length > 0 ? " " + Def.Arguments : "") + " /key=" + cfg.SessionKey;
                psi.RedirectStandardError = true;
                psi.StandardErrorEncoding = Encoding.UTF8;
            }
            else
            {
                psi.FileName = path;
                psi.Arguments = Def.Arguments;
                if (Def.StartHidden) psi.WindowStyle = ProcessWindowStyle.Hidden;
            }

            var p = new Process { StartInfo = psi, EnableRaisingEvents = true };
            var err = new StringBuilder();
            p.ErrorDataReceived += delegate (object s, DataReceivedEventArgs e)
            {
                if (e.Data != null) lock (err) err.AppendLine(e.Data);
            };
            p.Exited += delegate { OnProcessExited(p, err); };

            try
            {
                p.Start();
            }
            catch (Win32Exception ex)
            {
                return Fail(ex.NativeErrorCode == 740
                    ? "Windows says it needs to run as administrator. Start RD Macros as administrator, or turn that off for " + Def.FileName + "."
                    : "Windows couldn't start it: " + ex.Message);
            }
            catch (Exception ex)
            {
                return Fail("Couldn't start it: " + ex.Message);
            }

            job.Add(p);
            if (psi.RedirectStandardError) p.BeginErrorReadLine();

            process = p;
            stderr = err;
            stopRequested = false;
            try { Pid = p.Id; } catch (Exception) { Pid = 0; }
            StartedAt = DateTime.Now;
            SetState(MacroState.Starting, null, false);
            mainWindow = IntPtr.Zero;
            if (Def.StartHidden) HideWindowWhenItAppears(p);

            if (settleTimer != null) settleTimer.Dispose();
            settleTimer = new Timer(delegate
            {
                Post(delegate
                {
                    bool alive = false;
                    try { alive = !p.HasExited; } catch (Exception) { }
                    if (process == p && State == MacroState.Starting && alive)
                        SetState(MacroState.Running, null, false);
                });
            }, null, SettleMs, Timeout.Infinite);
            return null;
        }

        /// <summary>Stops the macro and waits (up to ~2 s) until it has really ended.</summary>
        public void Stop()
        {
            var p = process;
            if (p == null)
            {
                if (State == MacroState.Error) SetState(MacroState.Off, null, false);
                return;
            }
            stopRequested = true;
            SetState(MacroState.Stopping, null, false);

            bool forced = EndProcess(p, IsAutoHotkey, StopTimeoutMs, mainWindow);
            ReleaseStuckKeys();

            process = null;
            Pid = 0;
            SetState(MacroState.Off, forced ? "It didn't close by itself, so it was ended." : null, false);
        }

        /// <summary>
        /// Same as <see cref="Stop"/>, but the waiting happens on a worker thread so the window never
        /// freezes: the switch shows "Stopping…" and flips off when the macro has really ended.
        /// </summary>
        public void StopAsync(Action done)
        {
            var p = process;
            if (p == null) { Stop(); if (done != null) done(); return; }
            if (State == MacroState.Stopping) return;
            stopRequested = true;
            SetState(MacroState.Stopping, null, false);
            IntPtr win = mainWindow;
            bool ahk = IsAutoHotkey;
            ThreadPool.QueueUserWorkItem(delegate
            {
                bool forced = EndProcess(p, ahk, StopTimeoutMs, win);
                Post(delegate
                {
                    ReleaseStuckKeys();
                    if (process == p) { process = null; Pid = 0; }
                    SetState(MacroState.Off, forced ? "It didn't close by itself, so it was ended." : null, false);
                    if (done != null) done();
                });
            });
        }

        /// <summary>Asks the macro to close without waiting (used to stop several at once).</summary>
        public void RequestExit()
        {
            var p = process;
            if (p == null) return;
            stopRequested = true;
            try
            {
                if (p.HasExited) return;
                if (IsAutoHotkey)
                    foreach (IntPtr h in Native.FindWindowsOfProcess(p.Id, "AutoHotkey"))
                        Native.PostMessage(h, Native.WM_COMMAND, (IntPtr)AHK_ID_FILE_EXIT, IntPtr.Zero);
                else
                    CloseWindowsOf(p.Id, mainWindow);
            }
            catch (Exception) { }
        }

        /// <summary>
        /// Same as clicking the X on each of its visible windows (WM_SYSCOMMAND / SC_CLOSE).
        /// Speed AutoClicker saves its settings when it closes, so this matters.
        /// </summary>
        private static void CloseWindowsOf(int pid, IntPtr hiddenMain, bool plainClose = false)
        {
            foreach (IntPtr h in Native.FindWindowsOfProcess(pid, null))
                if (Native.IsWindowVisible(h) || h == hiddenMain)
                {
                    if (plainClose) Native.PostMessage(h, Native.WM_CLOSE, IntPtr.Zero, IntPtr.Zero);
                    else Native.PostMessage(h, 0x0112 /* WM_SYSCOMMAND */, (IntPtr)0xF060 /* SC_CLOSE */, IntPtr.Zero);
                }
        }

        // ---- running in the background (Speed AutoClicker) ----
        private volatile IntPtr mainWindow;

        /// <summary>Hides its window the moment it shows up, so it runs in the background.</summary>
        private void HideWindowWhenItAppears(Process p)
        {
            int pid = p.Id;
            var t = new Thread(delegate ()
            {
                DateTime until = DateTime.Now.AddSeconds(10), settledAt = DateTime.MaxValue;
                while (DateTime.Now < until && DateTime.Now < settledAt)
                {
                    try { if (p.HasExited) return; } catch (Exception) { return; }
                    foreach (IntPtr h in Native.FindWindowsOfProcess(pid, null))
                    {
                        if (!Native.IsWindowVisible(h) || Native.GetWindowTextLength(h) == 0) continue;
                        Native.ShowWindow(h, 0 /* SW_HIDE */);
                        mainWindow = h;
                        // Watch a little longer in case it shows itself again while loading.
                        if (settledAt == DateTime.MaxValue) settledAt = DateTime.Now.AddMilliseconds(1500);
                    }
                    Thread.Sleep(10);
                }
            });
            t.IsBackground = true;
            t.Start();
        }

        public bool WindowKnown { get { return mainWindow != IntPtr.Zero; } }

        public bool WindowVisible
        {
            get { var h = mainWindow; return h != IntPtr.Zero && Native.IsWindowVisible(h); }
        }

        /// <summary>Clears an error/notice line from the card.</summary>
        public void ClearMessage()
        {
            if (Message == null) return;
            SetState(State == MacroState.Error ? MacroState.Off : State, null, false);
        }

        /// <summary>
        /// Shows its window if hidden, hides it if shown (Speed AutoClicker).
        /// Returns true when the window is now shown, false when hidden, null if there is none.
        /// </summary>
        public bool? ToggleWindow()
        {
            var p = process;
            if (p == null) return null;
            try
            {
                IntPtr h = mainWindow;
                if (h == IntPtr.Zero) { p.Refresh(); h = p.MainWindowHandle; mainWindow = h; }
                if (h == IntPtr.Zero) return null;
                if (Native.IsWindowVisible(h) && !Native.IsIconic(h))
                {
                    Native.ShowWindow(h, 0 /* SW_HIDE */);
                    return false;
                }
                Native.ShowWindow(h, Native.SW_RESTORE);
                Native.SetForegroundWindow(h);
                return true;
            }
            catch (Exception) { return null; }
        }

        /// <summary>
        /// Ends a process politely, then by force. AutoHotkey gets its own Exit command first so its
        /// OnExit code runs. Returns true if it had to be killed.
        /// </summary>
        public static bool EndProcess(Process p, bool isAutoHotkey, int timeoutMs, IntPtr hiddenMain = default(IntPtr))
        {
            try
            {
                if (p.HasExited) return false;
                if (isAutoHotkey)
                {
                    foreach (IntPtr h in Native.FindWindowsOfProcess(p.Id, "AutoHotkey"))
                        Native.PostMessage(h, Native.WM_COMMAND, (IntPtr)AHK_ID_FILE_EXIT, IntPtr.Zero);
                    if (p.WaitForExit(timeoutMs)) return false;
                }
                else
                {
                    // Close its visible windows like the X button would, so it can save its settings.
                    // Retried: right after start its window may not exist yet.
                    var until = DateTime.Now.AddMilliseconds(timeoutMs);
                    int attempt = 0;
                    do
                    {
                        // Alternate the X-button close and a plain close message, in case one is ignored.
                        CloseWindowsOf(p.Id, hiddenMain, attempt++ % 2 == 1);
                        if (p.WaitForExit(200)) return false;
                    } while (DateTime.Now < until);
                }
                p.Kill();
                p.WaitForExit(1500);
                return true;
            }
            catch (InvalidOperationException) { return false; }   // it was already gone
            catch (Win32Exception) { return false; }              // gone, or not ours to end
        }

        private void ReleaseStuckKeys()
        {
            foreach (int vk in Def.ReleaseKeysOnStop) Native.ReleaseKeyIfDown(vk);
        }

        private void OnProcessExited(Process p, StringBuilder err)
        {
            // Runs on a worker thread. Wait for the last error lines, then report on the UI thread.
            try { p.WaitForExit(); } catch (Exception) { }
            int code = 0;
            try { code = p.ExitCode; } catch (Exception) { }
            string text;
            lock (err) text = err.ToString().Trim();

            Post(delegate
            {
                if (p != process) return;         // stopped by us (already handled) or an old run
                process = null;
                Pid = 0;
                ReleaseStuckKeys();
                if (stopRequested) { SetState(MacroState.Off, null, false); return; }

                bool early = (DateTime.Now - StartedAt).TotalMilliseconds < EarlyExitMs;
                if (text.Length > 0)
                    SetState(MacroState.Error, "Script error: " + CleanError(text), true);
                else if (early && code != 0)
                    SetState(MacroState.Error, "It closed right after starting (exit code " + code + ").", true);
                else if (early)
                    SetState(MacroState.Error, "It closed right after starting. Is another copy already open?", true);
                else
                    SetState(MacroState.Off, IsAutoHotkey ? "Closed by its quit key (F6) or outside the app." : "Its window was closed outside the app.", false);
            });
        }

        private static string CleanError(string s)
        {
            s = s.Replace("\r", "");
            var lines = s.Split('\n');
            var sb = new StringBuilder();
            foreach (var l in lines)
            {
                string t = l.Trim();
                if (t.Length == 0) continue;
                if (sb.Length > 0) sb.Append("  ");
                sb.Append(t);
                if (sb.Length > 400) break;
            }
            return sb.ToString();
        }

        private string Fail(string why)
        {
            SetState(MacroState.Error, why, true);
            return why;
        }

        private void SetState(MacroState s, string message, bool isError)
        {
            State = s;
            Message = message;
            MessageIsError = isError;
            var h = Changed;
            if (h != null) h(this);
        }

        private void Post(SendOrPostCallback cb)
        {
            if (ui != null) ui.Post(cb, null); else cb(null);
        }
    }
}
