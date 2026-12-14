using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Web.Script.Serialization;

namespace RogueDemonMacros.Performance
{
    public enum FlagState { Inactive, Active, NeedsReapply, ChangedOutside }

    /// <summary>What the app wrote, so OFF can put back exactly what was there before.</summary>
    public sealed class LedgerKey
    {
        public string Name { get; set; }
        public string Before { get; set; }    // raw JSON value before, or null = the flag wasn't there
        public string Written { get; set; }   // raw JSON value the app wrote
    }

    public sealed class LedgerTarget
    {
        public string File { get; set; }
        public bool ExistedBefore { get; set; }
        public bool DirExistedBefore { get; set; }
        /// <summary>Hash of the file right after the app wrote it, to know if anything touched it since.</summary>
        public string WrittenHash { get; set; }
        /// <summary>Exact copy of the file before the app wrote it (null if there was none).</summary>
        public string OriginalCopy { get; set; }
        public List<LedgerKey> Keys { get; set; }
        public LedgerTarget() { Keys = new List<LedgerKey>(); }
    }

    public sealed class Ledger
    {
        public int Version { get; set; }
        public string ConfigName { get; set; }
        public string AppliedAt { get; set; }
        public string BackupId { get; set; }
        public List<LedgerTarget> Targets { get; set; }
        public Ledger() { Targets = new List<LedgerTarget>(); Version = 1; }
    }

    /// <summary>The real state on disk, worked out from the files (never from a remembered flag).</summary>
    public sealed class StateReport
    {
        public FlagState State;
        public string Headline;
        public List<string> Details = new List<string>();
        public string ConfigName;
        public string AppliedAt;
        public int FlagsApplied;
        public int FlagsMatching;
        public List<RobloxFolder> Folders = new List<RobloxFolder>();
        public List<string> NotAppliedFolders = new List<string>();
        public bool RobloxRunning;
        public bool IsOn { get { return State != FlagState.Inactive; } }
    }

    public sealed class OperationResult
    {
        public bool Ok;
        public string Message;
        public List<string> Notes = new List<string>();
    }

    /// <summary>
    /// Applies a flag configuration to Roblox and takes it back off, safely:
    ///  - writes ONLY the supported (allowlisted, valid, enabled) flags,
    ///  - into Roblox's own player folders (…\Roblox\Versions\version-…\ClientSettings\ClientAppSettings.json),
    ///  - keeps every other key in those files as it is,
    ///  - backs files up first and keeps a ledger (performance\applied.json) of every value it changed,
    ///  - reads the files back to verify before reporting success,
    ///  - on OFF puts back only values it wrote that nobody has changed since (others are reported as conflicts).
    /// VeloStrap's own files are never written.
    /// </summary>
    public sealed class FlagEngine
    {
        public readonly string DataDir;
        public readonly FlagRules Rules;
        public readonly RobloxInstall Install;
        private readonly string ledgerPath;
        private readonly string backupRoot;
        private readonly JavaScriptSerializer json = new JavaScriptSerializer { MaxJsonLength = 16 * 1024 * 1024 };

        public FlagEngine(string dataDir, RobloxInstall install)
        {
            DataDir = dataDir;
            Directory.CreateDirectory(dataDir);
            Rules = new FlagRules(dataDir);
            Install = install;
            ledgerPath = Path.Combine(dataDir, "applied.json");
            backupRoot = Path.Combine(dataDir, "backups");
        }

        public Ledger LoadLedger()
        {
            if (!File.Exists(ledgerPath)) return null;
            try { return json.Deserialize<Ledger>(File.ReadAllText(ledgerPath)); }
            catch (Exception ex) { throw new IOException("The record of applied flags (" + ledgerPath + ") is unreadable: " + ex.Message, ex); }
        }

        public List<VeloStrapInstall> VeloStrap() { return Install.FindVeloStrap(); }

