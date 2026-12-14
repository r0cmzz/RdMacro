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

; Block: like Original Macro V1, but for the block key (F).
;   Quick tap  -> your F reaches the game, then a burst of fast F presses after you lift your finger.
;   Long press -> nothing extra: the game gets your real hold (block stays held).
;   A press during the burst stops it and counts as a new tap / hold (never lost, never breaks a hold).
;   Only while Roblox is in front, and never while the chat is open (no "fffff" in chat).
;   F4 = pause / resume, F6 = quit (same keys as the other macros).
SetKeyDelay -1
SetMouseDelay -1

cps := 120          ; presses per second in the burst
burst := 10         ; presses after each quick tap
holdMs := 200       ; a press longer than this = hold: the macro does nothing
enabled := false
chatOpen := false
; Started from the app with /on = armed right away (same as pressing F4 once).
if (A_Args.Length && A_Args[1] = "/on")
    enabled := true

; ~ lets F4 / F6 also reach the other macros, so one press pauses / quits all of them.
~F4:: {
    global enabled
    enabled := !enabled
}
~F6::ExitApp

; Combat Controls: the app passes the keys chosen in its Combat settings window as
; /trigger=<key> /output=<key> (AutoHotkey key names, keyboard keys as vkXX).
; Missing or invalid = F.
trigger := ArgInput("trigger", "vk46", false)
output := ArgInput("output", "vk46", true)

RobloxWin := "ahk_exe RobloxPlayerBeta.exe"
HotIfWinActive RobloxWin
; Chat: keys still reach the game (~). While it's open the macro does nothing.
Hotkey "~/", (*) => SetChat(true)
Hotkey "~Enter", (*) => SetChat(false)
Hotkey "~Escape", (*) => SetChat(false)
if (trigger != "LButton")
    Hotkey "~LButton", (*) => SetChat(false)   ; clicking back into the game closes the chat box
; Your key always reaches the game too (~).
Hotkey "~" trigger, OnTrigger
HotIf

SetChat(state) {
    global chatOpen
    chatOpen := state
}

OnTrigger(*) {
    if (!enabled || chatOpen)
        return
    Loop
    {
        ; Wait for you to lift your finger (up to holdMs).
        if !KeyWait(trigger, "T" holdMs / 1000)
        {
            KeyWait trigger     ; long press (block held): do nothing until you let go
            return
        }
        ; Quick tap: burst after you lifted your finger.
        if !SendBurst()
            return
        ; You pressed again during the burst: that press is handled here as a new tap or hold.
    }
}

; Sends the burst. Returns true if you pressed the key again during it.
SendBurst() {
    Loop burst
    {
        if (!enabled || chatOpen || !WinActive(RobloxWin))
            return false
        if GetKeyState(trigger, "P")
            return true
        SendDown(output)
        ; You pressed right now? Then this down IS your press: no "up", so the hold isn't broken.
        if (output = trigger && GetKeyState(trigger, "P"))
            return true
        SendUp(output)
        Sleep 1000 // cps
    }
    return false
}

; ---- Combat Controls helpers (same as Original Macro V1) ----

; Reads /name=<input> from the command line. Falls back to def if missing or not usable.
ArgInput(name, def, allowWheel) {
    for a in A_Args
        if RegExMatch(a, "i)^/" name "=(.+)$", &m)
            return ValidInput(m[1], allowWheel) ? m[1] : def
    return def
}

ValidInput(k, allowWheel) {
    if (k ~= "i)^(LButton|RButton|MButton|XButton1|XButton2)$")
        return true
    if (k ~= "i)^(WheelUp|WheelDown)$")
        return allowWheel
    if !(k ~= "i)^vk[0-9A-F]{2}$")
        return false
    vk := Integer("0x" SubStr(k, 3))
    return vk >= 0x08 && vk <= 0xFE && vk != 0x73 && vk != 0x75 && vk != 0x1B   ; not F4 / F6 / Esc
}

; The press / release of the input, sent straight to Windows.
; A scroll has no release: it is sent once, on the "down".
SendDown(k) => SendInput1(k, true)
SendUp(k) => SendInput1(k, false)

SendInput1(k, down) {
    switch k, "Off" {
        case "LButton":  MouseEv(down ? 0x02 : 0x04, 0)
        case "RButton":  MouseEv(down ? 0x08 : 0x10, 0)
        case "MButton":  MouseEv(down ? 0x20 : 0x40, 0)
        case "XButton1": MouseEv(down ? 0x80 : 0x100, 1)
        case "XButton2": MouseEv(down ? 0x80 : 0x100, 2)
        case "WheelUp":   (down && DllCall("mouse_event", "UInt", 0x800, "UInt", 0, "UInt", 0, "Int", 120, "UPtr", 0))
        case "WheelDown": (down && DllCall("mouse_event", "UInt", 0x800, "UInt", 0, "UInt", 0, "Int", -120, "UPtr", 0))
        default:
            vk := Integer("0x" SubStr(k, 3)), sc := GetKeySC(k), ext := (sc & 0x100) ? 1 : 0
            DllCall("keybd_event", "UChar", vk, "UChar", sc & 0xFF, "UInt", down ? ext : ext | 2, "UPtr", 0)
    }
}

MouseEv(flag, data) {
    DllCall("mouse_event", "UInt", flag, "UInt", 0, "UInt", 0, "UInt", data, "UPtr", 0)
}
