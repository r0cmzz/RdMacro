#Requires AutoHotkey v2.0
#SingleInstance Force

; [Rogue Demon Macros] launch guard: this runs only from the RD Macros app.
if (!RdmGuard())
    ExitApp()
RdmGuard() {
    key := ""
    for a in A_Args
        if RegExMatch(a, "i)^/key=(.+)$", &m)
            key := m[1]
    return key != "" && key == EnvGet("RDM_SESSION")
}

CoordMode("Pixel", "Screen")
SendMode("Input")
InstallKeybdHook()      ; so "is your finger on W/A/S/D" is always known
InstallMouseHook()

; =====================================================================
;  Breathing V2 [Automatic]  -  smart automatic breathing (2026-12-12)
;
;  F4 = on / off,  F6 = quit,  F7 = show the bar reading
;
;  The game lets you breathe WITHOUT slowing down only while you are
;  standing still, hitting (M1) or jumping. Breathing while running on the
;  ground makes you heavy and cancels the sprint. So the script breathes on
;  its own at exactly those moments, and never while you run on the ground:
;
;   STANDING  (no W/A/S/D for 0.25 s) and bar below 85%
;             -> holds G, lets go at 94% (the bar coasts 1-4% -> ~97%).
;                The moment you press W/A/S/D it lets go of G (same instant).
;   HITTING   (M1) and bar below 85%
;             -> holds G while you fight (0.5 s after each click), up to 94%.
;   JUMPING   (Space) and bar at 40% or lower
;             -> 17 quick G taps (V1 style), then G in the air. The taps make
;                the bar keep rising ~35% BY ITSELF after G is let go, so it
;                lets go early (57%) and the bar fills on while you run.
;                Landing while moving: G up at once.
;   After a jump or fight breath, if you hold W it sprints again (double-tap W).
;
;   It never reaches 100% (that breaks the breath).
;   F / skills 1-5: G up at once. Chat (/) or Roblox not in front: nothing.
;   It never blocks, delays or resends your keys: everything goes straight
;   to the game. Your own G key works as normal.
;
;  Measured from your videos (30 fps): G held fills ~55%/s; after G up the
;  bar coasts 1-4% (plain hold) or ~35% (after quick taps); breathing cancels
;  the sprint (W² icon off); a jump is ~0.65 s in the air; the bar drains
;  ~16%/s while you run. Reading the bar does not make the game stutter
;  (checked frame by frame).
; =====================================================================

; ---------- Settings ----------
ToggleKey     := "F4"
QuitKey       := "F6"
CheckKey      := "F7"
BreathKey     := "g"
JumpKey       := "Space"
SprintKey     := "w"
FightKey      := "LButton"
MoveKeys      := ["w", "a", "s", "d"]
StopKeys      := ["f", "1", "2", "3", "4", "5"]   ; G up at once when you press these

; When to breathe
StandOn       := true
StandBelow    := 0.85    ; standing: start when the bar is below this
StandDelayMs  := 250     ; standing = no W/A/S/D for this long
FightOn       := true
FightBelow    := 0.85    ; hitting: start when the bar is below this
FightMs       := 500     ; keep breathing this long after each M1 click
JumpOn        := true
JumpBelow     := 0.40    ; jumping: start when the bar is at/below this (taps + coast)

; Where to stop (the bar must never reach 100%)
HoldTop       := 0.94    ; plain hold (standing / hitting): let go here, coasts to ~97%
TargetLevel   := 0.92    ; jump: where the bar should end up after the tap coast
TapBurst      := 17      ; jump: quick G taps first (V1). 0 = plain hold
TapCoast      := 0.35    ; jump: how far the bar keeps rising after G up following the taps
FillRate      := 0.55    ; bar per second while G is held (measured) - for the safety limit
; Bar broke? lower HoldTop to 0.90 / TargetLevel to 0.88. Stops too low? raise them a little.

; Timing
StartDelayMs  := 50      ; jump -> G this long after Space (as in your video)
LandMs        := 650     ; time in the air after a jump; then "landed"
ResprintOn    := true    ; after a jump / fight breath, holding W -> double-tap W to sprint again
TapMs         := 30      ; gap between the sprint double-tap presses
TickMs        := 10      ; bar check during a breath
IdleMs        := 100     ; "am I standing still with a low bar?" check
QuietMs       := 300     ; after F / a skill, no breathing for this long
CoastMs       := 800     ; after a jump breath with taps, the bar is still rising by itself:
                         ; no other breath starts during this time (it would overfill)

