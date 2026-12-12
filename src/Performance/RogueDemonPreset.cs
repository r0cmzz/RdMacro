using System;
using System.Collections.Generic;

namespace RogueDemonMacros.Performance
{
    /// <summary>
    /// RnmFastFlag v.1, the built-in configuration: only flags on Roblox's allowlist (everything else
    /// is ignored by Roblox since 29 Sep 2025), chosen for smoothness in Rogue Demon.
    ///
    /// Built for a PC where Roblox is held back by the CPU (i5-10400F with an RTX 3060 Ti): besides the
    /// lighter graphics it pauses the lighting voxelizer, which otherwise keeps re-computing lighting on
    /// the CPU every time things move (fights, skills, dashes).
    ///
    /// On purpose NOT in it:
    ///  - DFFlagDisableDPIScale: it changes the size of the game's UI, which would move the breathing
    ///    bar that Breathing V2 reads (it was measured with Roblox's default UI).
    ///  - FFlagDebugSkyGray: only changes the look, no measurable gain.
    ///  - Vulkan / OpenGL: less stable than D3D11 on Windows (community results conflict).
    /// </summary>
    public static class RogueDemonPreset
    {
        public const string Name = "RnmFastFlag v.1";

        /// <summary>Name, value (as Bloxstrap/VeloStrap write it), and why.</summary>
        public static readonly string[][] Flags =
        {
            new[] { "DFIntDebugFRMQualityLevelOverride", "1", "Locks graphics quality at the lightest level: the biggest frame-rate gain." },
            new[] { "DFFlagTextureQualityOverrideEnabled", "True", "Lets the texture quality below take effect." },
            new[] { "DFIntTextureQualityOverride", "0", "Lightest textures: less video memory, fewer stutters." },
            new[] { "FIntDebugForceMSAASamples", "0", "No anti-aliasing (edge smoothing): saves GPU work every frame." },
            new[] { "DFFlagDebugPauseVoxelizer", "True", "Stops the CPU re-computing the lighting while things move: steadier frames in fights." },
            new[] { "FIntFRMMaxGrassDistance", "0", "No grass drawn." },
            new[] { "FIntFRMMinGrassDistance", "0", "No grass drawn." },
            new[] { "FIntGrassMovementReducedMotionFactor", "0", "No grass movement." },
            new[] { "DFIntCSGLevelOfDetailSwitchingDistance", "0", "Simpler shapes sooner (less geometry)." },
            new[] { "DFIntCSGLevelOfDetailSwitchingDistanceL12", "0", "Simpler shapes sooner (less geometry)." },
            new[] { "DFIntCSGLevelOfDetailSwitchingDistanceL23", "0", "Simpler shapes sooner (less geometry)." },
            new[] { "DFIntCSGLevelOfDetailSwitchingDistanceL34", "0", "Simpler shapes sooner (less geometry)." },
            new[] { "FFlagDebugGraphicsPreferD3D11", "True", "DirectX 11: the most stable renderer on Windows." },
            new[] { "FFlagHandleAltEnterFullscreenManually", "False", "Alt+Enter gives real (exclusive) fullscreen: smoother, less input lag." },
        };

        public static FlagConfig Create()
        {
            var c = new FlagConfig
            {
                Name = Name,
                SourceFile = "built into RD Macros",
                ImportedAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm"),
            };
            foreach (var f in Flags)
            {
                string raw = "\"" + f[1] + "\"";
                c.Flags.Add(new FlagEntry { Name = f[0], Raw = raw, ImportedRaw = raw, Enabled = true });
            }
            c.SourceHash = FlagConfig.HashText(c.ToFlatJson(false));
            return c;
        }

        /// <summary>Why a flag of the preset is there (for tooltips), or null.</summary>
        public static string Why(string flag)
        {
            foreach (var f in Flags) if (f[0] == flag) return f[2];
            return null;
        }
    }
}
