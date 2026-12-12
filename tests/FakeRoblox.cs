// Test double for the game window: a black window titled "Roblox", run as
// RobloxPlayerBeta.exe so the macros' window checks match it. It logs every key
// and mouse button it receives to the file given as the first argument.
using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

internal sealed class FakeRoblox : Form
{
    private readonly StreamWriter log;
    private readonly Stopwatch clock = Stopwatch.StartNew();

    private FakeRoblox(string path)
    {
        Text = "Roblox";
        BackColor = Color.Black;
        StartPosition = FormStartPosition.Manual;
        Location = new Point(120, 120);
        ClientSize = new Size(900, 560);
        KeyPreview = true;
        TopMost = true;
        log = new StreamWriter(new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.ReadWrite)) { AutoFlush = true };
    }

    private void Log(string s) { log.WriteLine(clock.ElapsedMilliseconds + " " + s); }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData) { return false; }
    protected override void OnKeyDown(KeyEventArgs e) { Log("kdown " + e.KeyCode); e.Handled = true; }
    protected override void OnKeyUp(KeyEventArgs e) { Log("kup " + e.KeyCode); e.Handled = true; }
    protected override void OnMouseDown(MouseEventArgs e) { Log("mdown " + e.Button); }
    protected override void OnMouseUp(MouseEventArgs e) { Log("mup " + e.Button); }
    protected override void OnMouseWheel(MouseEventArgs e) { Log(e.Delta > 0 ? "wheel up" : "wheel down"); }

    [STAThread]
    private static void Main(string[] args)
    {
        Application.Run(new FakeRoblox(args[0]));
    }
}
