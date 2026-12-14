using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Web.Script.Serialization;

namespace RogueDemonMacros.Performance
{
    /// <summary>One flag of a configuration. <see cref="Raw"/> is the exact JSON value token.</summary>
    public sealed class FlagEntry
    {
        public string Name { get; set; }
        public string Raw { get; set; }
        /// <summary>Only matters for supported flags: off = kept in the list but not applied.</summary>
        public bool Enabled { get; set; }
        /// <summary>The value it had when imported, to show what was edited.</summary>
        public string ImportedRaw { get; set; }
        /// <summary>A flag the user added themselves (not part of the built-in RnmFastFlag preset).
        /// Custom flags are written to Roblox even when they are not on Roblox's allowlist.</summary>
        public bool Custom { get; set; }
    }

    /// <summary>A saved set of flags (for example "VeloStrap", or one you made).</summary>
    public sealed class FlagConfig
    {
        public string Name { get; set; }
        public string SourceFile { get; set; }
        public string SourceHash { get; set; }
        public string ImportedAt { get; set; }
        /// <summary>A set of flags the user added in the app (shown as its own card; can be deleted).</summary>
        public bool UserSet { get; set; }
        /// <summary>The set's switch: its flags are in Roblox while it is on.</summary>
        public bool On { get; set; }
        public List<FlagEntry> Flags { get; set; }

        public FlagConfig() { Flags = new List<FlagEntry>(); }

        /// <summary>Builds a configuration from a flat JSON flag file, without changing any value.</summary>
        public static FlagConfig FromFile(string name, string path)
        {
            string text;
            try { text = File.ReadAllText(path); }
            catch (Exception ex) { throw new IOException("Couldn't read " + path + ": " + ex.Message, ex); }
            if (text.Trim().Length == 0) throw new FormatException("The file " + Path.GetFileName(path) + " is empty (0 flags). Paste your flags into it and save it, then import again.");
            List<FlatJson.Entry> entries;
            try { entries = FlatJson.Parse(text); }
            catch (FormatException ex) { throw new FormatException(Path.GetFileName(path) + " is not a valid flag file. " + ex.Message, ex); }
            var c = new FlagConfig
            {
                Name = name,
                SourceFile = path,
                SourceHash = HashText(text),
                ImportedAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm"),
            };
            foreach (var e in entries)
                c.Flags.Add(new FlagEntry { Name = e.Key, Raw = e.Raw, ImportedRaw = e.Raw, Enabled = true });
            return c;
        }

        /// <summary>Flat JSON of every flag, as VeloStrap/Bloxstrap/Roblox use.</summary>
        public string ToFlatJson(bool onlyEnabled)
        {
            return FlatJson.Write(Flags.Where(f => !onlyEnabled || f.Enabled).Select(f => new FlatJson.Entry(f.Name, f.Raw)));
        }

        public static string HashText(string text)
        {
            using (var sha = SHA256.Create())
                return BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(text ?? ""))).Replace("-", "");
        }

        public static string HashFile(string path)
        {
            return File.Exists(path) ? HashText(File.ReadAllText(path)) : null;
        }
    }

    /// <summary>Saved configurations: performance\configs\*.json in the app folder.</summary>
    public sealed class ConfigStore
    {
        private readonly string dir;
        private readonly JavaScriptSerializer json = new JavaScriptSerializer { MaxJsonLength = 16 * 1024 * 1024 };

        public ConfigStore(string dataDir)
        {
            dir = Path.Combine(dataDir, "configs");
            Directory.CreateDirectory(dir);
        }

        public List<FlagConfig> LoadAll()
        {
            var list = new List<FlagConfig>();
            foreach (var f in Directory.GetFiles(dir, "*.json").OrderBy(f => f))
            {
                try { list.Add(json.Deserialize<FlagConfig>(File.ReadAllText(f))); }
                catch (Exception) { /* a broken file is skipped, never deleted */ }
            }
            return list;
        }

        public void Save(FlagConfig c)
        {
            string path = PathOf(c.Name);
            string tmp = path + ".tmp";
            File.WriteAllText(tmp, json.Serialize(c), new UTF8Encoding(false));
            if (File.Exists(path)) File.Replace(tmp, path, null); else File.Move(tmp, path);
        }

        public void Delete(string name) { string p = PathOf(name); if (File.Exists(p)) File.Delete(p); }

        public bool Exists(string name) { return File.Exists(PathOf(name)); }

        private string PathOf(string name)
        {
            var safe = new string(name.Select(ch => Path.GetInvalidFileNameChars().Contains(ch) ? '_' : ch).ToArray());
            return Path.Combine(dir, safe + ".json");
        }
    }
}
