using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;

namespace RogueDemonMacros.Core
{
    /// <summary>
    /// Updates the app from its GitHub distribution repository (r0cmzz/RdMacro-dist):
    ///  1. Check: reads version.txt on the main branch and compares it with this app's version.
    ///  2. Download: the repository as a zip (HTTPS, github.com only).
    ///  3. Install: copies the new files over the app folder. Never touches your own data:
    ///     RogueDemonMacros.ini (settings, combat buttons), performance\ (FastFlag state and backups),
    ///     backup folders, obj\, tests\bin\. The running exe can't be overwritten, so it is renamed to
    ///     RogueDemonMacros.old.exe first (Windows allows that) and removed on the next start.
    /// </summary>
    public static class Updater
    {
        public const string Repo = "r0cmzz/RdMacro-dist";
        // Updates come from the latest GitHub Release's assets (the exe-only package), not the source.
        // "releases/latest/download/<asset>" always points to the newest published release.
        public static string VersionUrl = "https://github.com/" + Repo + "/releases/latest/download/version.txt";
        public static string ZipUrl = "https://github.com/" + Repo + "/releases/latest/download/RD-Macros.zip";
        public const string ExeName = "RogueDemonMacros.exe";

        // Your own data: never overwritten by an update.
        private static readonly string[] KeepFiles = { "RogueDemonMacros.ini" };
        private static readonly string[] KeepDirs = { "performance", "obj", "tests/bin" };

        /// <summary>The newest version on GitHub ("0.02"), or throws if it can't be read.</summary>
        public static string LatestVersion()
        {
            using (var wc = NewClient())
            {
                string v = wc.DownloadString(VersionUrl + "?t=" + DateTime.UtcNow.Ticks).Trim();   // no stale cache
                decimal d;
                if (!TryParse(v, out d)) throw new FormatException("version.txt on GitHub isn't a version number: \"" + v + "\"");
                return v;
            }
        }

        /// <summary>True if <paramref name="remote"/> is a higher version than <paramref name="local"/> (0.01 &lt; 0.02 &lt; 0.1).</summary>
        public static bool IsNewer(string remote, string local)
        {
            decimal r, l;
            return TryParse(remote, out r) && TryParse(local, out l) && r > l;
        }

        private static bool TryParse(string v, out decimal d)
        {
            return decimal.TryParse((v ?? "").Trim().TrimStart('v', 'V'), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out d);
        }

        /// <summary>Downloads the update zip to a temp file and returns its path.</summary>
        public static string Download()
        {
            string zip = Path.Combine(Path.GetTempPath(), "rdmacros-update-" + DateTime.Now.Ticks + ".zip");
            using (var wc = NewClient()) wc.DownloadFile(ZipUrl, zip);
            return zip;
        }

        /// <summary>
        /// Installs the zip into <paramref name="appDir"/>. Returns the version installed.
        /// Checks the zip first (it must contain the app and a version.txt); nothing is changed if it doesn't.
        /// </summary>
        public static string Install(string zipPath, string appDir)
        {
            string work = Path.Combine(Path.GetTempPath(), "rdmacros-update-" + DateTime.Now.Ticks);
            Directory.CreateDirectory(work);
            try
            {
                ZipFile.ExtractToDirectory(zipPath, work);
                // GitHub zips have one top folder (RdMacro-main\); the app is inside it.
                string root = Directory.GetFiles(work, ExeName, SearchOption.AllDirectories)
                                       .Select(Path.GetDirectoryName).OrderBy(p => p.Length).FirstOrDefault();
                if (root == null) throw new InvalidDataException("The download doesn't contain " + ExeName + ". Nothing was changed.");
                string versionFile = Path.Combine(root, "version.txt");
                if (!File.Exists(versionFile)) throw new InvalidDataException("The download has no version.txt. Nothing was changed.");
                string version = File.ReadAllText(versionFile).Trim();

                foreach (string src in Directory.GetFiles(root, "*", SearchOption.AllDirectories))
                {
                    string rel = src.Substring(root.Length).TrimStart('\\', '/').Replace('\\', '/');
                    if (Skip(rel)) continue;
                    string dst = Path.Combine(appDir, rel.Replace('/', '\\'));
                    Directory.CreateDirectory(Path.GetDirectoryName(dst));
                    if (string.Equals(rel, ExeName, StringComparison.OrdinalIgnoreCase) && File.Exists(dst))
                    {
                        // The running exe can't be overwritten, but it can be renamed.
                        string old = Path.Combine(appDir, "RogueDemonMacros.old.exe");
                        if (File.Exists(old)) { try { File.Delete(old); } catch (Exception) { old = Path.Combine(appDir, "RogueDemonMacros.old" + DateTime.Now.Ticks + ".exe"); } }
                        File.Move(dst, old);
                    }
                    string tmp = dst + ".rdm-new";
                    File.Copy(src, tmp, true);
                    if (File.Exists(dst)) File.Delete(dst);
                    File.Move(tmp, dst);
                }
                return version;
            }
            finally
            {
                try { Directory.Delete(work, true); } catch (Exception) { }
            }
        }

        private static bool Skip(string rel)
        {
            if (KeepFiles.Any(k => string.Equals(k, rel, StringComparison.OrdinalIgnoreCase))) return true;
            if (KeepDirs.Any(d => rel.StartsWith(d + "/", StringComparison.OrdinalIgnoreCase))) return true;
            if (rel.IndexOf("/backup/", StringComparison.OrdinalIgnoreCase) >= 0) return true;   // macros\...\backup
            return false;
        }

        /// <summary>Removes the previous exe left by an update (called at start).</summary>
        public static void CleanUp(string appDir)
        {
            foreach (var f in Directory.GetFiles(appDir, "RogueDemonMacros.old*.exe"))
                try { File.Delete(f); } catch (Exception) { /* still in use: next time */ }
        }

        private static WebClient NewClient()
        {
            // .NET Framework defaults can be older than what GitHub accepts.
            ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
            var wc = new WebClient();
            wc.Headers[HttpRequestHeader.UserAgent] = "RDMacros-Updater";
            wc.Headers[HttpRequestHeader.CacheControl] = "no-cache";
            return wc;
        }
    }
}
