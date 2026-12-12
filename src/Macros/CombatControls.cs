using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Forms;
using System.Xml;
using RogueDemonMacros.Core;

namespace RogueDemonMacros.Macros
{
    /// <summary>Which kinds of input a binding slot accepts.</summary>
    [Flags]
    public enum InputKinds
    {
        MainButtons = 1,   // left, right, middle click
        SideButtons = 2,   // Mouse 4 / Mouse 5
        Wheel = 4,         // scroll up / down (one notch, no "held" state)
        Keyboard = 8,
        AllButtons = MainButtons | SideButtons | Keyboard,
        Everything = AllButtons | Wheel,
    }

    /// <summary>
    /// One input, written the way AutoHotkey names it: LButton, RButton, MButton, XButton1, XButton2,
    /// WheelUp, WheelDown, or vkXX (a keyboard key by its virtual-key code, so it works on any layout).
    /// </summary>
    public static class InputBinding
    {
        public const int VK_F4 = 0x73, VK_F6 = 0x75, VK_ESCAPE = 0x1B;

        private static readonly string[] Mouse = { "LButton", "RButton", "MButton", "XButton1", "XButton2", "WheelUp", "WheelDown" };

        /// <summary>The canonical spelling of a token, or null if it isn't one.</summary>
        public static string Normalize(string token)
        {
            if (string.IsNullOrWhiteSpace(token)) return null;
            token = token.Trim();
            foreach (var m in Mouse) if (string.Equals(m, token, StringComparison.OrdinalIgnoreCase)) return m;
            int vk = KeyCode(token);
            return vk > 0 ? "vk" + vk.ToString("X2") : null;
        }

        /// <summary>Virtual-key code of a keyboard token (vkXX), or 0.</summary>
        public static int KeyCode(string token)
        {
            if (token == null || token.Length != 4 || !token.StartsWith("vk", StringComparison.OrdinalIgnoreCase)) return 0;
            int vk;
            if (!int.TryParse(token.Substring(2), System.Globalization.NumberStyles.HexNumber, null, out vk)) return 0;
            // 1-6 are mouse buttons, 0xFF is "no key": not keyboard keys.
            return vk >= 0x08 && vk <= 0xFE ? vk : 0;
        }

        public static InputKinds KindOf(string token)
        {
            switch (Normalize(token))
            {
                case null: return 0;
                case "LButton": case "RButton": case "MButton": return InputKinds.MainButtons;
                case "XButton1": case "XButton2": return InputKinds.SideButtons;
                case "WheelUp": case "WheelDown": return InputKinds.Wheel;
                default: return InputKinds.Keyboard;
            }
        }

        /// <summary>Null when the token can be used in a slot that accepts these kinds, else why not.</summary>
        public static string Problem(string token, InputKinds allowed)
        {
            string t = Normalize(token);
            if (t == null) return "That isn't a mouse button or key the macros can use.";
            int vk = KeyCode(t);
            if (vk == VK_F4 || vk == VK_F6) return "F4 and F6 are the pause / quit keys of every macro, so they can't be bound.";
            if (vk == VK_ESCAPE) return "Esc is kept for cancelling.";
            var kind = KindOf(t);
            if ((allowed & kind) != 0) return null;
            if (kind == InputKinds.Wheel) return "Scrolling has no \"held\" state, so it can't be used here. Pick a button or key.";
            if (kind == InputKinds.Keyboard) return "This one can only use mouse buttons.";
            if (kind == InputKinds.SideButtons) return "This one can only use left, right or middle click.";
            return "That input can't be used here.";
        }

        /// <summary>Short name for the UI: "Left Click", "Mouse 4", "Scroll Up", "E", "Space".</summary>
        public static string DisplayName(string token)
        {
            switch (Normalize(token))
            {
                case null: return "None";
                case "LButton": return "Left Click";
                case "RButton": return "Right Click";
                case "MButton": return "Middle Click";
                case "XButton1": return "Mouse 4";
                case "XButton2": return "Mouse 5";
                case "WheelUp": return "Scroll Up";
                case "WheelDown": return "Scroll Down";
            }
            return KeyName(KeyCode(Normalize(token)));
        }

