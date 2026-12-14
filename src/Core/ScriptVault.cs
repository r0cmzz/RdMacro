using System;
using System.IO;
using System.Reflection;

namespace RogueDemonMacros.Core
{
    /// <summary>
    /// The AutoHotkey macro scripts live inside the app (as embedded resources), not as files in the
    /// macros folder. At start the vault writes them to a hidden, random run folder, and deletes that
    /// folder when the app closes. So the macros folder has no script files to open, read or double-click;
    /// the app runs its own private copy, which also carries the launch guard.
    ///
    /// The exe built by build.ps1 carries the scripts; a build without them (the test harness) has no
    /// resources, so callers fall back to the files on disk. Resource name: "RogueDemonMacros.vault.&lt;id&gt;.ahk".
    /// </summary>
    public sealed class ScriptVault : IDisposable
    {
        private readonly Assembly asm;
        private readonly string dir;
        private readonly object gate = new object();

        public ScriptVault(Assembly source)
        {
            asm = source;
            string root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "RD Macros", "run");
            CleanStale(root);
            dir = Path.Combine(root, Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            try { new DirectoryInfo(dir).Attributes |= FileAttributes.Hidden; } catch (Exception) { }
        }

        /// <summary>Is this script embedded in the app?</summary>
        public bool Has(string resourceName)
        {
            if (resourceName == null) return false;
            using (var s = asm.GetManifestResourceStream(resourceName)) return s != null;
        }

        /// <summary>Writes the embedded script to the hidden run folder (once) and returns its path.</summary>
        public string Extract(string resourceName, string fileName)
        {
            string path = Path.Combine(dir, fileName);
            lock (gate)
            {
                if (File.Exists(path)) return path;
                using (var s = asm.GetManifestResourceStream(resourceName))
                {
                    if (s == null) throw new FileNotFoundException("The app is missing an embedded macro (" + resourceName + ").");
                    string tmp = path + ".tmp";
                    using (var f = File.Create(tmp)) s.CopyTo(f);
                    if (File.Exists(path)) File.Delete(path);
                    File.Move(tmp, path);
                }
            }
            return path;
        }

        private static void CleanStale(string root)
        {
            try
            {
                if (!Directory.Exists(root)) return;
                foreach (var d in Directory.GetDirectories(root))
                    try { Directory.Delete(d, true); } catch (Exception) { /* another copy may be using it */ }
            }
            catch (Exception) { }
        }

        public void Dispose()
        {
            try { if (Directory.Exists(dir)) Directory.Delete(dir, true); } catch (Exception) { }
        }
    }
}
