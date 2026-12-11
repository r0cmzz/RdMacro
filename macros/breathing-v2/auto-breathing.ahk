#Requires AutoHotkey v2.0
#SingleInstance Force
CoordMode("Pixel", "Screen")

; =====================================================================
;  Smart Auto Breathing
;
;  F4 = turn on / off,  F6 = quit   (Rogue Demon Macros: was F6 = on / off)
;  F7 = show how full the script thinks the bar is (to check it reads it)
;
;  How the game works (measured frame by frame from your videos):
;   - Holding G fills the breathing bar (white, bottom to top) at ~60%/s.
;   - After letting go of G the bar still rises ~6% for a moment.
;   - With G up, the bar drains slowly: ~16%/s.
;   - If the bar gets FULL while G is still held, breathing BREAKS for ~3 s.
;   - Q (dash) WORKS while G is held, and that's the boosted dash.
;
;  Your manual rhythm (from your video, it repeats every ~2.5 s):
;     W held (sprint) -> let go of W and press G in the SAME frame
;     -> Q one frame later while G stays held -> keep G ~0.8 s
;     -> let go of G and press W in the very next frame -> sprint again.
;
;  What the script does (copies that rhythm):
;   - W down  -> lets go of G at once and sprints (one press is enough).
;   - W up    -> holds G at once and breathes up to ~90%.
;   - Q while holding W -> your dash combo, done for you: W up -> G ->
;                Q one frame later -> G ~0.6 s -> W again. Just keep W held
;                and tap Q. (Q while not sprinting: dash with G as it is.)
;   - Bar reaches 82% -> lets go of G (it coasts ~6% to ~90%), never breaks.
;   - Standing still: if the bar ever drops to 10%, breathes again.
;   - M1      -> works WITH G held. In combat each click breathes: holding
;                W -> W up, G 0.5 s, W again; not holding W -> up to ~90%.
;   - F / skills 1-5 -> lets go of G first, then sends your key.
;   - Space   -> lets go of G BEFORE the jump and keeps it up the whole
;                time you're in the air (0.55 s). Breathes again after you land
;                (unless you're holding W).
;   - Chat (/) or Roblox not in front -> lets go of G and does nothing.
; =====================================================================

; ---------- Settings ----------
ToggleKey    := "F4"    ; turns the script on/off   [Rogue Demon Macros: was F6]
QuitKey      := "F6"    ; closes the script          [Rogue Demon Macros]
CheckKey     := "F7"    ; shows the bar reading
BreathKey    := "g"     ; the game's charge-breath key
SprintKey    := "w"     ; the game sprints on a double-tap of this key
AutoSprint   := true    ; true = one W press sprints (script does the double-tap)
TapMs        := 35      ; gap between the taps the script sends for auto-sprint
; Keys that need G let go first. Q and M1 are NOT here: they work with G held.
ReleaseKeys  := ["f", "1", "2", "3", "4", "5"]
FightKey     := "LButton"   ; M1: G stays held, and pressing it keeps you breathing
GapMs        := 25      ; wait after letting go of G before sending your key
ResumeDelay  := 250     ; after F / M1 / a skill, wait this long before breathing
WGraceMs     := 30      ; after W goes up, wait this long before G (one frame)
JumpKey      := "Space"
AirMs        := 550     ; a jump is ~0.5 s in the air: NO G during that time
DashKey      := "q"
DashAfterGMs := 33      ; Q goes out this long after G (one frame, like you)
DashBreathMs := 600     ; G stays held this long after the dash (you: 0.4-0.66 s)
FightBreathMs := 500    ; M1 while holding W: breathe this long after each click

BarStop      := 0.82    ; let go of G here; it coasts ~6% more to ~88-90% (never 100%!)
BarResume    := 0.10    ; standing: breathe again if the bar drops to 10%
MaxHoldMs    := 1400    ; safety: never hold G longer than this in one go

; Where the bar is, as a fraction of the Roblox window's inside area.
; Measured on your screen (window 1920x974 under the title bar):
; x = 29, top y = 383, bottom y = 745.
BarX         := 0.0151
BarTop       := 0.3583
BarBottom    := 0.7300
BarInset     := 6       ; pixels to stay inside the bar's rounded ends

RobloxWin    := "ahk_exe RobloxPlayerBeta.exe"
; ------------------------------

global enabled := false
global chatOpen := false
global sprinting := false
global topUp := false     ; true = breathe up to the top (~90%) now
global pauseUntil := 0    ; no breathing before this time
global holdStart := 0
global dashCycle := false ; true = the Q dash combo is running
global dashEnd := 0
global down := Map()      ; which of our keys are held right now

; [Rogue Demon Macros] ~ (was $) lets F4 / F6 also reach the other macros, so one
; press pauses / quits all of them together.
Hotkey("~" ToggleKey, ToggleBreath)
Hotkey("~" QuitKey, (*) => ExitApp())   ; OnExit below still lets go of G
Hotkey("$" CheckKey, ShowBar)

; Chat detection (keys still reach the game thanks to ~).
HotIf(InRoblox)
Hotkey("~/", (*) => SetChat(true))
Hotkey("~Enter", (*) => SetChat(false))
Hotkey("~Escape", (*) => SetChat(false))

; Key handling while playing (not while chatting).
HotIf(Playing)
for key in ReleaseKeys {
    Hotkey("*" key, ReleaseKeyDown.Bind(key))
    Hotkey("*" key " up", ReleaseKeyUp.Bind(key))
}
Hotkey("*" SprintKey, SprintDown)
Hotkey("*" SprintKey " up", SprintUp)
Hotkey("~*" FightKey, FightDown)   ; ~ = the click goes straight to the game
Hotkey("*" DashKey, DashDown)
Hotkey("*" DashKey " up", DashUp)
Hotkey("*" JumpKey, JumpDown)
Hotkey("*" JumpKey " up", JumpUp)
; Your own G presses are swallowed so they can't overfill the bar.
Hotkey("*" BreathKey, (*) => 0)
Hotkey("*" BreathKey " up", (*) => 0)
HotIf()

OnExit((*) => ReleaseG())

; [Rogue Demon Macros] started from the app with /on = switched on right away
; (same as pressing F4 once). F4 still turns it on / off in game.
if (A_Args.Length && A_Args[1] = "/on")
    ToggleBreath()

InRoblox(*) => enabled && WinActive(RobloxWin)
Playing(*)  => enabled && WinActive(RobloxWin) && !chatOpen

ToggleBreath(*) {
    global enabled, chatOpen, sprinting, topUp, pauseUntil
    enabled := !enabled
    chatOpen := false
    sprinting := GetKeyState(SprintKey, "P")
    topUp := !sprinting
    pauseUntil := 0
    down.Clear()
    if enabled {
        SetTimer(Tick, 15)
    } else {
        SetTimer(Tick, 0)
        ReleaseG()
        UnstickKeys()
    }
    ShowTip(enabled ? "Smart Breathing: ON" : "Smart Breathing: OFF")
}

; ---------- W: sprint <-> breathe ----------
; W down: G up at once, then sprint (the script does the double-tap).
SprintDown(*) {
    global sprinting, topUp, dashCycle
    if down.Get(SprintKey, false)      ; ignore Windows key-repeat
        return
    down[SprintKey] := true
    dashCycle := false
    sprinting := true
    topUp := false
    if ReleaseG()
        Sleep(GapMs)                   ; let the game see G go up first
    StartSprint()
}

; W up: breathe at once (one frame later), up to ~90%.
SprintUp(*) {
    global sprinting, topUp, pauseUntil, dashCycle
    down[SprintKey] := false
    dashCycle := false                 ; you stopped: just keep breathing
    Send("{Blind}{" SprintKey " up}")
    sprinting := false
    topUp := true
    pauseUntil := A_TickCount + WGraceMs
}

; ---------- Q while sprinting: your dash combo, done for you ----------
; You keep holding W and just tap Q. The script does what you do by hand:
;   W up -> G -> Q one frame later -> G ~0.6 s -> G up -> W again (sprint).
DashDown(*) {
    global dashCycle, dashEnd, sprinting
    if down.Get(DashKey, false)        ; ignore Windows key-repeat
        return
    down[DashKey] := true
    if sprinting && down.Get(SprintKey, false) && !dashCycle && !BarAtLeast(BarStop) {
        dashEnd := A_TickCount + DashAfterGMs + DashBreathMs
        dashCycle := true
        sprinting := false
        Send("{Blind}{" SprintKey " up}")   ; stop sprinting in the game
        HoldG()                             ; G in the same frame
        Sleep(DashAfterGMs)                 ; one frame later...
    }
    Send("{Blind}{" DashKey " down}")       ; ...the dash, with G held
    if !GetKeyState(DashKey, "P")             ; you let go meanwhile: no stuck Q
        Send("{Blind}{" DashKey " up}")
}

DashUp(*) {
    down[DashKey] := false
    Send("{Blind}{" DashKey " up}")
}

; End of the dash breath: G up, then straight back to sprinting if you
; are still holding W (like you do by hand: G up -> W next frame).
EndDash() {
    global dashCycle, sprinting, topUp
    dashCycle := false
    if down.Get(SprintKey, false) {
        ReleaseG()
        Sleep(GapMs)
        sprinting := true
        StartSprint()
    } else {
        topUp := true                       ; you stopped: keep breathing
    }
}

; ---------- Space: no breathing in the air ----------
JumpDown(*) {
    global pauseUntil, topUp
    if down.Get(JumpKey, false)        ; ignore Windows key-repeat
        return
    down[JumpKey] := true
    if ReleaseG()
        Sleep(GapMs)                   ; G up before the jump goes out
    Send("{Blind}{" JumpKey " down}")
    if !GetKeyState(JumpKey, "P")
        Send("{Blind}{" JumpKey " up}")
    pauseUntil := Max(pauseUntil, A_TickCount + AirMs)
    if !sprinting
        topUp := true                  ; after landing, breathe up to ~90%
}

JumpUp(*) {
    down[JumpKey] := false
    Send("{Blind}{" JumpKey " up}")
}

; ---------- M1: fight while breathing ----------
; M1 works WITH G held. Each click keeps you breathing:
;  - holding W (sprinting): W up -> G for 0.5 s after the click -> W again
;    (more clicks keep it going, like a fight combo)
;  - not holding W: breathe up to ~90%
FightDown(*) {
    global topUp, dashCycle, dashEnd, sprinting
    now := A_TickCount
    if dashCycle {
        dashEnd := Max(dashEnd, now + FightBreathMs)
        return
    }
    if sprinting && down.Get(SprintKey, false) {
        if BarAtLeast(BarStop)
            return                     ; bar already high: keep sprinting
        dashEnd := now + FightBreathMs
        dashCycle := true
        sprinting := false
        Send("{Blind}{" SprintKey " up}")
        HoldG()
    } else if !sprinting {
        topUp := true
    }
}

; ---------- F / skills: G up first ----------
ReleaseKeyDown(key, *) {
    if down.Get(key, false)
        return
    down[key] := true
    if ReleaseG()
        Sleep(GapMs)
    Send("{Blind}{" key " down}")
}

ReleaseKeyUp(key, *) {
    global pauseUntil
    down[key] := false
    Send("{Blind}{" key " up}")
    pauseUntil := A_TickCount + ResumeDelay
}

; ---------- Main loop (every 15 ms) ----------
Tick() {
    global topUp, pauseUntil
    now := A_TickCount
    UnstickKeys()
    if dashCycle {
        if !WinActive(RobloxWin) || chatOpen
            || now >= dashEnd || BarAtLeast(BarStop) || now - holdStart > MaxHoldMs
            EndDash()
        else if !GetKeyState(BreathKey)
            HoldG()
        return
    }
    if !WinActive(RobloxWin) || chatOpen || sprinting || ReleaseKeyHeld() || now < pauseUntil {
        ReleaseG()
        return
    }
    if GetKeyState(BreathKey) {
        ; Breathing: stop before the bar is full (it coasts ~4% more).
        if BarAtLeast(BarStop) {
            ReleaseG()
            topUp := false
        } else if (now - holdStart > MaxHoldMs) {
            ReleaseG()                 ; bar not readable? take a break
            topUp := false
            pauseUntil := now + 300
        }
    } else if topUp || !BarAtLeast(BarResume) {
        if BarAtLeast(BarStop)
            topUp := false             ; already high enough
        else
            HoldG()
    }
}

ReleaseKeyHeld() {
    for key in ReleaseKeys
        if down.Get(key, false)
            return true
    return false
}

; ---------- Reading the bar ----------
; Is the bar filled (white) at this level? 0 = bottom, 1 = top.
BarAtLeast(level) {
    try {
        WinGetClientPos(&cx, &cy, &cw, &ch, RobloxWin)
        top := cy + ch * BarTop + BarInset
        bot := cy + ch * BarBottom - BarInset
        x := Round(cx + cw * BarX)
        y := Round(bot - level * (bot - top))
        c := PixelGetColor(x, y)
        return ((c >> 16 & 0xFF) + (c >> 8 & 0xFF) + (c & 0xFF)) / 3 > 150
    }
    return false
}

ShowBar(*) {
    level := 0
    loop 20 {
        if BarAtLeast(A_Index / 20)
            level := A_Index * 5
    }
    ShowTip("Breathing bar: about " level "%")
}

; ---------- Helpers ----------
; Sends the sprint (double-tap W) but never leaves W stuck down: if you
; let go of W while it's being sent, it ends with W up.
StartSprint() {
    if AutoSprint {
        Send("{Blind}{" SprintKey " down}")
        Sleep(TapMs)
        Send("{Blind}{" SprintKey " up}")
        Sleep(TapMs)
    }
    if GetKeyState(SprintKey, "P")
        Send("{Blind}{" SprintKey " down}")
}

; Safety net: if the game thinks W / Q / Space is held but your finger is
; not on it, let it go. This is what stops the character walking alone.
UnstickKeys() {
    global sprinting
    for key in [SprintKey, DashKey, JumpKey] {
        if GetKeyState(key) && !GetKeyState(key, "P") {
            Send("{Blind}{" key " up}")
            down[key] := false
            if (key = SprintKey)
                sprinting := false
        }
    }
}
SetChat(state) {
    global chatOpen
    chatOpen := state
    if state
        ReleaseG()
}

HoldG() {
    global holdStart
    Send("{Blind}{" BreathKey " down}")   ; {Blind}: never touches Shift (shift lock)
    holdStart := A_TickCount
}

; Lets go of G. Returns true if G was actually held.
ReleaseG() {
    if GetKeyState(BreathKey) {
        Send("{Blind}{" BreathKey " up}")
        return true
    }
    return false
}

ShowTip(text) {
    ToolTip(text)
    SetTimer(() => ToolTip(), -1500)
}
