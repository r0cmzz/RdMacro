#Requires AutoHotkey v2.0
#SingleInstance Force
; Original Macro V1, written for AutoHotkey v2 (same behavior as the v1 script).
SetMouseDelay -1

cps := 120
burst := 10     ; كم نقرة يرسل الماكرو بعد كل نقرة سريعة
holdMs := 200   ; ضغط أطول من كذا (بالملي ثانية) = ضغط مطوّل: الماكرو ما يتدخل أبداً
enabled := false
; [Rogue Demon Macros] started from the app with /on = armed right away
; (same as pressing F4 once). F4 still pauses / resumes it in game.
if (A_Args.Length && A_Args[1] = "/on")
    enabled := true

; [Rogue Demon Macros] ~ lets F4 / F6 also reach the other macros, so one press
; pauses / quits all of them together.
~F4:: {                     ; تشغيل / إيقاف الماكرو
    global enabled
    enabled := !enabled
}
~F6::ExitApp                ; خروج نهائي

; [Rogue Demon Macros] Combat Controls: the app passes the buttons chosen in its
; Combat Controls window as /trigger=<key> /output=<key> (AutoHotkey key names,
; keyboard keys as vkXX). Missing or invalid = the original Left Click.
trigger := ArgInput("trigger", "LButton", false)
output := ArgInput("output", "LButton", true)

; The tap button always reaches the game too (~), same as the original ~LButton.
HotIfWinActive "ahk_exe RobloxPlayerBeta.exe"
Hotkey "~" trigger, OnTrigger
HotIf

OnTrigger(*) {
    global enabled
    if !enabled
        return              ; لو مطفي، الكليك العادي يشتغل (ضغط مطوّل طبيعي)

    ; ضغطتك نفسها توصل للعبة طبيعية، والماكرو ما يرسل ولا شي وأنت ضاغط
    ; (عشان السكل يتشحن وأنت ماسك، وينطلق لما تشيل إصبعك).
    ; ننتظر تشيل إصبعك (لين holdMs):
    if !KeyWait(trigger, "T" holdMs / 1000)
    {
        ; ضغط مطوّل: الماكرو ما يتدخل أبداً لين تشيل إصبعك
        KeyWait trigger
        return
    }

    ; نقرة سريعة: بعد ما شلت إصبعك، دفعة نقرات سريعة
    Loop burst
    {
        if (!enabled || GetKeyState(trigger, "P"))   ; ضغطت من جديد؟ وقف الدفعة وخل ضغطتك تمشي
            break
        SendTap(output)
        Sleep 1000 // cps
    }
}

; ---- [Rogue Demon Macros] Combat Controls helpers ----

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
        case "RButton":  MouseTap(0x08, 0x10, 0)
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
    DllCall("mouse_event", "UInt", down, "UInt", 0, "UInt", 0, "UInt", data, "UPtr", 0) ; Down
    DllCall("mouse_event", "UInt", up, "UInt", 0, "UInt", 0, "UInt", data, "UPtr", 0)   ; Up
}