        /// <summary>Roblox folders the app writes to (not VeloStrap's, which VeloStrap rewrites on each launch).</summary>
        public List<RobloxFolder> Targets(out List<RobloxFolder> all)
        {
            all = Install.FindPlayerFolders(VeloStrap());
            return all.Where(f => !f.ManagedByVeloStrap).ToList();
        }

        public List<FlagEntry> Applicable(FlagConfig c)
        {
            return c.Flags.Where(f => f.Enabled && IsApplied(f)).ToList();
        }

        /// <summary>
        /// Whether a flag is written to Roblox. Built-in preset flags are written only when they are on
        /// Roblox's allowlist. A flag the user added themselves (<see cref="FlagEntry.Custom"/>) is always
        /// written, whatever its name or value: the user decides. (Its value is a JSON token that already
        /// parsed, so the file stays valid JSON.) Roblox itself still ignores flags off its allowlist.
        /// </summary>
        public bool IsApplied(FlagEntry f)
        {
            if (f.Custom) return true;
            string why;
            return Rules.Check(f.Name, f.Raw, out why) == FlagSupport.Supported;
        }

        // ================================================================ state

        public StateReport Detect()
        {
            var r = new StateReport { RobloxRunning = RobloxInstall.RobloxRunning() };
            List<RobloxFolder> all;
            var targets = Targets(out all);
            r.Folders = all;
            var ledger = LoadLedger();

            foreach (var f in all.Where(x => x.ManagedByVeloStrap))
                r.Details.Add("VeloStrap's Roblox (" + f.Version + ") gets VeloStrap's own flag file every time VeloStrap launches it; this app doesn't write there.");

            if (ledger == null)
            {
                r.State = FlagState.Inactive;
                r.Headline = "INACTIVE";
                int foreign = targets.Count(t => File.Exists(t.SettingsFile));
                if (foreign > 0) r.Details.Add(foreign + " Roblox folder(s) already have a ClientAppSettings.json that this app didn't write. It is left as is.");
                if (targets.Count == 0) r.Details.Add("No Roblox player found in " + Install.RobloxVersionsDir + ".");
                return r;
            }

            r.ConfigName = ledger.ConfigName;
            r.AppliedAt = ledger.AppliedAt;
            var changed = new List<string>();
            foreach (var t in ledger.Targets)
            {
                bool gone = !Directory.Exists(Path.GetDirectoryName(Path.GetDirectoryName(t.File)));
                if (gone) continue;    // Roblox removed that old version: nothing to check
                Dictionary<string, string> cur;
                string err = ReadMap(t.File, out cur);
                foreach (var k in t.Keys)
                {
                    r.FlagsApplied++;
                    string now;
                    if (err == null && cur.TryGetValue(k.Name, out now) && now == k.Written) r.FlagsMatching++;
                    else changed.Add(k.Name + " in " + VersionOf(t.File) + (err != null ? " (file unreadable)" : cur.ContainsKey(k.Name) ? " (now " + FlatJson.Display(cur[k.Name]) + ")" : " (removed)"));
                }
            }
            var appliedDirs = new HashSet<string>(ledger.Targets.Select(t => Path.GetDirectoryName(Path.GetDirectoryName(t.File))), StringComparer.OrdinalIgnoreCase);
            r.NotAppliedFolders = targets.Where(t => !appliedDirs.Contains(t.Dir)).Select(t => t.Version).ToList();

            if (changed.Count > 0)
            {
                r.State = FlagState.ChangedOutside;
                r.Headline = "CHANGED OUTSIDE";
                r.Details.Insert(0, "Changed by something else since it was applied: " + string.Join(", ", changed.Take(6).ToArray()) + (changed.Count > 6 ? " and " + (changed.Count - 6) + " more" : "") + ".");
            }
            else if (r.NotAppliedFolders.Count > 0 || r.FlagsApplied == 0)
            {
                r.State = FlagState.NeedsReapply;
                r.Headline = "NEEDS RE-APPLY";
                r.Details.Insert(0, "Roblox updated: the new version (" + string.Join(", ", r.NotAppliedFolders.ToArray()) + ") doesn't have the flags yet. Use Re-apply.");
            }
            else
            {
                r.State = FlagState.Active;
                r.Headline = "ACTIVE";
            }
            return r;
        }

