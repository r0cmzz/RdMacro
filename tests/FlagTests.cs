// Fast Flags engine tests, with real files.  Tests.exe --flags <appDir>
//  - sandbox: a temp copy of a Roblox Versions folder + a copy of your real VeloStrap data
//  - real:    one full ON / restart-detect / OFF cycle on your actual Roblox folders,
//             checking they end up exactly as they were.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using RogueDemonMacros.Performance;

namespace RdmTests
{
    internal static class FlagTests
    {
        private static int passed, failed;
        private static string sandbox;

        private static void Check(bool ok, string what, string detail = null)
        {
            if (ok) passed++; else failed++;
            Console.WriteLine((ok ? "  [PASS] " : "  [FAIL] ") + what + (!ok && detail != null ? "   <" + detail + ">" : ""));
        }

        private static void Section(string s) { Console.WriteLine(); Console.WriteLine("== " + s); }

        public static int Run(string appDir)
        {
            sandbox = Path.Combine(Path.GetTempPath(), "rdm-flags-" + Process.GetCurrentProcess().Id);
            try
            {
                RealDetectAndImport();
                Sandbox();
                CustomFlags();
                RealCycle();
            }
            catch (Exception ex) { Check(false, "crashed: " + ex); }
            finally { try { Directory.Delete(sandbox, true); } catch (Exception) { } }
            Console.WriteLine();
            Console.WriteLine("PASSED " + passed + "   FAILED " + failed);
            return failed == 0 ? 0 : 1;
        }

        // ------------------------------------------------------------ 1-3: detect + import (real)
        private static VeloStrapInstall realVelo;

