using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using RogueDemonMacros.Config;
using RogueDemonMacros.Core;
using RogueDemonMacros.Macros;
using RogueDemonMacros.Processes;

namespace RogueDemonMacros.UI
{
    /// <summary>A category in the sidebar: icon, name, and which version (if any) is running.</summary>
    public sealed class NavItem : Canvas
    {
        public readonly MacroCategory Category;
        private readonly Tween hover, select, live;
        private bool selected;
        private string runningLabel;   // "V2 ON" or null
        private readonly Font titleFont = Theme.Display(14.5f);
        private readonly Font subFont = Theme.Body(8f);
        private readonly Font pillFont = Theme.BodySemi(7f);

        public NavItem(MacroCategory cat)
        {
            Category = cat;
            BackColor = Theme.Sidebar;
            Height = Theme.S(56);
            Cursor = Cursors.Hand;
            hover = new Tween(this, 0, 150);
            select = new Tween(this, 0, 220);
            live = new Tween(this, 0, 220);
            AccessibleRole = AccessibleRole.PageTab;
            AccessibleName = cat.Title;
        }

        public bool Selected
        {
            get { return selected; }
            set { selected = value; select.To(value ? 1 : 0); }
        }

        public void SetRunning(MacroRunner r)
        {
            SetStatus(r == null ? null : r.Def.NavText + " ON");
        }

        /// <summary>Show the ON / OFF status on the right (off for Settings).</summary>
        public bool ShowStatus = true;

        /// <summary>Text under the title (default "N versions").</summary>
        public string Subtitle;

        /// <summary>Pill text when something is on (null = OFF).</summary>
        public void SetStatus(string onLabel)
        {
            if (onLabel == runningLabel) return;
            runningLabel = onLabel;
            live.To(onLabel == null ? 0 : 1);
            Invalidate();
        }

        protected override void OnMouseEnter(EventArgs e) { hover.To(1); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hover.To(0); base.OnMouseLeave(e); }
        protected override void OnGotFocus(EventArgs e) { hover.To(1); base.OnGotFocus(e); }
        protected override void OnLostFocus(EventArgs e) { hover.To(0); base.OnLostFocus(e); }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (e.KeyCode == Keys.Space || e.KeyCode == Keys.Enter) OnClick(EventArgs.Empty);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            Theme.Quality(g);
            g.Clear(Theme.Sidebar);
            float s = select.Value, h = hover.Value, lv = live.Value;
            var r = new RectangleF(Theme.Sf(12), Theme.Sf(2), Width - Theme.Sf(24), Height - Theme.Sf(4));

            // Hover: a faint surface. Selected: a red wash fading to the right + a red bar on the left.
            if (h > 0.01f && s < 0.99f)
                Gfx.FillRound(g, Gfx.Alpha(Theme.Surface, (int)(255 * h * (1 - s))), r, Theme.Sf(10));
            if (s > 0.01f)
            {
                using (var path = Gfx.Round(r, Theme.Sf(10)))
                using (var lg = new LinearGradientBrush(r, Gfx.Alpha(Theme.Red, (int)(46 * s)), Gfx.Alpha(Theme.Red, 0), LinearGradientMode.Horizontal))
                    g.FillPath(lg, path);
                float bh = r.Height * 0.56f * s;
                Gfx.FillRound(g, Theme.Red, new RectangleF(r.X, r.Y + (r.Height - bh) / 2, Theme.Sf(3), bh), Theme.Sf(1.5f));
            }

