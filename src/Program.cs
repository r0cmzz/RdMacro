using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Threading;
using System.Windows.Forms;
using RogueDemonMacros.Config;
using RogueDemonMacros.Core;
using RogueDemonMacros.Macros;
using RogueDemonMacros.Processes;
using RogueDemonMacros.UI;

namespace RogueDemonMacros
{
    internal static class Program
    {
        [STAThread]
        private static void Main()
        {
            bool first;
            using (var mutex = new Mutex(true, "RogueDemonMacros.SingleInstance", out first))
            {
                if (!first)
                {
                    // Already open: bring that window up instead of starting a second app.
                    IntPtr h = Native.FindWindow(null, AppConfig.WindowTitle);
                    if (h != IntPtr.Zero)
                    {
                        if (Native.IsIconic(h)) Native.ShowWindow(h, Native.SW_RESTORE);
                        Native.SetForegroundWindow(h);
                    }
                    return;
                }

                Native.SetProcessDPIAware();
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Application.ThreadException += (s, e) => ReportCrash(e.Exception);
                AppDomain.CurrentDomain.UnhandledException += (s, e) => ReportCrash(e.ExceptionObject as Exception);

                using (var probe = new Form()) Theme.Init(probe);
                // Gives the UI thread a sync context before any macro event can fire.
                SynchronizationContext.SetSynchronizationContext(new WindowsFormsSynchronizationContext());

                var cfg = AppConfig.Load(AppDomain.CurrentDomain.BaseDirectory);
                var manager = new MacroManager(cfg, MacroCatalog.Create(cfg), SynchronizationContext.Current);
                using (var logo = LoadLogo())
                    Application.Run(new MainForm(cfg, manager, logo));
            }
        }

        /// <summary>The Rogue Demon logo is built into the exe; it is pre-scaled once for crisp drawing.</summary>
        internal static Bitmap LoadLogo()
        {
            int size = Theme.S(132) * 2;
            var stream = typeof(Program).Assembly.GetManifestResourceStream("RogueDemonMacros.logo.png");
            if (stream == null) return new Bitmap(1, 1);
            using (stream)
            using (var src = new Bitmap(stream))
            {
                int h = size * src.Height / src.Width;
                var dst = new Bitmap(size, h);
                using (var g = Graphics.FromImage(dst))
                {
                    g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                    g.DrawImage(src, 0, 0, size, h);
                }
                return dst;
            }
        }

        private static void ReportCrash(Exception ex)
        {
            try
            {
                System.IO.File.AppendAllText(System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "error.log"),
                    DateTime.Now + "  " + ex + "\r\n\r\n");
                MessageBox.Show("Something went wrong:\n\n" + (ex == null ? "unknown error" : ex.Message) +
                                "\n\nDetails were saved to error.log.", AppConfig.WindowTitle, MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            catch (Exception) { }
        }
    }
}
