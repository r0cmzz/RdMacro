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

; M2 AutoClicker: hold the lower side mouse button (Mouse 4) in Roblox = fast right clicks.
SetMouseDelay -1

cps := 20           ; right clicks per second while you hold Mouse 4: fast but human-like (safer)
enabled := false
; Started from the app with /on = on right away (same as pressing F4 once).
if (A_Args.Length && A_Args[1] = "/on")
    enabled := true

; ~ lets F4 / F6 also reach the other macros, so one press pauses / quits all of them.
~F4:: {                     ; pause / resume the macro
    global enabled
    enabled := !enabled
}
~F6::ExitApp                ; quit

; Combat Controls: the app passes the buttons chosen in its Combat Controls window as
; /trigger=<key> /output=<key> (AutoHotkey key names, keyboard keys as vkXX).
; Missing or invalid = the original Mouse 4 / Right Click.
trigger := ArgInput("trigger", "XButton1", false)
output := ArgInput("output", "RButton", true)
; /testinput (automated tests only): simulated presses don't count as "physical", so the
; test build tracks the hold with the trigger's own down / up events instead.
testInput := false
for a in A_Args
    if (a = "/testinput")
        testInput := true
held := false

; The hold button is used only as the trigger inside Roblox (the game doesn't get it), like Mouse 4 was.
; Exceptions: Left Click is passed through (otherwise you couldn't click in Roblox), and so is a trigger
; that is also the output (so the macro's own presses aren't swallowed by its own hotkey).
HotIfWinActive "ahk_exe RobloxPlayerBeta.exe"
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

; One press + release of the input, sent straight to Windows (same call the original used for clicks).
SendTap(k) {
    switch k, "Off" {
        case "LButton":  MouseTap(0x02, 0x04, 0)
        case "RButton":  MouseTap(0x08, 0x10, 0)   ; right down / right up
        case "MButton":  MouseTap(0x20, 0x40, 0)
        case "XButton1": MouseTap(0x80, 0x100, 1)
        case "XButton2": MouseTap(0x80, 0x100, 2)
        case "WheelUp":   DllCall("mouse_event", "UInt", 0x800, "UInt", 0, "UInt", 0, "Int", 120, "UPtr", 0)
        case "WheelDown": DllCall("mouse_event", "UInt", 0x800, "UInt", 0, "UInt", 0, "Int", -120, "UPtr", 0)
        default:
            vk := Integer("0x" SubStr(k, 3)), sc := GetKeySC(k), ext := (sc & 0x100) ? 1 : 0
            DllCall("keybd_event", "UChar", vk, "UChar", sc & 0xFF, "UInt", ext, "UPtr", 0)       ; down
            DllCall("keybd_event", "UChar", vk, "UChar", sc & 0xFF, "UInt", ext | 2, "UPtr", 0)   ; up
    }
}

MouseTap(down, up, data) {
    DllCall("mouse_event", "UInt", down, "UInt", 0, "UInt", 0, "UInt", data, "UPtr", 0)
    DllCall("mouse_event", "UInt", up, "UInt", 0, "UInt", 0, "UInt", data, "UPtr", 0)
}
