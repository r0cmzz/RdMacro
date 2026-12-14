using System;
using System.Linq;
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
            bool updated = Environment.GetCommandLineArgs().Any(a => string.Equals(a, "/updated", StringComparison.OrdinalIgnoreCase));
            using (var mutex = new Mutex(true, "RogueDemonMacros.SingleInstance", out first))
            {
                if (!first && updated)
                {
                    // Started by the updater: the old version is closing. Wait for it (up to 20 s).
                    try { first = mutex.WaitOne(20000); }
                    catch (AbandonedMutexException) { first = true; }   // it closed without releasing: ours now
                }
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
                try { Updater.CleanUp(cfg.BaseDir); } catch (Exception) { }   // the exe left by the last update
                // Opened from inside a ZIP: Windows unpacks only the exe to a temp folder, so settings and
                // Fast Flag backups would be lost when it closes. Ask to extract first.
                if (cfg.BaseDir.IndexOf(".zip", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    ThemedDialog.Tell(null, "Extract the ZIP first",
                        "RD Macros was opened from inside the ZIP file, so your settings couldn't be kept.\n\nRight-click the ZIP → Extract All, then open " +
                        System.IO.Path.GetFileName(Application.ExecutablePath) + " from the extracted folder.");
                    return;
                }
                // The released exe carries its macros inside it, so it doesn't need a "macros" folder.
                // Only a build without them (from source, without build.ps1) reads them from that folder.
                bool embedded = System.Reflection.Assembly.GetExecutingAssembly().GetManifestResourceNames()
                                      .Any(n => n.StartsWith("RogueDemonMacros.vault.", StringComparison.Ordinal));
                if (!embedded && !System.IO.Directory.Exists(cfg.MacrosDir))
                {
                    ThemedDialog.Tell(null, "The macros folder is missing",
                        "The \"macros\" folder should be next to " + System.IO.Path.GetFileName(Application.ExecutablePath) + ":\n" + cfg.MacrosDir +
                        "\n\nKeep the whole app folder together (download it again if needed).");
                }
                // The scripts live inside this exe; the vault unpacks them to a hidden folder while the app
                // runs and deletes it on exit, so the macros folder has no script files to open or run.
                using (var vault = new Core.ScriptVault(System.Reflection.Assembly.GetExecutingAssembly()))
                {
                    var manager = new MacroManager(cfg, MacroCatalog.Create(cfg), SynchronizationContext.Current, vault);
                    using (var logo = LoadLogo())
                    {
                        var form = new MainForm(cfg, manager, logo);
                        if (updated) form.Shown += delegate { form.Notice("Updated to version " + AppConfig.AppVersion + "."); };
                        Application.Run(form);
                    }
                }
            }
        }

        /// <summary>The app logo is built into the exe; it is pre-scaled once for crisp drawing.</summary>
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