; Where the bar is, as a fraction of the Roblox window's inside area.
; Measured from your video (game 1920x1072): inside x = 26, top y = 401, bottom y = 751.
BarX          := 0.0135
BarTop        := 0.3741
BarBottom     := 0.7006
BarInset      := 2

RobloxWin     := "ahk_exe RobloxPlayerBeta.exe"
; ------------------------------

global enabled := false
global chatOpen := false
global mode := ""             ; "" / "stand" / "fight" / "jump"  (what the current breath is for)
global stopAt := 0.94         ; let go of G at this bar level (current breath)
global holdUntil := 0         ; safety: never hold G past this
global landAt := 0            ; when the current jump lands
global fightUntil := 0        ; fight breath lasts until this
global lastMoveAt := 0        ; last time a move key was held
global quietUntil := 0        ; no breathing before this (after F / skills)
global jumpDown := false      ; Space is held (ignore key-repeat)
global tapped := false        ; the current breath started with quick taps (the bar will coast)
global warnedAt := 0

Hotkey("~" ToggleKey, Toggle)
Hotkey("~" QuitKey, (*) => ExitApp())
Hotkey("$" CheckKey, ShowBar)

; Chat: keys still reach the game (~).
HotIf(InRoblox)
Hotkey("~/", (*) => SetChat(true))
Hotkey("~Enter", (*) => SetChat(false))
Hotkey("~Escape", (*) => SetChat(false))

; Playing: everything is ~ (pass-through): the game gets your keys untouched.
HotIf(Playing)
Hotkey("~*" JumpKey, OnJump)
Hotkey("~*" JumpKey " up", OnJumpUp)
Hotkey("~*" FightKey, OnHit)
for key in MoveKeys
    Hotkey("~*" key, OnMove)
for key in StopKeys
    Hotkey("~*" key, OnStopKey)
HotIf()

OnExit((*) => EndBreath(false))

; Started from the app with /on = switched on right away.
if (A_Args.Length && A_Args[1] = "/on")
    Toggle()

InRoblox(*) => enabled && WinActive(RobloxWin)
Playing(*)  => enabled && WinActive(RobloxWin) && !chatOpen

Toggle(*) {
    global enabled, chatOpen, lastMoveAt, searchedBar
    enabled := !enabled
    chatOpen := false
    lastMoveAt := A_TickCount
    searchedBar := false        ; turned on again: allow a fresh bar search if needed
    if enabled {
        SetTimer(IdleTick, IdleMs)
    } else {
        SetTimer(IdleTick, 0)
        EndBreath(false)
    }
    ShowTip(enabled ? "Breathing V2: ON (automatic)" : "Breathing V2: OFF")
}

SetChat(state) {
    global chatOpen
    chatOpen := state
    if state
        EndBreath(false)
}

; ---------- Standing: checked every 100 ms (one pixel read when standing) ----------
IdleTick() {
    global lastMoveAt
    now := A_TickCount
    if Moving() {
        lastMoveAt := now
        return
    }
    if (!StandOn || mode != "" || chatOpen || !WinActive(RobloxWin))
        return
    if (now - lastMoveAt < StandDelayMs || now < landAt || now < quietUntil || GetKeyState(BreathKey, "P"))
        return
    if !BarAtLeast(StandBelow)
        StartBreath("stand", false, HoldTop)
}

; A move key pressed: a standing breath stops at once (you are about to run).
OnMove(*) {
    global lastMoveAt
    lastMoveAt := A_TickCount
    if (mode = "stand")
        EndBreath(false)
}

; ---------- Hitting ----------
OnHit(*) {
    global fightUntil, mode
    if !FightOn
        return
    fightUntil := A_TickCount + FightMs
    if (mode = "stand")
        mode := "fight"                ; already breathing: keep going while you fight
    else if (mode = "" && A_TickCount >= quietUntil && !BarAtLeast(FightBelow))
        StartBreath("fight", false, HoldTop)
}

