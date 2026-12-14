using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using RogueDemonMacros.Config;
using RogueDemonMacros.Core;
using RogueDemonMacros.Macros;
using RogueDemonMacros.Performance;
using RogueDemonMacros.Processes;

namespace RogueDemonMacros.UI
{
    /// <summary>
    /// The window. It only shows state and forwards clicks: every switch goes through
    /// <see cref="MacroManager"/>, and every card redraws from the runner's real state.
    /// </summary>
    public sealed class MainForm : Form
    {
        private readonly AppConfig cfg;
        private readonly MacroManager manager;
        private readonly Sidebar sidebar;
        private readonly TitleBar titleBar = new TitleBar();
        private readonly Canvas content = new Canvas { Dock = DockStyle.Fill };
        private readonly List<CategoryPage> pages = new List<CategoryPage>();
        private readonly Dictionary<MacroCategory, Control> pageOf = new Dictionary<MacroCategory, Control>();
        private readonly MacroCategory perfCategory = new MacroCategory { Id = "performance", Title = "FastFlag", Glyph = "performance", Versions = new MacroDefinition[0] };
        private PerformancePage perfPage;
        private readonly MacroCategory settingsCategory = new MacroCategory { Id = "settings", Title = "Settings", Glyph = "settings", Versions = new MacroDefinition[0] };
        private SettingsPage settingsPage;
        private readonly MacroCategory aboutCategory = new MacroCategory { Id = "about", Title = "About", Glyph = "info", Versions = new MacroDefinition[0] };
        private AboutPage aboutPage;
        private readonly Toast toast = new Toast();
        private readonly PageTransition transition = new PageTransition();
        private readonly Timer heartbeat = new Timer { Interval = 900 };
        private Control current;
        private bool closing;

        public MainForm(AppConfig cfg, MacroManager manager, Bitmap logo, FlagEngine flags = null)
        {
            if (flags == null) flags = new FlagEngine(Path.Combine(cfg.BaseDir, "performance"), RobloxInstall.ForThisPc());
            this.cfg = cfg;
            this.manager = manager;
            Text = AppConfig.WindowTitle;
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = Theme.Bg;
            var work = Screen.PrimaryScreen.WorkingArea;
            ClientSize = new Size(Math.Min(Theme.S(1240), work.Width - 20), Math.Min(Theme.S(660), work.Height - 12));
            DoubleBuffered = true;
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch (Exception) { }

            sidebar = new Sidebar(cfg, manager.Categories.Concat(new[] { perfCategory, settingsCategory, aboutCategory }), logo) { Dock = DockStyle.Left };
            titleBar.Dock = DockStyle.Top;

            int i = 0;
            foreach (var cat in manager.Categories)
            {
                var page = new CategoryPage(cat, i++, manager) { Visible = false };
                foreach (var card in page.Cards)
                {
                    var c = card;
                    c.Toggle.Requested += delegate { OnToggle(c.Runner); };
                    c.OpenFolderClicked += delegate { OpenFolder(c.Runner); };
                    c.ShowWindowClicked += delegate
                    {
                        bool? shown = c.Runner.ToggleWindow();
                        if (shown == null) ShowToast("Its window isn't ready yet. Try again in a second.", ToastKind.Info);
                        else ShowToast(shown.Value ? c.Runner.Def.Name + " window shown. Press the button again to hide it."
                                                   : c.Runner.Def.Name + " is running in the background.", ToastKind.Info);
                    };
                }
                pages.Add(page);
                pageOf[cat] = page;
                content.Controls.Add(page);
            }
            // PERFORMANCE: Fast Flags
            perfPage = new PerformancePage(perfCategory, i, flags, ShowToast) { Visible = false };
            pageOf[perfCategory] = perfPage;
            content.Controls.Add(perfPage);
            var perfNav = sidebar.Items.First(n => n.Category == perfCategory);
            perfNav.Subtitle = "RnmFastFlag v.1";
            Action syncPerf = delegate
            {
                var st = perfPage.State;
                perfNav.SetStatus(st.State == FlagState.Active ? "ACTIVE" : st.IsOn ? "CHECK" : null);
            };
            perfPage.StateChanged += syncPerf;
            syncPerf();
            // SETTINGS: the keys of every combat macro (its own page, under APP in the sidebar)
            var combat = manager.Categories.First(c => c.Id == "combat");
            settingsPage = new SettingsPage(settingsCategory, i + 1, cfg.Combat, combat.Versions, ChangeCombatControl) { Visible = false };
            pageOf[settingsCategory] = settingsPage;
            content.Controls.Add(settingsPage);
            var settingsNav = sidebar.Items.First(n => n.Category == settingsCategory);
            settingsNav.Subtitle = "Keys & controls";
            settingsNav.ShowStatus = false;
            // ABOUT: how to use the app, that it is still being worked on, and who made it (last in the sidebar)
            aboutPage = new AboutPage(aboutCategory, i + 2) { Visible = false };
            pageOf[aboutCategory] = aboutPage;
            content.Controls.Add(aboutPage);
            var aboutNav = sidebar.Items.First(n => n.Category == aboutCategory);
            aboutNav.Subtitle = "How to use · info";
            aboutNav.ShowStatus = false;
            content.Controls.Add(toast);
            content.Controls.Add(transition);
            content.Resize += delegate { foreach (var p in pageOf.Values) p.Bounds = PageBounds(); };

            Controls.Add(content);
            Controls.Add(titleBar);
            Controls.Add(sidebar);

            sidebar.CategoryClicked += ShowCategory;
            sidebar.StopAll.Click += delegate { StopAll(); };
            titleBar.MinButton.Click += delegate { WindowState = FormWindowState.Minimized; };
            titleBar.CloseButton.Click += delegate { Close(); };

            manager.RunnerChanged += OnRunnerChanged;
            heartbeat.Tick += delegate { foreach (var p in pages) foreach (var c in p.Cards) c.Heartbeat(); };
            heartbeat.Start();

            var first = pageOf.Keys.FirstOrDefault(c => c.Id == cfg.LastCategory) ?? manager.Categories[0];
            ShowCategory(first);
            RefreshAll();
        }

