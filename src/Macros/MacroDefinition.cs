using System;
using RogueDemonMacros.Config;

namespace RogueDemonMacros.Macros
{
    public enum MacroKind { AutoHotkeyV1, AutoHotkeyV2, NativeExe }

    /// <summary>One line of the "Controls" list on a card: [keys] what it does.</summary>
    public sealed class KeyHint
    {
        public string Keys;
        public string Action;
        public KeyHint(string keys, string action) { Keys = keys; Action = action; }
    }

    /// <summary>Everything the app needs to know about one macro version.</summary>
    public sealed class MacroDefinition
    {
        public string Id;              // "m1-v1"
        public string CategoryId;      // "combat"
        /// <summary>Versions with the same group never run together (default: the category).</summary>
        public string ExclusiveGroup;
        public string Group { get { return ExclusiveGroup ?? CategoryId; } }
        /// <summary>Copies of macros started outside the app that clash with this one (default: the category list).</summary>
        public string[] OutsideConflicts;
        public int Version;            // 1 / 2
        public string Name;            // "Original M1 Macro"
        public string Description;
        /// <summary>One short line under the name on the card: what the macro is for.</summary>
        public string Info;
        public MacroKind Kind;
        public string Folder;          // sub folder of macros\
        public string FileName;        // script or exe inside Folder
        /// <summary>Resource name when the script is embedded in the app (run from the vault, not a loose file).</summary>
        public string Embedded;
        public string Arguments = "";  // passed to the script / exe
        public KeyHint[] Controls = new KeyHint[0];

        /// <summary>Keys this macro grabs everywhere (not only in Roblox), to warn about clashes.</summary>
        public string[] GlobalHotkeys = new string[0];

        /// <summary>Virtual keys to let go of after the macro stops, if Windows still sees them held.</summary>
        public int[] ReleaseKeysOnStop = new int[0];

        /// <summary>Has its own window the user may want to bring up (Speed AutoClicker).</summary>
        public bool HasWindow;

        /// <summary>Filled in at start-up: the program that runs it.</summary>
        public RuntimeInfo Runtime;

        public string FullPath(AppConfig cfg)
        {
            return System.IO.Path.Combine(System.IO.Path.Combine(cfg.MacrosDir, Folder), FileName);
        }

        /// <summary>Pill at the top of the card. Default "VERSION n".</summary>
        public string Tag;
        /// <summary>Short word in the sidebar pill ("V1 ON"). Default "Vn".</summary>
        public string NavLabel;
        /// <summary>Show the big faint version number on the card.</summary>
        public bool ShowNumber = true;
        /// <summary>Keep its window hidden; it runs in the background (Speed AutoClicker).</summary>
        public bool StartHidden;

        public string TagText { get { return Tag ?? "VERSION " + Version; } }
        public string NavText { get { return NavLabel ?? "V" + Version; } }
    }

    public sealed class MacroCategory
    {
        public string Id;
        public string Title;          // "M1"
        public string Subtitle;
        public string Glyph;          // icon name for the UI
        public MacroDefinition[] Versions;

        /// <summary>
        /// Other copies of macros that drive the same input. If one runs outside
        /// the app, starting a version here would fight it. Matches a script or exe
        /// file name in the process command line.
        /// </summary>
        public string[] OutsideConflicts = new string[0];
    }
}
