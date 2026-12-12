// Combat Controls tests:  Tests.exe --bindings <appDir>
// Uses a temporary ini (your RogueDemonMacros.ini is not touched) and puts the AutoClicker's own
// settings file back exactly as it was at the end. The in-game part sends real keys and clicks to the
// fake "Roblox" window, so it briefly takes over the keyboard and mouse (skip with RDM_NO_INPUT=1).
using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using RogueDemonMacros.Config;
using RogueDemonMacros.Core;
using RogueDemonMacros.Macros;
using RogueDemonMacros.Processes;
using RogueDemonMacros.UI;

namespace RdmTests
{
    internal static partial class Harness
    {
        [DllImport("user32.dll", EntryPoint = "mouse_event")] private static extern void MouseEv(uint flags, int dx, int dy, int data, UIntPtr extra);
        [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();

        private static CombatControls cc;
        private static FakeGame game;

        private static int BindingTests(string dir)
        {
            Native.SetProcessDPIAware();
            using (var probe = new Form()) Theme.Init(probe);
            appDir = dir;
            testDir = Path.Combine(Path.GetTempPath(), "rdm-bindings-" + System.Diagnostics.Process.GetCurrentProcess().Id);
            Directory.CreateDirectory(testDir);
            File.WriteAllText(Path.Combine(testDir, "RogueDemonMacros.ini"),
                "[Paths]\r\nAutoHotkeyV1=\r\nAutoHotkeyV2=\r\nMacrosFolder=" + Path.Combine(dir, "macros") + "\r\n[App]\r\nLastCategory=combat\r\n", Encoding.Unicode);
            string clickerCfg = SpeedClickerSettings.ConfigPath;
            byte[] clickerBackup = File.Exists(clickerCfg) ? File.ReadAllBytes(clickerCfg) : null;
            try
            {
                cfg = AppConfig.Load(testDir);
                cc = cfg.Combat;
                manager = new MacroManager(cfg, MacroCatalog.Create(cfg), SynchronizationContext.Current);

                Run("Defaults are the original buttons", TestDefaults);
                Run("Invalid bindings are refused, nothing changes", TestRefused);
                Run("Each macro is independent; saved and restored from the ini", TestIndependentAndPersisted);
                Run("Missing / invalid saved values fall back to the originals", TestInvalidSaved);
                Run("Scripts fall back to the originals on bad arguments", TestScriptFallback);
                Run("AutoClicker: bindings go into its own settings file", TestClickerFile);
                if (!NoInput)
                {
                    game = FakeGame.Start(appDir, testDir);
                    Run("Original Macro V1: every kind of trigger / output works in game", TestM1InGame);
                    Run("M2 AutoClicker: every kind of trigger / output works in game", TestM2InGame);
                    Run("AutoClicker: new hotkey + button work in game", TestClickerInGame);
                    Run("Changing a running macro restarts it with the new buttons", TestRestartRunning);
                    game.Dispose();
                    Run("Combat Controls window: listening picks up real buttons, keys and scroll", TestDialogListening);
                }
                else Note("in-game checks skipped (RDM_NO_INPUT=1)");
            }
            finally
            {
                try { manager.StopAll(); } catch (Exception) { }
                if (clickerBackup != null) File.WriteAllBytes(clickerCfg, clickerBackup);
                Check(clickerBackup == null || File.ReadAllBytes(clickerCfg).SequenceEqual(clickerBackup), "AutoClicker settings file restored byte for byte");
                try { Directory.Delete(testDir, true); } catch (Exception) { }
            }
            Console.WriteLine();
            Console.WriteLine("PASSED " + passed + "   FAILED " + failed);
            return failed == 0 ? 0 : 1;
        }

        // ------------------------------------------------------------ model

        private static void TestDefaults()
        {
            foreach (var s in CombatControls.Slots)
                Check(cc.Get(s.MacroId, s.Key) == s.Default || s.MacroId == CombatControls.ClickerId,
                      s.MacroId + " " + s.Label + " = " + InputBinding.DisplayName(cc.Get(s.MacroId, s.Key)));
            Check(manager.Get("m1-v1").Def.Arguments == "/on /trigger=LButton /output=LButton", "Original Macro V1 args: " + manager.Get("m1-v1").Def.Arguments);
            Check(manager.Get("m2-clicker").Def.Arguments == "/on /trigger=XButton1 /output=RButton", "M2 args: " + manager.Get("m2-clicker").Def.Arguments);
            Check(manager.Get("breathing-v1").Def.Arguments == "" && manager.Get("breathing-v2").Def.Arguments == "/on", "Breathing macros untouched");
        }

        private static void TestRefused()
        {
            Check(cc.Set("m1-v1", "Trigger", "vk73") != null, "F4 refused (pause key)");
            Check(cc.Set("m2-clicker", "Output", "vk75") != null, "F6 refused (quit key)");
            Check(cc.Set("m2-clicker", "Trigger", "WheelUp") != null, "Scroll refused as a hold trigger");
            Check(cc.Set("m1-v1", "Trigger", "WheelDown") != null, "Scroll refused as a tap trigger");
            Check(cc.Set(CombatControls.ClickerId, "Output", "vk45") != null, "Keyboard key refused as AutoClicker output");
            Check(cc.Set(CombatControls.ClickerId, "Output", "XButton1") != null, "Mouse 4 refused as AutoClicker output");
            Check(cc.Set("m1-v1", "Output", "Banana") != null, "Unknown name refused");
            Check(cc.Get("m1-v1", "Trigger") == "LButton" && cc.Get("m2-clicker", "Output") == "RButton", "nothing changed");
        }

        private static void TestIndependentAndPersisted()
        {
            Check(cc.Set("m2-clicker", "Output", "vk45") == null, "M2 output set to E");
            Check(cc.Set("m2-clicker", "Trigger", "XButton2") == null, "M2 trigger set to Mouse 5");
            Check(cc.Get("m1-v1", "Trigger") == "LButton" && cc.Get("m1-v1", "Output") == "LButton", "Original Macro V1 unchanged");
            var fresh = new CombatControls(cfg.IniPath, SpeedClickerSettings.ConfigPath);
            Check(fresh.Get("m2-clicker", "Output") == "vk45" && fresh.Get("m2-clicker", "Trigger") == "XButton2", "restored after restart (read back from the ini)");
            Check(fresh.Get("m1-v1", "Output") == "LButton", "other macro still default after restart");
            Check(cc.Reset("m2-clicker") == null && cc.IsDefault("m2-clicker"), "Reset to default");
            fresh = new CombatControls(cfg.IniPath, SpeedClickerSettings.ConfigPath);
            Check(fresh.Get("m2-clicker", "Output") == "RButton" && fresh.Get("m2-clicker", "Trigger") == "XButton1", "reset is saved too");
        }

        private static void TestInvalidSaved()
        {
            Native.WritePrivateProfileString(CombatControls.Section, "m2-clicker.Trigger", "Banana", cfg.IniPath);
            Native.WritePrivateProfileString(CombatControls.Section, "m1-v1.Output", "vk73", cfg.IniPath);
            Native.WritePrivateProfileString(CombatControls.Section, "m1-v1.Trigger", "WheelUp", cfg.IniPath);
            Native.WritePrivateProfileString(CombatControls.Section, "m2-clicker.Output", "", cfg.IniPath);
            cc.Reload();
            Check(cc.Get("m2-clicker", "Trigger") == "XButton1" && cc.Get("m1-v1", "Output") == "LButton" && cc.Get("m1-v1", "Trigger") == "LButton",
                  "invalid values replaced by the originals");
            Check(cc.Get("m2-clicker", "Output") == "RButton", "missing value = original");
            Check(cc.Problems.Count == 3, "3 problems reported for the notice: " + string.Join("; ", cc.Problems.ToArray()));
            cc.Reset("m1-v1"); cc.Reset("m2-clicker"); cc.Reload();
            Check(cc.Problems.Count == 0, "clean after reset");
        }

        private static void TestScriptFallback()
        {
            var r = manager.Get("m2-clicker");
            string keep = r.Def.Arguments;
            r.Def.Arguments = "/on /trigger=Banana /output=vk73";
            StartAndWait(r);
            string keys = AhkView(r.Pid, 65408, "XButton1");
            Check(keys.Contains("XButton1"), "bad trigger → Mouse 4 hotkey", keys);
            string vars = AhkView(r.Pid, 65407, "output");
            Check(vars.Contains("RButton"), "bad output → Right Click", Line(vars, "output"));
            StopAndCheck(r);
            r.Def.Arguments = keep;
        }

        private static void TestClickerFile()
        {
            if (!cc.ClickerConfigExists) { Note("AutoClicker has no settings file yet: skipped"); return; }
            Check(cc.Set(CombatControls.ClickerId, "Trigger", "vk77") == null, "AutoClicker trigger set to F8");
            Check(cc.Set(CombatControls.ClickerId, "Output", "RButton") == null, "AutoClicker output set to Right Click");
            string text = File.ReadAllText(SpeedClickerSettings.ConfigPath);
            Check(text.Contains("&lt;string&gt;F8&lt;/string&gt;"), "ac.config Hotkey = F8");
            Check(text.Contains("<setting name=\"MouseButton\" serializeAs=\"String\">Right</setting>"), "ac.config MouseButton = Right");
            Check(text.Contains("<setting name=\"ClickRate\" serializeAs=\"String\">"), "its other settings kept");
            var d = manager.Get(CombatControls.ClickerId).Def;
            MacroCatalog.ApplyCombatControls(d, cc);
            Check(d.Controls[0].Keys == "Hold F8" && d.Controls[0].Action.StartsWith("Right"), "card shows: " + d.Controls[0].Keys + " · " + d.Controls[0].Action);
            Check(d.GlobalHotkeys.SequenceEqual(new[] { "F8" }), "clash check uses the new hotkey");
            Check(cc.Get("m1-v1", "Trigger") == "LButton", "other macros unchanged");
            Check(cc.Reset(CombatControls.ClickerId) == null && cc.Get(CombatControls.ClickerId, "Trigger") == "XButton2" && cc.Get(CombatControls.ClickerId, "Output") == "LButton", "reset: Mouse 5 / Left Click");
            MacroCatalog.ApplyCombatControls(d, cc);
        }

        // ------------------------------------------------------------ in game

        private static void Press(string token, bool down)
        {
            switch (token)
            {
                case "LButton": MouseEv(down ? 0x02u : 0x04u, 0, 0, 0, UIntPtr.Zero); break;
                case "RButton": MouseEv(down ? 0x08u : 0x10u, 0, 0, 0, UIntPtr.Zero); break;
                case "MButton": MouseEv(down ? 0x20u : 0x40u, 0, 0, 0, UIntPtr.Zero); break;
                case "XButton1": MouseEv(down ? 0x80u : 0x100u, 0, 0, 1, UIntPtr.Zero); break;
                case "XButton2": MouseEv(down ? 0x80u : 0x100u, 0, 0, 2, UIntPtr.Zero); break;
                default: Key((byte)InputBinding.KeyCode(token), down); break;
            }
        }

        private static string LogName(string token)
        {
            switch (token)
            {
                case "LButton": return "mdown Left";
                case "RButton": return "mdown Right";
                case "MButton": return "mdown Middle";
                case "XButton1": return "mdown XButton1";
                case "XButton2": return "mdown XButton2";
                case "WheelUp": return "wheel up";
                case "WheelDown": return "wheel down";
                default: return "kdown " + (Keys)InputBinding.KeyCode(token);
            }
        }

        /// <summary>Puts the fake game in front with the cursor on it; false (and nothing is sent) if it can't.</summary>
        private static bool Focus()
        {
            if (!game.Activate()) { NoGame(); return false; }
            Cursor.Position = game.Center();
            Thread.Sleep(120);
            return true;
        }

        private static MacroRunner StartWith(string id, string trigger, string output, string extraArgs = "")
        {
            Check(cc.Set(id, "Trigger", trigger) == null && cc.Set(id, "Output", output) == null, id + ": " + InputBinding.DisplayName(trigger) + " → " + InputBinding.DisplayName(output) + " saved");
            var r = manager.Get(id);
            MacroCatalog.ApplyCombatControls(r.Def, cc);
            r.Def.Arguments += extraArgs;
            StartAndWait(r);
            string cmd = CommandLine(r.Pid) ?? "";
            Check(cmd.Contains("/trigger=" + trigger) && cmd.Contains("/output=" + output), "started with /trigger=" + trigger + " /output=" + output);
            string keys = AhkView(r.Pid, 65408, trigger);
            Check(keys.Contains(trigger), "hotkey " + trigger + " registered", keys);
            return r;
        }

        private static void TestM1InGame()
        {
            var cases = new[]
            {
                new[] { "LButton", "LButton" },    // original
                new[] { "XButton1", "RButton" },
                new[] { "XButton2", "WheelUp" },
                new[] { "vk45", "vk51" },          // E → Q
                new[] { "MButton", "WheelDown" },
                new[] { "RButton", "XButton1" },
                new[] { "vk20", "MButton" },       // Space → Middle
                new[] { "vkA0", "XButton2" },      // Left Shift → Mouse 5
            };
            foreach (var c in cases)
            {
                string trig = c[0], outp = c[1];
                var r = StartWith("m1-v1", trig, outp);
                if (!Focus()) { r.Stop(); return; }
                int before = game.Count(LogName(outp)), trigBefore = game.Count(LogName(trig));
                Press(trig, true); Thread.Sleep(40); Press(trig, false);
                Thread.Sleep(600);
                int got = game.Count(LogName(outp)) - before;
                int expected = trig == outp ? 11 : 10;   // the tap itself reaches the game too
                Check(got == expected, "tap " + InputBinding.DisplayName(trig) + " → " + got + "× " + InputBinding.DisplayName(outp) + " (expected " + expected + ")");
                Check(game.Count(LogName(trig)) - trigBefore >= 1, "the tap itself still reaches the game");

                if (trig != "LButton")
                {
                    // The old button no longer triggers it.
                    before = game.Count(LogName(outp));
                    Press("LButton", true); Thread.Sleep(40); Press("LButton", false);
                    Thread.Sleep(500);
                    int stray = game.Count(LogName(outp)) - before - (outp == "LButton" ? 1 : 0);
                    Check(stray == 0, "Left Click no longer triggers it (" + stray + " extra)");
                }
                StopAndCheck(r);
            }
            cc.Reset("m1-v1");
            MacroCatalog.ApplyCombatControls(manager.Get("m1-v1").Def, cc);
        }

        private static void TestM2InGame()
        {
            Note("Simulated presses never count as physical, so the test build (/testinput) follows the trigger's own up event instead of its physical state.");
            var cases = new[]
            {
                new[] { "XButton1", "RButton" },   // original
                new[] { "XButton2", "LButton" },
                new[] { "vk46", "WheelUp" },       // F → scroll up
                new[] { "MButton", "vk47" },       // Middle → G
                new[] { "LButton", "XButton2" },   // Left passes through
                new[] { "RButton", "WheelDown" },
                new[] { "vk51", "MButton" },       // Q → Middle
            };
            foreach (var c in cases)
            {
                string trig = c[0], outp = c[1];
                var r = StartWith("m2-clicker", trig, outp, " /testinput");
                if (!Focus()) { r.Stop(); return; }
                int before = game.Count(LogName(outp)), trigBefore = game.Count(LogName(trig));
                Press(trig, true); Thread.Sleep(400); Press(trig, false);
                Thread.Sleep(150);
                int got = game.Count(LogName(outp)) - before;
                Check(got >= 10, "hold " + InputBinding.DisplayName(trig) + " 0.4 s → " + got + "× " + InputBinding.DisplayName(outp));
                int after = game.Count(LogName(outp));
                Thread.Sleep(300);
                Check(game.Count(LogName(outp)) == after, "stops when let go");
                int trigSeen = game.Count(LogName(trig)) - trigBefore;
                if (trig == "LButton") Check(trigSeen >= 1, "Left Click trigger still reaches the game");
                else Check(trigSeen == 0, InputBinding.DisplayName(trig) + " is used only as the trigger (game didn't get it)");

                if (trig != "XButton1")
                {
                    before = game.Count(LogName(outp));
                    Press("XButton1", true); Thread.Sleep(300); Press("XButton1", false);
                    Thread.Sleep(200);
                    Check(game.Count(LogName(outp)) == before, "Mouse 4 no longer triggers it");
                }
                StopAndCheck(r);
            }
            cc.Reset("m2-clicker");
            MacroCatalog.ApplyCombatControls(manager.Get("m2-clicker").Def, cc);
        }

        private static void TestClickerInGame()
        {
            if (!cc.ClickerConfigExists) { Note("AutoClicker has no settings file yet: skipped"); return; }
            var r = manager.Get(CombatControls.ClickerId);
            foreach (var c in new[] { new[] { "vk77", "RButton" }, new[] { "MButton", "MButton" }, new[] { "XButton2", "LButton" } })
            {
                string trig = c[0], outp = c[1];
                Check(cc.Set(r.Def.Id, "Trigger", trig) == null && cc.Set(r.Def.Id, "Output", outp) == null, "AutoClicker: " + InputBinding.DisplayName(trig) + " → " + InputBinding.DisplayName(outp) + " saved");
                MacroCatalog.ApplyCombatControls(r.Def, cc);
                StartAndWait(r);
                Check(WaitFor(() => r.WindowKnown, 6000), "loaded");
                Pump(1200);
                if (!Focus()) { r.Stop(); return; }
                int before = game.Count(LogName(outp));
                Press(trig, true); Thread.Sleep(400); Press(trig, false);
                Thread.Sleep(300);
                int got = game.Count(LogName(outp)) - before - (trig == outp ? 1 : 0);
                Check(got >= 5, "hold " + InputBinding.DisplayName(trig) + " → " + got + "× " + InputBinding.DisplayName(outp));
                StopAndCheck(r);
                cc.Reload();
                Check(cc.Get(r.Def.Id, "Trigger") == trig && cc.Get(r.Def.Id, "Output") == outp, "still set after it saved its own settings on close");
            }
            cc.Reset(r.Def.Id);
            MacroCatalog.ApplyCombatControls(r.Def, cc);
        }

        private static void TestRestartRunning()
        {
            Bitmap logo = LoadLogoForTest();
            var form = new MainForm(cfg, manager, logo);
            var change = typeof(MainForm).GetMethod("ChangeCombatControl", BindingFlags.NonPublic | BindingFlags.Instance);
            var r = manager.Get("m2-clicker");
            MacroCatalog.ApplyCombatControls(r.Def, cc);
            StartAndWait(r);
            int oldPid = r.Pid;
            var args = new object[] { "m2-clicker", (Func<string>)(() => cc.Set("m2-clicker", "Trigger", "XButton2")), false };
            string err = (string)change.Invoke(form, args);
            Check(err == null && (bool)args[2], "saved and restarted" + (err == null ? "" : ": " + err));
            WaitRunning(r);
            Check(r.Pid != oldPid && Exited(oldPid), "old process ended, new one running");
            string cmd = CommandLine(r.Pid) ?? "";
            Check(cmd.Contains("/trigger=XButton2"), "new process uses Mouse 5: " + cmd);
            Check(r.Def.Controls[0].Keys == "Hold Mouse 5", "card shows Hold Mouse 5");
            Check(manager.Get("m1-v1").Def.Arguments == "/on /trigger=LButton /output=LButton", "Original Macro V1 untouched");
            args = new object[] { "m2-clicker", (Func<string>)(() => cc.Reset("m2-clicker")), false };
            change.Invoke(form, args);
            r.Stop();
            Check(cc.IsDefault("m2-clicker"), "reset back to the originals");
            form.Dispose();
        }

        // ------------------------------------------------------------ the window

        private static void TestDialogListening()
        {
            var combat = manager.Categories.First(c => c.Id == "combat");
            string lastWritten = null;
            CombatControlWriter writer = delegate (string id, Func<string> write, out bool restarted) { restarted = false; lastWritten = id; return write(); };
            var d = new CombatControlsDialog(cc, combat.Versions, writer) { StartPosition = FormStartPosition.CenterScreen, TopMost = true };
            d.Show();
            Pump(300);
            for (int i = 0; i < 20 && GetForegroundWindow() != d.Handle; i++) { Native.keybd_event(0x12, 0, 0, UIntPtr.Zero); Native.keybd_event(0x12, 0, 2, UIntPtr.Zero); Native.SetForegroundWindow(d.Handle); Pump(80); }
            if (GetForegroundWindow() != d.Handle) { Check(false, "could not bring the Combat controls window to the front"); d.Close(); return; }

            var chips = Find<BindingChip>(d).ToList();
            Check(chips.Count == 6, "6 bindings shown (2 per combat macro)");
            Check(chips.Select(c => c.Text).SequenceEqual(new[] { "Left Click", "Left Click", "Mouse 5", "Left Click", "Mouse 4", "Right Click" }),
                  "current bindings shown: " + string.Join(", ", chips.Select(c => c.Text).ToArray()));
            Func<string, string, BindingChip> chip = (id, key) => chips.First(c => c.Slot.MacroId == id && c.Slot.Key == key);

            Action<BindingChip> clickChip = c =>
            {
                Cursor.Position = c.PointToScreen(new Point(c.Width / 2, c.Height / 2));
                Pump(60);
                MouseEv(0x02, 0, 0, 0, UIntPtr.Zero); Pump(30); MouseEv(0x04, 0, 0, 0, UIntPtr.Zero);
                Pump(150);
            };

            // Mouse 5 as M2's hold button
            var t = chip("m2-clicker", "Trigger");
            clickChip(t);
            Check(t.Listening, "clicking a binding starts listening");
            Press("XButton2", true); Pump(30); Press("XButton2", false); Pump(150);
            Check(!t.Listening && t.Text == "Mouse 5" && cc.Get("m2-clicker", "Trigger") == "XButton2" && lastWritten == "m2-clicker", "pressed Mouse 5 → saved as Mouse 5");

            // A key as M2's output
            var o = chip("m2-clicker", "Output");
            clickChip(o);
            Press("vk45", true); Pump(30); Press("vk45", false); Pump(150);
            Check(o.Text == "E" && cc.Get("m2-clicker", "Output") == "vk45", "pressed E → saved as E");

            // Scroll as Original Macro V1's output
            var mo = chip("m1-v1", "Output");
            clickChip(mo);
            MouseEv(0x800, 0, 0, -120, UIntPtr.Zero); Pump(150);
            Check(mo.Text == "Scroll Down" && cc.Get("m1-v1", "Output") == "WheelDown", "scrolled down → saved as Scroll Down");

            // Left click while listening = Left Click (here: change the M1 trigger to Right then back to Left)
            var mt = chip("m1-v1", "Trigger");
            clickChip(mt);
            Press("RButton", true); Pump(30); Press("RButton", false); Pump(150);
            Check(mt.Text == "Right Click" && cc.Get("m1-v1", "Trigger") == "RButton", "right-clicked → Right Click");
            clickChip(mt);
            clickChip(mt);
            Check(mt.Text == "Left Click" && cc.Get("m1-v1", "Trigger") == "LButton", "left-clicked → Left Click");

            // Scroll refused for a hold trigger, Esc cancels, F4 refused
            clickChip(t);
            MouseEv(0x800, 0, 0, 120, UIntPtr.Zero); Pump(150);
            Check(!t.Listening && cc.Get("m2-clicker", "Trigger") == "XButton2", "scroll refused for the hold button (unchanged)");
            clickChip(t);
            Press("vk1B", true); Pump(30); Press("vk1B", false); Pump(150);
            Check(!t.Listening && d.Visible && cc.Get("m2-clicker", "Trigger") == "XButton2", "Esc cancels (window stays, unchanged)");
            clickChip(t);
            Press("vk73", true); Pump(30); Press("vk73", false); Pump(150);
            Check(cc.Get("m2-clicker", "Trigger") == "XButton2", "F4 refused");

            // Reset buttons
            var resetM2 = Find<FlatButton>(d).Where(b => b.Text == "Reset to default").ToList();
            Check(resetM2.Count == 3, "a Reset to default button per macro");
            foreach (var b in resetM2) if (b.Enabled) { Cursor.Position = b.PointToScreen(new Point(b.Width / 2, b.Height / 2)); Pump(60); MouseEv(0x02, 0, 0, 0, UIntPtr.Zero); Pump(30); MouseEv(0x04, 0, 0, 0, UIntPtr.Zero); Pump(200); }
            Check(cc.IsDefault("m1-v1") && cc.IsDefault("m2-clicker"), "Reset to default restores the originals");
            Check(chips.Select(c => c.Text).Take(2).Concat(chips.Skip(4).Select(c => c.Text)).SequenceEqual(new[] { "Left Click", "Left Click", "Mouse 4", "Right Click" }), "chips show the originals again");
            d.Close();
            d.Dispose();
        }
    }
}