        // Borderless, but still minimizes from the taskbar and has a shadow.
        protected override CreateParams CreateParams
        {
            get
            {
                var cp = base.CreateParams;
                cp.Style |= 0x00020000 /* WS_MINIMIZEBOX */ | 0x00080000 /* WS_SYSMENU */;
                cp.ClassStyle |= 0x00020000; // CS_DROPSHADOW
                return cp;
            }
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            try
            {
                int round = 2; // Windows 11 rounded corners
                Native.DwmSetWindowAttribute(Handle, 33, ref round, 4);
                int border = Theme.Border.R | (Theme.Border.G << 8) | (Theme.Border.B << 16);
                Native.DwmSetWindowAttribute(Handle, 34, ref border, 4);
            }
            catch (Exception) { /* older Windows: square corners */ }
        }

        private Rectangle PageBounds() { return new Rectangle(0, 0, content.Width, content.Height); }

        // ---------------- navigation ----------------

        private void ShowCategory(MacroCategory cat)
        {
            var next = pageOf[cat];
            foreach (var item in sidebar.Items) item.Selected = item.Category == cat;
            titleBar.Crumb = cat.Title;
            titleBar.Invalidate();
            cfg.LastCategory = cat.Id;
            if (next == current) return;

            next.Bounds = PageBounds();
            if (next == settingsPage) OnSettingsShown();
            var prev = current;
            current = next;
            next.Visible = true;
            next.BringToFront();
            if (prev != null && IsHandleCreated && Visible && prev.Width > 0)
                transition.Run(prev, next);
            if (prev != null) prev.Visible = false;
            toast.BringToFront();
        }

        // ---------------- switching macros ----------------

        private bool acting;

        private void OnToggle(MacroRunner r)
        {
            if (r.State == MacroState.Starting || r.State == MacroState.Stopping) return;   // no double clicks
            acting = true;
            try { DoToggle(r); }
            finally { acting = false; }
        }

        private void DoToggle(MacroRunner r)
        {
            if (r.IsActive)
            {
                // Stops in the background: the window stays responsive, the switch spins until it's off.
                r.StopAsync(delegate { ShowToast(r.Def.Name + " is off.", ToastKind.Info); });
                return;
            }

            StartPlan plan;
            Cursor = Cursors.WaitCursor;
            try { plan = manager.PlanStart(r.Def.Id); }
            finally { Cursor = Cursors.Default; }

            bool stopOutside = false;
            if (plan.Outside.Count > 0)
            {
                string list = string.Join("\n", plan.Outside.Select(o => "•  " + o).ToArray());
                stopOutside = ThemedDialog.Ask(this, "Another macro is already running",
                    "This is open outside RD Macros and uses the same keys:\n\n" + list +
                    "\n\nRunning both would make them fight. Close it and turn on " + r.Def.Name + "?",
                    "Close it and continue", "Cancel");
                if (!stopOutside) { ShowToast(r.Def.Name + " was not started.", ToastKind.Info); return; }
            }

            string err = manager.Start(plan, stopOutside);
            if (err != null)
            {
                ShowToast(r.Def.Name + ": " + err, ToastKind.Error);
                return;
            }
            if (plan.WillStop.Count > 0)
                ShowToast("Switched to " + r.Def.Name + ". " +
                          string.Join(", ", plan.WillStop.Select(x => x.Def.Name).ToArray()) + " was turned off.",
                          ToastKind.Success);
            else
                ShowToast(r.Def.Name + " is on.", ToastKind.Success);
        }