; ---------- Jumping ----------
OnJump(*) {
    global jumpDown, landAt, mode
    if jumpDown                        ; Windows key-repeat while Space is held
        return
    jumpDown := true
    landAt := A_TickCount + LandMs
    if !JumpOn
        return
    if (mode = "stand") {
        mode := "jump"                 ; breathing while standing, then jump: keep breathing in the air
        return
    }
    if (mode != "" || A_TickCount < quietUntil)
        return
    if BarAtLeast(JumpBelow + 0.01)
        return                         ; bar high enough: a normal jump
    SetTimer(StartJumpBreath, -StartDelayMs)
}

OnJumpUp(*) {
    global jumpDown
    jumpDown := false
}

StartJumpBreath() {
    StartBreath("jump", TapBurst > 0, Max(0.05, TargetLevel - (TapBurst > 0 ? TapCoast : 0.03)))
}

; ---------- One breath ----------
StartBreath(why, taps, stopLevel) {
    global mode, stopAt, holdUntil, tapped
    if (mode != "" || !enabled || chatOpen || !WinActive(RobloxWin) || A_TickCount < quietUntil)
        return
    if !BarReady() {
        if (A_TickCount - warnedAt > 5000)
            WarnNoBar()
        return
    }
    if BarAtLeast(stopLevel)
        return
    mode := why
    stopAt := stopLevel
    tapped := taps
    ; Safety limit: from an empty bar to the stop level at the measured rate, plus a little.
    holdUntil := A_TickCount + Round(stopLevel / FillRate * 1000) + 150
    if taps {
        ; V1's G key: quick taps first (they make the bar keep rising after G up) ...
        loop TapBurst {
            if (mode != why || BarAtLeast(stopAt))
                break
            Send("{Blind}{" BreathKey " down}")
            Sleep(1)
            Send("{Blind}{" BreathKey " up}")
        }
        if (mode != why)
            return                     ; stopped during the taps (F, skill, chat...)
        if BarAtLeast(stopAt) {
            EndBreath(true)            ; the taps already got it high enough
            return
        }
    }
    ; ... G held. BreathTick lets go of it at the right moment.
    Send("{Blind}{" BreathKey " down}")
    SetTimer(BreathTick, TickMs)
}

BreathTick() {
    if (mode = "") {
        SetTimer(BreathTick, 0)
        return
    }
    now := A_TickCount
    if (!enabled || chatOpen || !WinActive(RobloxWin)) {
        EndBreath(false)
        return
    }
    if (BarAtLeast(stopAt) || now >= holdUntil) {
        EndBreath(mode != "stand")     ; high enough (or safety limit)
        return
    }
    switch mode {
        case "stand":
            if Moving() {
                EndBreath(false)       ; you started moving
                return
            }
        case "fight":
            if (now >= fightUntil) {
                EndBreath(true)        ; fight over (standing? the standing breath takes over)
                return
            }
        case "jump":
            if (now >= landAt && Moving()) {
                EndBreath(true)        ; landed and moving: don't slow down
                return
            }
    }
    if !GetKeyState(BreathKey)         ; G got lost (e.g. you tapped G): hold it again
        Send("{Blind}{" BreathKey " down}")
}

; Lets go of G. resprint = sprint again if you are holding W.
EndBreath(resprint) {
    global mode, tapped, quietUntil
    if (mode = "")
        return
    mode := ""
    SetTimer(BreathTick, 0)
    if !GetKeyState(BreathKey, "P")    ; never let go of a G your finger is holding
        Send("{Blind}{" BreathKey " up}")
    if tapped                          ; the bar keeps rising by itself for a moment:
        quietUntil := Max(quietUntil, A_TickCount + CoastMs)   ; no new breath on top of it
    tapped := false
    if (resprint && ResprintOn && GetKeyState(SprintKey, "P"))
        SprintAgain()
}

; Breathing cancels the sprint in the game. Sprint = double-tap W, so:
; W up -> W down -> W up -> W down (your finger stays on W the whole time).
SprintAgain() {
    Send("{Blind}{" SprintKey " up}")
    Sleep(TapMs)
    Send("{Blind}{" SprintKey " down}")
    Sleep(TapMs)
    Send("{Blind}{" SprintKey " up}")
    Sleep(TapMs)
    if GetKeyState(SprintKey, "P")     ; you let go meanwhile: leave W up
        Send("{Blind}{" SprintKey " down}")
}

OnStopKey(*) {
    global quietUntil
    quietUntil := A_TickCount + QuietMs
    EndBreath(false)
}

Moving() {
    for key in MoveKeys
        if GetKeyState(key, "P")
            return true
    return false
}

