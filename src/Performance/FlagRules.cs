using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace RogueDemonMacros.Performance
{
    public enum FlagSupport { Supported, NotAllowlisted, Invalid }

    /// <summary>
    /// Which flags Roblox will actually read from ClientAppSettings.json, and whether a value
    /// has the right type for its flag name.
    ///
    /// Since 29 Sep 2025 the Roblox client only honours an allowlist of flags from that file
    /// (https://devforum.roblox.com/t/allowlist-for-local-client-configuration-via-fast-flags/3966569).
    /// Every other flag is ignored by Roblox, whoever writes it (Bloxstrap / VeloStrap too).
    /// The list ships built in and can be updated without rebuilding in performance\allowlist.txt.
    /// </summary>
    public sealed class FlagRules
    {
        public static readonly string[] BuiltInAllowlist =
        {
            // Geometry
            "DFIntCSGLevelOfDetailSwitchingDistance",
            "DFIntCSGLevelOfDetailSwitchingDistanceL12",
            "DFIntCSGLevelOfDetailSwitchingDistanceL23",
            "DFIntCSGLevelOfDetailSwitchingDistanceL34",
            // Rendering
            "FFlagHandleAltEnterFullscreenManually",
            "DFFlagTextureQualityOverrideEnabled",
            "DFIntTextureQualityOverride",
            "FIntDebugForceMSAASamples",
            "DFFlagDisableDPIScale",
            "FFlagDebugGraphicsPreferD3D11",
            "FFlagDebugSkyGray",
            "DFFlagDebugPauseVoxelizer",
            "DFIntDebugFRMQualityLevelOverride",
            "FIntFRMMaxGrassDistance",
            "FIntFRMMinGrassDistance",
            "FFlagDebugGraphicsPreferVulkan",
            "FFlagDebugGraphicsPreferOpenGL",
            // User interface
            "FIntGrassMovementReducedMotionFactor",
        };

        public const string Source = "Roblox allowlist, DevForum post of 29 Sep 2025 (last edited 16 Oct 2025)";

        private readonly HashSet<string> allow;
        public string ListSource { get; private set; }

        private static readonly Regex NameRx = new Regex(@"^(DF|SF|F)(Flag|Int|String|Log)[A-Za-z0-9_]+$");

        public FlagRules(string dataDir)
        {
            // An optional performance\allowlist.txt (one name per line, # comments) replaces the
            // built-in list, for when Roblox changes it.
            string file = Path.Combine(dataDir, "allowlist.txt");
            if (File.Exists(file))
            {
                var names = File.ReadAllLines(file).Select(l => l.Split('#')[0].Trim()).Where(l => l.Length > 0).ToList();
                if (names.Count > 0)
                {
                    allow = new HashSet<string>(names, StringComparer.Ordinal);
                    ListSource = "your list in " + file;
                    return;
                }
            }
            allow = new HashSet<string>(BuiltInAllowlist, StringComparer.Ordinal);
            ListSource = Source;
        }

        public int AllowlistCount { get { return allow.Count; } }

        /// <summary>Checks one flag. <paramref name="why"/> explains anything that isn't Supported.</summary>
        public FlagSupport Check(string name, string raw, out string why)
        {
            why = null;
            var m = NameRx.Match(name ?? "");
            if (!m.Success)
            {
                why = "Not a valid flag name: Roblox flag names start with FFlag, DFFlag, FInt, DFInt, FString, DFString, FLog or DFLog.";
                return FlagSupport.Invalid;
            }
            string kind = m.Groups[2].Value;
            string value = FlatJson.Display(raw);
            string typeProblem = TypeProblem(kind, raw, value);
            if (typeProblem != null)
            {
                why = typeProblem;
                return FlagSupport.Invalid;
            }
            if (!allow.Contains(name))
            {
                why = "Ignored by Roblox: not on the Fast Flag allowlist, so Roblox does not read it from ClientAppSettings.json (no effect even if written).";
                return FlagSupport.NotAllowlisted;
            }
            return FlagSupport.Supported;
        }

        /// <summary>Null if the value fits the flag type, else the reason.</summary>
        public static string TypeProblem(string kind, string raw, string value)
        {
            switch (kind)
            {
                case "Flag":
                    if (raw == "true" || raw == "false") return null;
                    string v = (value ?? "").Trim();
                    if (v.Equals("true", StringComparison.OrdinalIgnoreCase) || v.Equals("false", StringComparison.OrdinalIgnoreCase)) return null;
                    return "Wrong value type: an FFlag must be True or False, not \"" + value + "\".";
                case "Int":
                case "Log":
                    long n;
                    if (long.TryParse((value ?? "").Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out n)
                        && n >= int.MinValue && n <= int.MaxValue) return null;
                    return "Wrong value type: an " + (kind == "Int" ? "FInt" : "FLog") + " must be a whole number between -2147483648 and 2147483647, not \"" + value + "\".";
                default: // String
                    return null;
            }
        }

        /// <summary>The flag's type word for display: Bool / Int / String / Log.</summary>
        public static string TypeName(string name)
        {
            var m = NameRx.Match(name ?? "");
            if (!m.Success) return "?";
            switch (m.Groups[2].Value) { case "Flag": return "Bool"; case "Int": return "Int"; case "Log": return "Log"; default: return "String"; }
        }
    }
}
