using System;
using System.Drawing;
using System.Windows.Forms;

namespace RogueDemonMacros.UI
{
    /// <summary>
    /// On/off switch. It never flips itself: a click raises <see cref="Requested"/> and the
    /// owner sets <see cref="On"/> from the macro's real state, so it can't show a lie.
    /// </summary>
    public sealed class ToggleSwitch : Canvas
    {
        private readonly Tween knob, hover;
        private bool on, busy;
        private float spin;
        private readonly Timer spinTimer = new Timer { Interval = 16 };

        public event EventHandler Requested;

        public ToggleSwitch()
        {
            Size = new Size(Theme.S(50), Theme.S(28));
            Cursor = Cursors.Hand;
            knob = new Tween(this, 0, 220);
            hover = new Tween(this, 0, 140);
            spinTimer.Tick += delegate { spin = (spin + 9) % 360; Invalidate(); };
            AccessibleRole = AccessibleRole.CheckButton;
        }

        public bool On
        {
            get { return on; }
            set { if (on == value) return; on = value; knob.To(on ? 1 : 0); AccessibleName = on ? "On" : "Off"; }
        }

        /// <summary>Starting/stopping: shows a small spinner in the knob and ignores clicks.</summary>
        public bool Busy
        {
            get { return busy; }
            set { if (busy == value) return; busy = value; spinTimer.Enabled = value; Cursor = value ? Cursors.WaitCursor : Cursors.Hand; Invalidate(); }
        }

        protected override void OnMouseEnter(EventArgs e) { hover.To(1); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hover.To(0); base.OnMouseLeave(e); }

        protected override void OnMouseClick(MouseEventArgs e)
        {
            base.OnMouseClick(e);
            if (e.Button == MouseButtons.Left && !busy && Enabled && Requested != null) Requested(this, EventArgs.Empty);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if ((e.KeyCode == Keys.Space || e.KeyCode == Keys.Enter) && !busy && Requested != null) Requested(this, EventArgs.Empty);
        }

        protected override void Dispose(bool disposing) { if (disposing) spinTimer.Dispose(); base.Dispose(disposing); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            Theme.Quality(g);
            g.Clear(Parent != null ? Parent.BackColor : Theme.Surface);
            float t = knob.Value;
            var track = new RectangleF(1, 1, Width - 2, Height - 2);
            float r = track.Height / 2;

            Color offTrack = Gfx.Mix(Theme.SurfaceRaised, Theme.BorderStrong, hover.Value * 0.6f);
            Color onTrack = Gfx.Mix(Theme.Red, Theme.RedSoft, hover.Value * 0.35f);
            Gfx.FillRound(g, Gfx.Mix(offTrack, onTrack, t), track, r);
            if (t < 0.99f) Gfx.StrokeRound(g, Gfx.Alpha(Theme.BorderStrong, (int)(255 * (1 - t))), Theme.Sf(1), track, r);
            if (!Enabled) Gfx.FillRound(g, Gfx.Alpha(Theme.Bg, 140), track, r);

            float pad = Theme.Sf(4);
            float d = track.Height - pad * 2;
            float x = track.X + pad + (track.Width - pad * 2 - d) * t;
            var k = new RectangleF(x, track.Y + pad, d, d);
            using (var shadow = new SolidBrush(Color.FromArgb(60, 0, 0, 0)))
                g.FillEllipse(shadow, k.X, k.Y + Theme.Sf(1), k.Width, k.Height);
            using (var b = new SolidBrush(Gfx.Mix(Theme.TextMuted, Color.White, t)))
                g.FillEllipse(b, k);
            if (busy)
                using (var p = new Pen(on ? Theme.Red : Theme.Bg, Theme.Sf(2)) { StartCap = System.Drawing.Drawing2D.LineCap.Round, EndCap = System.Drawing.Drawing2D.LineCap.Round })
                {
                    float i = d * 0.24f;
                    g.DrawArc(p, k.X + i, k.Y + i, k.Width - i * 2, k.Height - i * 2, spin, 250);
                }
            if (Focused && ShowFocusCues)
                Gfx.StrokeRound(g, Gfx.Alpha(Theme.Text, 120), Theme.Sf(1), new RectangleF(0, 0, Width - 1, Height - 1), r + 1);
        }
    }