        // ================================================================ apply

        public OperationResult Apply(FlagConfig config)
        {
            var res = new OperationResult();
            if (LoadLedger() != null)
                return Fail(res, "Flags are already applied. Turn them off first (or use Re-apply) so nothing is applied twice.");

            var flags = Applicable(config);
            if (flags.Count == 0)
                return Fail(res, "\"" + config.Name + "\" has no supported flags switched on, so there is nothing Roblox would read.");

            List<RobloxFolder> all;
            var targets = Targets(out all);
            if (targets.Count == 0)
                return Fail(res, "No Roblox player was found in " + Install.RobloxVersionsDir + ". Start Roblox once so it installs, then try again.");

            // Read everything first: if any existing file can't be read safely, touch nothing.
            var plans = new List<KeyValuePair<RobloxFolder, List<FlatJson.Entry>>>();
            foreach (var t in targets)
            {
                List<FlatJson.Entry> entries = new List<FlatJson.Entry>();
                if (File.Exists(t.SettingsFile))
                {
                    try { entries = FlatJson.Parse(File.ReadAllText(t.SettingsFile)); }
                    catch (Exception ex)
                    {
                        return Fail(res, "The existing ClientAppSettings.json in " + t.Version + " couldn't be read (" + ex.Message + "). Nothing was changed, so it isn't overwritten.");
                    }
                }
                plans.Add(new KeyValuePair<RobloxFolder, List<FlatJson.Entry>>(t, entries));
            }

            string backupId;
            try { backupId = Backup("before-apply"); }
            catch (Exception ex) { return Fail(res, "Couldn't make a backup first, so nothing was changed: " + ex.Message); }

            var ledger = new Ledger { ConfigName = config.Name, AppliedAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm"), BackupId = backupId };
            var written = new List<LedgerTarget>();
            try
            {
                foreach (var plan in plans)
                {
                    var t = plan.Key;
                    var entries = plan.Value;
                    var lt = new LedgerTarget
                    {
                        File = t.SettingsFile,
                        ExistedBefore = File.Exists(t.SettingsFile),
                        DirExistedBefore = Directory.Exists(Path.GetDirectoryName(t.SettingsFile)),
                    };
                    foreach (var f in flags)
                    {
                        var e = entries.FirstOrDefault(x => x.Key == f.Name);
                        lt.Keys.Add(new LedgerKey { Name = f.Name, Before = e == null ? null : e.Raw, Written = f.Raw });
                        if (e == null) entries.Add(new FlatJson.Entry(f.Name, f.Raw)); else e.Raw = f.Raw;
                    }
                    if (lt.ExistedBefore)
                    {
                        lt.OriginalCopy = Path.Combine(backupRoot, backupId, "original-" + t.Version + ".json");
                        File.Copy(t.SettingsFile, lt.OriginalCopy, true);
                    }
                    Directory.CreateDirectory(Path.GetDirectoryName(t.SettingsFile));
                    WriteAtomic(t.SettingsFile, FlatJson.Write(entries));
                    lt.WrittenHash = FlagConfig.HashFile(t.SettingsFile);
                    written.Add(lt);
                    string problem = Verify(lt, true);
                    if (problem != null) throw new IOException("Check after writing failed in " + t.Version + ": " + problem);
                }
                ledger.Targets = written;
                WriteAtomic(ledgerPath, json.Serialize(ledger));
            }
            catch (Exception ex)
            {
                // Put every file already written back as it was.
                foreach (var lt in written) TryUndo(lt);
                try { if (File.Exists(ledgerPath)) File.Delete(ledgerPath); } catch (Exception) { }
                if (ex is UnauthorizedAccessException)
                    return Fail(res, "Windows refused to write to the Roblox folder (" + ex.Message + "). Nothing was left changed.");
                return Fail(res, "Applying failed and was rolled back: " + ex.Message);
            }

            res.Ok = true;
            res.Message = flags.Count + " flag(s) applied to " + targets.Count + " Roblox folder(s) and checked.";
            int skipped = config.Flags.Count - flags.Count;
            if (skipped > 0) res.Notes.Add(skipped + " flag(s) were not written: switched off, ignored by Roblox, or invalid.");
            if (RobloxInstall.RobloxRunning()) res.Notes.Add("Roblox is open: close it completely and start it again. Roblox only reads flags when it starts.");
            return res;
        }

        // ================================================================ revert

        public OperationResult Revert()
        {
            var res = new OperationResult();
            Ledger ledger;
            try { ledger = LoadLedger(); }
            catch (Exception ex) { return Fail(res, ex.Message); }
            if (ledger == null) { res.Ok = true; res.Message = "Nothing to turn off: no flags are applied by this app."; return res; }

            try { Backup("before-off"); } catch (Exception) { /* a missing backup must not block turning off */ }

            int restored = 0;
            foreach (var t in ledger.Targets)
            {
                string folder = Path.GetDirectoryName(Path.GetDirectoryName(t.File));
                if (!Directory.Exists(folder)) { res.Notes.Add(VersionOf(t.File) + " was removed by a Roblox update; nothing to restore there."); continue; }
                if (!File.Exists(t.File))
                {
                    res.Notes.Add("ClientAppSettings.json in " + VersionOf(t.File) + " was deleted by something else; left as is.");
                    continue;
                }
                // Untouched since the app wrote it: put the original back byte for byte.
                if (t.WrittenHash != null && FlagConfig.HashFile(t.File) == t.WrittenHash)
                {
                    try
                    {
                        if (!t.ExistedBefore)
                        {
                            File.Delete(t.File);
                            string d = Path.GetDirectoryName(t.File);
                            if (!t.DirExistedBefore && Directory.Exists(d) && !Directory.EnumerateFileSystemEntries(d).Any()) Directory.Delete(d);
                        }
                        else if (t.OriginalCopy != null && File.Exists(t.OriginalCopy))
                        {
                            File.Copy(t.OriginalCopy, t.File, true);
                            if (FlagConfig.HashFile(t.File) != FlagConfig.HashFile(t.OriginalCopy))
                                return Fail(res, "Check after turning off failed in " + VersionOf(t.File) + ": the file doesn't match the original copy.");
                        }
                        else goto keyLevel;
                    }
                    catch (Exception ex) { return Fail(res, "Couldn't write " + t.File + ": " + ex.Message + ". The flags are still on; try again."); }
                    restored += t.Keys.Count;
                    continue;
                }
                keyLevel:
                List<FlatJson.Entry> entries;
                try { entries = FlatJson.Parse(File.ReadAllText(t.File)); }
                catch (Exception ex)
                {
                    return Fail(res, "ClientAppSettings.json in " + VersionOf(t.File) + " was changed outside the app and can't be read (" + ex.Message + "). Nothing was changed; fix or delete that file, then try again.");
                }
                foreach (var k in t.Keys)
                {
                    var e = entries.FirstOrDefault(x => x.Key == k.Name);
                    string now = e == null ? null : e.Raw;
                    if (now != k.Written)
                    {
                        res.Notes.Add(k.Name + " in " + VersionOf(t.File) + " was changed by something else (" + (now == null ? "removed" : FlatJson.Display(now)) + "), so it was left as it is now.");
                        continue;
                    }
                    if (k.Before == null) entries.Remove(e); else e.Raw = k.Before;
                    restored++;
                }
                try
                {
                    if (entries.Count == 0 && !t.ExistedBefore)
                    {
                        File.Delete(t.File);
                        string dir = Path.GetDirectoryName(t.File);
                        if (!t.DirExistedBefore && Directory.Exists(dir) && !Directory.EnumerateFileSystemEntries(dir).Any()) Directory.Delete(dir);
                    }
                    else WriteAtomic(t.File, FlatJson.Write(entries));
                }
                catch (Exception ex) { return Fail(res, "Couldn't write " + t.File + ": " + ex.Message + ". The flags are still on; try again."); }
                string problem = Verify(t, false);
                if (problem != null) return Fail(res, "Check after turning off failed in " + VersionOf(t.File) + ": " + problem);
            }

            try { File.Delete(ledgerPath); }
            catch (Exception ex) { return Fail(res, "Values were restored, but the record " + ledgerPath + " couldn't be removed: " + ex.Message); }
            res.Ok = true;
            res.Message = restored + " value(s) put back as they were before.";
            if (RobloxInstall.RobloxRunning()) res.Notes.Add("Roblox is open: the flags stay in effect in that session until you close Roblox completely and start it again.");
            return res;
        }

        // ================================================================ backups / reset / view

        /// <summary>Copies every Roblox flag file (and records missing ones) into performance\backups\&lt;id&gt;.</summary>
        public string Backup(string label)
        {
            string id = DateTime.Now.ToString("yyyyMMdd-HHmmss-fff") + "-" + label;
            string dir = Path.Combine(backupRoot, id);
            Directory.CreateDirectory(dir);
            List<RobloxFolder> all;
            var targets = Targets(out all);
            var manifest = new StringBuilder();
            int n = 0;
            foreach (var t in targets)
            {
                if (File.Exists(t.SettingsFile))
                {
                    string copy = (++n) + "-" + t.Version + ".json";
                    File.Copy(t.SettingsFile, Path.Combine(dir, copy));
                    manifest.Append(t.SettingsFile).Append('\t').Append(copy).Append("\r\n");
                }
                else manifest.Append(t.SettingsFile).Append("\tABSENT\r\n");
            }
            File.WriteAllText(Path.Combine(dir, "manifest.txt"), manifest.ToString());
            return id;
        }

        public List<string> Backups()
        {
            if (!Directory.Exists(backupRoot)) return new List<string>();
            return Directory.GetDirectories(backupRoot).Select(Path.GetFileName).OrderByDescending(x => x).ToList();
        }

        /// <summary>Puts every file of a backup back exactly. Only while no flags are applied.</summary>
        public OperationResult RestoreBackup(string id)
        {
            var res = new OperationResult();
            if (LoadLedger() != null) return Fail(res, "Turn the flags off first, so the restore doesn't fight with what the app applied.");
            string dir = Path.Combine(backupRoot, id);
            string manifest = Path.Combine(dir, "manifest.txt");
            if (!File.Exists(manifest)) return Fail(res, "That backup is incomplete (no manifest).");
            Backup("before-restore");
            int n = 0;
            foreach (var line in File.ReadAllLines(manifest))
            {
                var parts = line.Split('\t');
                if (parts.Length != 2) continue;
                string target = parts[0];
                if (!Directory.Exists(Path.GetDirectoryName(Path.GetDirectoryName(target)))) { res.Notes.Add(VersionOf(target) + " no longer exists; skipped."); continue; }
                if (parts[1] == "ABSENT") { if (File.Exists(target)) { File.Delete(target); n++; } continue; }
                Directory.CreateDirectory(Path.GetDirectoryName(target));
                File.Copy(Path.Combine(dir, parts[1]), target, true);
                if (FlagConfig.HashFile(target) != FlagConfig.HashFile(Path.Combine(dir, parts[1]))) return Fail(res, "Check after restoring failed for " + target + ".");
                n++;
            }
            res.Ok = true;
            res.Message = "Backup " + id + " restored (" + n + " file(s)).";
            return res;
        }

        /// <summary>Roblox's default is no ClientAppSettings.json at all. Backs up, then removes them.</summary>
        public OperationResult ResetToDefault()
        {
            var res = new OperationResult();
            if (LoadLedger() != null) { var off = Revert(); if (!off.Ok) return off; res.Notes.AddRange(off.Notes); }
            string id = Backup("before-reset");
            List<RobloxFolder> all;
            int n = 0;
            foreach (var t in Targets(out all))
                if (File.Exists(t.SettingsFile)) { File.Delete(t.SettingsFile); n++; }
            res.Ok = true;
            res.Message = n == 0 ? "Roblox already has no flag file: it's on its defaults." : n + " flag file(s) removed; Roblox is back to its defaults. Backup: " + id + ".";
            return res;
        }

        /// <summary>The live flag files, as text, for "View configuration".</summary>
        public string Describe()
        {
            var sb = new StringBuilder();
            List<RobloxFolder> all;
            Targets(out all);
            foreach (var f in all)
            {
                sb.Append("=== ").Append(f.SettingsFile).Append(f.ManagedByVeloStrap ? "   (VeloStrap's Roblox)" : "").Append(f.Running ? "   (running now)" : "").Append("\r\n");
                sb.Append(File.Exists(f.SettingsFile) ? File.ReadAllText(f.SettingsFile) : "(no file: Roblox uses its defaults)").Append("\r\n\r\n");
            }
            foreach (var v in VeloStrap())
                sb.Append("=== VeloStrap flags (read only): ").Append(v.FlagsFile).Append(v.IsLinkHandler ? "   (opens roblox:// links)" : "").Append("\r\n")
                  .Append(File.Exists(v.FlagsFile) ? File.ReadAllText(v.FlagsFile) : "(missing)").Append("\r\n\r\n");
            if (sb.Length == 0) sb.Append("No Roblox or VeloStrap files found.");
            return sb.ToString();
        }

        // ================================================================ helpers

        /// <summary>Checks a target against the ledger: applied=true means our values must be there.</summary>
        private string Verify(LedgerTarget t, bool applied)
        {
            Dictionary<string, string> cur;
            if (!File.Exists(t.File))
                return applied ? "the file is missing after writing" : null;
            string err = ReadMap(t.File, out cur);
            if (err != null) return err;
            foreach (var k in t.Keys)
            {
                string now;
                cur.TryGetValue(k.Name, out now);
                if (applied && now != k.Written) return k.Name + " reads back as " + (now ?? "missing");
            }
            return null;
        }

        private void TryUndo(LedgerTarget t)
        {
            try
            {
                if (!File.Exists(t.File)) return;
                var entries = FlatJson.Parse(File.ReadAllText(t.File));
                foreach (var k in t.Keys)
                {
                    var e = entries.FirstOrDefault(x => x.Key == k.Name);
                    if (e == null) continue;
                    if (k.Before == null) entries.Remove(e); else e.Raw = k.Before;
                }
                if (entries.Count == 0 && !t.ExistedBefore) File.Delete(t.File);
                else WriteAtomic(t.File, FlatJson.Write(entries));
                string dir = Path.GetDirectoryName(t.File);
                if (!t.DirExistedBefore && Directory.Exists(dir) && !Directory.EnumerateFileSystemEntries(dir).Any()) Directory.Delete(dir);
            }
            catch (Exception) { }
        }

        private static string ReadMap(string path, out Dictionary<string, string> map)
        {
            map = new Dictionary<string, string>();
            if (!File.Exists(path)) return null;
            try
            {
                foreach (var e in FlatJson.Parse(File.ReadAllText(path))) map[e.Key] = e.Raw;
                return null;
            }
            catch (Exception ex) { return ex.Message; }
        }

        private static void WriteAtomic(string path, string text)
        {
            string tmp = path + ".rdm-tmp";
            File.WriteAllText(tmp, text, new UTF8Encoding(false));
            if (File.Exists(path)) File.Replace(tmp, path, null);
            else File.Move(tmp, path);
        }

        private static string VersionOf(string settingsFile)
        {
            return Path.GetFileName(Path.GetDirectoryName(Path.GetDirectoryName(settingsFile)));
        }

        private static OperationResult Fail(OperationResult r, string msg) { r.Ok = false; r.Message = msg; return r; }
    }
}
