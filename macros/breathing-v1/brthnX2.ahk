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

A_HotkeyInterval := 0
#HotIf WinExist("Roblox")
#HotIf WinActive("Roblox")

global suspended := false
global chatting := false

#SuspendExempt
^g:: {
    suspended := true
    Suspend
}

^+g:: {
    ExitApp
}

~/:: {
    global
    if (!suspended & !chatting) {
        chatting := true
        Suspend true
    }
}

~Enter:: {
    global 
    if (!suspended & chatting) {
        chatting := false
        Suspend false
    }
}

~Escape:: {
    global 
    if (!suspended & chatting) {
        chatting := false
        Suspend false
    }
}

~LButton:: {
    global 
    if (!suspended & chatting) {
        chatting := false
        Suspend false
    }
}

#SuspendExempt False
g:: {
    Loop 17 {
        Send "{g down}"
        Sleep 1
        Send "{g up}"
    }
    Send "{g down}"
    Sleep 70
    if (!GetKeyState("g", "P"))
        Send "{g up}"

    KeyWait "g"
    Send "{g up}"
}

; [Rogue Demon Macros] F4 = pause / resume, F6 = quit, same keys as the other
; macros. ~ lets the key reach the other macros too (one press for all).
#HotIf
#SuspendExempt
~F4:: {
    global suspended
    Suspend
    suspended := A_IsSuspended
}
~F6::ExitApp
#SuspendExempt False