        // ---------------- combat controls ----------------

        /// <summary>Settings page shown: re-read the saved keys (the AutoClicker may have changed its own) and update the cards.</summary>
        private void OnSettingsShown()
        {
            settingsPage.Reload();
            foreach (var d in manager.Categories.First(c => c.Id == "combat").Versions) MacroCatalog.ApplyCombatControls(d, cfg.Combat);
            RefreshAll();
        }

        /// <summary>
        /// Saves a combat binding and makes it real: a running macro is stopped first (the AutoClicker
        /// writes its settings file when it closes, and scripts get their buttons when they start),
        /// then the change is written, then it is started again with the new buttons.
        /// </summary>
        private string ChangeCombatControl(string macroId, Func<string> write, out bool restarted)
        {
            restarted = false;
            var r = manager.Get(macroId);
            bool wasOn = r.IsActive;
            string err;
            acting = true;
            try
            {
                if (wasOn) r.Stop();
                err = write();
                MacroCatalog.ApplyCombatControls(r.Def, cfg.Combat);
                if (wasOn)
                {
                    string startErr = r.Start();
                    if (startErr == null) restarted = true;
                    else if (err == null) err = "Saved, but " + r.Def.Name + " couldn't start again: " + startErr;
                }
            }
            finally { acting = false; }
            RefreshAll();
            return err;
        }

        // ---------------- updates from GitHub ----------------

        private string availableUpdate;

        /// <summary>Asks GitHub (in the background) whether a newer version exists; shows the button if so.</summary>
        private void CheckForUpdate()
        {
            var ui = System.Threading.SynchronizationContext.Current;
            System.Threading.ThreadPool.QueueUserWorkItem(delegate
            {
                string latest = null;
                try { latest = Updater.LatestVersion(); } catch (Exception) { /* offline / GitHub down: try next time */ }
                if (latest == null || !Updater.IsNewer(latest, AppConfig.AppVersion)) return;
                ui.Post(delegate
                {
                    if (closing || IsDisposed) return;
                    availableUpdate = latest;
                    sidebar.ShowUpdate(latest);
                    ShowToast("Update " + latest + " is available. Click \"Update to " + latest + "\" at the bottom left.", ToastKind.Info);
                }, null);
            });
        }

        private void RunUpdate()
        {
            if (availableUpdate == null) return;
            if (!ThemedDialog.Ask(this, "Update to " + availableUpdate,
                    "RD Macros " + AppConfig.AppVersion + " → " + availableUpdate + ", from GitHub (" + Updater.Repo + ").\n\n" +
                    "Running macros are stopped, the new version is downloaded and installed, and the app restarts by itself.\n\n" +
                    "Your settings stay: combat buttons, FastFlag and backups are not touched.",
                    "Update now", "Later")) return;

            sidebar.UpdateButton.Enabled = false;
            sidebar.UpdateButton.Text = "Updating…";
            Cursor = Cursors.WaitCursor;
            acting = true;
            try { manager.StopAll(); } finally { acting = false; }   // SpeedAutoClicker.exe can't be replaced while it runs
            string appDir = cfg.BaseDir;
            var ui = System.Threading.SynchronizationContext.Current;
            System.Threading.ThreadPool.QueueUserWorkItem(delegate
            {
                string error = null, installed = null;
                try
                {
                    string zip = Updater.Download();
                    try { installed = Updater.Install(zip, appDir); }
                    finally { try { File.Delete(zip); } catch (Exception) { } }
                }
                catch (Exception ex) { error = ex.Message; }
                ui.Post(delegate
                {
                    Cursor = Cursors.Default;
                    if (error != null)
                    {
                        sidebar.UpdateButton.Enabled = true;
                        sidebar.ShowUpdate(availableUpdate);
                        ThemedDialog.Tell(this, "The update didn't work", error + "\n\nYour app wasn't changed: keep using this version and try again later.");
                        return;
                    }
                    // Start the new version; it waits for this one to close (single-instance lock).
                    try
                    {
                        Process.Start(new ProcessStartInfo(Path.Combine(appDir, Updater.ExeName), "/updated") { WorkingDirectory = appDir, UseShellExecute = false });
                    }
                    catch (Exception ex)
                    {
                        ThemedDialog.Tell(this, "Updated to " + installed, "The update is installed, but the app couldn't restart by itself (" + ex.Message + "). Open RD Macros again.");
                    }
                    Close();
                }, null);
            });
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            sidebar.UpdateButton.Click += delegate { RunUpdate(); };
            CheckForUpdate();
            if (!cfg.AhkV2.Found) { PromptInstallAutoHotkey(); return; }
            if (cfg.Combat.Problems.Count > 0)
                ShowToast("Some saved combat controls couldn't be used, so the original buttons are used. Open Combat controls to set them again.", ToastKind.Error);
        }

