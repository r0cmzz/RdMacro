using System;
using System.Collections.Generic;
using System.IO;
using System.Xml;

namespace RogueDemonMacros.Macros
{
    /// <summary>
    /// Reads Speed AutoClicker's own saved settings (%LOCALAPPDATA%\fabi.me\ac.config)
    /// so the card can show the real hotkey and mode. Read-only: the app never changes them.
    /// </summary>
    public static class SpeedClickerSettings
    {
        public static string ConfigPath
        {
            get
            {
                return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                                    @"fabi.me\ac.config");
            }
        }

        public static KeyHint[] ReadControls()
        {
            var s = Read();
            var hints = new List<KeyHint>();
            string hotkey = s.ContainsKey("Hotkey") ? s["Hotkey"] : null;
            string mode = s.ContainsKey("ActivationMode") ? s["ActivationMode"] : null;
            string button = s.ContainsKey("MouseButton") ? s["MouseButton"] : "Left";

            if (hotkey != null)
            {
                string verb = mode == "Hold" ? "Hold " : (mode == "Toggle" ? "Tap " : "");
                hints.Add(new KeyHint(verb + FriendlyKey(hotkey),
                    button + " clicks" + (mode == "Hold" ? " while held" : (mode == "Toggle" ? " on / off" : ""))));
            }
            else
            {
                hints.Add(new KeyHint("Its hotkey", "Start / stop clicking (set in its window)"));
            }
            if (s.ContainsKey("ClickRate"))
            {
                bool unlimited = s.ContainsKey("UnlimitedClickRate") && s["UnlimitedClickRate"] == "True";
                hints.Add(new KeyHint("Rate", unlimited ? "Unlimited" : s["ClickRate"] + " (its own setting)"));
            }
            hints.Add(new KeyHint("Its window", "Change hotkey, rate and mode"));
            return hints.ToArray();
        }

        /// <summary>Its hotkey as an AutoHotkey-style name, to compare with other macros.</summary>
        public static string HotkeyName()
        {
            var s = Read();
            return s.ContainsKey("Hotkey") ? s["Hotkey"] : null;
        }

        private static string FriendlyKey(string k)
        {
            switch (k)
            {
                case "XButton1": return "Mouse 4";
                case "XButton2": return "Mouse 5";
                case "MButton": return "Middle mouse";
                default: return k;
            }
        }

        private static Dictionary<string, string> Read()
        {
            var d = new Dictionary<string, string>();
            try
            {
                if (!File.Exists(ConfigPath)) return d;
                var doc = new XmlDocument();
                doc.Load(ConfigPath);
                foreach (XmlNode n in doc.SelectNodes("//setting"))
                {
                    string name = n.Attributes["name"] == null ? null : n.Attributes["name"].Value;
                    if (name == null) continue;
                    string val = n.InnerText.Trim();
                    if (name == "Hotkey")
                    {
                        // Stored as an XML-serialized string array: take the first entry.
                        try
                        {
                            var inner = new XmlDocument();
                            inner.LoadXml(val);
                            var first = inner.SelectSingleNode("//*[local-name()='string']");
                            val = first == null ? null : first.InnerText.Trim();
                        }
                        catch (Exception) { val = null; }
                        if (string.IsNullOrEmpty(val)) continue;
                    }
                    d[name] = val;
                }
            }
            catch (Exception) { /* unreadable: show generic hints */ }
            return d;
        }
    }
}
