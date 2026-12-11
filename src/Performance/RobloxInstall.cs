using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using Microsoft.Win32;

namespace RogueDemonMacros.Performance
{
    /// <summary>One VeloStrap installation (its data folder holds the flags it uses).</summary>
    public sealed class VeloStrapInstall
    {
        public string DataDir;
        public string ExePath;          // may be null if only the data folder was found
        public string FlagsFile;        // Modifications\ClientSettings\ClientAppSettings.json
        public bool IsLinkHandler;      // roblox:// links open this one
        public string FlagsHash;
        public string VersionsDir { get { return Path.Combine(DataDir, "Versions"); } }
    }

    /// <summary>A Roblox player version folder: Roblox reads ClientSettings\ClientAppSettings.json from it at start.</summary>
    public sealed class RobloxFolder
    {
        public string Dir;
        public bool ManagedByVeloStrap;  // VeloStrap rewrites this folder's flag file on every launch
        public bool Running;
        public DateTime Installed;
        public string SettingsFile { get { return Path.Combine(Dir, "ClientSettings", "ClientAppSettings.json"); } }
        public string Version { get { return Path.GetFileName(Dir); } }
    }

    /// <summary>Finds Roblox and VeloStrap on this PC. Paths can be overridden (tests).</summary>
    public sealed class RobloxInstall
    {
        public string RobloxVersionsDir;
        public List<string> VeloStrapCandidates = new List<string>();
        public bool ReadRegistry = true;

        public static RobloxInstall ForThisPc()
        {
            var r = new RobloxInstall
            {
                RobloxVersionsDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Roblox\Versions"),
            };
            r.VeloStrapCandidates.Add(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Velostrap"));
            return r;
        }

        /// <summary>The exe that opens roblox:// links, or null.</summary>
        public static string LinkHandlerExe()
        {
            foreach (string key in new[] { @"Software\Classes\roblox-player\shell\open\command", @"Software\Classes\roblox\shell\open\command" })
            {
                try
                {
                    using (var k = Registry.CurrentUser.OpenSubKey(key))
                    {
                        var cmd = k == null ? null : k.GetValue("") as string;
                        if (string.IsNullOrEmpty(cmd)) continue;
                        cmd = cmd.Trim();
                        string exe = cmd.StartsWith("\"") ? cmd.Substring(1, cmd.IndexOf('"', 1) - 1) : cmd.Split(' ')[0];
                        return exe;
                    }
                }
                catch (Exception) { }
            }
            return null;
        }

        /// <summary>
        /// VeloStrap installs: the one roblox:// links open (data next to its exe, or in
        /// %LOCALAPPDATA%\Velostrap) plus any other data folder that has a Settings.json.
        /// Installs whose flag files are byte-identical are all listed; callers can de-duplicate by hash.
        /// </summary>
        public List<VeloStrapInstall> FindVeloStrap()
        {
            var found = new List<VeloStrapInstall>();
            string handler = ReadRegistry ? LinkHandlerExe() : null;
            if (handler != null && Path.GetFileName(handler).IndexOf("velostrap", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                string dir = Path.GetDirectoryName(handler);
                string data = File.Exists(Path.Combine(dir, "Settings.json")) ? dir : VeloStrapCandidates.FirstOrDefault();
                if (data != null) Add(found, data, handler, true);
            }
            foreach (var c in VeloStrapCandidates) Add(found, c, File.Exists(Path.Combine(c, "Velostrap.exe")) ? Path.Combine(c, "Velostrap.exe") : null, false);
            return found;
        }

        private static void Add(List<VeloStrapInstall> list, string dataDir, string exe, bool handler)
        {
            if (dataDir == null || !File.Exists(Path.Combine(dataDir, "Settings.json"))) return;
            string full = Path.GetFullPath(dataDir).TrimEnd('\\');
            if (list.Any(v => string.Equals(v.DataDir, full, StringComparison.OrdinalIgnoreCase))) return;
            string flags = Path.Combine(full, @"Modifications\ClientSettings\ClientAppSettings.json");
            list.Add(new VeloStrapInstall
            {
                DataDir = full,
                ExePath = exe,
                IsLinkHandler = handler,
                FlagsFile = flags,
                FlagsHash = FlagConfig.HashFile(flags),
            });
        }

        /// <summary>Roblox player version folders: Roblox's own, and VeloStrap's (reported, not written).</summary>
        public List<RobloxFolder> FindPlayerFolders(IEnumerable<VeloStrapInstall> velo)
        {
            var running = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var p in Process.GetProcessesByName("RobloxPlayerBeta"))
            {
                try { running.Add(Path.GetDirectoryName(p.MainModule.FileName).TrimEnd('\\')); } catch (Exception) { }
                finally { p.Dispose(); }
            }
            var list = new List<RobloxFolder>();
            Scan(list, RobloxVersionsDir, false, running);
            if (velo != null) foreach (var v in velo) Scan(list, v.VersionsDir, true, running);
            return list;
        }

        private static void Scan(List<RobloxFolder> list, string versionsDir, bool velo, HashSet<string> running)
        {
            if (string.IsNullOrEmpty(versionsDir) || !Directory.Exists(versionsDir)) return;
            foreach (var d in Directory.GetDirectories(versionsDir))
            {
                string exe = Path.Combine(d, "RobloxPlayerBeta.exe");
                if (!File.Exists(exe)) continue;
                list.Add(new RobloxFolder
                {
                    Dir = d.TrimEnd('\\'),
                    ManagedByVeloStrap = velo,
                    Running = running.Contains(d.TrimEnd('\\')),
                    Installed = File.GetLastWriteTime(exe),
                });
            }
        }

        public static bool RobloxRunning()
        {
            var ps = Process.GetProcessesByName("RobloxPlayerBeta");
            foreach (var p in ps) p.Dispose();
            return ps.Length > 0;
        }
    }
}