        /// <summary>The macros need AutoHotkey v2; if it isn't installed, say so once with a button to get it.</summary>
        private void PromptInstallAutoHotkey()
        {
            bool get = ThemedDialog.Ask(this, "AutoHotkey v2 is needed",
                "The macros run on AutoHotkey v2, and it isn't installed on this PC, so no macro can start yet.\n\n" +
                "It's free and official. Click \"Get AutoHotkey\" to open its download page, install the v2 version, " +
                "then close and reopen RD Macros.\n\n" +
                "(The Fast Flags page works without it.)",
                "Get AutoHotkey", "Later");
            if (!get) return;
            try { Process.Start(new ProcessStartInfo("https://www.autohotkey.com/download/") { UseShellExecute = true }); }
            catch (Exception)
            {
                try { Clipboard.SetText("https://www.autohotkey.com/download/"); } catch (Exception) { }
                ThemedDialog.Tell(this, "Couldn't open the browser",
                    "Go to this page yourself to download AutoHotkey v2 (the link is copied for you):\n\nhttps://www.autohotkey.com/download/");
            }
        }

        private void StopAll()
        {
            int n = manager.All.Count(x => x.IsActive);
            acting = true;
            try { manager.StopAll(); }
            finally { acting = false; }
            if (n > 0) ShowToast("All macros stopped.", ToastKind.Info);
        }

        private void OpenFolder(MacroRunner r)
        {
            string path = r.Def.FullPath(cfg);
            try
            {
                if (File.Exists(path)) Process.Start("explorer.exe", "/select,\"" + path + "\"");
                else Process.Start("explorer.exe", "\"" + Path.GetDirectoryName(path) + "\"");
            }
            catch (Exception ex) { ShowToast("Couldn't open the folder: " + ex.Message, ToastKind.Error); }
        }

        private void OnRunnerChanged(MacroRunner r)
        {
            if (closing || IsDisposed) return;
            RefreshAll();
            if (acting) return;   // the click handler reports its own result
            // Things that happened on their own (a script error, its own quit key) get a notice too.
            if (r.State == MacroState.Error && r.Message != null)
                ShowToast(r.Def.Name + " couldn't keep running: " + r.Message, ToastKind.Error);
            else if (r.State == MacroState.Off && r.Message != null && !r.MessageIsError)
                ShowToast(r.Def.Name + ": " + r.Message, ToastKind.Info);
        }

        private void RefreshAll()
        {
            foreach (var page in pages)
            {
                page.SetRunning(manager.AllActiveIn(page.Category.Id));
                foreach (var card in page.Cards)
                {
                    List<MacroRunner> with;
                    var keys = manager.SharedHotkeys(card.Runner, out with);
                    card.Info = keys.Count == 0 ? null :
                        string.Join(", ", keys.ToArray()) + (keys.Count == 1 ? " is" : " are") + " also a hotkey of " +
                        string.Join(", ", with.Select(w => w.Def.Name).ToArray()) + ". While both run, only one of them gets it.";
                    card.Sync();
                }
            }
            foreach (var item in sidebar.Items)
            {
                if (item.Category.Versions.Length == 0) continue;   // Performance has its own status
                var on = manager.AllActiveIn(item.Category.Id);
                item.SetStatus(on.Count == 0 ? null : on.Count == 1 ? on[0].Def.NavText + " ON" : on.Count + " ON");
            }
            sidebar.StopAll.Enabled = manager.All.Any(x => x.IsActive);
        }

        /// <summary>A green notice at the bottom (for example "Updated to version 0.02.").</summary>
        public void Notice(string text) { ShowToast(text, ToastKind.Success); }

        private void ShowToast(string text, ToastKind kind)
        {
            if (closing) return;
            toast.Show(text, kind, content);
        }

        // ---------------- closing ----------------

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            closing = true;
            heartbeat.Stop();
            Cursor = Cursors.WaitCursor;
            manager.StopAll();          // polite exit for each (OnExit code runs), force after 2 s
            try { cfg.Save(); } catch (Exception) { }
            base.OnFormClosing(e);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) heartbeat.Dispose();
            base.Dispose(disposing);
        }
    }
}
