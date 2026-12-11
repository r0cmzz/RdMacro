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

#HotIf WinActive("ahk_exe RobloxPlayerBeta.exe")

~LButton:: {
    global enabled
    if !enabled
        return              ; لو مطفي، الكليك العادي يشتغل (ضغط مطوّل طبيعي)

    ; ضغطتك نفسها توصل للعبة طبيعية، والماكرو ما يرسل ولا شي وأنت ضاغط
    ; (عشان السكل يتشحن وأنت ماسك، وينطلق لما تشيل إصبعك).
    ; ننتظر تشيل إصبعك (لين holdMs):
    if !KeyWait("LButton", "T" holdMs / 1000)
    {
        ; ضغط مطوّل: الماكرو ما يتدخل أبداً لين تشيل إصبعك
        KeyWait "LButton"
        return
    }

    ; نقرة سريعة: بعد ما شلت إصبعك، دفعة نقرات سريعة
    Loop burst
    {
        if (!enabled || GetKeyState("LButton", "P"))   ; ضغطت من جديد؟ وقف الدفعة وخل ضغطتك تمشي
            break
        DllCall("mouse_event", "UInt", 0x02, "UInt", 0, "UInt", 0, "UInt", 0, "UPtr", 0) ; Down
        DllCall("mouse_event", "UInt", 0x04, "UInt", 0, "UInt", 0, "UInt", 0, "UPtr", 0) ; Up
        Sleep 1000 // cps
    }
}

#HotIf
