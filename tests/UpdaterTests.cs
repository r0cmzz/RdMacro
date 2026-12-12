// Updater test:  Tests.exe --updater
// Everything happens in a temporary folder (a fake app folder and a fake GitHub zip). Your real app is not touched.
using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using RogueDemonMacros.Core;

namespace RdmTests
{
    internal static partial class Harness
    {
        private static void UpdaterTest()
        {
            Check(Updater.IsNewer("0.02", "0.01") && Updater.IsNewer("0.1", "0.02") && !Updater.IsNewer("0.01", "0.01") && !Updater.IsNewer("0.01", "0.02"),
                  "version order: 0.01 < 0.02 < 0.1, same = no update");
            Check(!Updater.IsNewer("abc", "0.01"), "a broken version.txt is never an update");

            string box = Path.Combine(Path.GetTempPath(), "rdm-updater-" + System.Diagnostics.Process.GetCurrentProcess().Id);
            if (Directory.Exists(box)) Directory.Delete(box, true);
            string app = Path.Combine(box, "app"), repo = Path.Combine(box, "zip-src", "RdMacro-main");

            // Your installed app: old exe, your settings, your FastFlag state, a backup, an old script.
            Write(app, "RogueDemonMacros.exe", "OLD EXE");
            Write(app, "RogueDemonMacros.ini", "my settings");
            Write(app, @"performance\applied.json", "my fastflag state");
            Write(app, @"macros\m1-v1\backup\Macro m1 (before polish).ahk.bak", "my backup");
            Write(app, @"macros\m1-v1\Macro m1.ahk", "old script");
            Write(app, "version.txt", "0.01");

            // What GitHub has: new exe, new script, a new file, and its own ini / performance (must NOT win).
            Write(repo, "RogueDemonMacros.exe", "NEW EXE");
            Write(repo, "version.txt", "0.99");
            Write(repo, @"macros\m1-v1\Macro m1.ahk", "new script");
            Write(repo, @"macros\block\Block.ahk", "new macro");
            Write(repo, "RogueDemonMacros.ini", "github default ini");
            Write(repo, @"performance\applied.json", "github junk");
            string zip = Path.Combine(box, "update.zip");
            ZipFile.CreateFromDirectory(Path.Combine(box, "zip-src"), zip);

            // The running exe: Windows lets it be renamed but not overwritten or deleted. Simulate that lock.
            string installed;
            using (new FileStream(Path.Combine(app, "RogueDemonMacros.exe"), FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete))
                installed = Updater.Install(zip, app);

            Check(installed == "0.99", "installed version read from the download: " + installed);
            Check(Read(app, "RogueDemonMacros.exe") == "NEW EXE", "the app (exe) is the new one, even though the old one was running");
            Check(File.Exists(Path.Combine(app, "RogueDemonMacros.old.exe")) && Read(app, "RogueDemonMacros.old.exe") == "OLD EXE", "the running exe was moved aside as RogueDemonMacros.old.exe");
            Check(Read(app, @"macros\m1-v1\Macro m1.ahk") == "new script" && Read(app, @"macros\block\Block.ahk") == "new macro", "scripts updated, new files added");
            Check(Read(app, "RogueDemonMacros.ini") == "my settings", "your settings (ini, combat buttons) kept");
            Check(Read(app, @"performance\applied.json") == "my fastflag state", "your FastFlag state kept");
            Check(Read(app, @"macros\m1-v1\backup\Macro m1 (before polish).ahk.bak") == "my backup", "your backups kept");
            Check(!Directory.GetFiles(app, "*.rdm-new", SearchOption.AllDirectories).Any(), "no half-written files left");

            Updater.CleanUp(app);
            Check(!File.Exists(Path.Combine(app, "RogueDemonMacros.old.exe")), "next start: the old exe is removed");

            // A download that isn't the app: refused, nothing changed.
            string bad = Path.Combine(box, "bad.zip");
            Directory.CreateDirectory(Path.Combine(box, "bad-src", "x"));
            Write(Path.Combine(box, "bad-src", "x"), "readme.txt", "not the app");
            ZipFile.CreateFromDirectory(Path.Combine(box, "bad-src"), bad);
            bool refused = false;
            try { Updater.Install(bad, app); } catch (InvalidDataException) { refused = true; }
            Check(refused && Read(app, "RogueDemonMacros.exe") == "NEW EXE", "a wrong download is refused and nothing is changed");

            try { Directory.Delete(box, true); } catch (Exception) { }
        }

        private static void Write(string dir, string rel, string text)
        {
            string p = Path.Combine(dir, rel);
            Directory.CreateDirectory(Path.GetDirectoryName(p));
            File.WriteAllText(p, text);
        }

        private static string Read(string dir, string rel) { return File.ReadAllText(Path.Combine(dir, rel)); }
    }
}