        private static string KeyName(int vk)
        {
            switch (vk)
            {
                case 0xA0: return "Left Shift";
                case 0xA1: return "Right Shift";
                case 0xA2: return "Left Ctrl";
                case 0xA3: return "Right Ctrl";
                case 0xA4: return "Left Alt";
                case 0xA5: return "Right Alt";
                case 0x5B: return "Left Win";
                case 0x5C: return "Right Win";
                case 0x20: return "Space";
                case 0x0D: return "Enter";
                case 0x09: return "Tab";
                case 0x08: return "Backspace";
                case 0x14: return "Caps Lock";
            }
            if (vk >= 0x30 && vk <= 0x39) return ((char)vk).ToString();
            if (vk >= 0x41 && vk <= 0x5A) return ((char)vk).ToString();
            if (vk >= 0x70 && vk <= 0x87) return "F" + (vk - 0x6F);
            if (vk >= 0x60 && vk <= 0x69) return "Num " + (vk - 0x60);
            // Ask Windows for the name on this keyboard layout (keys like ; ' [ differ per layout).
            uint sc = Native.MapVirtualKey((uint)vk, 0 /* MAPVK_VK_TO_VSC */);
            bool ext = IsExtended(vk);
            if (sc != 0)
            {
                var sb = new StringBuilder(64);
                int lparam = (int)(sc << 16) | (ext ? 1 << 24 : 0);
                if (Native.GetKeyNameText(lparam, sb, sb.Capacity) > 0)
                {
                    string n = sb.ToString();
                    return n.Length == 1 ? n.ToUpperInvariant() : char.ToUpperInvariant(n[0]) + n.Substring(1).ToLowerInvariant();
                }
            }
            string e = ((Keys)vk).ToString();
            return e == vk.ToString() ? "Key " + vk.ToString("X2") : e;
        }

        private static bool IsExtended(int vk)
        {
            switch (vk)
            {
                case 0x21: case 0x22: case 0x23: case 0x24: case 0x25: case 0x26: case 0x27: case 0x28:
                case 0x2D: case 0x2E: case 0x6F: case 0x90: case 0x5B: case 0x5C: case 0x5D: case 0xA3: case 0xA5:
                    return true;
            }
            return false;
        }

        // ---- Speed AutoClicker spells inputs as Windows Forms key names ----

        /// <summary>Token → the name Speed AutoClicker stores ("XButton2", "F8", "LShiftKey").</summary>
        public static string ToKeysName(string token)
        {
            string t = Normalize(token);
            if (t == null || KindOf(t) == InputKinds.Wheel) return null;
            if (KindOf(t) != InputKinds.Keyboard) return t;   // LButton, RButton, MButton, XButton1, XButton2: same names
            string n = ((Keys)KeyCode(t)).ToString();
            int dummy;
            return int.TryParse(n, out dummy) ? null : n;     // no name for this code
        }

        /// <summary>A Speed AutoClicker key name → token, or null.</summary>
        public static string FromKeysName(string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return null;
            Keys k;
            try { k = (Keys)Enum.Parse(typeof(Keys), name.Trim(), true); }
            catch (Exception) { return null; }
            int vk = (int)(k & Keys.KeyCode);
            switch (vk)
            {
                case 1: return "LButton";
                case 2: return "RButton";
                case 4: return "MButton";
                case 5: return "XButton1";
                case 6: return "XButton2";
                case 0x10: return "vkA0";   // plain Shift/Ctrl/Alt: count as the left one
                case 0x11: return "vkA2";
                case 0x12: return "vkA4";
            }
            return Normalize("vk" + vk.ToString("X2"));
        }
    }

    /// <summary>One configurable input of one combat macro.</summary>
    public sealed class BindingSlot
    {
        public string MacroId;     // "m2-clicker"
        public string Key;         // "Trigger" / "Output"
        public string Label;       // "Hold button"
        public string Help;        // one line under the label
        public string Default;     // token
        public InputKinds Allowed;
        public string IniKey { get { return MacroId + "." + Key; } }
    }

    /// <summary>
    /// The buttons each combat macro uses, chosen in the Combat Controls window.
    /// The AutoHotkey macros keep theirs in RogueDemonMacros.ini ([CombatControls]) and get them as
    /// /trigger= /output= arguments when they start. Speed AutoClicker keeps its own settings file, so its
    /// two inputs are read from and written to that file (only while it isn't running: it saves on close).
    /// Missing or invalid values always fall back to the original buttons.
    /// </summary>
    public sealed class CombatControls
    {
        public const string Section = "CombatControls";
        public const string ClickerId = "m1-v2";

