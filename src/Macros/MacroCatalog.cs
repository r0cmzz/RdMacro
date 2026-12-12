using System;
using System.Collections.Generic;
using RogueDemonMacros.Config;

namespace RogueDemonMacros.Macros
{
    /// <summary>
    /// The four macro versions and how each one runs. The macro files themselves live in
    /// macros\&lt;folder&gt;\ and are your original files (see README for the two marked lines
    /// that let the app switch them on at start).
    /// </summary>
    public static class MacroCatalog
    {
        private const int VK_G = 0x47, VK_W = 0x57, VK_Q = 0x51, VK_SPACE = 0x20;

        public static List<MacroCategory> Create(AppConfig cfg)
        {
            // ---------------- M1 ----------------
            var m1v1 = new MacroDefinition
            {
                Id = "m1-v1", CategoryId = "combat", ExclusiveGroup = "m1", Version = 1,
                OutsideConflicts = new[] { "Macro m1.ahk", "SpeedAutoClicker.exe" },
                Name = "Original Macro V1",
                Description = "Your AutoHotkey v1 clicker. Pressing the left mouse button in Roblox fires " +
                              "120 clicks per second. A long press stops it until you lift your finger.",
                Kind = MacroKind.AutoHotkeyV2, Folder = "m1-v1", FileName = "Macro m1.ahk",
                Runtime = cfg.AhkV2,   // Arguments and Controls: ApplyCombatControls (below)
            };

            var m1v2 = new MacroDefinition
            {
                Id = "m1-v2", CategoryId = "combat", ExclusiveGroup = "m1", Version = 2,
                OutsideConflicts = new[] { "Macro m1.ahk", "SpeedAutoClicker.exe" },
                Name = "AutoClicker",
                Tag = "AUTOCLICKER", NavLabel = "CLICKER", ShowNumber = false, StartHidden = true,
                Description = "Speed AutoClicker 1.6.2 with your saved settings, running in the background " +
                              "(its window stays hidden). The window button opens its settings.",
                Kind = MacroKind.NativeExe, Folder = "m1-v2", FileName = "SpeedAutoClicker.exe",
                HasWindow = true,
                Runtime = new RuntimeInfo { Label = "Windows app", Version = "1.6.2" },
            };

            // ---------------- Breathing ----------------
            var b1 = new MacroDefinition
            {
                Id = "breathing-v1", CategoryId = "breathing", Version = 1,
                Name = "V1 [Manual]",
                Description = "Your AutoHotkey v2 breath macro. Pressing G in Roblox sends a fast " +
                              "17-tap burst, then holds G until you let go.",
                Kind = MacroKind.AutoHotkeyV2, Folder = "breathing-v1", FileName = "brthnX2.ahk",
                Controls = new[]
                {
                    new KeyHint("G", "Tap burst, then hold"),
                    new KeyHint("F4", "Pause / resume"),
                    new KeyHint("F6", "Quit (switch turns off)"),
                    new KeyHint("/  ·  Enter / Esc", "Chat opens / closes: pause / resume"),
                },
                GlobalHotkeys = new[] { "^g", "^+g" },
                ReleaseKeysOnStop = new[] { VK_G },
                Runtime = cfg.AhkV2,
            };

            var b2 = new MacroDefinition
            {
                Id = "breathing-v2", CategoryId = "breathing", Version = 2,
                Name = "V2 [Automatic]",
                Description = "Breathes by itself whenever it doesn't slow you down: standing, hitting and jumping. " +
                              "Never while you run, never past ~97%, and your keys are never blocked or delayed.",
                Kind = MacroKind.AutoHotkeyV2, Folder = "breathing-v2", FileName = "auto-breathing.ahk", Arguments = "/on",
                Controls = new[]
                {
                    new KeyHint("Standing", "Breathes up to ~97%"),
                    new KeyHint("M1", "Breathes while you fight"),
                    new KeyHint("Space", "Low bar: fills on the jump"),
                    new KeyHint("Holding W", "Sprints again after"),
                    new KeyHint("F4", "Pause / resume (starts on)"),
                    new KeyHint("F6", "Quit (switch turns off)"),
                    new KeyHint("F7", "Show the bar reading"),
                },
                GlobalHotkeys = new[] { "F7" },
                ReleaseKeysOnStop = new[] { VK_G, VK_W, VK_Q, VK_SPACE },
                Runtime = cfg.AhkV2,
            };

            // ---------------- M2 ----------------
            var m2 = new MacroDefinition
            {
                Id = "m2-clicker", CategoryId = "combat", ExclusiveGroup = "m2", Version = 3,
                OutsideConflicts = new[] { "M2 AutoClicker.ahk" },
                Name = "M2 AutoClicker",
                Tag = "AUTOCLICKER", NavLabel = "CLICKER", ShowNumber = false,
                Description = "Hold the lower side mouse button (Mouse 4) in Roblox for fast right clicks.",
                Kind = MacroKind.AutoHotkeyV2, Folder = "m2", FileName = "M2 AutoClicker.ahk",
                Runtime = cfg.AhkV2,
            };

            foreach (var d in new[] { m1v1, m1v2, m2 }) ApplyCombatControls(d, cfg.Combat);

            return new List<MacroCategory>
            {
                new MacroCategory
                {
                    Id = "combat", Title = "Combat", Glyph = "combat",
                    Subtitle = "Mouse macros. One M1 macro at a time; the M2 AutoClicker can run alongside it.",
                    Versions = new[] { m1v1, m1v2, m2 },
                },
                new MacroCategory
                {
                    Id = "breathing", Title = "Breathing", Glyph = "breathing",
                    Subtitle = "Breath (G key) macros. Both press G, so one version runs at a time.",
                    Versions = new[] { b1, b2 },
                    OutsideConflicts = new[] { "brthnX2.ahk", "auto-breathing.ahk", "BreathingHelper.ahk", "BreathingHelper.exe" },
                },
            };
        }

        /// <summary>
        /// Puts a combat macro's chosen buttons (Combat Controls) into what it runs with and what its card shows.
        /// AutoHotkey macros get them as arguments; the AutoClicker reads its own settings file.
        /// Call again after a binding changes; a running macro must be restarted to pick it up.
        /// </summary>
        public static void ApplyCombatControls(MacroDefinition def, CombatControls cc)
        {
            Func<string, string> name = key => InputBinding.DisplayName(cc.Get(def.Id, key));
            switch (def.Id)
            {
                case "m1-v1":
                    def.Arguments = "/on" + cc.ScriptArguments(def.Id);
                    def.Controls = new[]
                    {
                        new KeyHint("Tap " + name("Trigger"), cc.Get(def.Id, "Output") == "LButton"
                            ? "Burst of 10 fast clicks" : "Burst of 10 × " + name("Output")),
                        new KeyHint("Long press", "Untouched (skills charge)"),
                        new KeyHint("F4", "Pause / resume"),
                        new KeyHint("F6", "Quit"),
                    };
                    break;
                case "m1-v2":
                    def.Controls = SpeedClickerSettings.ReadControls();
                    string clickerKey = SpeedClickerSettings.HotkeyName();
                    def.GlobalHotkeys = clickerKey == null ? new string[0] : new[] { clickerKey };
                    break;
                case "m2-clicker":
                    def.Arguments = "/on" + cc.ScriptArguments(def.Id);
                    def.Controls = new[]
                    {
                        new KeyHint("Hold " + name("Trigger"), name("Output") + " × 120/s"),
                        new KeyHint("F4", "Pause / resume"),
                        new KeyHint("F6", "Quit"),
                    };
                    break;
            }
        }
    }
}
