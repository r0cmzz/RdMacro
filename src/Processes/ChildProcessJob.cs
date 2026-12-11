using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using RogueDemonMacros.Core;

namespace RogueDemonMacros.Processes
{
    /// <summary>
    /// A Windows job object with "kill on close": every macro process is put in it, so if the
    /// app is closed in any way (even killed or crashed) no macro is left running in the background.
    /// </summary>
    public sealed class ChildProcessJob
    {
        private readonly IntPtr handle;

        public ChildProcessJob()
        {
            handle = Native.CreateJobObject(IntPtr.Zero, null);
            if (handle == IntPtr.Zero) return;
            var info = new Native.JOBOBJECT_EXTENDED_LIMIT_INFORMATION();
            info.BasicLimitInformation.LimitFlags = 0x2000; // JOB_OBJECT_LIMIT_KILL_ON_JOB_CLOSE
            Native.SetInformationJobObject(handle, 9 /* ExtendedLimitInformation */, ref info,
                Marshal.SizeOf(typeof(Native.JOBOBJECT_EXTENDED_LIMIT_INFORMATION)));
            // The handle is never closed on purpose: Windows closes it when the app exits,
            // and that is what ends the children.
        }

        public bool Add(Process p)
        {
            if (handle == IntPtr.Zero) return false;
            try { return Native.AssignProcessToJobObject(handle, p.Handle); }
            catch (Exception) { return false; }
        }
    }
}
