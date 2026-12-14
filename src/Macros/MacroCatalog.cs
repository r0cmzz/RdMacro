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
                Name = "M1 V1 [Updated]",
                Info = "Makes your M1 hit faster: every quick tap fires a burst of clicks.",
                Description = "Your AutoHotkey v1 clicker. Pressing the left mouse button in Roblox fires " +
                              "120 clicks per second. A long press stops it until you lift your finger.",
                Kind = MacroKind.AutoHotkeyV2, Folder = "m1-v1", FileName = "Macro m1.ahk",
                Runtime = cfg.AhkV2,   // Arguments and Controls: ApplyCombatControls (below)
            };

            var m1v2 = new MacroDefinition
            {
                Id = "m1-v2", CategoryId = "combat", ExclusiveGroup = "m1", Version = 2,
                OutsideConflicts = new[] { "Macro m1.ahk", "AutoClicker.ahk", "SpeedAutoClicker.exe" },
                Name = "AutoClicker",
                Tag = "AUTOCLICKER", NavLabel = "CLICKER",
                Description = "Hold the side button in Roblox for very fast clicks, to escape combos.",
                Kind = MacroKind.AutoHotkeyV2, Folder = "m1-v2", FileName = "AutoClicker.ahk",
                Runtime = cfg.AhkV2,
            };

            // ---------------- Breathing ----------------
            var b1 = new MacroDefinition
            {
                Id = "breathing-v1", CategoryId = "breathing", Version = 1,
                Name = "V1 [Manual]",
                Info = "Fills the breathing bar with a single G press.",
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
                Info = "Breathes for you automatically, without slowing you down.",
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
                Name = "M2",
                Tag = "AUTOCLICKER", NavLabel = "M2",
                Description = "Hold the lower side mouse button (Mouse 4) in Roblox for fast right clicks.",
                Kind = MacroKind.AutoHotkeyV2, Folder = "m2", FileName = "M2 AutoClicker.ahk",
                Runtime = cfg.AhkV2,
            };

            // ---------------- F (block) ----------------
            var fBoost = new MacroDefinition
            {
                Id = "f-booster", CategoryId = "combat", ExclusiveGroup = "block", Version = 4,
                OutsideConflicts = new[] { "Block.ahk", "Block Macro.ahk", "F Booster.ahk" },
                Name = "Block",
                Tag = "BLOCK", NavLabel = "BLOCK",
                Description = "Like Original Macro V1, for the block key: a quick F tap sends a burst of fast F presses; " +
                              "holding F blocks normally. Roblox only, never while chatting.",
                Kind = MacroKind.AutoHotkeyV2, Folder = "block", FileName = "Block.ahk",
                ReleaseKeysOnStop = new[] { 0x46 /* F */ },
                Runtime = cfg.AhkV2,
            };

            foreach (var d in new[] { m1v1, m1v2, m2, fBoost }) ApplyCombatControls(d, cfg.Combat);

            // Every macro is an AutoHotkey script embedded in the app (run from the vault).
            foreach (var d in new[] { m1v1, m1v2, m2, b1, b2, fBoost })
                d.Embedded = "RogueDemonMacros.vault." + d.Id + ".ahk";

            return new List<MacroCategory>
            {
                new MacroCategory
                {
                    Id = "combat", Title = "Combat", Glyph = "combat",
                    Subtitle = "Combat macros. One M1 macro at a time; M2 and Block can run alongside it.",
                    Versions = new[] { m1v1, m1v2, m2, fBoost },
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
                            ? "10-click burst" : "10 × " + name("Output")),
                        new KeyHint("Long press", "Skills charge"),
                        new KeyHint("F4", "Pause"),
                        new KeyHint("F6", "Quit"),
                    };
                    break;
                case "m1-v2":
                    def.Info = "Use it to escape combos: hold " + Plain(cc.Get(def.Id, "Trigger")) + " for rapid clicks.";
                    def.Arguments = "/on" + cc.ScriptArguments(def.Id);
                    def.Controls = new[]
                    {
                        new KeyHint("Hold " + name("Trigger"), InputBinding.KindOf(cc.Get(def.Id, "Output")) == InputKinds.MainButtons
                            ? name("Output").Substring(0, 1) + name("Output").Substring(1).ToLowerInvariant() + "s"
                            : name("Output") + " spam"),
                        new KeyHint("F4", "Pause"),
                        new KeyHint("F6", "Quit"),
                    };
                    break;
                case "f-booster":
                    def.Info = "Makes your block faster: every quick " + InputBinding.DisplayName(cc.Get(def.Id, "Trigger")) +
                               " tap sends a burst of blocks.";
                    def.Arguments = "/on" + cc.ScriptArguments(def.Id);
                    def.Controls = new[]
                    {
                        new KeyHint("Tap " + name("Trigger"), "10 × " + name("Output")),
                        new KeyHint("Hold " + name("Trigger"), "Block held"),
                        new KeyHint("F4", "Pause"),
                        new KeyHint("F6", "Quit"),
                    };
                    break;
                case "m2-clicker":
                    string m2Out = cc.Get(def.Id, "Output");
                    def.Info = "Makes your M2 smoother: hold " + Plain(cc.Get(def.Id, "Trigger")) + " for fast " +
                               (InputBinding.KindOf(m2Out) == InputKinds.MainButtons
                                   ? InputBinding.DisplayName(m2Out).ToLowerInvariant() + "s."
                                   : InputBinding.DisplayName(m2Out) + " presses.");
                    def.Arguments = "/on" + cc.ScriptArguments(def.Id);
                    def.Controls = new[]
                    {
                        new KeyHint("Hold " + name("Trigger"), InputBinding.KindOf(cc.Get(def.Id, "Output")) == InputKinds.MainButtons
                            ? name("Output").Substring(0, 1) + name("Output").Substring(1).ToLowerInvariant() + "s"   // "Right clicks"
                            : name("Output") + " spam"),
                        new KeyHint("F4", "Pause"),
                        new KeyHint("F6", "Quit"),
                    };
                    break;
            }
        }

        /// <summary>A button name for the info line, saying where the side buttons are.</summary>
        private static string Plain(string token)
        {
            switch (token)
            {
                case "XButton1": return "Mouse 4 (the back side button)";
                case "XButton2": return "Mouse 5 (the front side button)";
                default: return InputBinding.DisplayName(token);
            }
        }
    }
}