        public static readonly BindingSlot[] Slots =
        {
            new BindingSlot { MacroId = "m1-v1", Key = "Trigger", Label = "Tap button", Default = "LButton", Allowed = InputKinds.AllButtons,
                              Help = "Quick tap = burst. Long press is left alone." },
            new BindingSlot { MacroId = "m1-v1", Key = "Output", Label = "Burst sends", Default = "LButton", Allowed = InputKinds.Everything,
                              Help = "What the 10-tap burst presses." },
            new BindingSlot { MacroId = ClickerId, Key = "Trigger", Label = "Hold button", Default = "XButton2", Allowed = InputKinds.AllButtons,
                              Help = "Hold it to click. Saved in the AutoClicker's own settings." },
            new BindingSlot { MacroId = ClickerId, Key = "Output", Label = "Clicks with", Default = "LButton", Allowed = InputKinds.MainButtons,
                              Help = "The AutoClicker can only click left, right or middle." },
            new BindingSlot { MacroId = "m2-clicker", Key = "Trigger", Label = "Hold button", Default = "XButton1", Allowed = InputKinds.AllButtons,
                              Help = "Hold it in Roblox for the fast clicks." },
            new BindingSlot { MacroId = "m2-clicker", Key = "Output", Label = "Sends", Default = "RButton", Allowed = InputKinds.Everything,
                              Help = "What it presses 120 times a second." },
            new BindingSlot { MacroId = "f-booster", Key = "Trigger", Label = "Tap key", Default = "vk46", Allowed = InputKinds.AllButtons,
                              Help = "Quick tap = burst. Long press (block held) is left alone." },
            new BindingSlot { MacroId = "f-booster", Key = "Output", Label = "Burst sends", Default = "vk46", Allowed = InputKinds.Everything,
                              Help = "What the 10-press burst presses." },
        };

        private readonly string iniPath;
        private readonly string clickerConfig;
        private readonly Dictionary<string, string> values = new Dictionary<string, string>();

        /// <summary>Saved values that couldn't be used (and were replaced by the default), for a notice.</summary>
        public readonly List<string> Problems = new List<string>();

        public CombatControls(string iniPath, string clickerConfigPath)
        {
            this.iniPath = iniPath;
            clickerConfig = clickerConfigPath;
            Reload();
        }

        public static IEnumerable<BindingSlot> SlotsOf(string macroId) { return Slots.Where(s => s.MacroId == macroId); }
        public static BindingSlot Slot(string macroId, string key) { return Slots.First(s => s.MacroId == macroId && s.Key == key); }

        public string Get(string macroId, string key) { return values[macroId + "." + key]; }

        public bool IsDefault(string macroId)
        {
            return SlotsOf(macroId).All(s => Get(s.MacroId, s.Key) == s.Default);
        }

        /// <summary>Re-reads everything (ini + AutoClicker settings).</summary>
        public void Reload()
        {
            values.Clear();
            Problems.Clear();
            foreach (var s in Slots)
            {
                string raw = s.MacroId == ClickerId ? ReadClicker(s) : ReadIni(s.IniKey);
                if (string.IsNullOrEmpty(raw)) { values[s.IniKey] = s.Default; continue; }   // missing: default
                string t = InputBinding.Normalize(raw);
                if (t == null || InputBinding.Problem(t, s.Allowed) != null)
                {
                    Problems.Add(s.MacroId + " " + s.Label + " (\"" + raw + "\")");
                    t = s.Default;
                }
                values[s.IniKey] = t;
            }
        }

        /// <summary>
        /// Saves one binding. Returns null when saved, otherwise why not (nothing changed then).
        /// For the AutoClicker the caller must make sure it isn't running (it would overwrite the file on close).
        /// </summary>
        public string Set(string macroId, string key, string token)
        {
            var s = Slot(macroId, key);
            string t = InputBinding.Normalize(token);
            string why = InputBinding.Problem(t, s.Allowed);
            if (why != null) return why;
            string err = macroId == ClickerId ? WriteClicker(s, t) : WriteIni(s.IniKey, t);
            if (err != null) return err;
            values[s.IniKey] = t;
            return null;
        }

        /// <summary>Puts one macro's inputs back to the original buttons.</summary>
        public string Reset(string macroId)
        {
            foreach (var s in SlotsOf(macroId))
            {
                string err = Set(s.MacroId, s.Key, s.Default);
                if (err != null) return err;
            }
            return null;
        }

        /// <summary>Command-line arguments for an AutoHotkey combat macro: " /trigger=X /output=Y".</summary>
        public string ScriptArguments(string macroId)
        {
            var sb = new StringBuilder();
            foreach (var s in SlotsOf(macroId)) sb.Append(" /").Append(s.Key.ToLowerInvariant()).Append('=').Append(Get(s.MacroId, s.Key));
            return sb.ToString();
        }

        // ---------------- ini ----------------