            // icon: a small round badge, red while selected or running
            float ts = Theme.Sf(34);
            var tile = new RectangleF(r.X + Theme.Sf(14), r.Y + (r.Height - ts) / 2, ts, ts);
            float hot = Math.Max(s, lv);
            Gfx.FillRound(g, Gfx.Mix(Theme.SurfaceRaised, Theme.RedDeep, hot), tile, Theme.Sf(10));
            if (hot > 0.01f) Gfx.StrokeRound(g, Gfx.Alpha(Theme.Red, (int)(110 * hot)), Theme.Sf(1), tile, Theme.Sf(10));
            float gs = Theme.Sf(18);
            Glyphs.Draw(g, Category.Glyph, new RectangleF(tile.X + (ts - gs) / 2, tile.Y + (ts - gs) / 2, gs, gs),
                Gfx.Mix(Gfx.Mix(Theme.TextFaint, Theme.TextMuted, h), Theme.RedSoft, hot), Theme.Sf(1.6f));

            float tx = tile.Right + Theme.Sf(13);
            var tf = StringFormat.GenericTypographic;
            using (var b = new SolidBrush(Gfx.Mix(Theme.TextMuted, Theme.Text, Math.Max(s, h))))
                g.DrawString(Category.Title.ToUpperInvariant(), titleFont, b, tx, r.Y + Theme.Sf(10), tf);
            using (var b = new SolidBrush(Theme.TextFaint))
                g.DrawString(Subtitle ?? Category.Versions.Length + " versions", subFont, b, tx + Theme.Sf(1), r.Y + Theme.Sf(32), tf);

