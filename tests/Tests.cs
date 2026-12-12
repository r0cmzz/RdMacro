// Test harness for Rogue Demon Macros. Built together with the app sources by run-tests.ps1.
//   Tests.exe <appDir>                 process + macro tests
//   Tests.exe --ui <appDir> <outDir>   drives the real window and saves screenshots
//   Tests.exe --hold <appDir>          (internal) starts a macro and waits to be killed
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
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
        private static int passed, failed;
        private static string appDir, testDir;
        private static AppConfig cfg;
        private static MacroManager manager;

        [STAThread]
        private static int Main(string[] args)
        {
            SynchronizationContext.SetSynchronizationContext(new WindowsFormsSynchronizationContext());
            if (args[0] == "--hold") return Hold(args[1]);
            if (args[0] == "--ui") return UiTests(args[1], args[2]);
            if (args[0] == "--render") return RenderOffscreen(args[1], args[2]);
            if (args[0] == "--clicker") return ClickerStopTest(args[1]);
            if (args[0] == "--flags") return FlagTests.Run(args[1]);
            if (args[0] == "--bindings") return BindingTests(args[1]);
            if (args[0] == "--updater") { Run("Updater: check, install, keep your data", UpdaterTest); Console.WriteLine("PASSED " + passed + "   FAILED " + failed); return failed == 0 ? 0 : 1; }
            if (args[0] == "--fboost")
            {
                appDir = args[1]; cfg = AppConfig.Load(args[1]);
                manager = new MacroManager(cfg, MacroCatalog.Create(cfg), SynchronizationContext.Current);
                Run("Block", delegate
                {
                    var r = manager.Get("f-booster");
                    Check(r.Def.CategoryId == "combat" && r.Def.Group == "block", "on the Combat page, own group (runs alongside M1 / M2)");
                    StartAndWait(r);
                    CheckCommandLine(r, "AutoHotkey64.exe", "Block.ahk", "/on" + cfg.Combat.ScriptArguments("f-booster"));
                    string vars = AhkView(r.Pid, 65407, "enabled");
                    Check(Regex.IsMatch(vars, @"(?m)^enabled\b[^\r\n]*:\s*1\s*$"), "enabled = 1 (armed by the app)", Line(vars, "enabled"));
                    Check(Regex.IsMatch(vars, @"(?m)^trigger\b[^\r\n]*vk46"), "trigger = F (vk46)", Line(vars, "trigger"));
                    string keys = AhkView(r.Pid, 65408, "vk46");
                    Check(keys.Contains("~vk46") && keys.Contains("~F4") && keys.Contains("~F6") && keys.Contains("~/"), "hotkeys ~F, ~F4, ~F6, chat ~/ registered", keys);
                    var m1 = manager.Get("m1-v1");
                    manager.Start(manager.PlanStart("m1-v1"), false); WaitRunning(m1);
                    Check(r.State == MacroState.Running && m1.State == MacroState.Running, "Block + Original Macro V1 run together");
                    manager.StopAll();
                    Check(r.State == MacroState.Off && m1.State == MacroState.Off, "both stopped");
                });
                Console.WriteLine("PASSED " + passed + "   FAILED " + failed);
                return failed == 0 ? 0 : 1;
            }
            if (args[0] == "--perfui") return PerfUiTest(args[1]);
            if (args[0] == "--screen")
            {
                // Real on-screen capture of one page (nothing is started).
                Native.SetProcessDPIAware();
                using (var probe = new Form()) Theme.Init(probe);
                cfg = AppConfig.Load(args[1]);
                manager = new MacroManager(cfg, MacroCatalog.Create(cfg), SynchronizationContext.Current);
                var form = new MainForm(cfg, manager, LoadLogoForTest());
                form.StartPosition = FormStartPosition.CenterScreen;
                form.TopMost = true;
                form.Show();
                Pump(400);
                Click(Find<NavItem>(form).First(n => n.Category.Id == args[2]));
                if (args.Length > 4 && args[4] == "update") Find<Sidebar>(form).First().ShowUpdate("0.03");   // show the update button
                Pump(900);
                // Only this window (DrawToBitmap): no other programs or overlays end up in the picture.
                using (var shot = new Bitmap(form.ClientSize.Width, form.ClientSize.Height))
                {
                    form.DrawToBitmap(shot, new Rectangle(Point.Empty, shot.Size));
                    shot.Save(args[3]);
                }
                form.Close();
                return 0;
            }
            if (args[0] == "--m2")
            {
                appDir = args[1]; cfg = AppConfig.Load(args[1]);
                manager = new MacroManager(cfg, MacroCatalog.Create(cfg), SynchronizationContext.Current);
                Run("M2 AutoClicker", delegate
                {
                    var r = manager.Get("m2-clicker");
                    StartAndWait(r);
                    CheckCommandLine(r, "AutoHotkey64.exe", "M2 AutoClicker.ahk", "/on" + cfg.Combat.ScriptArguments("m2-clicker"));
                    string vars = AhkView(r.Pid, 65407, "enabled");
                    Check(Regex.IsMatch(vars, @"(?m)^enabled\b[^\r\n]*:\s*1\s*$"), "enabled = 1 (on when started from the app)", Line(vars, "enabled"));
                    string keys = AhkView(r.Pid, 65408, "XButton1");
                    Check(keys.Contains("XButton1") && keys.Contains("~F4") && keys.Contains("~F6"), "hotkeys XButton1 (Mouse 4), ~F4, ~F6 registered");
                    StopAndCheck(r);

                    // Same Combat page, different groups: M2 runs alongside an M1 macro.
                    var clicker = manager.Get("m1-v2"); var orig = manager.Get("m1-v1");
                    Check(manager.Start(manager.PlanStart("m1-v2"), false) == null, "AutoClicker (M1) started"); WaitRunning(clicker);
                    var plan = manager.PlanStart("m2-clicker");
                    Check(plan.WillStop.Count == 0, "starting M2 stops nothing");
                    manager.Start(plan, false); WaitRunning(r);
                    Check(clicker.State == MacroState.Running && r.State == MacroState.Running, "AutoClicker + M2 run together");
                    plan = manager.PlanStart("m1-v1");
                    Check(plan.WillStop.Count == 1 && plan.WillStop[0] == clicker, "switching to Original Macro V1 stops only the AutoClicker");
                    manager.Start(plan, false); WaitRunning(orig);
                    Check(clicker.State == MacroState.Off && orig.State == MacroState.Running && r.State == MacroState.Running, "Original Macro V1 + M2 run together, AutoClicker off");
                    Check(manager.AllActiveIn("combat").Count == 2, "Combat shows 2 running");
                    manager.StopAll();
                });
                Console.WriteLine("PASSED " + passed + "   FAILED " + failed);
                return failed == 0 ? 0 : 1;
            }
            if (args[0] == "--m1") { appDir = args[1]; cfg = AppConfig.Load(args[1]); manager = new MacroManager(cfg, MacroCatalog.Create(cfg), SynchronizationContext.Current); Run("Original Macro V1 on AutoHotkey v2", TestM1V1); Console.WriteLine("PASSED " + passed + "   FAILED " + failed); return failed == 0 ? 0 : 1; }
            if (args[0].StartsWith("--") || !Directory.Exists(Path.Combine(args[0], "macros")))
            {
                Console.WriteLine("Unknown option or not an app folder: " + args[0]);
                return 2;
            }

            appDir = args[0];
            testDir = Path.Combine(Path.GetTempPath(), "rdm-tests-" + Process.GetCurrentProcess().Id);
            Directory.CreateDirectory(testDir);
            cfg = AppConfig.Load(appDir);
            manager = new MacroManager(cfg, MacroCatalog.Create(cfg), SynchronizationContext.Current);

            Run("Runtimes are found", TestRuntimes);
            Run("M1 V1 (Original M1) starts armed, hotkeys live, stops cleanly", TestM1V1);
            Run("M1 V2 (Speed AutoClicker) starts, window opens, clicks in game window, closes", TestM1V2);
            Run("Breathing V1 (brthnX2) starts, G burst works in game window, stops", TestBreathingV1);
            Run("Breathing V2 (Local D) starts ON, breathes in game window, F6 works, OnExit runs", TestBreathingV2);
            Run("Same category: switching versions stops the other", TestSwitching);
            Run("Different categories run together; shared F6 is reported", TestCrossCategory);
            Run("No duplicate processes", TestNoDuplicates);
            Run("Errors: missing runtime, missing file, script error", TestErrors);
            Run("Macro closed outside the app is noticed", TestClosedOutside);
            Run("Outside copy is detected and only closed when allowed", TestOutsideCopy);
            Run("Stop all", TestStopAll);
            Run("App killed: job object ends its macros", TestJobKill);

            manager.StopAll();
            Console.WriteLine();
            Console.WriteLine("PASSED " + passed + "   FAILED " + failed);
            try { Directory.Delete(testDir, true); } catch (Exception) { }
            return failed == 0 ? 0 : 1;
        }

        // ------------------------------------------------------------------ tests

        private static void TestRuntimes()
        {
            Note("AutoHotkey v1.1 is no longer needed: every macro runs on v2.");
            Check(cfg.AhkV2.Found && cfg.AhkV2.Version.StartsWith("2."), "AutoHotkey v2 found: " + cfg.AhkV2.Path + " " + cfg.AhkV2.Version);
            foreach (var r in manager.All) Check(r.Availability() == null, r.Def.Id + " available (" + (r.Availability() ?? "ok") + ")");
        }

        private static void TestM1V1()
        {
            var r = manager.Get("m1-v1");
            StartAndWait(r);
            CheckCommandLine(r, "AutoHotkey64.exe", "Macro m1.ahk", "/on" + cfg.Combat.ScriptArguments("m1-v1"));
            string vars = AhkView(r.Pid, 65407, "enabled");
            Check(Regex.IsMatch(vars, @"(?m)^enabled\b[^\r\n]*:\s*1\s*$"), "enabled = 1 (armed by the app)", Line(vars, "enabled"));
            string keys = AhkView(r.Pid, 65408, "LButton");
            Check(keys.Contains("~F4") && keys.Contains("~F6") && keys.Contains("~LButton"), "hotkeys ~F4 (pause), ~F6 (quit), ~LButton registered");
            Note("Holding LMB needs your physical mouse button (the script checks the physical state), so the 120/s loop itself is not simulated.");
            StopAndCheck(r);
        }

        private static void TestM1V2()
        {
            var r = manager.Get("m1-v2");
            StartAndWait(r);
            CheckCommandLine(r, "SpeedAutoClicker.exe", null, null);
            Check(WaitFor(() => r.WindowKnown && !r.WindowVisible, 6000), "runs in the background: its window exists but is hidden");
            Pump(1700);
            Check(!r.WindowVisible, "still hidden after it finished loading");
            Check(r.ToggleWindow() == true && r.WindowVisible, "window button shows it");
            Pump(300);
            Check(r.ToggleWindow() == false && !r.WindowVisible, "window button hides it again");

            using (var game = FakeGame.Start(appDir, testDir))
            {
                if (game.Activate())
                {
                    var center = game.Center();
                    var old = Cursor.Position;
                    Cursor.Position = center;
                    Thread.Sleep(150);
                    XButton2(true);                 // its configured hotkey: hold Mouse 5
                    Thread.Sleep(400);
                    XButton2(false);
                    Thread.Sleep(400);
                    Cursor.Position = old;
                    int clicks = game.Count("mdown Left");
                    Check(clicks >= 5, "holding Mouse 5 made it click in the game window (" + clicks + " clicks in 0.4 s)");
                    int after = game.Count("mdown Left");
                    Thread.Sleep(300);
                    Check(game.Count("mdown Left") == after, "clicking stopped when Mouse 5 was let go");
                }
                else NoGame();
            }
            StopAndCheck(r);

            // Quick on/off: stopped before its window even exists.
            Check(r.Start() == null, "quick on/off: started");
            Pump(150);
            StopAndCheck(r);
        }

        private static void TestBreathingV1()
        {
            var r = manager.Get("breathing-v1");
            StartAndWait(r);
            CheckCommandLine(r, "AutoHotkey64.exe", "brthnX2.ahk", null);
            string keys = AhkView(r.Pid, 65408, "~F6");
            Check(keys.Contains("~F4") && keys.Contains("~F6"), "hotkeys ~F4 (pause), ~F6 (quit) registered");
            Check(keys.Contains("^g") && keys.Contains("^+g") && Regex.IsMatch(keys, @"(?m)^\S*\s*g\s*$|\tg\b|\bg\r?$") || keys.Contains("\ng"), "hotkeys g, ^g, ^+g registered");

            using (var game = FakeGame.Start(appDir, testDir))
            {
                if (game.Activate())
                {
                    Key(0x47, true); Thread.Sleep(250); Key(0x47, false);
                    Thread.Sleep(400);
                    int downs = game.Count("kdown G");
                    Check(downs >= 18, "one G press -> " + downs + " G presses reached the game (17-tap burst + hold)");
                    Check(game.Last("G").StartsWith("kup"), "G is up again after letting go");
                }
                else NoGame();
            }
            StopAndCheck(r);
        }

        private static void TestBreathingV2()
        {
            var r = manager.Get("breathing-v2");
            StartAndWait(r);
            CheckCommandLine(r, "AutoHotkey64.exe", "auto-breathing.ahk", "/on");
            string vars = AhkView(r.Pid, 65407, "enabled");
            Check(Regex.IsMatch(vars, @"(?m)^enabled\b[^\r\n]*:\s*1\s*$"), "enabled = 1 (switched on by the app)", Line(vars, "enabled"));
            string keys = AhkView(r.Pid, 65408, "F7");
            Check(keys.Contains("~F4") && keys.Contains("~F6") && keys.Contains("F7") && keys.Contains("*w") && keys.Contains("*q"), "hotkeys ~F4 (on/off), ~F6 (quit), F7, *w, *q registered");

            using (var game = FakeGame.Start(appDir, testDir))
            {
                if (game.Activate())
                {
                    // Standing still with an empty bar (the test window is black): it should hold G,
                    // and let go by itself within its 1.4 s safety limit.
                    Check(WaitFor(() => game.Count("kdown G") >= 1, 1500), "standing still: it pressed G by itself");
                    Check(WaitFor(() => game.Count("kup G") >= 1, 2500), "and let go of G by itself (safety limit, bar unreadable)");

                    // W press while it holds G -> G goes up first, then its sprint tap (W down, W up).
                    // (The second half of the double-tap is only sent while W is PHYSICALLY held, which
                    // a test can't fake: injected keys don't count as physical for AutoHotkey.)
                    WaitFor(() => (Native.GetAsyncKeyState(0x47) & 0x8000) != 0, 2500);
                    int wBefore = game.Count("kdown W");
                    Key(0x57, true); Thread.Sleep(120); Key(0x57, false);
                    Check(WaitFor(() => game.Count("kdown W") > wBefore && game.Count("kup W") > 0, 1000), "W press -> sprint tap sent to the game");
                    Check(game.GUpBeforeW(), "G was let go BEFORE W went down");
                    Thread.Sleep(200);

                    // F6 turns it off in game.
                    Key(0x75, true); Thread.Sleep(40); Key(0x75, false);
                    Thread.Sleep(300);
                    string v2 = AhkView(r.Pid, 65407, "enabled");
                    Check(Regex.IsMatch(v2, @"(?m)^enabled\b[^\r\n]*:\s*0\s*$"), "F6 switched it off in game", Line(v2, "enabled"));
                    Key(0x75, true); Thread.Sleep(40); Key(0x75, false);   // back on
                    Thread.Sleep(300);
                    game.Activate();
                    Check(WaitFor(() => (Native.GetAsyncKeyState(0x47) & 0x8000) != 0, 2000), "on again: holding G");
                }
                else NoGame();
            }
            StopAndCheck(r);
            Check((Native.GetAsyncKeyState(0x47) & 0x8000) == 0, "G is not left held after stopping");
        }

        private static void TestSwitching()
        {
            var b1 = manager.Get("breathing-v1");
            var b2 = manager.Get("breathing-v2");
            Check(manager.Start(manager.PlanStart(b1.Def.Id), false) == null, "V1 started");
            WaitRunning(b1);
            int pid1 = b1.Pid;
            var plan = manager.PlanStart(b2.Def.Id);
            Check(plan.WillStop.Count == 1 && plan.WillStop[0] == b1, "plan says V1 will stop");
            Check(manager.Start(plan, false) == null, "V2 started");
            WaitRunning(b2);
            Check(b1.State == MacroState.Off && Exited(pid1), "V1 process ended");
            Check(manager.ActiveIn("breathing") == b2, "only V2 active");

            var m1 = manager.Get("m1-v1");
            var m2 = manager.Get("m1-v2");
            manager.Start(manager.PlanStart(m1.Def.Id), false); WaitRunning(m1);
            int pm1 = m1.Pid;
            manager.Start(manager.PlanStart(m2.Def.Id), false); WaitRunning(m2);
            Check(m1.State == MacroState.Off && Exited(pm1), "M1: V1 ended when V2 started");
            Check(b2.State == MacroState.Running, "switching M1 did not touch Breathing");
            manager.StopAll();
        }

        private static void TestCrossCategory()
        {
            var m1 = manager.Get("m1-v1");
            var b2 = manager.Get("breathing-v2");
            manager.Start(manager.PlanStart(m1.Def.Id), false); WaitRunning(m1);
            manager.Start(manager.PlanStart(b2.Def.Id), false); WaitRunning(b2);
            Check(m1.IsActive && b2.IsActive, "M1 V1 and Breathing V2 run together");
            List<MacroRunner> with;
            var keys = manager.SharedHotkeys(m1, out with);
            Check(keys.Count == 0, "no clash warning (F4/F6 are shared on purpose): " + string.Join(",", keys.ToArray()));
            manager.StopAll();
        }

        private static void TestNoDuplicates()
        {
            var r = manager.Get("breathing-v1");
            r.Start(); r.Start();
            WaitRunning(r);
            r.Start();
            int n = CountProcesses("brthnX2.ahk");
            Check(n == 1, "three Start() calls -> " + n + " process");
            r.Stop();
        }

        private static void TestErrors()
        {
            var job = new ChildProcessJob();
            var ctx = SynchronizationContext.Current;

            var noRt = new MacroDefinition { Id = "t1", CategoryId = "t", Version = 1, Name = "t", Kind = MacroKind.AutoHotkeyV2,
                Folder = Path.Combine(appDir, "macros", "breathing-v1"), FileName = "brthnX2.ahk",
                Runtime = new RuntimeInfo { Label = "AutoHotkey v2", Problem = "AutoHotkey v2 is not installed." } };
            var r1 = new MacroRunner(noRt, cfg, job, ctx);
            string e1 = r1.Start();
            Check(e1 != null && r1.State == MacroState.Error && e1.Contains("not installed"), "missing runtime -> " + e1);

            var noFile = new MacroDefinition { Id = "t2", CategoryId = "t", Version = 1, Name = "t", Kind = MacroKind.AutoHotkeyV2,
                Folder = testDir, FileName = "nope.ahk", Runtime = cfg.AhkV2 };
            var r2 = new MacroRunner(noFile, cfg, job, ctx);
            string e2 = r2.Start();
            Check(e2 != null && e2.Contains("missing"), "missing file -> " + e2);

            File.WriteAllText(Path.Combine(testDir, "broken.ahk"), "#Requires AutoHotkey v2.0\r\nx := (\r\n");
            var bad = new MacroDefinition { Id = "t3", CategoryId = "t", Version = 1, Name = "t", Kind = MacroKind.AutoHotkeyV2,
                Folder = testDir, FileName = "broken.ahk", Runtime = cfg.AhkV2 };
            var r3 = new MacroRunner(bad, cfg, job, ctx);
            Check(r3.Start() == null, "broken script launched");
            Check(WaitFor(() => r3.State == MacroState.Error, 4000), "broken script -> error state: " + r3.Message);
            Check(r3.Message != null && r3.Message.Contains("broken.ahk"), "error text names the script and line");
        }

        private static void TestClosedOutside()
        {
            var r = manager.Get("breathing-v1");
            StartAndWait(r);
            Pump(3300);
            using (var p = Process.GetProcessById(r.Pid)) p.Kill();
            Check(WaitFor(() => r.State == MacroState.Off, 3000), "state went to Off");
            Check(r.Message != null && r.Message.Contains("outside"), "message: " + r.Message);
        }

        private static void TestOutsideCopy()
        {
            // A stand-in for your own brthnX2.ahk started by double-click (it only stays open).
            string dir = Path.Combine(testDir, "outside");
            Directory.CreateDirectory(dir);
            string script = Path.Combine(dir, "brthnX2.ahk");
            File.WriteAllText(script, "#Requires AutoHotkey v2.0\r\nPersistent\r\n");
            var outside = Process.Start(cfg.AhkV2.Path, "\"" + script + "\"");
            Pump(700);

            var plan = manager.PlanStart("breathing-v2");
            Check(plan.Outside.Any(o => o.Pid == outside.Id), "outside brthnX2.ahk found (process " + outside.Id + ")");
            string err = manager.Start(plan, false);
            Check(err != null && !manager.Get("breathing-v2").IsActive && !outside.HasExited, "not allowed -> not started, outside copy left alone");
            plan = manager.PlanStart("breathing-v2");
            Check(manager.Start(plan, true) == null, "allowed -> started");
            Check(outside.WaitForExit(3000), "outside copy was closed");
            WaitRunning(manager.Get("breathing-v2"));
            manager.StopAll();
        }

        private static void TestStopAll()
        {
            manager.Start(manager.PlanStart("m1-v1"), false);
            manager.Start(manager.PlanStart("breathing-v2"), false);
            WaitRunning(manager.Get("m1-v1")); WaitRunning(manager.Get("breathing-v2"));
            var pids = manager.All.Where(x => x.IsActive).Select(x => x.Pid).ToList();
            var sw = Stopwatch.StartNew();
            manager.StopAll();
            Check(manager.All.All(x => x.State == MacroState.Off), "all off");
            Check(pids.All(Exited), "all processes ended (" + sw.ElapsedMilliseconds + " ms)");
        }

        private static void TestJobKill()
        {
            var psi = new ProcessStartInfo(Application.ExecutablePath, "--hold \"" + appDir + "\"")
            { UseShellExecute = false, RedirectStandardOutput = true, CreateNoWindow = true };
            var child = Process.Start(psi);
            string line = child.StandardOutput.ReadLine();
            int pid;
            Check(int.TryParse(line, out pid), "helper started a macro (process " + line + ")");
            if (pid == 0) return;
            child.Kill();
            Check(WaitFor(() => Exited(pid), 3000), "macro ended together with the killed app");
        }

        private static int Hold(string dir)
        {
            var c = AppConfig.Load(dir);
            var m = new MacroManager(c, MacroCatalog.Create(c), SynchronizationContext.Current);
            var r = m.Get("breathing-v1");
            r.Start();
            Console.WriteLine(r.Pid);
            Console.Out.Flush();
            while (true) Pump(1000);
        }

        // ------------------------------------------------------------------ UI test

        private static int UiTests(string dir, string outDir)
        {
            Directory.CreateDirectory(outDir);
            appDir = dir;
            Native.SetProcessDPIAware();
            Application.EnableVisualStyles();
            using (var probe = new Form()) Theme.Init(probe);
            cfg = AppConfig.Load(dir);
            manager = new MacroManager(cfg, MacroCatalog.Create(cfg), SynchronizationContext.Current);
            var form = new MainForm(cfg, manager, typeof(MainForm).Assembly.GetManifestResourceStream("RogueDemonMacros.logo.png") == null
                ? new Bitmap(1, 1) : LoadLogoForTest());
            form.Show();
            Pump(600);

            var cards = Find<VersionCard>(form).ToDictionary(c => c.Runner.Def.Id);
            var nav = Find<NavItem>(form).ToDictionary(n => n.Category.Id);

            Click(nav["combat"]); Pump(500);
            Snap(form, outDir, "01-m1-all-off");
            Click(cards["m1-v1"].Toggle); WaitRunning(manager.Get("m1-v1")); Pump(500);
            Check(cards["m1-v1"].Toggle.On && manager.Get("m1-v1").State == MacroState.Running, "UI: M1 V1 switch -> process running");
            Snap(form, outDir, "02-m1-v1-on");
            Click(cards["m1-v2"].Toggle); WaitRunning(manager.Get("m1-v2")); Pump(900);
            form.Activate(); Pump(300);
            Check(!cards["m1-v1"].Toggle.On && cards["m1-v2"].Toggle.On, "UI: M1 V2 switch turned V1 off");
            Snap(form, outDir, "03-m1-switched-to-v2");

            Click(nav["breathing"]); Pump(150);
            Snap(form, outDir, "04-transition-midway");
            Pump(400);
            Click(cards["breathing-v2"].Toggle); WaitRunning(manager.Get("breathing-v2")); Pump(500);
            Snap(form, outDir, "05-breathing-v2-on");
            Click(cards["breathing-v1"].Toggle); WaitRunning(manager.Get("breathing-v1")); Pump(500);
            Check(manager.ActiveIn("breathing").Def.Id == "breathing-v1", "UI: Breathing switched to V1");
            Snap(form, outDir, "06-breathing-switched-to-v1");
            // A real screen capture (toast + window frame are only visible on screen).
            Click(cards["breathing-v2"].Toggle); WaitRunning(manager.Get("breathing-v2"));
            form.TopMost = true; form.Activate(); Pump(450);
            var bounds = form.Bounds; bounds.Inflate(12, 12);
            using (var shot = new Bitmap(bounds.Width, bounds.Height))
            {
                using (var g = Graphics.FromImage(shot)) g.CopyFromScreen(bounds.Location, Point.Empty, bounds.Size);
                shot.Save(Path.Combine(outDir, "06b-on-screen-with-toast.png"));
            }
            form.TopMost = false;
            Click(cards["breathing-v1"].Toggle); WaitRunning(manager.Get("breathing-v1")); Pump(300);

            Click(nav["combat"]); Pump(400);
            Click(cards["m1-v1"].Toggle); WaitRunning(manager.Get("m1-v1"));
            Click(nav["breathing"]); Pump(400);
            Click(cards["breathing-v2"].Toggle); WaitRunning(manager.Get("breathing-v2")); Pump(500);
            Snap(form, outDir, "07-shared-f6-note");

            Click(cards["breathing-v2"].Toggle); Pump(500);
            Check(!manager.Get("breathing-v2").IsActive, "UI: switch off -> stopped");
            Snap(form, outDir, "08-breathing-off");

            var pids = manager.All.Where(x => x.IsActive).Select(x => x.Pid).ToList();
            Check(pids.Count == 1, "one macro still running before close (" + pids.Count + ")");
            form.Close();
            Pump(300);
            Check(pids.All(Exited), "closing the window stopped every macro");
            Console.WriteLine("PASSED " + passed + "   FAILED " + failed);
            return failed == 0 ? 0 : 1;
        }

        // AutoClicker only (no key or mouse input): hidden start, then background stop timing
        // and how long the UI thread is ever blocked while it stops.
        private static int ClickerStopTest(string dir)
        {
            appDir = dir;
            cfg = AppConfig.Load(dir);
            manager = new MacroManager(cfg, MacroCatalog.Create(cfg), SynchronizationContext.Current);
            var r = manager.Get("m1-v2");
            for (int round = 1; round <= 3; round++)
            {
                Console.WriteLine("-- round " + round);
                Check(r.Start() == null, "started");
                Check(WaitFor(() => r.State == MacroState.Running && r.WindowKnown, 8000), "running, window found");
                Pump(1800);
                Check(!r.WindowVisible, "window stays hidden");
                if (round == 2) { r.ToggleWindow(); Pump(400); Check(r.WindowVisible, "shown with the window button"); }
                int pid = r.Pid;
                bool done = false;
                var sw = Stopwatch.StartNew();
                long worstGap = 0, last = 0;
                r.StopAsync(delegate { done = true; });
                long callMs = sw.ElapsedMilliseconds;
                while (!done && sw.ElapsedMilliseconds < 6000)
                {
                    Application.DoEvents();
                    long now = sw.ElapsedMilliseconds;
                    worstGap = Math.Max(worstGap, now - last);
                    last = now;
                    Thread.Sleep(5);
                }
                Check(done && r.State == MacroState.Off && Exited(pid), "stopped in " + sw.ElapsedMilliseconds + " ms");
                Check(r.Message == null, "closed normally (settings saved), not force-ended", r.Message);
                Check(callMs < 50 && worstGap < 60, "window never froze (stop call " + callMs + " ms, longest UI pause " + worstGap + " ms)");
                Pump(300);
            }
            Console.WriteLine("PASSED " + passed + "   FAILED " + failed);
            return failed == 0 ? 0 : 1;
        }

        // Draws both pages without ever showing the window (no focus taken, no macro started).
        private static int RenderOffscreen(string dir, string outDir)
        {
            Directory.CreateDirectory(outDir);
            Native.SetProcessDPIAware();
            using (var probe = new Form()) Theme.Init(probe);
            cfg = AppConfig.Load(dir);
            manager = new MacroManager(cfg, MacroCatalog.Create(cfg), SynchronizationContext.Current);
            var form = new MainForm(cfg, manager, LoadLogoForTest());
            form.CreateControl();
            var pages = Find<CategoryPage>(form).Cast<Control>().Concat(Find<PerformancePage>(form).Cast<Control>()).ToList();
            foreach (var page in pages)
            {
                page.Visible = true;
                page.BringToFront();
                page.PerformLayout();
                using (var b = new Bitmap(page.Width, page.Height))
                {
                    using (var g = Graphics.FromImage(b)) RenderTree(page, g, Point.Empty);
                    string id = page is CategoryPage ? ((CategoryPage)page).Category.Id : "performance";
                    b.Save(Path.Combine(outDir, "render-" + id + ".png"));
                }
            }
            Console.WriteLine("rendered");
            return 0;
        }

        // The real Performance switch in the real window (never shown), on your real Roblox folders.
        private static int PerfUiTest(string dir)
        {
            Native.SetProcessDPIAware();
            using (var probe = new Form()) Theme.Init(probe);
            cfg = AppConfig.Load(dir);
            manager = new MacroManager(cfg, MacroCatalog.Create(cfg), SynchronizationContext.Current);
            var inst = RogueDemonMacros.Performance.RobloxInstall.ForThisPc();
            var engine = new RogueDemonMacros.Performance.FlagEngine(Path.Combine(dir, "performance"), inst);
            List<RogueDemonMacros.Performance.RobloxFolder> all;
            var targets = engine.Targets(out all);
            var before = targets.ToDictionary(t => t.SettingsFile, t => RogueDemonMacros.Performance.FlagConfig.HashFile(t.SettingsFile));
            Check(engine.LoadLedger() == null, "starts with nothing applied");

            var form = new MainForm(cfg, manager, LoadLogoForTest());
            form.CreateControl();
            var page = Find<PerformancePage>(form).First();
            var toggle = Find<ToggleSwitch>(page).First();
            Check(!toggle.On && page.State.State == RogueDemonMacros.Performance.FlagState.Inactive, "switch OFF, page INACTIVE");
            try
            {
                Click(toggle); Pump(300);
                Check(toggle.On && page.State.State == RogueDemonMacros.Performance.FlagState.Active, "switch ON -> page reads ACTIVE from the files (" + page.State.Headline + ")");
                foreach (var t in targets)
                    Check(File.Exists(t.SettingsFile) && RogueDemonMacros.Performance.FlatJson.Parse(File.ReadAllText(t.SettingsFile)).Count == 11, t.Version + ": 11 flags in ClientAppSettings.json");

                // "restart the app": a second, fresh window over the same folders
                var form2 = new MainForm(cfg, manager, LoadLogoForTest());
                form2.CreateControl();
                var page2 = Find<PerformancePage>(form2).First();
                Check(Find<ToggleSwitch>(page2).First().On && page2.State.State == RogueDemonMacros.Performance.FlagState.Active, "fresh window (app restart) shows ON / ACTIVE");
                form2.Dispose();

                Click(toggle); Pump(300);
                Check(!toggle.On && page.State.State == RogueDemonMacros.Performance.FlagState.Inactive, "switch OFF -> page reads INACTIVE");
            }
            finally
            {
                if (engine.LoadLedger() != null) { var r = engine.Revert(); Check(r.Ok, "safety revert: " + r.Message); }
            }
            foreach (var t in targets)
                Check(RogueDemonMacros.Performance.FlagConfig.HashFile(t.SettingsFile) == before[t.SettingsFile] && !Directory.Exists(Path.GetDirectoryName(t.SettingsFile)) == (before[t.SettingsFile] == null),
                      t.Version + ": exactly as before");
            Check(engine.LoadLedger() == null, "nothing left applied");
            form.Dispose();
            Console.WriteLine("PASSED " + passed + "   FAILED " + failed);
            return failed == 0 ? 0 : 1;
        }

        // Draws a control and its (own-visible) children, even though the window is never shown.
        private static void RenderTree(Control c, Graphics g, Point at)
        {
            if (c.Width <= 0 || c.Height <= 0) return;
            using (var b = new Bitmap(c.Width, c.Height))
            {
                c.DrawToBitmap(b, new Rectangle(Point.Empty, b.Size));
                g.DrawImage(b, at);
            }
            var getState = typeof(Control).GetMethod("GetState", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            for (int i = c.Controls.Count - 1; i >= 0; i--)
            {
                var child = c.Controls[i];
                if (!(bool)getState.Invoke(child, new object[] { 2 })) continue;   // its own Visible flag
                RenderTree(child, g, new Point(at.X + child.Left, at.Y + child.Top));
            }
        }

        private static Bitmap LoadLogoForTest()
        {
            var mi = typeof(MainForm).Assembly.GetType("RogueDemonMacros.Program")
                .GetMethod("LoadLogo", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);
            return (Bitmap)mi.Invoke(null, null);
        }

        private static IEnumerable<T> Find<T>(Control root) where T : Control
        {
            foreach (Control c in root.Controls)
            {
                if (c is T) yield return (T)c;
                foreach (var x in Find<T>(c)) yield return x;
            }
        }

        private static void Click(Control c)
        {
            // WinForms only raises a mouse click when the real cursor is on the control, so
            // the test presses Space on it instead (same handler path as a click).
            Native.SendMessage(c.Handle, 0x0100, (IntPtr)0x20, IntPtr.Zero); // WM_KEYDOWN VK_SPACE
            Native.SendMessage(c.Handle, 0x0101, (IntPtr)0x20, IntPtr.Zero); // WM_KEYUP
            Pump(50);
        }

        private static void Snap(Form f, string dir, string name)
        {
            using (var b = new Bitmap(f.ClientSize.Width, f.ClientSize.Height))
            {
                f.DrawToBitmap(b, new Rectangle(Point.Empty, b.Size));
                b.Save(Path.Combine(dir, name + ".png"));
            }
        }

        // ------------------------------------------------------------------ helpers

        private static void Run(string name, Action test)
        {
            Console.WriteLine();
            Console.WriteLine("== " + name);
            try { test(); }
            catch (Exception ex) { Check(false, "crashed: " + ex); }
            finally { try { manager.StopAll(); } catch (Exception) { } }
        }

        private static void Check(bool ok, string what, string detail = null)
        {
            if (ok) passed++; else failed++;
            Console.WriteLine((ok ? "  [PASS] " : "  [FAIL] ") + what + (detail != null && !ok ? "   <" + detail + ">" : ""));
        }

        private static void Note(string s) { Console.WriteLine("  [NOTE] " + s); }

        internal static readonly bool NoInput = Environment.GetEnvironmentVariable("RDM_NO_INPUT") == "1";
        private static void NoGame()
        {
            if (NoInput) Note("in-game key/mouse check skipped (RDM_NO_INPUT=1: no input is injected in this run)");
            else Check(false, "could not bring the test game window to the front");
        }

        private static void Pump(int ms)
        {
            var end = DateTime.Now.AddMilliseconds(ms);
            while (DateTime.Now < end) { Application.DoEvents(); Thread.Sleep(5); }
        }

        private static bool WaitFor(Func<bool> cond, int ms)
        {
            var end = DateTime.Now.AddMilliseconds(ms);
            while (DateTime.Now < end) { Application.DoEvents(); if (cond()) return true; Thread.Sleep(10); }
            Application.DoEvents();
            return cond();
        }

        private static void StartAndWait(MacroRunner r)
        {
            string err = manager.Start(manager.PlanStart(r.Def.Id), false);
            Check(err == null, "started" + (err == null ? "" : ": " + err));
            WaitRunning(r);
        }

        private static void WaitRunning(MacroRunner r)
        {
            bool ok = WaitFor(() => r.State == MacroState.Running, 4000);
            Check(ok, r.Def.Id + " is running (process " + r.Pid + ")", r.State + " " + r.Message);
        }

        private static void StopAndCheck(MacroRunner r)
        {
            int pid = r.Pid;
            var sw = Stopwatch.StartNew();
            r.Stop();
            Check(r.State == MacroState.Off && Exited(pid), "stopped in " + sw.ElapsedMilliseconds + " ms");
            Check(r.Message == null, "closed politely (no force needed)", r.Message);
        }

        private static bool Exited(int pid)
        {
            try { using (var p = Process.GetProcessById(pid)) return p.HasExited; }
            catch (ArgumentException) { return true; }
        }

        private static void CheckCommandLine(MacroRunner r, string exe, string script, string arg)
        {
            string cmd = CommandLine(r.Pid) ?? "";
            Check(cmd.IndexOf(exe, StringComparison.OrdinalIgnoreCase) >= 0
                  && (script == null || cmd.Contains(Path.Combine(appDir, "macros")) && cmd.Contains(script))
                  && (arg == null || cmd.TrimEnd().EndsWith(arg)), "command line: " + cmd);
        }

        private static string CommandLine(int pid)
        {
            using (var s = new System.Management.ManagementObjectSearcher("SELECT CommandLine FROM Win32_Process WHERE ProcessId=" + pid))
                foreach (System.Management.ManagementObject mo in s.Get()) return mo["CommandLine"] as string;
            return null;
        }

        private static int CountProcesses(string scriptName)
        {
            int n = 0;
            using (var s = new System.Management.ManagementObjectSearcher("SELECT CommandLine FROM Win32_Process WHERE Name LIKE 'AutoHotkey%'"))
                foreach (System.Management.ManagementObject mo in s.Get())
                    if (((mo["CommandLine"] as string) ?? "").Contains(scriptName)) n++;
            return n;
        }

        private static string Line(string text, string start)
        {
            foreach (var l in text.Split('\n')) if (l.TrimStart().StartsWith(start)) return l.Trim();
            return "(no line starting with " + start + ")";
        }

        // Opens AutoHotkey's own "ListVars" (65407) / "ListHotkeys" (65408) view of a running
        // script, reads its text, and hides the window again.
        private static string AhkView(int pid, int command, string expect)
        {
            var h = Native.FindWindowsOfProcess(pid, "AutoHotkey").FirstOrDefault();
            if (h == IntPtr.Zero) return "";
            string text = "";
            Native.PostMessage(h, Native.WM_COMMAND, (IntPtr)command, IntPtr.Zero);
            WaitFor(() =>
            {
                IntPtr edit = FindWindowEx(h, IntPtr.Zero, "Edit", null);
                if (edit == IntPtr.Zero) return false;
                int len = (int)Native.SendMessage(edit, 0x000E, IntPtr.Zero, IntPtr.Zero);
                var sb = new StringBuilder(len + 1);
                SendMessageText(edit, 0x000D, (IntPtr)(len + 1), sb);
                text = sb.ToString();
                return text.Contains(expect);
            }, 3000);
            Native.ShowWindow(h, 0);
            return text;
        }

        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr FindWindowEx(IntPtr parent, IntPtr after, string cls, string title);
        [DllImport("user32.dll", CharSet = CharSet.Unicode, EntryPoint = "SendMessageW")] private static extern IntPtr SendMessageText(IntPtr h, int msg, IntPtr w, StringBuilder l);
        [DllImport("user32.dll")] private static extern void mouse_event(uint flags, int dx, int dy, uint data, UIntPtr extra);

        private static void Key(byte vk, bool down)
        {
            Native.keybd_event(vk, (byte)Native.MapVirtualKey(vk, 0), down ? 0u : 2u, UIntPtr.Zero);
        }

        private static void XButton2(bool down) { mouse_event(down ? 0x0080u : 0x0100u, 0, 0, 2, UIntPtr.Zero); }
    }

    /// <summary>Starts the fake game window and reads what it received.</summary>
    internal sealed class FakeGame : IDisposable
    {
        private Process p;
        private string log;

        [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr h, out RECT r);
        [StructLayout(LayoutKind.Sequential)] private struct RECT { public int L, T, R, B; }

        public static FakeGame Start(string appDir, string testDir)
        {
            var g = new FakeGame();
            if (Harness.NoInput) return g;
            g.log = Path.Combine(testDir, "game-" + DateTime.Now.Ticks + ".log");
            string exe = Path.Combine(appDir, @"tests\bin\RobloxPlayerBeta.exe");
            g.p = Process.Start(exe, "\"" + g.log + "\"");
            g.p.WaitForInputIdle(5000);
            for (int i = 0; i < 100 && g.p.MainWindowHandle == IntPtr.Zero; i++) { Thread.Sleep(30); g.p.Refresh(); }
            return g;
        }

        public bool Activate()
        {
            if (p == null) return false;
            IntPtr h = p.MainWindowHandle;
            for (int i = 0; i < 20; i++)
            {
                // Tapping Alt lets a background program bring a window to the front.
                Native.keybd_event(0x12, 0, 0, UIntPtr.Zero);
                Native.keybd_event(0x12, 0, 2, UIntPtr.Zero);
                Native.SetForegroundWindow(h);
                Thread.Sleep(80);
                if (GetForegroundWindow() == h) { Thread.Sleep(150); return true; }
            }
            return false;
        }

        public Point Center()
        {
            RECT r; GetWindowRect(p.MainWindowHandle, out r);
            return new Point((r.L + r.R) / 2, (r.T + r.B) / 2);
        }

        private string[] Lines()
        {
            using (var fs = new FileStream(log, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
            using (var sr = new StreamReader(fs))
                return sr.ReadToEnd().Split(new[] { '\n' }, StringSplitOptions.RemoveEmptyEntries).Select(s => s.Trim()).ToArray();
        }

        public int Count(string what) { return Lines().Count(l => l.EndsWith(what)); }

        /// <summary>The last G event before the last W down is a G up.</summary>
        public bool GUpBeforeW()
        {
            var lines = Lines();
            int w = Array.FindLastIndex(lines, l => l.EndsWith("kdown W"));
            if (w < 0) return false;
            for (int i = w - 1; i >= 0; i--)
            {
                if (lines[i].EndsWith("kup G")) return true;
                if (lines[i].EndsWith("kdown G")) return false;
            }
            return true;
        }
        public string Last(string key)
        {
            var l = Lines().LastOrDefault(x => x.EndsWith(" " + key));
            return l == null ? "" : l.Substring(l.IndexOf(' ') + 1);
        }

        public void Dispose()
        {
            try { if (p != null && !p.HasExited) { p.Kill(); p.WaitForExit(2000); } } catch (Exception) { }
        }
    }
}
