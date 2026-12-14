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

; AutoClicker: hold the side button (default Mouse 5) in Roblox = very fast clicks.
; Used to escape combos. Only inside Roblox; the button is normal everywhere else.
SetMouseDelay -1
SetKeyDelay -1

cps := 20           ; clicks per second while held: a fast but human-like rate (safer)
enabled := false
if (A_Args.Length && A_Args[1] = "/on")
    enabled := true

trigger := ArgInput("trigger", "XButton2", false)   ; default Mouse 5
output := ArgInput("output", "LButton", true)        ; default Left Click

; Simulated presses don't count as "physical", so the test build follows the trigger's up event.
testInput := false
for a in A_Args
    if (a = "/testinput")
        testInput := true
held := false

; ~ lets F4 / F6 also reach the other macros, so one press pauses / quits all of them.
~F4:: {
    global enabled
    enabled := !enabled
}
~F6::ExitApp

RobloxWin := "ahk_exe RobloxPlayerBeta.exe"
HotIfWinActive RobloxWin
; The hold button is the trigger only (the game doesn't get it), like the AutoClicker was.
; Exceptions: Left Click passes through (so you can still click in Roblox), and a trigger that is
; also the output passes through (so the clicker's own presses aren't swallowed by its hotkey).
Hotkey ((trigger = "LButton" || trigger = output) ? "~" : "") trigger, OnTrigger
if testInput
    Hotkey "~" trigger " up", OnTriggerUp
HotIf

OnTriggerUp(*) {
    global held
    held := false
}

OnTrigger(*) {
    global enabled, held
    if !enabled
        return
    held := true
    while (enabled && (testInput ? held : GetKeyState(trigger, "P")))
    {
        SendTap(output)
        Sleep 1000 // cps
    }
}

; ---- Combat Controls helpers ----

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

SendTap(k) {
    switch k, "Off" {
        case "LButton":  MouseTap(0x02, 0x04, 0)
        case "RButton":  MouseTap(0x08, 0x10, 0)
        case "MButton":  MouseTap(0x20, 0x40, 0)
        case "XButton1": MouseTap(0x80, 0x100, 1)
        case "XButton2": MouseTap(0x80, 0x100, 2)
        case "WheelUp":   DllCall("mouse_event", "UInt", 0x800, "UInt", 0, "UInt", 0, "Int", 120, "UPtr", 0)
        case "WheelDown": DllCall("mouse_event", "UInt", 0x800, "UInt", 0, "UInt", 0, "Int", -120, "UPtr", 0)
        default:
            vk := Integer("0x" SubStr(k, 3)), sc := GetKeySC(k), ext := (sc & 0x100) ? 1 : 0
            DllCall("keybd_event", "UChar", vk, "UChar", sc & 0xFF, "UInt", ext, "UPtr", 0)
            DllCall("keybd_event", "UChar", vk, "UChar", sc & 0xFF, "UInt", ext | 2, "UPtr", 0)
    }
}

MouseTap(down, up, data) {
    DllCall("mouse_event", "UInt", down, "UInt", 0, "UInt", 0, "UInt", data, "UPtr", 0)
    DllCall("mouse_event", "UInt", up, "UInt", 0, "UInt", 0, "UInt", data, "UPtr", 0)
}