            if (!ShowStatus) return;
            // status on the right: a glowing red dot + its label while on, a quiet "OFF" otherwise
            string label = runningLabel ?? "OFF";
            SizeF ps = g.MeasureString(label, pillFont, 1000, tf);
            float rx = r.Right - Theme.Sf(14), cy = r.Y + r.Height / 2;
            using (var b = new SolidBrush(Gfx.Mix(Theme.TextFaint, Theme.RedSoft, lv)))
                g.DrawString(label, pillFont, b, rx - ps.Width, cy - ps.Height / 2, tf);
            if (lv > 0.01f)
            {
                float d = Theme.Sf(7), dx = rx - ps.Width - Theme.Sf(9) - d;
                using (var glow = new SolidBrush(Gfx.Alpha(Theme.Red, (int)(60 * lv))))
                    g.FillEllipse(glow, dx - d * 0.6f, cy - d * 1.1f, d * 2.2f, d * 2.2f);
                using (var b = new SolidBrush(Gfx.Alpha(Theme.Red, (int)(255 * lv))))
                    g.FillEllipse(b, dx, cy - d / 2, d, d);
            }
        }
    }

    /// <summary>Left column: logo, app name, categories, Stop all, and what's installed.</summary>
    public sealed class Sidebar : Canvas
    {
        private readonly Bitmap logo;
        private readonly AppConfig cfg;
        public readonly List<NavItem> Items = new List<NavItem>();
        public readonly FlatButton StopAll = new FlatButton { Style = ButtonStyle.Outline, Glyph = "power", Text = "Stop all macros" };
        /// <summary>Shown next to the version when GitHub has a newer one.</summary>
        public readonly FlatButton UpdateButton = new FlatButton { Style = ButtonStyle.Primary, Glyph = "import", Visible = false };
        private readonly Font brandFont = Theme.Display(24f);
        private readonly Font brandSub = Theme.BodySemi(8f);
        private readonly Font labelFont = Theme.BodySemi(7.25f);
        private readonly Font rtFont = Theme.Body(8f);

        public event Action<MacroCategory> CategoryClicked;
        private readonly List<int> dividers = new List<int>();   // lines between the sections
        private readonly List<KeyValuePair<string, int>> sections = new List<KeyValuePair<string, int>>();   // label, y

        public Sidebar(AppConfig cfg, IEnumerable<MacroCategory> cats, Bitmap logo)
        {
            this.cfg = cfg;
            this.logo = logo;
            BackColor = Theme.Sidebar;
            Width = Theme.S(272);
            // Sections: GAMEPLAY (combat, breathing), OPTIMIZE (FastFlag), APP (settings, about).
            // The items are placed in OnLayout, so they can tighten up to fit above "Stop all macros".
            foreach (var c in cats)
            {
                var item = new NavItem(c) { Width = Width };
                var cc = c;
                item.Click += delegate { if (CategoryClicked != null) CategoryClicked(cc); };
                Controls.Add(item);
                Items.Add(item);
            }
            StopAll.Enabled = false;
            Controls.Add(StopAll);
            UpdateButton.BackColor = Theme.Sidebar;
            UpdateButton.Font = Theme.BodySemi(8.25f);
            Controls.Add(UpdateButton);
        }

        /// <summary>Shows the "Update to x" button (null hides it).</summary>
        public void ShowUpdate(string version)
        {
            UpdateButton.Text = version == null ? "" : "Update to " + version;
            UpdateButton.Visible = version != null;
            PerformLayout();
            Invalidate();
        }

        protected override void OnLayout(LayoutEventArgs e)
        {
            base.OnLayout(e);
            foreach (var i in Items) i.Width = Width;
            // Bottom: [Update to x] (when there is one) · Stop all · a status line (AutoHotkey + version).
            int bottom = Height - Theme.S(52);
            if (UpdateButton.Visible)
            {
                UpdateButton.SetBounds(Theme.S(24), bottom - Theme.S(34), Width - Theme.S(48), Theme.S(34));
                bottom = UpdateButton.Top - Theme.S(8);
            }
            StopAll.SetBounds(Theme.S(24), bottom - Theme.S(38), Width - Theme.S(48), Theme.S(38));
            LayoutItems(StopAll.Top - Theme.S(12));
        }

        private static string SectionOf(MacroCategory c)
        {
            return c.Id == "performance" ? "OPTIMIZE" : c.Id == "settings" ? "APP" : null;
        }

        /// <summary>
        /// Places the items and section labels from the top down. When they wouldn't fit above
        /// <paramref name="maxBottom"/> (short window, update button shown) the rows get a little shorter.
        /// </summary>
        private void LayoutItems(int maxBottom)
        {
            int top = Theme.S(214);
            int itemH = Theme.S(56), gap = Theme.S(4), pre = Theme.S(8), post = Theme.S(28);
            int breaks = 0;
            for (int i = 1; i < Items.Count; i++) if (SectionOf(Items[i].Category) != null) breaks++;
            int natural = Items.Count * (itemH + gap) + breaks * (pre + post);
            if (natural > maxBottom - top)
            {
                float k = Math.Max(0.8f, (float)(maxBottom - top) / natural);
                itemH = (int)(itemH * k); gap = Math.Max(Theme.S(2), (int)(gap * k));
                pre = (int)(pre * k); post = Math.Max(Theme.S(24), (int)(post * k));
            }
            dividers.Clear();
            sections.Clear();
            int y = top;
            sections.Add(new KeyValuePair<string, int>("GAMEPLAY", y - Theme.S(22)));
            for (int i = 0; i < Items.Count; i++)
            {
                string section = SectionOf(Items[i].Category);
                if (section != null && i > 0)
                {
                    y += pre;
                    dividers.Add(y);
                    y += post;
                    sections.Add(new KeyValuePair<string, int>(section, y - Theme.S(22)));
                }
                Items[i].SetBounds(0, y, Width, itemH);
                y += itemH + gap;
            }
            Invalidate();
        }

        // Dragging the window by the empty sidebar area.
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
            g.Clear(Theme.Sidebar);
            using (var pen = new Pen(Theme.Border, 1)) g.DrawLine(pen, Width - 1, 0, Width - 1, Height);

            // logo, with a soft red glow behind it
            float ls = Theme.Sf(90);
            var lr = new RectangleF((Width - ls) / 2, Theme.Sf(22), ls, ls * logo.Height / logo.Width);
            using (var glowPath = new GraphicsPath())
            {
                var gr = RectangleF.Inflate(lr, ls * 0.45f, ls * 0.45f);
                glowPath.AddEllipse(gr);
                using (var pgb = new PathGradientBrush(glowPath) { CenterColor = Gfx.Alpha(Theme.Red, 46), SurroundColors = new[] { Gfx.Alpha(Theme.Red, 0) } })
                    g.FillEllipse(pgb, gr);
            }
            g.DrawImage(logo, lr);

            // wordmark
            float y = lr.Bottom + Theme.Sf(10);
            // Same layout as before: the name big on top, "MACROS" small and red underneath
            // with a short red line on each side.
            float sp = Theme.Sf(4f);
            float w1 = Gfx.MeasureSpaced(g, "RD", brandFont, sp);
            Gfx.DrawSpaced(g, "RD", brandFont, Theme.Text, (Width - w1) / 2, y, sp);
            float sp2 = Theme.Sf(5f);
            float w2 = Gfx.MeasureSpaced(g, "MACROS", brandSub, sp2);
            float y2 = y + brandFont.GetHeight(g) + Theme.Sf(2);
            float lineW = Theme.Sf(22);
            using (var pen = new Pen(Gfx.Alpha(Theme.Red, 160), Theme.Sf(1)))
            {
                float my = y2 + brandSub.GetHeight(g) / 2;
                g.DrawLine(pen, (Width - w2) / 2 - lineW - Theme.Sf(10), my, (Width - w2) / 2 - Theme.Sf(10), my);
                g.DrawLine(pen, (Width + w2) / 2 + Theme.Sf(10), my, (Width + w2) / 2 + lineW + Theme.Sf(10), my);
            }
            Gfx.DrawSpaced(g, "MACROS", brandSub, Theme.Red, (Width - w2) / 2, y2, sp2);

            // section labels, each with a short red tick, and the line between the sections
            foreach (var sec in sections)
            {
                using (var b = new SolidBrush(Theme.Red)) g.FillRectangle(b, Theme.Sf(26), sec.Value + Theme.Sf(4), Theme.Sf(8), Theme.Sf(2));
                Gfx.DrawSpaced(g, sec.Key, labelFont, Theme.TextFaint, Theme.Sf(40), sec.Value, Theme.Sf(1.8f));
            }
            foreach (int dy in dividers)
                using (var lg = new LinearGradientBrush(new RectangleF(Theme.Sf(26), dy, Width - Theme.Sf(52), 1),
                                                         Theme.BorderStrong, Gfx.Alpha(Theme.Border, 0), LinearGradientMode.Horizontal))
                using (var pen = new Pen(lg, Theme.Sf(1)))
                    g.DrawLine(pen, Theme.Sf(26), dy, Width - Theme.Sf(26), dy);

            // status line at the very bottom: AutoHotkey (green = ready, amber = missing) · version
            using (var pen = new Pen(Theme.Border, 1)) g.DrawLine(pen, Theme.Sf(24), Height - Theme.Sf(38), Width - Theme.Sf(24), Height - Theme.Sf(38));
            float sy = Height - Theme.Sf(26);
            var rt = cfg.AhkV2;
            float d = Theme.Sf(6);
            using (var b = new SolidBrush(rt.Found ? Theme.Green : Theme.Amber))
                g.FillEllipse(b, Theme.Sf(27), sy + Theme.Sf(4), d, d);
            string rtText = rt.Found ? "AutoHotkey " + rt.Version : "AutoHotkey v2 not found";
            using (var b = new SolidBrush(rt.Found ? Theme.TextFaint : Theme.Amber))
                g.DrawString(rtText, rtFont, b, Theme.Sf(39), sy - Theme.Sf(1));
            string ver = "v" + AppConfig.AppVersion;   // the credit lives on the About page
            float vw = Gfx.MeasureSpaced(g, ver, labelFont, Theme.Sf(1.4f));
            Gfx.DrawSpaced(g, ver, labelFont, Gfx.Mix(Theme.TextFaint, Theme.Red, 0.45f), Width - Theme.Sf(26) - vw, sy + Theme.Sf(1), Theme.Sf(1.4f));
        }
    }
}
