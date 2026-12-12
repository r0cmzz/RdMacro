# Rogue Demon Macros · Version 0.01

One window that runs your Rogue Demon (Roblox) macros, with a real on/off switch for each.
Version 0.01 is the first real release.

**Start it:** double-click `RogueDemonMacros.exe` in this folder. Needs AutoHotkey v2.

| Category  | Macro | What it's for | What runs |
|-----------|-------|---------------|-----------|
| Combat    | M1 V1 [Updated] | Makes your M1 hit faster: every quick tap fires a burst of clicks | `macros\m1-v1\Macro m1.ahk` |
| Combat    | AutoClicker | Escape combos: hold Mouse 5 (front side button) for rapid clicks | `macros\m1-v2\SpeedAutoClicker.exe` (runs hidden) |
| Combat    | M2 | Makes your M2 smoother: hold Mouse 4 (back side button) for fast right clicks | `macros\m2\M2 AutoClicker.ahk` |
| Combat    | Block | Makes your block faster: every quick F tap sends a burst of blocks | `macros\block\Block.ahk` |
| Breathing | V1 [Manual] | Fills the breathing bar with a single G press | `macros\breathing-v1\brthnX2.ahk` |
| Breathing | V2 [Automatic] | Breathes for you automatically, without slowing you down | `macros\breathing-v2\auto-breathing.ahk` |
| Performance | Fast Flags | Roblox graphics flags (see below) | built into the app |

## What's in 0.01

- **Combat settings** (gear icon on the Combat page): every combat macro's buttons can be changed, saved
  automatically, Reset to default per macro.
- **M1 V1 [Updated]:** a hold is never broken by a burst, no press is lost, works only inside Roblox.
- **Block:** new. Quick F tap = burst of F presses; holding F blocks normally; never while chatting.
- **Breathing V2 [Automatic]:** rewritten from gameplay measurements: breathes by itself while standing,
  hitting and jumping, never while running, never past ~97%, never blocks your keys.
- An info line on every card saying what the macro is for.

## How it works

- Every macro runs as **its own process** with the program it was written for. Your v1 and v2
  scripts can't share one AutoHotkey, and the clicker is a separate Windows app, so nothing is merged
  into one file.
- **One version per category.** Both M1 versions click the mouse and both Breathing versions press G,
  so turning one on turns the other one off first. M1 and Breathing can run at the same time.
- **Switches show the real state.** A switch only shows ON while its process is actually running.
  If a macro quits on its own (its own quit key, a script error), the switch goes off and the card says why.
- **Stopping is polite.** AutoHotkey scripts get their own "Exit" command, so their exit code runs
  (Local D lets go of G). The clicker gets the same close as its X button, so it saves its settings.
  A macro is only force-ended if it doesn't close within 3 seconds. After a Breathing macro stops,
  the app also lets go of G (and W/Q/Space for Local D) in case one was left held.
- **Closing the window stops every macro.** The macros are also tied to the app through a Windows
  job object, so even if the app crashes or is killed, no macro keeps running in the background.
- **No duplicates.** A version that is already running is never started twice, and only one copy of
  the app can be open. If a copy of one of these macros is already running **outside** the app
  (for example you double-clicked `brthnX2.ahk`, or `BreathingHelper.exe` is open), the app finds it
  and asks before closing it. It never closes it without asking.
- **Errors are shown on the card**: AutoHotkey missing, a macro file missing, or a script error
  (with the file and line number).
- Minimizing keeps your macros running.

## What was changed in your macros

