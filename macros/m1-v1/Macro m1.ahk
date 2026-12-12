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
; Only inside Roblox: anywhere else the button is completely normal.
RobloxWin := "ahk_exe RobloxPlayerBeta.exe"
HotIfWinActive RobloxWin
Hotkey "~" trigger, OnTrigger
HotIf

OnTrigger(*) {
    global enabled
    if !enabled
        return              ; لو مطفي، الكليك العادي يشتغل (ضغط مطوّل طبيعي)

    ; ضغطتك نفسها توصل للعبة طبيعية، والماكرو ما يرسل ولا شي وأنت ضاغط
    ; (عشان السكل يتشحن وأنت ماسك، وينطلق لما تشيل إصبعك).
    Loop
    {
        ; ننتظر تشيل إصبعك (لين holdMs):
        if !KeyWait(trigger, "T" holdMs / 1000)
        {
            ; ضغط مطوّل: الماكرو ما يتدخل أبداً لين تشيل إصبعك
            KeyWait trigger
            return
        }
        ; نقرة سريعة: بعد ما شلت إصبعك، دفعة نقرات سريعة
        if !SendBurst()
            return          ; الدفعة خلصت (أو طلعت من روبلوكس / وقفته)
        ; [polish] ضغطت من جديد وسط الدفعة: هذي الضغطة ما تضيع، نرجع نشوف
        ; هل هي نقرة سريعة (دفعة جديدة) ولا ضغط مطوّل (ما نتدخل).
    }
}

; Sends the burst. Returns true if you pressed the button again during it
; (that press is then handled by OnTrigger's loop as a new tap or hold).
SendBurst() {
    Loop burst
    {
        if (!enabled || !WinActive(RobloxWin))    ; [polish] only while Roblox is in front
            return false
        if GetKeyState(trigger, "P")              ; ضغطت من جديد؟ وقف الدفعة وخل ضغطتك تمشي
            return true
        SendDown(output)
        ; [polish] You pressed right now (between the check and this click)? Then this
        ; down IS your press: no "up" is sent, so the game sees one unbroken hold.
        if (output = trigger && GetKeyState(trigger, "P"))
            return true
        SendUp(output)
        Sleep 1000 // cps
    }
    return false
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

; The press / release of the input, sent straight to Windows (same call the original used for clicks).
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
