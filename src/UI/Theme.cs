using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Windows.Forms;

namespace RogueDemonMacros.UI
{
    /// <summary>Colors, fonts and sizes. Red/black/white come from the Rogue Demon logo.</summary>
    public static class Theme
    {
        public static readonly Color Bg = Color.FromArgb(11, 11, 13);
        public static readonly Color Sidebar = Color.FromArgb(16, 16, 19);
        public static readonly Color Surface = Color.FromArgb(22, 22, 26);
        public static readonly Color SurfaceHover = Color.FromArgb(27, 27, 32);
        public static readonly Color SurfaceRaised = Color.FromArgb(32, 32, 38);
        public static readonly Color Border = Color.FromArgb(38, 38, 45);
        public static readonly Color BorderStrong = Color.FromArgb(56, 56, 64);

        public static readonly Color Red = Color.FromArgb(237, 28, 36);     // logo red
        public static readonly Color RedSoft = Color.FromArgb(255, 77, 84);
        public static readonly Color RedDeep = Color.FromArgb(70, 14, 18);

        public static readonly Color Text = Color.FromArgb(244, 244, 245);
        public static readonly Color TextMuted = Color.FromArgb(160, 160, 170);
        public static readonly Color TextFaint = Color.FromArgb(98, 98, 108);
        public static readonly Color Amber = Color.FromArgb(245, 166, 35);
        public static readonly Color Green = Color.FromArgb(52, 199, 120);

        private static float scale = 1f;
        public static float ScaleFactor { get { return scale; } }

        public static void Init(Control c)
        {
            using (var g = c.CreateGraphics()) scale = g.DpiX / 96f;
        }

        /// <summary>Pixels at the current screen scale.</summary>
        public static int S(float v) { return (int)Math.Round(v * scale); }
        public static float Sf(float v) { return v * scale; }

        // Fonts: sizes are in points, Windows applies screen scale itself.
        public static Font Display(float size) { return MakeFont("Bahnschrift SemiBold Condensed", size, FontStyle.Regular, "Segoe UI Semibold"); }
        public static Font DisplayBold(float size) { return MakeFont("Bahnschrift", size, FontStyle.Bold, "Segoe UI Black"); }
        public static Font Body(float size) { return MakeFont("Segoe UI", size, FontStyle.Regular, "Arial"); }
        public static Font BodySemi(float size) { return MakeFont("Segoe UI Semibold", size, FontStyle.Regular, "Arial"); }
        public static Font Mono(float size) { return MakeFont("Cascadia Mono", size, FontStyle.Regular, "Consolas"); }

        private static Font MakeFont(string family, float size, FontStyle style, string fallback)
        {
            try
            {
                using (var ff = new FontFamily(family)) { }
                return new Font(family, size, style, GraphicsUnit.Point);
            }
            catch (ArgumentException)
            {
                return new Font(fallback, size, style, GraphicsUnit.Point);
            }
        }

        public static void Quality(Graphics g)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
        }
    }

    /// <summary>Small drawing helpers.</summary>
    public static class Gfx
    {
        public static GraphicsPath Round(RectangleF r, float radius)
        {
            var p = new GraphicsPath();
            float d = Math.Min(radius * 2, Math.Min(r.Width, r.Height));
            if (d <= 0.5f) { p.AddRectangle(r); return p; }
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }

        public static void FillRound(Graphics g, Color c, RectangleF r, float radius)
        {
            using (var p = Round(r, radius)) using (var b = new SolidBrush(c)) g.FillPath(b, p);
        }

        public static void StrokeRound(Graphics g, Color c, float width, RectangleF r, float radius)
        {
            using (var p = Round(r, radius)) using (var pen = new Pen(c, width)) g.DrawPath(pen, p);
        }

        public static Color Mix(Color a, Color b, float t)
        {
            t = Math.Max(0, Math.Min(1, t));
            return Color.FromArgb(
                (int)(a.A + (b.A - a.A) * t), (int)(a.R + (b.R - a.R) * t),
                (int)(a.G + (b.G - a.G) * t), (int)(a.B + (b.B - a.B) * t));
        }

        public static Color Alpha(Color c, int a) { return Color.FromArgb(Math.Max(0, Math.Min(255, a)), c); }

        /// <summary>Draws text with extra spacing between letters (for small caps labels).</summary>
        public static float DrawSpaced(Graphics g, string s, Font f, Color c, float x, float y, float spacing)
        {
            using (var b = new SolidBrush(c))
            {
                var fmt = StringFormat.GenericTypographic;
                foreach (char ch in s)
                {
                    string t = ch.ToString();
                    g.DrawString(t, f, b, x, y, fmt);
                    float w = ch == ' ' ? g.MeasureString("n", f, 1000, fmt).Width * 0.6f : g.MeasureString(t, f, 1000, fmt).Width;
                    x += w + spacing;
                }
            }
            return x - spacing;
        }

        public static float MeasureSpaced(Graphics g, string s, Font f, float spacing)
        {
            var fmt = StringFormat.GenericTypographic;
            float x = 0;
            foreach (char ch in s)
                x += (ch == ' ' ? g.MeasureString("n", f, 1000, fmt).Width * 0.6f : g.MeasureString(ch.ToString(), f, 1000, fmt).Width) + spacing;
            return x - spacing;
        }

        public static float Ease(float t) { t = Math.Max(0, Math.Min(1, t)); return 1 - (float)Math.Pow(1 - t, 3); }
    }

    /// <summary>
    /// A value that glides to its target (toggle knobs, hover glows, borders).
    /// One shared 60 fps timer drives all of them and stops when nothing moves.
    /// </summary>
    public sealed class Tween
    {
        private static readonly Timer timer = new Timer { Interval = 15 };
        private static readonly System.Collections.Generic.List<Tween> moving = new System.Collections.Generic.List<Tween>();
        static Tween() { timer.Tick += delegate { Step(); }; }

        private readonly Control owner;
        private readonly float durationMs;
        private float from, to;
        private DateTime start;
        public float Value { get; private set; }
        public float Target { get { return to; } }

        public Tween(Control owner, float initial, float durationMs)
        {
            this.owner = owner; this.durationMs = durationMs;
            Value = from = to = initial;
        }

        public void To(float target)
        {
            if (Math.Abs(target - to) < 0.0001f) return;
            from = Value; to = target; start = DateTime.Now;
            if (!moving.Contains(this)) moving.Add(this);
            if (!timer.Enabled) timer.Start();
        }

        public void Jump(float v) { from = to = Value = v; moving.Remove(this); }

        private static void Step()
        {
            for (int i = moving.Count - 1; i >= 0; i--)
            {
                var t = moving[i];
                float k = (float)(DateTime.Now - t.start).TotalMilliseconds / t.durationMs;
                t.Value = t.from + (t.to - t.from) * Gfx.Ease(k);
                if (k >= 1) { t.Value = t.to; moving.RemoveAt(i); }
                if (!t.owner.IsDisposed) t.owner.Invalidate();
            }
            if (moving.Count == 0) timer.Stop();
        }
    }

    /// <summary>Base for every custom-painted control: double-buffered, no flicker.</summary>
    public class Canvas : Control
    {
        public Canvas()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Theme.Bg;
        }
    }
}