        private string ReadIni(string key)
        {
            var sb = new StringBuilder(256);
            Native.GetPrivateProfileString(Section, key, "", sb, sb.Capacity, iniPath);
            return sb.ToString().Trim();
        }

        private string WriteIni(string key, string value)
        {
            try
            {
                if (!Native.WritePrivateProfileString(Section, key, value, iniPath))
                    return "Couldn't save to " + Path.GetFileName(iniPath) + " (is the folder read-only?).";
                return ReadIni(key) == value ? null : "Couldn't save to " + Path.GetFileName(iniPath) + ".";
            }
            catch (Exception ex) { return "Couldn't save: " + ex.Message; }
        }

        // ---------------- Speed AutoClicker's ac.config ----------------

        public bool ClickerConfigExists { get { return clickerConfig != null && File.Exists(clickerConfig); } }

        private XmlNode ClickerSetting(XmlDocument doc, string name)
        {
            return doc.SelectSingleNode("//setting[@name='" + name + "']");
        }

        private string ReadClicker(BindingSlot s)
        {
            try
            {
                if (!ClickerConfigExists) return null;
                var doc = new XmlDocument();
                doc.Load(clickerConfig);
                if (s.Key == "Trigger")
                {
                    var n = ClickerSetting(doc, "Hotkey");
                    if (n == null) return null;
                    var inner = new XmlDocument();
                    inner.LoadXml(n.InnerText.Trim());
                    var keys = inner.SelectNodes("//*[local-name()='string']").Cast<XmlNode>().Select(x => x.InnerText.Trim()).Where(x => x.Length > 0).ToList();
                    if (keys.Count == 0) return null;
                    if (keys.Count > 1) return string.Join("+", keys.ToArray());   // a key combo: not something this window edits
                    return InputBinding.FromKeysName(keys[0]) ?? keys[0];
                }
                else
                {
                    var n = ClickerSetting(doc, "MouseButton");
                    if (n == null) return null;
                    switch (n.InnerText.Trim())
                    {
                        case "Left": return "LButton";
                        case "Right": return "RButton";
                        case "Middle": return "MButton";
                        default: return n.InnerText.Trim();
                    }
                }
            }
            catch (Exception) { return null; }   // unreadable: defaults
        }

        private string WriteClicker(BindingSlot s, string token)
        {
            if (!ClickerConfigExists)
                return "The AutoClicker hasn't saved its settings yet. Turn it on once, then try again.";
            try
            {
                var doc = new XmlDocument { PreserveWhitespace = true };
                doc.Load(clickerConfig);
                string settingName = s.Key == "Trigger" ? "Hotkey" : "MouseButton";
                var node = ClickerSetting(doc, settingName);
                if (node == null)
                {
                    var parent = doc.SelectSingleNode("//AutoClicker.Properties.Settings");
                    if (parent == null) return "The AutoClicker's settings file has an unexpected layout, so it was left alone.";
                    var el = doc.CreateElement("setting");
                    el.SetAttribute("name", settingName);
                    el.SetAttribute("serializeAs", s.Key == "Trigger" ? "Xml" : "String");
                    parent.AppendChild(el);
                    node = el;
                }
                if (s.Key == "Trigger")
                {
                    string name = InputBinding.ToKeysName(token);
                    if (name == null) return "The AutoClicker can't use that key.";
                    node.InnerText = "<?xml version=\"1.0\" encoding=\"utf-16\"?>\r\n" +
                        "<ArrayOfString xmlns:xsi=\"http://www.w3.org/2001/XMLSchema-instance\" xmlns:xsd=\"http://www.w3.org/2001/XMLSchema\">\r\n" +
                        "  <string>" + System.Security.SecurityElement.Escape(name) + "</string>\r\n" +
                        "</ArrayOfString>";
                }
                else
                {
                    switch (token)
                    {
                        case "LButton": node.InnerText = "Left"; break;
                        case "RButton": node.InnerText = "Right"; break;
                        case "MButton": node.InnerText = "Middle"; break;
                        default: return "The AutoClicker can only click left, right or middle.";
                    }
                }
                // Write to a temp file first, then swap, so a failure never leaves a half-written file.
                string tmp = clickerConfig + ".rdm-tmp";
                using (var w = new XmlTextWriter(tmp, new UTF8Encoding(true))) doc.Save(w);
                File.Copy(tmp, clickerConfig, true);
                File.Delete(tmp);
                return ReadClicker(s) == token ? null : "The AutoClicker's settings didn't take the new value.";
            }
            catch (Exception ex) { return "Couldn't change the AutoClicker's settings: " + ex.Message; }
        }
    }
}