        private static void RealDetectAndImport()
        {
            Section("Detect VeloStrap (real install)");
            var inst = RobloxInstall.ForThisPc();
            var velo = inst.FindVeloStrap();
            foreach (var v in velo) Console.WriteLine("    found: " + v.DataDir + (v.IsLinkHandler ? "  (opens roblox:// links)" : "") + "  flags " + (v.FlagsHash ?? "missing").Substring(0, 12));
            realVelo = velo.FirstOrDefault(v => v.IsLinkHandler);
            Check(realVelo != null, "the install roblox:// links use is found (" + (realVelo == null ? "none" : realVelo.DataDir) + ")");
            Check(velo.Select(v => v.FlagsHash).Distinct().Count() == 1, "both installs have the same flags (imported once, no duplicate)");

            Section("Import your real VeloStrap flags (read only)");
            string before = FlagConfig.HashFile(realVelo.FlagsFile);
            var c = FlagConfig.FromFile("VeloStrap", realVelo.FlagsFile);
            Check(c.Flags.Count == 98, "98 flags imported (" + c.Flags.Count + ")");
            var original = FlatJson.Parse(File.ReadAllText(realVelo.FlagsFile));
            var again = FlatJson.Parse(c.ToFlatJson(false));
            Check(original.Count == again.Count && original.Zip(again, (a, b) => a.Key == b.Key && a.Raw == b.Raw).All(x => x),
                  "every name and value round-trips exactly, same order");
            var tex = c.Flags.First(f => f.Name == "FStringPartTexturePackTable2022");
            Check(FlatJson.Display(tex.Raw).StartsWith("{\"glass\""), "escaped JSON text value kept intact: " + FlatJson.Display(tex.Raw).Substring(0, 20) + "...");
            Check(FlagConfig.HashFile(realVelo.FlagsFile) == before, "VeloStrap's file is unchanged after import");

            Section("Validate against Roblox's allowlist and value types");
            var rules = new FlagRules(Path.Combine(sandbox, "rules"));
            string why;
            var supported = c.Flags.Where(f => rules.Check(f.Name, f.Raw, out why) == FlagSupport.Supported).Select(f => f.Name).ToList();
            var invalid = c.Flags.Where(f => rules.Check(f.Name, f.Raw, out why) == FlagSupport.Invalid).Select(f => f.Name).ToList();
            Console.WriteLine("    supported: " + string.Join(", ", supported.ToArray()));
            Console.WriteLine("    invalid:   " + string.Join(", ", invalid.ToArray()));
            Check(supported.Count == 11, "11 of your flags are on the allowlist (" + supported.Count + ")");
            Check(invalid.Contains("TM2SkipMipsForUnstreamable2"), "TM2SkipMipsForUnstreamable2 flagged invalid (no FFlag/FInt/... prefix)");
            rules.Check("DFIntTaskSchedulerTargetFps", "\"5588562\"", out why);
            Check(why != null && why.Contains("allowlist"), "DFIntTaskSchedulerTargetFps explained as ignored: " + why);
            Check(rules.Check("FIntDebugForceMSAASamples", "\"abc\"", out why) == FlagSupport.Invalid, "edit check: FInt = \"abc\" rejected: " + why);
            Check(rules.Check("FFlagDebugSkyGray", "\"maybe\"", out why) == FlagSupport.Invalid, "edit check: FFlag = \"maybe\" rejected");
            Check(rules.Check("FIntDebugForceMSAASamples", "\"4\"", out why) == FlagSupport.Supported, "edit check: FInt = 4 accepted");

            Section("Your Desktop\\Macros\\FastFlags\\V1.txt");
            string v1 = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), @"Macros\FastFlags\V1.txt");
            try { FlagConfig.FromFile("V1", v1); Check(new FileInfo(v1).Length > 0, "V1.txt imported"); }
            catch (FormatException ex) { Check(new FileInfo(v1).Length == 0 && ex.Message.Contains("empty"), "empty file gives a clear message: " + ex.Message); }
        }

        // ------------------------------------------------------------ 4-10: sandbox (real file copies)
        private static string vA, vB, veloDir;

        private static FlagEngine NewEngine(string dataDir)
        {
            var inst = new RobloxInstall { RobloxVersionsDir = Path.Combine(sandbox, @"Roblox\Versions"), ReadRegistry = false };
            inst.VeloStrapCandidates.Add(veloDir);
            return new FlagEngine(dataDir, inst);
        }

        private static string MakeVersion(string name)
        {
            string d = Path.Combine(sandbox, @"Roblox\Versions", name);
            Directory.CreateDirectory(d);
            File.WriteAllText(Path.Combine(d, "RobloxPlayerBeta.exe"), "test");
            return d;
        }

        private static string Cas(string versionDir) { return Path.Combine(versionDir, @"ClientSettings\ClientAppSettings.json"); }

        private static Dictionary<string, string> Map(string file)
        {
            return FlatJson.Parse(File.ReadAllText(file)).ToDictionary(e => e.Key, e => e.Raw);
        }

        private static void Sandbox()
        {
            Section("Sandbox setup (copies of your real files)");
            veloDir = Path.Combine(sandbox, "Velostrap");
            Directory.CreateDirectory(Path.Combine(veloDir, @"Modifications\ClientSettings"));
            string veloSettings = Path.Combine(realVelo.DataDir, "Settings.json");
            if (File.Exists(veloSettings)) File.Copy(veloSettings, Path.Combine(veloDir, "Settings.json"));
            File.Copy(realVelo.FlagsFile, Path.Combine(veloDir, @"Modifications\ClientSettings\ClientAppSettings.json"));
            vA = MakeVersion("version-aaaa");                  // no flag file yet
            vB = MakeVersion("version-bbbb");                  // has its own flags already
            Directory.CreateDirectory(Path.GetDirectoryName(Cas(vB)));
            string bOriginal = "{\n    \"FFlagSomethingElse\": \"True\",\n    \"FIntDebugForceMSAASamples\": 4\n}";
            File.WriteAllText(Cas(vB), bOriginal);
            string bHash = FlagConfig.HashFile(Cas(vB));
            string veloHash = FlagConfig.HashFile(Path.Combine(veloDir, @"Modifications\ClientSettings\ClientAppSettings.json"));
            string data = Path.Combine(sandbox, "data");
            var eng = NewEngine(data);
            var cfg = FlagConfig.FromFile("VeloStrap", Path.Combine(veloDir, @"Modifications\ClientSettings\ClientAppSettings.json"));
            Check(eng.Detect().State == FlagState.Inactive, "starts INACTIVE");

            Section("ON: apply");
            var r = eng.Apply(cfg);
            Check(r.Ok, "apply: " + r.Message, r.Message);
            Check(File.Exists(Cas(vA)) && Map(Cas(vA)).Count == 11, "new file in version-aaaa has exactly the 11 supported flags");
            var mb = Map(Cas(vB));
            Check(mb["FFlagSomethingElse"] == "\"True\"", "unrelated flag in version-bbbb kept");
            Check(mb["FIntDebugForceMSAASamples"] == "\"1\"" && mb.Count == 12, "version-bbbb: MSAA set to your 1 (was 4), 11 managed + 1 unrelated");
            Check(!Map(Cas(vA)).ContainsKey("DFIntTaskSchedulerTargetFps"), "ignored flags are not written");
            Check(eng.Detect().State == FlagState.Active, "state ACTIVE");
            Check(FlagConfig.HashFile(Path.Combine(veloDir, @"Modifications\ClientSettings\ClientAppSettings.json")) == veloHash, "VeloStrap's flag file untouched");

            Section("Restart the app: state comes from the files");
            Check(NewEngine(data).Detect().State == FlagState.Active, "a fresh engine reads ACTIVE");
            Check(!NewEngine(data).Apply(cfg).Ok, "applying again is refused (no duplicate)");

            Section("OFF: revert, nothing touched since");
            r = eng.Revert();
            Check(r.Ok, "revert: " + r.Message, r.Message);
            Check(!File.Exists(Cas(vA)) && !Directory.Exists(Path.GetDirectoryName(Cas(vA))), "version-aaaa: the file and folder the app created are gone again");
            Check(FlagConfig.HashFile(Cas(vB)) == bHash, "version-bbbb: byte-for-byte the original file again");
            Check(NewEngine(data).Detect().State == FlagState.Inactive, "state INACTIVE (fresh engine too)");

            Section("Rogue Demon · Smooth preset: ON, then OFF");
            var rd = RogueDemonPreset.Create();
            r = eng.Apply(rd);
            Check(r.Ok, "apply preset: " + r.Message, r.Message);
            var mrd = Map(Cas(vA));
            Check(mrd.Count == RogueDemonPreset.Flags.Length, "version-aaaa: all " + RogueDemonPreset.Flags.Length + " preset flags written (" + mrd.Count + ")");
            Check(RogueDemonPreset.Flags.All(f => mrd.ContainsKey(f[0]) && mrd[f[0]] == "\"" + f[1] + "\""), "every preset value written exactly");
            Check(!mrd.ContainsKey("DFFlagDisableDPIScale"), "UI size flag NOT written (keeps the breathing bar where V2 reads it)");
            Check(Map(Cas(vB))["FFlagSomethingElse"] == "\"True\"", "version-bbbb: unrelated flag kept");
            Check(eng.Detect().State == FlagState.Active, "state ACTIVE");
            r = eng.Revert();
            Check(r.Ok && !File.Exists(Cas(vA)) && FlagConfig.HashFile(Cas(vB)) == bHash, "OFF: both versions back byte for byte");

            Section("Only RnmFastFlag v.1: the Performance page switches an old applied config over");
            {
                string pdata = Path.Combine(sandbox, "page-data");
                var peng = NewEngine(pdata);
                var pstore = new ConfigStore(pdata);
                pstore.Save(cfg);                                   // an old "VeloStrap" copy in the app
                var other = FlagConfig.FromFile("Old one", Path.Combine(veloDir, @"Modifications\ClientSettings\ClientAppSettings.json"));
                other.Name = "Old one"; pstore.Save(other);
                Check(peng.Apply(cfg).Ok && peng.LoadLedger().ConfigName == "VeloStrap", "setup: an old config is applied");
                using (var probe = new System.Windows.Forms.Form()) RogueDemonMacros.UI.Theme.Init(probe);
                var page = new RogueDemonMacros.UI.PerformancePage(new RogueDemonMacros.Macros.MacroCategory { Id = "performance", Title = "Performance", Versions = new RogueDemonMacros.Macros.MacroDefinition[0] },
                                                                   2, peng, (s, k) => { });
                var names = pstore.LoadAll().Select(c => c.Name).ToList();
                Check(names.Count == 1 && names[0] == RogueDemonPreset.Name, "only RnmFastFlag v.1 is left in the app: " + string.Join(", ", names.ToArray()));
                var led = NewEngine(pdata).LoadLedger();
                Check(led != null && led.ConfigName == RogueDemonPreset.Name, "the applied config is now RnmFastFlag v.1");
                var mp = Map(Cas(vA));
                Check(mp.Count == RogueDemonPreset.Flags.Length && RogueDemonPreset.Flags.All(f => mp.ContainsKey(f[0])), "Roblox file has exactly the " + RogueDemonPreset.Flags.Length + " RnmFastFlag flags (" + mp.Count + ")");
                Check(!mp.ContainsKey("DFFlagDisableDPIScale") && !mp.ContainsKey("FFlagDebugSkyGray"), "nothing left over from the old config");
                Check(NewEngine(pdata).Revert().Ok && !File.Exists(Cas(vA)) && FlagConfig.HashFile(Cas(vB)) == bHash, "OFF afterwards: Roblox files back byte for byte");
                page.Dispose();
            }

            Section("Edit a supported flag, switch one off");
            var msaa = cfg.Flags.First(f => f.Name == "FIntDebugForceMSAASamples");
            msaa.Raw = FlatJson.ToRaw("4", msaa.Raw);
            cfg.Flags.First(f => f.Name == "FFlagDebugSkyGray").Enabled = false;
            r = eng.Apply(cfg);
            var ma = Map(Cas(vA));
            Check(r.Ok && ma["FIntDebugForceMSAASamples"] == "\"4\"" && !ma.ContainsKey("FFlagDebugSkyGray") && ma.Count == 10, "edited value written, switched-off flag not written");

            Section("Conflict: something else edits the file while it's ON");
            var entries = FlatJson.Parse(File.ReadAllText(Cas(vB)));
            entries.First(e => e.Key == "DFIntTextureQualityOverride").Raw = "\"3\"";   // e.g. VeloStrap / you changed it
            entries.Add(new FlatJson.Entry("FFlagAddedLater", "\"True\""));
            File.WriteAllText(Cas(vB), FlatJson.Write(entries));
            var st = eng.Detect();
            Check(st.State == FlagState.ChangedOutside, "state shows CHANGED OUTSIDE: " + (st.Details.Count > 0 ? st.Details[0] : ""));
            r = eng.Revert();
            mb = Map(Cas(vB));
            Check(r.Ok && r.Notes.Any(n => n.Contains("DFIntTextureQualityOverride")), "revert reports the conflict instead of overwriting it");
            Check(mb["DFIntTextureQualityOverride"] == "\"3\"" && mb["FFlagAddedLater"] == "\"True\"", "the newer outside values are kept");
            Check(mb["FIntDebugForceMSAASamples"] == "4" && mb["FFlagSomethingElse"] == "\"True\"" && !mb.ContainsKey("DFFlagDisableDPIScale"), "everything else put back (MSAA 4 again, managed flags removed)");
            File.WriteAllText(Cas(vB), bOriginal);

            Section("Roblox updates while ON");
            r = eng.Apply(cfg);
            string vC = MakeVersion("version-cccc");
            st = eng.Detect();
            Check(st.State == FlagState.NeedsReapply && st.NotAppliedFolders.Contains("version-cccc"), "new version detected: NEEDS RE-APPLY");
            Directory.Delete(vA, true);   // Roblox removes the old version
            r = eng.Revert();
            Check(r.Ok && r.Notes.Any(n => n.Contains("version-aaaa")), "revert copes with the removed version: " + r.Message);
            Check(FlagConfig.HashFile(Cas(vB)) == bHash, "version-bbbb original again");
            r = eng.Apply(cfg);
            Check(r.Ok && File.Exists(Cas(vC)), "re-apply covers the new version");
            eng.Revert();

            Section("Missing file while ON");
            eng.Apply(cfg);
            File.Delete(Cas(vC));
            Check(eng.Detect().State == FlagState.ChangedOutside, "deleted file detected");
            r = eng.Revert();
            Check(r.Ok && !File.Exists(Cas(vC)), "revert ok, deleted file not recreated: " + string.Join(" | ", r.Notes.ToArray()));

            Section("Broken existing file: never overwritten");
            File.WriteAllText(Cas(vB), "{ this is not json");
            r = eng.Apply(cfg);
            Check(!r.Ok && File.ReadAllText(Cas(vB)) == "{ this is not json" && !File.Exists(Cas(vC)), "apply refused, nothing written anywhere: " + r.Message);
            Check(eng.Detect().State == FlagState.Inactive, "still INACTIVE (no false ACTIVE)");
            File.WriteAllText(Cas(vB), bOriginal);

            Section("No permission to write: rolled back");
            File.SetAttributes(Cas(vB), FileAttributes.ReadOnly);
            r = eng.Apply(cfg);
            File.SetAttributes(Cas(vB), FileAttributes.Normal);
            Check(!r.Ok && !File.Exists(Cas(vC)) && FlagConfig.HashFile(Cas(vB)) == bHash, "apply failed cleanly, the other folder was rolled back: " + r.Message);
            Check(eng.Detect().State == FlagState.Inactive, "still INACTIVE");

            Section("Backup / restore / reset");
            string id = eng.Backup("manual");
            File.WriteAllText(Cas(vB), "{\"FFlagX\": \"True\"}");
            r = eng.RestoreBackup(id);
            Check(r.Ok && FlagConfig.HashFile(Cas(vB)) == bHash, "restore puts the backed-up file back exactly");
            r = eng.ResetToDefault();
            Check(r.Ok && !File.Exists(Cas(vB)), "reset to default removes Roblox flag files (after a backup): " + r.Message);
            r = eng.RestoreBackup(id);
            Check(r.Ok && FlagConfig.HashFile(Cas(vB)) == bHash, "and that reset can be undone from the backup");
            Check(FlagConfig.HashFile(Path.Combine(veloDir, @"Modifications\ClientSettings\ClientAppSettings.json")) == veloHash, "VeloStrap's file never changed in any test");
        }

        // ------------------------------------------------------------ real Roblox folders
        // ------------------------------------------------------------ the user's own flags (sandbox)
        private static void CustomFlags()
        {
            Section("Your own flags: written whatever they are; built-in flags only when Roblox reads them");
            string root = Path.Combine(sandbox, "custom");
            var inst = new RobloxInstall { RobloxVersionsDir = Path.Combine(root, @"Roblox\Versions"), ReadRegistry = false };
            string ver = Path.Combine(inst.RobloxVersionsDir, "version-cccc");
            Directory.CreateDirectory(ver);
            File.WriteAllText(Path.Combine(ver, "RobloxPlayerBeta.exe"), "test");
            var eng = new FlagEngine(Path.Combine(root, "data"), inst);

            var c = new FlagConfig { Name = "RnmFastFlag v.1" };
            c.Flags.Add(new FlagEntry { Name = "FIntDebugForceMSAASamples", Raw = "\"0\"", Enabled = true });                  // built-in, allowlisted
            c.Flags.Add(new FlagEntry { Name = "DFIntSomethingNotAllowed", Raw = "\"5\"", Enabled = true });                    // built-in, not allowlisted
            c.Flags.Add(new FlagEntry { Name = "DFIntRakNetLoopMs", Raw = "\"1\"", Enabled = true, Custom = true });            // yours, not allowlisted
            c.Flags.Add(new FlagEntry { Name = "TextureQualityOverride", Raw = "\"1\"", Enabled = true, Custom = true });       // yours, not a real flag name
            c.Flags.Add(new FlagEntry { Name = "DFIntMaxFrameBufferSize", Raw = "6", Enabled = true, Custom = true });          // yours, bare number
            c.Flags.Add(new FlagEntry { Name = "FFlagSwitchedOff", Raw = "\"True\"", Enabled = false, Custom = true });       // yours, switched off

            var names = eng.Applicable(c).Select(f => f.Name).ToList();
            Check(names.Contains("FIntDebugForceMSAASamples"), "built-in allowlisted flag is written");
            Check(!names.Contains("DFIntSomethingNotAllowed"), "built-in flag off the allowlist is not written");
            Check(names.Contains("DFIntRakNetLoopMs") && names.Contains("TextureQualityOverride") && names.Contains("DFIntMaxFrameBufferSize"),
                  "your own flags are written even off the allowlist / with any name");
            Check(!names.Contains("FFlagSwitchedOff"), "a switched-off flag is not written");

            string cas = Path.Combine(ver, @"ClientSettings\ClientAppSettings.json");
            var r = eng.Apply(c);
            Check(r.Ok, "apply: " + r.Message);
            var m = Map(cas);
            Check(m.Count == 4 && m["DFIntMaxFrameBufferSize"] == "6" && m["TextureQualityOverride"] == "\"1\"", "the file has exactly those 4, values kept as written");
            Check(eng.Detect().State == FlagState.Active, "reads ACTIVE");
            var off = eng.Revert();
            Check(off.Ok && !File.Exists(cas), "OFF removes them again (there was no file before)");

            Section("Flag sets are saved with their switch");
            var store = new ConfigStore(Path.Combine(root, "data"));
            var set = new FlagConfig { Name = "My flags", UserSet = true, On = true };
            set.Flags.Add(new FlagEntry { Name = "DFIntRakNetLoopMs", Raw = "\"1\"", Enabled = true, Custom = true });
            store.Save(set);
            var back = store.LoadAll().First(x => x.Name == "My flags");
            Check(back.UserSet && back.On && back.Flags.Count == 1 && back.Flags[0].Custom, "UserSet, On and Custom survive a save / load");
        }

        private static void RealCycle()
        {
            Section("REAL: ON / restart / OFF on your actual Roblox folders");
            // This one writes to your real Roblox folders (and puts them back), so it only runs when asked.
            if (Environment.GetEnvironmentVariable("RDM_REAL_FLAGS") != "1")
            {
                Console.WriteLine("  [NOTE] skipped: it touches your real Roblox folders. Set RDM_REAL_FLAGS=1 to run it.");
                return;
            }
            var inst = RobloxInstall.ForThisPc();
            string data = Path.Combine(sandbox, "real-data");
            var eng = new FlagEngine(data, inst);
            List<RobloxFolder> all;
            var targets = eng.Targets(out all);
            Console.WriteLine("    Roblox folders: " + string.Join(", ", targets.Select(t => t.Version + (t.Running ? " (running)" : "")).ToArray()));
            var before = targets.ToDictionary(t => t.SettingsFile, t => new { Hash = FlagConfig.HashFile(t.SettingsFile), Dir = Directory.Exists(Path.GetDirectoryName(t.SettingsFile)) });
            string veloHash = FlagConfig.HashFile(realVelo.FlagsFile);
            var cfg = FlagConfig.FromFile("VeloStrap", realVelo.FlagsFile);
            bool applied = false;
            try
            {
                var r = eng.Apply(cfg);
                applied = r.Ok;
                Check(r.Ok, "apply: " + r.Message + " " + string.Join(" ", r.Notes.ToArray()), r.Message);
                foreach (var t in targets)
                    Check(File.Exists(t.SettingsFile) && Map(t.SettingsFile).Count == 11, t.Version + ": ClientAppSettings.json has the 11 supported flags");
                Check(new FlagEngine(data, RobloxInstall.ForThisPc()).Detect().State == FlagState.Active, "fresh engine (app restart) reads ACTIVE");
            }
            finally
            {
                if (applied)
                {
                    var off = eng.Revert();
                    Check(off.Ok, "revert: " + off.Message, off.Message);
                }
            }
            foreach (var t in targets)
            {
                var b = before[t.SettingsFile];
                Check(FlagConfig.HashFile(t.SettingsFile) == b.Hash && Directory.Exists(Path.GetDirectoryName(t.SettingsFile)) == b.Dir,
                      t.Version + ": exactly as before (" + (b.Hash == null ? "no flag file, no ClientSettings folder" : "same bytes") + ")");
            }
            Check(new FlagEngine(data, RobloxInstall.ForThisPc()).Detect().State == FlagState.Inactive, "fresh engine reads INACTIVE");
            Check(FlagConfig.HashFile(realVelo.FlagsFile) == veloHash, "your VeloStrap file is unchanged");
        }
    }
}