    public enum ButtonStyle { Primary, Outline, Ghost, Icon }

    /// <summary>Flat button with optional icon, hover glide and a disabled look.</summary>
    public sealed class FlatButton : Canvas
    {
        private readonly Tween hover;
        public ButtonStyle Style = ButtonStyle.Outline;
        public string Glyph;
        public Color Accent = Theme.Red;

        public FlatButton()
        {
            hover = new Tween(this, 0, 140);
            Cursor = Cursors.Hand;
            Font = Theme.BodySemi(9f);
            Height = Theme.S(34);
        }

        protected override void OnMouseEnter(EventArgs e) { hover.To(1); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hover.To(0); base.OnMouseLeave(e); }
        protected override void OnEnabledChanged(EventArgs e) { Cursor = Enabled ? Cursors.Hand : Cursors.Default; base.OnEnabledChanged(e); Invalidate(); }
        protected override void OnTextChanged(EventArgs e) { base.OnTextChanged(e); Invalidate(); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            Theme.Quality(g);
            g.Clear(Parent != null ? Parent.BackColor : Theme.Bg);
            float h = hover.Value;
            var r = new RectangleF(0.5f, 0.5f, Width - 1, Height - 1);
            float rad = Theme.Sf(7);
            Color fg;
            switch (Style)
            {
                case ButtonStyle.Primary:
                    Gfx.FillRound(g, Enabled ? Gfx.Mix(Accent, Theme.RedSoft, h * 0.4f) : Theme.SurfaceRaised, r, rad);
                    fg = Enabled ? Color.White : Theme.TextFaint;
                    break;
                case ButtonStyle.Outline:
                    Gfx.FillRound(g, Gfx.Mix(Gfx.Alpha(Accent, 0), Gfx.Alpha(Accent, 28), Enabled ? h : 0), r, rad);
                    Gfx.StrokeRound(g, Enabled ? Gfx.Mix(Gfx.Alpha(Accent, 150), Accent, h) : Theme.Border, Theme.Sf(1), r, rad);
                    fg = Enabled ? Gfx.Mix(Theme.Text, Color.White, h) : Theme.TextFaint;
                    break;
                case ButtonStyle.Ghost:
                    Gfx.FillRound(g, Gfx.Mix(Gfx.Alpha(Theme.SurfaceRaised, 0), Theme.SurfaceRaised, Enabled ? h : 0), r, rad);
                    fg = Enabled ? Gfx.Mix(Theme.TextMuted, Theme.Text, h) : Theme.TextFaint;
                    break;
                default: // Icon (title bar)
                    Color hot = Glyph == "close" ? Theme.Red : Theme.SurfaceRaised;
                    using (var b = new SolidBrush(Gfx.Mix(Gfx.Alpha(hot, 0), hot, h))) g.FillRectangle(b, ClientRectangle);
                    fg = Gfx.Mix(Theme.TextMuted, Color.White, h);
                    break;
            }

            float gs = Theme.Sf(Style == ButtonStyle.Icon ? 14 : 15);
            if (Style == ButtonStyle.Icon)
            {
                Glyphs.Draw(g, Glyph, new RectangleF((Width - gs) / 2, (Height - gs) / 2, gs, gs), fg, Theme.Sf(1.3f));
                return;
            }
            var fmt = StringFormat.GenericTypographic;
            SizeF ts = string.IsNullOrEmpty(Text) ? SizeF.Empty : g.MeasureString(Text, Font, 1000, fmt);
            float gap = Glyph != null && ts.Width > 0 ? Theme.Sf(8) : 0;
            float total = (Glyph != null ? gs : 0) + gap + ts.Width;
            float x = (Width - total) / 2;
            if (Glyph != null)
            {
                Glyphs.Draw(g, Glyph, new RectangleF(x, (Height - gs) / 2, gs, gs), fg, Theme.Sf(1.5f));
                x += gs + gap;
            }
            if (ts.Width > 0)
                using (var b = new SolidBrush(fg)) g.DrawString(Text, Font, b, x, (Height - ts.Height) / 2, fmt);
        }
    }
}
