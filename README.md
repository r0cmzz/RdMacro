# RD Macros

Macros and Fast Flags for **Rogue Demon** (Roblox), in one window, with a real on/off switch for each.

> **Work in progress.** RD Macros is still being worked on: things can change between versions and you may run into bugs.
> Updates are one click from inside the app.

## Install (for players)

1. Download **RD-Macros.zip** from the [latest release](https://github.com/r0cmzz/RdMacro-dist/releases/latest) and extract it (keep the whole folder together).
2. Install **[AutoHotkey v2](https://www.autohotkey.com/download/)** (free, official). The macros need it; the FastFlag page works without it.
3. Double-click **RogueDemonMacros.exe**.

Open the **About** page in the app (last item on the left) for a short guide.

**Antivirus / SmartScreen:** apps built with AutoHotkey are often flagged by mistake (false positive). RD Macros is safe: it only presses keys and reads the screen. On a Windows warning, click *More info → Run anyway*; in your antivirus, allow `RogueDemonMacros.exe`.

**Updates** are built in: when a new version is out, an *Update* button appears at the bottom left. One click, and your settings are kept.

## What's inside

| Category | Macro | What it's for |
|---|---|---|
| Combat | M1 V1 [Updated] | Faster M1: every quick tap fires a burst of clicks; a long press stays a normal hold |
| Combat | AutoClicker | Escape combos: hold Mouse 5 (front side button) for very fast left clicks |
| Combat | M2 | Smoother M2: hold Mouse 4 (back side button) for fast right clicks |
| Combat | Block | Faster block: every quick F tap sends a burst of blocks |
| Breathing | V1 [Manual] | Fills the breathing bar with a single G press |
| Breathing | V2 [Automatic] | Breathes for you whenever it doesn't slow you down |
| FastFlag | RnmFastFlag v.1 | The app's own Fast Flags for smoother FPS |
| FastFlag | Your own sets | Paste your own Fast Flags; each set gets its own card and switch |

- **Keys:** most macros use **F4 = pause / resume** and **F6 = quit**; each card lists its own keys.
- Macros only react while Roblox is the active window. One version per category runs at a time (M2 and Block can run alongside an M1 macro).
- **Settings** (sidebar) changes the buttons each combat macro listens to and presses. Every macro has its own; Reset to default puts one back.
- **Stop all macros** (bottom left) turns everything off. Closing the app stops every macro too.

## Is it allowed?

**Yes. RD Macros is not a hack or an exploit.**

- **No hacks, no exploits, no injecting:** it never touches the game itself. It doesn't read or change Roblox's memory, doesn't run scripts inside Roblox and doesn't modify any game file.
- **It presses keys like you do:** the macros only send normal key presses and mouse clicks, the same ones you could press yourself.
- **It only looks at the screen:** Breathing V2 reads the breathing bar from the picture on your screen, the same way your eyes do.
- **Fast Flags are Roblox's own feature:** FastFlag writes Roblox's official settings file (`ClientAppSettings.json`), and Roblox only reads the flags on its own allowlist, so nothing can unlock what Roblox doesn't allow. RnmFastFlag uses only allowlisted flags.
- **Within Rogue Demon's rules:** the game's rules don't list macros as bannable, and Fast Flags on Roblox's allowlist are allowed. Rules can change, so keep an eye on the game's announcements.

## FastFlag

- **RnmFastFlag v.1** is built in: lighter graphics and less lighting work for the CPU during fights, made for Rogue Demon.
  It never changes the game's UI size, so Breathing V2 keeps reading the bar.
- **Add your flags** lets you paste any Fast Flags (the usual JSON format). Each set gets its own card with a switch,
  **Edit flags** and **Delete**. Your sets are written to Roblox exactly as you entered them.
- Since 29 Sep 2025 Roblox only reads flags on its
  [allowlist](https://devforum.roblox.com/t/allowlist-for-local-client-configuration-via-fast-flags/3966569); the app shows
  for each set how many flags Roblox reads and how many it ignores.
- **ON** writes the flags into `ClientSettings\ClientAppSettings.json` of every Roblox version in `%LOCALAPPDATA%\Roblox\Versions`,
  keeps every other key in those files, and reads them back to check. **OFF** puts the files back exactly as they were.
- Roblox reads Fast Flags only when it starts: **close Roblox completely and open it again** after switching.
- **NEEDS RE-APPLY** means Roblox updated (new version folder); **CHANGED OUTSIDE** means another program edited the file.
  **Reset to default** removes Roblox's flag files so Roblox uses its own defaults.

## What's new in 0.05

- **Safer AutoClicker and M2:** they now click 20 times a second while held (was 120), a fast but human-like rate.

## What's new in 0.04

- **About page** (last in the sidebar): how to use the app, what it is, and credits.
- **Your own Fast Flags:** add any set of flags; each gets its own card, switch, Edit and Delete. RnmFastFlag stays built in.
- Updates now come from the [RdMacro-dist](https://github.com/r0cmzz/RdMacro-dist) releases.
- Everything in English; tidier sidebar that fits any window height.

<details>
<summary>Earlier versions</summary>

- **0.03:** new sidebar (GAMEPLAY / OPTIMIZE / APP), first update delivered through the app's own Update button.
- **0.02:** one-click updates from GitHub; FastFlag page with RnmFastFlag v.1.
- **0.01:** custom combat buttons, improved M1 V1, Block, rewritten Breathing V2.

</details>

---

## For developers

**Build:** `powershell -ExecutionPolicy Bypass -File build.ps1` uses the C# compiler built into Windows (.NET Framework 4.x), nothing to install.
The AutoHotkey scripts in `macros\` are embedded in the exe and run from a hidden folder with a per-launch key, so a player's folder has no `.ahk` to open.

**Package:** `powershell -ExecutionPolicy Bypass -File pack.ps1` makes `dist\RD-Macros.zip` (exe, LICENSE, README, version.txt; no source) and `dist\version.txt`.

**Release:**
1. Raise `AppVersion` in `src\Config\AppConfig.cs` and `src\AssemblyInfo.cs`; put the same number in `version.txt`.
2. Run `pack.ps1`.
3. Push the source, then create a GitHub Release `vX.XX` on **RdMacro-dist** with `dist\RD-Macros.zip` and `dist\version.txt`.
   The in-app updater reads `releases/latest/download/version.txt` there.

**Tests:** `powershell -ExecutionPolicy Bypass -File tests\run-tests.ps1` runs the macro and process tests; `tests\bin\Tests.exe --flags | --bindings | --updater | --guard <app folder>` runs the others.
Some tests send real keys and clicks to a fake "Roblox" window and **briefly take over your keyboard and mouse**; set `RDM_NO_INPUT=1` to skip that part.
The FastFlag test that writes to your real Roblox folders only runs with `RDM_REAL_FLAGS=1`.

**Settings file:** `RogueDemonMacros.ini` (made on first start). Leave a path blank to find it automatically:

```ini
[Paths]
AutoHotkeyV2=      ; e.g. C:\Program Files\AutoHotkey\v2\AutoHotkey64.exe
MacrosFolder=macros
```

| Folder (`src\`) | What's in it |
|---|---|
| `Config\` | `AppConfig`: version, ini settings, finding AutoHotkey |
| `Core\` | Win32 calls, `ScriptVault` (embedded scripts), `Updater` |
| `Macros\` | `MacroCatalog`: every macro (files, keys); `CombatControls`: custom buttons |
| `Performance\` | Fast Flag engine: allowlist rules, flag sets, apply / revert with backups |
| `Processes\` | start / stop / watch macros, one per category, kill-on-close job |
| `UI\` | window, sidebar, pages, cards, dialogs (all custom-drawn) |

## License

All rights reserved. See [LICENSE.txt](LICENSE.txt). Made by rnm.
