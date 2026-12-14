using System;
using System.Diagnostics;
using System.IO;
using System.Text;
using Microsoft.Win32;
using RogueDemonMacros.Core;

namespace RogueDemonMacros.Config
{
    /// <summary>A program that runs macros (an AutoHotkey build), found on this PC or not.</summary>
    public sealed class RuntimeInfo
    {
        public string Label;      // "AutoHotkey v1.1"
        public string Path;       // full path, or null
        public string Version;    // "1.1.37.02"
        public string Problem;    // why it can't be used, or null

        public bool Found { get { return Problem == null; } }
    }

    /// <summary>
    /// Settings from RogueDemonMacros.ini next to the exe. Every key is optional:
    /// blank AutoHotkey paths are found automatically.
    /// </summary>
    public sealed class AppConfig
    {
        public const string AppTitle = "RD MACROS";
        public const string WindowTitle = "RD Macros";
        /// <summary>The app's version, shown in the bottom-left corner. 0.01 = first real release.</summary>
        public const string AppVersion = "0.05";

        public string BaseDir { get; private set; }
        public string MacrosDir { get; private set; }
        public string IniPath { get; private set; }
        public RuntimeInfo AhkV1 { get; private set; }
        public RuntimeInfo AhkV2 { get; private set; }
        public string LastCategory { get; set; }
        /// <summary>A secret made new each time the app starts, passed to every macro so it runs only from here.</summary>
        public string SessionKey { get; private set; }
        /// <summary>The buttons each combat macro uses (Combat Controls window).</summary>
        public RogueDemonMacros.Macros.CombatControls Combat { get; private set; }

        public static AppConfig Load(string baseDir)
        {
            var c = new AppConfig();
            c.BaseDir = baseDir.TrimEnd('\\');
            c.IniPath = System.IO.Path.Combine(c.BaseDir, "RogueDemonMacros.ini");
            c.MacrosDir = c.ResolvePath(c.Read("Paths", "MacrosFolder", "macros"));
            c.LastCategory = c.Read("App", "LastCategory", "m1");
            c.AhkV1 = c.FindAutoHotkey(1, c.Read("Paths", "AutoHotkeyV1", ""));
            c.AhkV2 = c.FindAutoHotkey(2, c.Read("Paths", "AutoHotkeyV2", ""));
            if (!File.Exists(c.IniPath)) c.WriteDefaults();
            c.SessionKey = Guid.NewGuid().ToString("N");
            c.Combat = new RogueDemonMacros.Macros.CombatControls(c.IniPath);
            return c;
        }

        public void Save()
        {
            Native.WritePrivateProfileString("App", "LastCategory", LastCategory ?? "m1", IniPath);
        }

        public string ResolvePath(string p)
        {
            p = Environment.ExpandEnvironmentVariables(p ?? "");
            return System.IO.Path.IsPathRooted(p) ? p : System.IO.Path.GetFullPath(System.IO.Path.Combine(BaseDir, p));
        }

        private string Read(string section, string key, string def)
        {
            var sb = new StringBuilder(1024);
            Native.GetPrivateProfileString(section, key, def, sb, sb.Capacity, IniPath);
            return sb.ToString().Trim();
        }

        private void WriteDefaults()
        {
            try
            {
                File.WriteAllText(IniPath,
                    "; RD Macros settings. Leave a path blank to find it automatically.\r\n" +
                    "[Paths]\r\n" +
                    "; AutoHotkey v1.1 (runs M1 Version 1), e.g. C:\\Program Files\\AutoHotkey\\AutoHotkeyU64.exe\r\n" +
                    "AutoHotkeyV1=\r\n" +
                    "; AutoHotkey v2 (runs both Breathing versions), e.g. C:\\Program Files\\AutoHotkey\\v2\\AutoHotkey64.exe\r\n" +
                    "AutoHotkeyV2=\r\n" +
                    "MacrosFolder=macros\r\n" +
                    "[App]\r\n" +
                    "LastCategory=" + (LastCategory ?? "m1") + "\r\n", Encoding.Unicode);
            }
            catch (Exception) { /* read-only folder: run with defaults */ }
        }

        /// <summary>Finds an AutoHotkey build of the wanted major version (1 or 2).</summary>
        private RuntimeInfo FindAutoHotkey(int major, string configured)
        {
            var info = new RuntimeInfo { Label = major == 1 ? "AutoHotkey v1.1" : "AutoHotkey v2" };

            if (configured.Length > 0)
            {
                string p = ResolvePath(configured);
                string why = Check(p, major, info);
                if (why != null) info.Problem = "The " + info.Label + " path in RogueDemonMacros.ini doesn't work: " + why;
                return info;
            }

            foreach (string dir in InstallDirs())
            {
                string[] names = major == 1
                    ? new[] { "AutoHotkeyU64.exe", "AutoHotkeyU32.exe", "AutoHotkey.exe" }
                    : new[] { @"v2\AutoHotkey64.exe", @"v2\AutoHotkey32.exe", @"v2\AutoHotkey.exe", "AutoHotkey64.exe", "AutoHotkey.exe" };
                foreach (string n in names)
                    if (Check(System.IO.Path.Combine(dir, n), major, info) == null) return info;
            }
            info.Path = null;
            info.Problem = info.Label + " is not installed. Install it from autohotkey.com" +
                           (major == 1 ? " (v1.1)" : " (v2.0)") + ", or set its path in RogueDemonMacros.ini.";
            return info;
        }

        private static string Check(string path, int major, RuntimeInfo info)
        {
            if (!File.Exists(path)) return "file not found (" + path + ")";
            var v = FileVersionInfo.GetVersionInfo(path);
            if (v.FileMajorPart != major) return "it is version " + v.FileVersion + ", not " + major + ".x";
            info.Path = path;
            info.Version = v.FileVersion;
            info.Problem = null;
            return null;
        }

        private static string[] InstallDirs()
        {
            var dirs = new System.Collections.Generic.List<string>();
            foreach (var hive in new[] { Registry.LocalMachine, Registry.CurrentUser })
                foreach (string key in new[] { @"SOFTWARE\AutoHotkey", @"SOFTWARE\WOW6432Node\AutoHotkey" })
                {
                    try
                    {
                        using (var k = hive.OpenSubKey(key))
                        {
                            var d = k == null ? null : k.GetValue("InstallDir") as string;
                            if (!string.IsNullOrEmpty(d) && !dirs.Contains(d)) dirs.Add(d);
                        }
                    }
                    catch (Exception) { }
                }
            foreach (var root in new[] {
                Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
                Environment.GetEnvironmentVariable("ProgramW6432"),
                Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),
                System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs") })
            {
                if (string.IsNullOrEmpty(root)) continue;
                string d = System.IO.Path.Combine(root, "AutoHotkey");
                if (!dirs.Contains(d)) dirs.Add(d);
            }
            return dirs.ToArray();
        }
    }
}