Your originals were **copied** into `macros\`; your Desktop files and `D:\auto-breathing.ahk` were not
touched. Every change in the copies is marked `[Rogue Demon Macros]`.

**Same keys everywhere (not the AutoClicker): F4 = pause / resume, F6 = quit.** The keys pass through
(`~`), so one press pauses or quits every running macro together. Quitting with F6 turns its switch off.

- `Macro m1.ahk` (Original Macro V1)
  - starts armed when the app turns it on (same as pressing F4 once);
  - **quick tap**: your click reaches the game, and after you lift your finger it sends a burst of
    10 fast clicks;
  - **long press** (longer than 0.2 s, `holdMs` at the top of the script): the macro does nothing at
    all, so the game gets your real hold (skills charge) until you let go;
  - pressing again during a burst stops it, and that press counts as a new tap or hold (never lost).
    If it lands exactly as the burst clicks, no "release" is sent, so a hold is never broken;
  - only inside Roblox: anywhere else the button is completely normal, and a burst stops if you
    leave Roblox.
- `brthnX2.ahk` (V1 [Manual]): added F4 (suspend / resume) and F6 (quit). Ctrl+G and Ctrl+Shift+G
  still work too.
- `auto-breathing.ahk` (V2 [Automatic]): **rewritten** as smart automatic breathing (see below).
  F4 = on / off, F6 = quit, F7 = show the bar reading; it starts switched on when the app turns it on.

### Breathing V2 [Automatic]: how it works

Built from frame-by-frame measurements of real gameplay. In the game, breathing (G) is only free
(no slowdown) while you **stand still, hit (M1) or jump**; breathing while running on the ground makes
you heavy and cancels the sprint. So V2 breathes by itself at exactly those moments:

| Moment | When | What it does |
|---|---|---|
| Standing | no W/A/S/D for 0.25 s, bar below 85% | holds G, lets go at 94% (bar coasts to ~97%); any move key lets go of G instantly |
| Hitting | M1, bar below 85% | holds G while you fight (0.5 s after each click) |
| Jumping | Space, bar at 40% or lower | 17 quick G taps (like V1) then G in the air; lets go early so the bar keeps filling by itself (~35%) while you run |

- After a jump / fight breath, holding W sprints again (double-tap W).
- The bar never reaches 100% (that breaks the breath); no new breath starts while a tapped breath is still coasting.
- It never blocks, delays or resends your keys; your own G works as normal.
- F / skills 1-5 / chat: G up at once. If the bar isn't found on screen (window size changed), it does nothing; F7 shows the reading.
- Settings (stop levels, thresholds, on/off per moment) are at the top of the script.
- `SpeedAutoClicker.exe` (AutoClicker): unchanged. The app hides its window as soon as it opens, so it
  runs in the background; the window button on its card shows / hides it (for its settings).
  Turning it off happens in the background (about 0.1 s) and closes it normally, so its settings are saved.

## Things worth knowing

- **AutoClicker rate** comes from its own settings (`%LOCALAPPDATA%\fabi.me\ac.config`), shown on the card.
  Its hold button and click button can be changed in Combat settings (below); everything else stays in its own window.
- **brthnX2.ahk, found in the original (not changed):** in `^g::`, `suspended := true` sets a local
  variable, so after Ctrl+G and then opening/closing chat it un-suspends itself. The new F4 key does
  track this correctly.
- `D:\Breathing Helper\` is a separate, newer GUI version of V2 and was not used.

## Combat settings (custom buttons)

The **gear icon** at the top right of the Combat page opens Combat settings. Every combat macro has its own two buttons:

| Macro | Button you press | What the macro sends |
|---|---|---|
| Original Macro V1 | Tap button (default Left Click) | Burst sends (default Left Click) |
| AutoClicker | Hold button (default Mouse 5) | Clicks with (default Left Click; left / right / middle only) |
| M2 AutoClicker | Hold button (default Mouse 4) | Sends (default Right Click) |

- Click a button, then press the mouse button (left, right, middle, Mouse 4, Mouse 5), scroll, or key you want. Esc cancels.
  Scrolling can be sent, but it can't be a hold/tap button (it has no "held" state). F4 / F6 are kept for pause / quit.
- Changes are saved right away and are real: the scripts get them as `/trigger=` `/output=` when they start, and the
  AutoClicker's own settings file is updated. A macro that is running is restarted so it uses the new button.
- **Reset to default** puts one macro back to its original buttons. Changing one macro never changes another.
- Saved in `RogueDemonMacros.ini` under `[CombatControls]` (AutoClicker: in its own `ac.config`). A missing or broken value
  falls back to the original button, and the app tells you.
- Breathing macros, Fast Flags and Performance are not affected.

## Settings

`RogueDemonMacros.ini` (made on first start). Leave a path blank to find it automatically:

```ini
[Paths]
AutoHotkeyV1=      ; e.g. C:\Program Files\AutoHotkey\AutoHotkeyU64.exe
AutoHotkeyV2=      ; e.g. C:\Program Files\AutoHotkey\v2\AutoHotkey64.exe
MacrosFolder=macros
```

## Code layout (`src\`)

| Folder | What's in it |
|---|---|
| `Config\` | `AppConfig`: ini settings and finding AutoHotkey v1/v2 |
| `Macros\` | `MacroCatalog`: the four versions (files, runtime, keys); `SpeedClickerSettings`: reads the clicker's config |
| `Processes\` | `MacroRunner`: start/stop/watch one macro; `MacroManager`: one-per-category, outside copies, stop all; `ChildProcessJob`: kill-on-close job |
| `UI\` | window, sidebar, cards, switches, toasts, page transition, dialogs (all custom-drawn) |
| `Core\` | Win32 calls |

**Rebuild:** `powershell -ExecutionPolicy Bypass -File build.ps1` (uses the C# compiler built into
Windows, nothing to install).

## Tests (`tests\`)

`powershell -ExecutionPolicy Bypass -File tests\run-tests.ps1` runs the macro and process tests. It
starts each macro, reads AutoHotkey's own variable and hotkey lists to confirm the macro is armed and
its hotkeys are live, and sends real keys and clicks to a fake black "Roblox" window that records what
it receives. **It briefly takes over your keyboard and mouse**, so don't run it while you're playing.
Set `RDM_NO_INPUT=1` to skip the key and mouse part. Add `-Ui` to drive the real window and save
screenshots to `tests\screenshots\`.

## Performance: Fast Flags (VeloStrap)

**Where your flags come from:** VeloStrap (a Bloxstrap fork) keeps them in
`D:\Modifications\ClientSettings\ClientAppSettings.json` (your install on D:, which opens roblox:// links). An older copy in
`%LOCALAPPDATA%\Velostrap` has the identical file. The app **reads** these and never writes to VeloStrap.
Flag files in `Desktop\Macros\FastFlags` (.txt / .json) are imported too.

**What Roblox actually reads:** since 29 Sep 2025 Roblox only accepts an
[allowlist of 18 flags](https://devforum.roblox.com/t/allowlist-for-local-client-configuration-via-fast-flags/3966569)
from `ClientAppSettings.json`. Every other flag is ignored, whoever writes it. Of your 98 VeloStrap flags, 11 are on
the list. The app shows all 98, explains each ignored/invalid one, and only writes the 11 (each can be switched off or
edited). If Roblox changes the list, put the new names in `performance\allowlist.txt` (one per line).

**The switch:**
- **ON:** backs up, writes the enabled supported flags into `ClientSettings\ClientAppSettings.json` of every Roblox player
  version in `%LOCALAPPDATA%\Roblox\Versions`, keeps any other keys in those files, reads them back to check, and only then
  shows ACTIVE. What it changed is recorded in `performance\applied.json`.
- **OFF:** if nothing touched the files since, they go back byte for byte (files/folders the app created are removed).
  If something else changed one of the app's values since, that value is left alone and reported as a conflict.
- The state is always read from the files: after a restart the app shows the real state. **NEEDS RE-APPLY** means Roblox
  updated (new version folder). **CHANGED OUTSIDE** means another program edited the file.
- **Roblox reads flags only when it starts.** Turning flags on or off does nothing to a Roblox that is already open:
  close Roblox completely (the whole app, not just the game) and start it again.
- If you launch Roblox **through VeloStrap**, VeloStrap installs its own Roblox copy and writes its own flag file into it on every
  launch. The app reports that copy but doesn't fight VeloStrap over it.

**Buttons:** Import, Export (VeloStrap/Bloxstrap JSON), Save as, Backup, Restore (any backup in `performance\backups`),
Reset to default (Roblox's defaults = no flag file, backed up first), View (shows every live flag file).

No FPS or ping effect is claimed: none was measured. The supported flags are graphics settings (MSAA, texture quality,
grass, D3D11, DPI). Network flags like `DFIntConnectionMTUSize` are not on Roblox's list and do nothing.
