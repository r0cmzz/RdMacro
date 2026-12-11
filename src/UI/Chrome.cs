using System;
using System.Drawing;
using System.Windows.Forms;
using RogueDemonMacros.Core;

namespace RogueDemonMacros.UI
{
    /// <summary>Custom title bar: drag to move, breadcrumb, minimize and close.</summary>
    public sealed class TitleBar : Canvas
    {
        public readonly FlatButton MinButton = new FlatButton { Style = ButtonStyle.Icon, Glyph = "minimize" };
        public readonly FlatButton CloseButton = new FlatButton { Style = ButtonStyle.Icon, Glyph = "close" };
        private readonly Font font = Theme.Body(8.5f);
        private readonly Font fontStrong = Theme.BodySemi(8.5f);
        public string Crumb = "";

        public TitleBar()
        {
            BackColor = Theme.Bg;
            Height = Theme.S(40);
            foreach (var b in new[] { MinButton, CloseButton })
            {
                b.BackColor = Theme.Bg;
                b.Size = new Size(Theme.S(46), Height);
                Controls.Add(b);
            }
            new ToolTip().SetToolTip(MinButton, "Minimize (macros keep running)");
            new ToolTip().SetToolTip(CloseButton, "Close (stops all macros)");
        }

        protected override void OnLayout(LayoutEventArgs e)
        {
            base.OnLayout(e);
            CloseButton.Location = new Point(Width - CloseButton.Width, 0);
            MinButton.Location = new Point(CloseButton.Left - MinButton.Width, 0);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left) return;
            Native.ReleaseCapture();
            Native.SendMessage(FindForm().Handle, Native.WM_NCLBUTTONDOWN, (IntPtr)Native.HTCAPTION, IntPtr.Zero);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            Theme.Quality(g);
            g.Clear(Theme.Bg);
            float x = Theme.Sf(36);
            float y = (Height - font.GetHeight(g)) / 2;
            var fmt = StringFormat.GenericTypographic;
            using (var b = new SolidBrush(Theme.TextFaint))
            {
                g.DrawString("Rogue Demon Macros", font, b, x, y, fmt);
                x += g.MeasureString("Rogue Demon Macros", font, 1000, fmt).Width + Theme.Sf(10);
                g.DrawString("/", font, b, x, y, fmt);
                x += Theme.Sf(16);
            }
            using (var b = new SolidBrush(Theme.TextMuted)) g.DrawString(Crumb, fontStrong, b, x, y, fmt);
        }
    }

    public enum ToastKind { Info, Success, Error }

    /// <summary>Short message that slides up at the bottom of the page and fades away.</summary>
    public sealed class Toast : Canvas
    {
        private readonly Tween show;
        private readonly Timer hideTimer = new Timer();
        private readonly Font font = Theme.BodySemi(9f);
        private string text = "";
        private ToastKind kind;
        private int baseTop;

        public Toast()
        {
            BackColor = Theme.Bg;
            Visible = false;
            show = new Tween(this, 0, 260);
            hideTimer.Tick += delegate { hideTimer.Stop(); show.To(0); };
        }

        public void Show(string message, ToastKind k, Control host)
        {
            text = message;
            kind = k;
            using (var g = CreateGraphics())
            {
                float maxW = host.Width - Theme.Sf(160);
                SizeF ts = g.MeasureString(text, font, (int)(maxW - Theme.Sf(64)));
                Width = (int)Math.Min(maxW, ts.Width + Theme.Sf(70));
                Height = (int)(ts.Height + Theme.Sf(24));
            }
            Left = (host.Width - Width) / 2;
            baseTop = host.Height - Height - Theme.S(10);
            using (var path = Gfx.Round(new RectangleF(0, 0, Width, Height), Theme.Sf(10)))
            {
                var old = Region;
                Region = new Region(path);   // real rounded corners, no square edges over the page
                if (old != null) old.Dispose();
            }
            Top = baseTop + Theme.S(16);
            Visible = true;
            BringToFront();
            show.Jump(0);
            show.To(1);
            hideTimer.Stop();
            hideTimer.Interval = k == ToastKind.Error ? 7000 : 3600;
            hideTimer.Start();
            Invalidate();
        }

        protected override void OnClick(EventArgs e) { base.OnClick(e); hideTimer.Stop(); show.To(0); }

        protected override void OnPaint(PaintEventArgs e)
        {
            float t = show.Value;
            int top = baseTop + (int)(Theme.S(16) * (1 - t));
            if (Top != top) Top = top;
            if (t <= 0.01f && show.Target == 0) { Visible = false; return; }

            var g = e.Graphics;
            Theme.Quality(g);
            g.Clear(Parent != null ? Parent.BackColor : Theme.Bg);
            Color accent = kind == ToastKind.Error ? Theme.Amber : (kind == ToastKind.Success ? Theme.Red : Theme.TextMuted);
            var r = new RectangleF(0.5f, 0.5f, Width - 1, Height - 1);
            Color bg = Gfx.Mix(Theme.Bg, Theme.SurfaceRaised, t);
            Gfx.FillRound(g, bg, r, Theme.Sf(10));
            Gfx.StrokeRound(g, Gfx.Mix(Theme.Bg, Gfx.Mix(Theme.BorderStrong, accent, 0.45f), t), Theme.Sf(1), r, Theme.Sf(10));
            float isz = Theme.Sf(15);
            string icon = kind == ToastKind.Error ? "warning" : (kind == ToastKind.Success ? "check" : "info");
            Glyphs.Draw(g, icon, new RectangleF(Theme.Sf(16), (Height - isz) / 2, isz, isz), Gfx.Mix(bg, accent, t), Theme.Sf(1.6f));
            using (var b = new SolidBrush(Gfx.Mix(bg, Theme.Text, t)))
                g.DrawString(text, font, b, new RectangleF(Theme.Sf(42), Theme.Sf(12), Width - Theme.Sf(58), Height - Theme.Sf(18)));
        }

        protected override void Dispose(bool disposing) { if (disposing) hideTimer.Dispose(); base.Dispose(disposing); }
    }

    /// <summary>
    /// Category switch animation: the new page slides up a little and fades in over a
    /// snapshot of the old one, then this overlay goes away.
    /// </summary>
    public sealed class PageTransition : Canvas
    {
        private Bitmap from, to;
        private readonly Tween t;

        public PageTransition()
        {
            t = new Tween(this, 0, 240);
            Visible = false;
        }

        public void Run(Control oldPage, Control newPage)
        {
            FreeBitmaps();
            from = Snap(oldPage);
            to = Snap(newPage);
            Bounds = newPage.Bounds;
            Visible = true;
            BringToFront();
            t.Jump(0);
            t.To(1);
        }

        private static Bitmap Snap(Control c)
        {
            var b = new Bitmap(Math.Max(1, c.Width), Math.Max(1, c.Height));
            c.DrawToBitmap(b, new Rectangle(0, 0, b.Width, b.Height));
            return b;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            if (from == null || to == null) return;
            float k = t.Value;
            g.DrawImageUnscaled(from, 0, 0);
            var cm = new System.Drawing.Imaging.ColorMatrix { Matrix33 = k };
            using (var ia = new System.Drawing.Imaging.ImageAttributes())
            {
                ia.SetColorMatrix(cm);
                int dy = (int)(Theme.Sf(14) * (1 - k));
                g.DrawImage(to, new Rectangle(0, dy, to.Width, to.Height), 0, 0, to.Width, to.Height, GraphicsUnit.Pixel, ia);
            }
            if (k >= 1 && t.Target == 1) { Visible = false; BeginInvoke((Action)FreeBitmaps); }
        }

        private void FreeBitmaps()
        {
            if (from != null) { from.Dispose(); from = null; }
            if (to != null) { to.Dispose(); to = null; }
        }

        protected override void Dispose(bool disposing) { if (disposing) FreeBitmaps(); base.Dispose(disposing); }
    }
}
