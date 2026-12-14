using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Management;
using System.Threading;
using RogueDemonMacros.Config;
using RogueDemonMacros.Macros;

namespace RogueDemonMacros.Processes
{
    /// <summary>A macro process that was NOT started by this app but fights over the same input.</summary>
    public sealed class OutsideProcess
    {
        public int Pid;
        public string Name;       // "brthnX2.ahk" / "SpeedAutoClicker.exe"
        public bool IsAutoHotkey;
        public override string ToString() { return Name + " (process " + Pid + ")"; }
    }

    /// <summary>What turning a version on would also do, so the UI can ask first when needed.</summary>
    public sealed class StartPlan
    {
        public MacroRunner Target;
        public List<MacroRunner> WillStop = new List<MacroRunner>();       // other version of the same category
        public List<OutsideProcess> Outside = new List<OutsideProcess>();  // copies running outside the app
    }

    /// <summary>
    /// Owns every macro runner. Rules:
    ///  - one version per category (both M1 versions click the mouse, both breathing versions press G);
    ///  - never two copies of the same macro;
    ///  - copies started outside the app are found and only stopped if the user agrees;
    ///  - everything is stopped when the app closes (and a job object covers crashes).
    /// </summary>
    public sealed class MacroManager
    {
        public readonly List<MacroCategory> Categories;
        private readonly Dictionary<string, MacroRunner> runners = new Dictionary<string, MacroRunner>();
        private readonly ChildProcessJob job = new ChildProcessJob();

        public event Action<MacroRunner> RunnerChanged;

        public MacroManager(AppConfig cfg, List<MacroCategory> categories, SynchronizationContext ui, Core.ScriptVault vault = null)
        {
            Categories = categories;
            foreach (var cat in categories)
                foreach (var def in cat.Versions)
                {
                    var r = new MacroRunner(def, cfg, job, ui, vault);
                    r.Changed += delegate (MacroRunner x) { var h = RunnerChanged; if (h != null) h(x); };
                    runners[def.Id] = r;
                }
        }

        public MacroRunner Get(string id) { return runners[id]; }
        public IEnumerable<MacroRunner> All { get { return runners.Values; } }

        public MacroCategory CategoryOf(MacroRunner r)
        {
            return Categories.First(c => c.Id == r.Def.CategoryId);
        }

        public MacroRunner ActiveIn(string categoryId)
        {
            return runners.Values.FirstOrDefault(r => r.Def.CategoryId == categoryId && r.IsActive);
        }

        /// <summary>Every running macro of a category (Combat can have M1 and M2 on together).</summary>
        public List<MacroRunner> AllActiveIn(string categoryId)
        {
            return runners.Values.Where(r => r.Def.CategoryId == categoryId && r.IsActive).ToList();
        }

        /// <summary>Works out what else must stop for this version to start.</summary>
        public StartPlan PlanStart(string id)
        {
            var plan = new StartPlan { Target = runners[id] };
            foreach (var r in runners.Values)
                if (r != plan.Target && r.Def.Group == plan.Target.Def.Group && r.IsActive)
                    plan.WillStop.Add(r);
            plan.Outside = FindOutsideCopies(plan.Target.Def.OutsideConflicts ?? CategoryOf(plan.Target).OutsideConflicts);
            return plan;
        }

        /// <summary>
        /// Carries out a plan: stops the other version of the category, then (only if allowed)
        /// the outside copies, then starts the target. Returns null on success, else the error.
        /// </summary>
        public string Start(StartPlan plan, bool stopOutside)
        {
            foreach (var r in plan.WillStop) r.Stop();
            if (plan.Outside.Count > 0)
            {
                if (!stopOutside)
                    return "Another copy is already running outside the app: " +
                           string.Join(", ", plan.Outside.Select(o => o.ToString()).ToArray()) + ".";
                foreach (var o in plan.Outside) StopOutside(o);
            }
            return plan.Target.Start();
        }

        public void Stop(string id) { runners[id].Stop(); }

        /// <summary>Stops every running macro: asks them all at once, then waits for each.</summary>
        public void StopAll()
        {
            var active = runners.Values.Where(r => r.IsActive).ToList();
            foreach (var r in active) r.RequestExit();
            foreach (var r in active) r.Stop();
        }

        /// <summary>Global hotkeys this version shares with running versions of OTHER categories.</summary>
        public List<string> SharedHotkeys(MacroRunner r, out List<MacroRunner> with)
        {
            var keys = new List<string>();
            with = new List<MacroRunner>();
            foreach (var other in runners.Values)
            {
                if (other == r || other.Def.Group == r.Def.Group || !other.IsActive) continue;
                var shared = r.Def.GlobalHotkeys
                    .Where(k => other.Def.GlobalHotkeys.Any(o => string.Equals(o, k, StringComparison.OrdinalIgnoreCase)))
                    .ToList();
                if (shared.Count == 0) continue;
                keys.AddRange(shared.Where(k => !keys.Contains(k)));
                with.Add(other);
            }
            return keys;
        }

        // ---------------- outside copies ----------------

        public List<OutsideProcess> FindOutsideCopies(string[] conflicts)
        {
            var mine = new HashSet<int>(runners.Values.Where(r => r.Pid != 0).Select(r => r.Pid));
            mine.Add(Process.GetCurrentProcess().Id);
            var found = new List<OutsideProcess>();
            try
            {
                using (var searcher = new ManagementObjectSearcher("SELECT ProcessId, Name, CommandLine FROM Win32_Process"))
                using (var results = searcher.Get())
                {
                    foreach (ManagementObject mo in results)
                    {
                        using (mo)
                        {
                            int pid = Convert.ToInt32(mo["ProcessId"]);
                            if (mine.Contains(pid)) continue;
                            string name = (mo["Name"] as string) ?? "";
                            string cmd = (mo["CommandLine"] as string) ?? "";
                            bool isAhk = name.StartsWith("AutoHotkey", StringComparison.OrdinalIgnoreCase);
                            foreach (string match in conflicts)
                            {
                                bool hit = match.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)
                                    ? string.Equals(name, match, StringComparison.OrdinalIgnoreCase)
                                    : isAhk && cmd.IndexOf(match, StringComparison.OrdinalIgnoreCase) >= 0;
                                if (!hit) continue;
                                // Compiled AutoHotkey scripts (like BreathingHelper.exe) close the same way as scripts.
                                bool compiledAhk = match.Equals("BreathingHelper.exe", StringComparison.OrdinalIgnoreCase);
                                found.Add(new OutsideProcess { Pid = pid, Name = match, IsAutoHotkey = isAhk || compiledAhk });
                                break;
                            }
                        }
                    }
                }
            }
            catch (Exception) { /* WMI not available: skip the check rather than block the user */ }
            return found;
        }

        private static void StopOutside(OutsideProcess o)
        {
            try
            {
                using (var p = Process.GetProcessById(o.Pid))
                    MacroRunner.EndProcess(p, o.IsAutoHotkey, 2000);
            }
            catch (ArgumentException) { /* already closed */ }
            catch (Exception) { }
        }
    }
}