; ---------- Reading the bar ----------
BarPoint(level, &x, &y) {
    WinGetClientPos(&cx, &cy, &cw, &ch, RobloxWin)
    top := cy + ch * BarTop + BarInset
    bot := cy + ch * BarBottom - BarInset
    x := Round(cx + cw * BarX)
    y := Round(bot - level * (bot - top))
}

; Is the bar filled (white) at this level? 0 = bottom, 1 = top.
BarAtLeast(level) {
    try {
        BarPoint(level, &x, &y)
        return Bright(PixelGetColor(x, y)) > 150
    }
    return false
}

; The bar's inside is pure black (empty) or pure white (filled). Snow, walls and sky
; are never that pure (they measure ~30-210). If it isn't pure, the bar isn't where we look.
BarVisible() {
    try {
        BarPoint(1, &x, &yTop)
        BarPoint(0, &x, &yBot)
        t := Bright(PixelGetColor(x, yTop)), b := Bright(PixelGetColor(x, yBot))
        return (t < 20 || t > 235) && (b < 20 || b > 235)
    }
    return false
}

Bright(c) => ((c >> 16 & 0xFF) + (c >> 8 & 0xFF) + (c & 0xFF)) / 3
BarPure(x, y) => (v := Bright(PixelGetColor(x, y))) < 22 || v > 233

; Makes the bar read correctly on any screen size or resolution: looks for the tall, narrow,
; pure black/white strip on the left of the Roblox window and locks BarX / BarTop / BarBottom onto it.
; Runs only when the saved position no longer reads as a bar, so a working setup is never disturbed.
; Returns true if it found and set a new position.
FindBar() {
    global BarX, BarTop, BarBottom
    try WinGetClientPos(&cx, &cy, &cw, &ch, RobloxWin)
    catch
        return false
    if (cw < 200 || ch < 200)
        return false
    bestH := 0, bestX := 0, bestTop := 0, bestBot := 0
    xMax := Round(cw * 0.06), yEnd := Round(ch * 0.88), minH := ch * 0.18, maxH := ch * 0.55
    x := Round(cw * 0.006)
    while (x <= xMax) {
        y := Round(ch * 0.18), inRun := false, runTop := 0
        while (y <= yEnd) {
            if BarPure(cx + x, cy + y) {
                if !inRun
                    inRun := true, runTop := y
            } else if inRun {
                inRun := false
                h := y - runTop
                if (h > bestH && h > minH && h < maxH)
                    bestH := h, bestX := x, bestTop := runTop, bestBot := y - 1
            }
            y += 2
        }
        if inRun {
            h := yEnd - runTop
            if (h > bestH && h > minH && h < maxH)
                bestH := h, bestX := x, bestTop := runTop, bestBot := yEnd
        }
        x += 2
    }
    if (bestH = 0)
        return false
    ; centre on the bar's width at mid-height
    mid := cy + Round((bestTop + bestBot) / 2)
    xl := cx + bestX, xr := cx + bestX
    while (xl > cx && BarPure(xl - 1, mid))
        xl -= 1
    while (xr < cx + cw - 1 && BarPure(xr + 1, mid))
        xr += 1
    BarX := ((xl + xr) / 2 - cx) / cw
    BarTop := bestTop / ch
    BarBottom := bestBot / ch
    return true
}

; Reads the bar; if the saved spot isn't a bar, searches for it once, then reads again.
global searchedBar := false
BarReady() {
    global searchedBar
    if BarVisible()
        return true
    if (!searchedBar && FindBar()) {
        searchedBar := true
        return BarVisible()
    }
    return false
}

WarnNoBar() {
    global warnedAt
    warnedAt := A_TickCount
    ShowTip("Breathing V2: can't see the breathing bar (press F7)")
}

ShowBar(*) {
    global searchedBar
    found := BarVisible()
    if !found {
        searchedBar := false        ; F7 always re-searches
        found := FindBar() && BarVisible()
    }
    if !found {
        ShowTip("Breathing bar: not found. Make sure Roblox is in front and the bar is on screen.")
        return
    }
    level := 0
    loop 20
        if BarAtLeast(A_Index / 20)
            level := A_Index * 5
    ShowTip("Breathing bar: found, about " level "% full")
}

ShowTip(text) {
    ToolTip(text)
    SetTimer(() => ToolTip(), -1500)
}
