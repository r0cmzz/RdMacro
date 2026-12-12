using System;
using System.Drawing;
using System.Windows.Forms;

namespace RogueDemonMacros.UI
{
    /// <summary>Dark question box in the app's style (instead of the grey Windows one).</summary>
    public sealed class ThemedDialog : Form
    {
        private readonly string title, message;
        private readonly Font titleFont = Theme.Display(15f);
        private readonly Font bodyFont = Theme.Body(9.5f);
        private readonly string icon;

        private ThemedDialog(string title, string message, string yes, string no, string icon)
        {
            this.title = title; this.message = message; this.icon = icon;
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.CenterParent;
            ShowInTaskbar = false;
            BackColor = Theme.Surface;
            DoubleBuffered = true;
            KeyPreview = true;
            Width = Theme.S(460);

            int bodyH;
            using (var g = CreateGraphics())
                bodyH = (int)g.MeasureString(message, bodyFont, Width - Theme.S(92)).Height;
            Height = Theme.S(84) + bodyH + Theme.S(86);

            var yesB = new FlatButton { Style = ButtonStyle.Primary, Text = yes, BackColor = Theme.Surface };
            yesB.SetBounds(Width - Theme.S(24) - Theme.S(170), Height - Theme.S(60), Theme.S(170), Theme.S(36));
            yesB.Click += delegate { DialogResult = DialogResult.Yes; };
            Controls.Add(yesB);
            if (no != null)
            {
                var noB = new FlatButton { Style = ButtonStyle.Ghost, Text = no, BackColor = Theme.Surface };
                noB.SetBounds(yesB.Left - Theme.S(10) - Theme.S(110), yesB.Top, Theme.S(110), Theme.S(36));
                noB.Click += delegate { DialogResult = DialogResult.No; };
                Controls.Add(noB);
            }
        }

        protected override CreateParams CreateParams
        {
            get { var cp = base.CreateParams; cp.ClassStyle |= 0x20000; /* CS_DROPSHADOW */ return cp; }
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (e.KeyCode == Keys.Escape) DialogResult = DialogResult.No;
            if (e.KeyCode == Keys.Enter) DialogResult = DialogResult.Yes;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            Theme.Quality(g);
            g.Clear(Theme.Surface);
            using (var pen = new Pen(Theme.BorderStrong)) g.DrawRectangle(pen, 0, 0, Width - 1, Height - 1);
            using (var b = new SolidBrush(Theme.Red)) g.FillRectangle(b, 0, 0, Width, Theme.S(3));
            float isz = Theme.Sf(22);
            Glyphs.Draw(g, icon, new RectangleF(Theme.Sf(26), Theme.Sf(30), isz, isz), Theme.Amber, Theme.Sf(1.8f));
            using (var b = new SolidBrush(Theme.Text)) g.DrawString(title, titleFont, b, Theme.Sf(62), Theme.Sf(26));
            using (var b = new SolidBrush(Theme.TextMuted))
                g.DrawString(message, bodyFont, b, new RectangleF(Theme.Sf(64), Theme.Sf(66), Width - Theme.Sf(92), Height - Theme.Sf(130)));
        }

        /// <summary>Asks a yes/no question. Returns true for yes.</summary>
        public static bool Ask(IWin32Window owner, string title, string message, string yes, string no)
        {
            using (var d = new ThemedDialog(title, message, yes, no, "warning"))
                return d.ShowDialog(owner) == DialogResult.Yes;
        }

        public static void Tell(IWin32Window owner, string title, string message)
        {
            using (var d = new ThemedDialog(title, message, "OK", null, "warning"))
            {
                if (owner == null) { d.StartPosition = FormStartPosition.CenterScreen; d.ShowInTaskbar = true; d.Text = "RD Macros"; }
                d.ShowDialog(owner);
            }
        }
    }
}
