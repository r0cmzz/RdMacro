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
        private readonly Font titleFont = Theme.Display(15f);
        private readonly Font subFont = Theme.Body(8.25f);
        private readonly Font pillFont = Theme.BodySemi(7f);

        public NavItem(MacroCategory cat)
        {
            Category = cat;
            BackColor = Theme.Sidebar;
            Height = Theme.S(64);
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
            var r = new RectangleF(Theme.Sf(12), Theme.Sf(3), Width - Theme.Sf(24), Height - Theme.Sf(6));
            Color bg = Gfx.Mix(Gfx.Alpha(Theme.Surface, 0), Theme.Surface, Math.Max(s, h * 0.6f));
            Gfx.FillRound(g, bg, r, Theme.Sf(10));
            if (s > 0.01f)
            {
                Gfx.StrokeRound(g, Gfx.Alpha(Theme.Border, (int)(255 * s)), Theme.Sf(1), r, Theme.Sf(10));
                float bh = r.Height * 0.46f * s;
                Gfx.FillRound(g, Theme.Red, new RectangleF(r.X, r.Y + (r.Height - bh) / 2, Theme.Sf(3), bh), Theme.Sf(1.5f));
            }

            // icon tile
            float ts = Theme.Sf(36);
            var tile = new RectangleF(r.X + Theme.Sf(14), r.Y + (r.Height - ts) / 2, ts, ts);
            Gfx.FillRound(g, Gfx.Mix(Theme.SurfaceRaised, Theme.RedDeep, Math.Max(s, lv) * 0.9f), tile, Theme.Sf(9));
            float gs = Theme.Sf(20);
            Glyphs.Draw(g, Category.Glyph, new RectangleF(tile.X + (ts - gs) / 2, tile.Y + (ts - gs) / 2, gs, gs),
                Gfx.Mix(Theme.TextMuted, Theme.RedSoft, Math.Max(s, lv)), Theme.Sf(1.6f));

            float tx = tile.Right + Theme.Sf(12);
            using (var b = new SolidBrush(Gfx.Mix(Theme.TextMuted, Theme.Text, Math.Max(s, h))))
                g.DrawString(Category.Title.ToUpperInvariant(), titleFont, b, tx - Theme.Sf(2), r.Y + Theme.Sf(9));
            using (var b = new SolidBrush(Theme.TextFaint))
                g.DrawString(Subtitle ?? Category.Versions.Length + " versions", subFont, b, tx, r.Y + Theme.Sf(32));

            // status pill
            string pill = runningLabel ?? "OFF";
            var fmt = StringFormat.GenericTypographic;
            SizeF ps = g.MeasureString(pill, pillFont, 1000, fmt);
            var pr = new RectangleF(r.Right - ps.Width - Theme.Sf(30), r.Y + (r.Height - Theme.Sf(20)) / 2, ps.Width + Theme.Sf(18), Theme.Sf(20));
            Gfx.FillRound(g, Gfx.Mix(Gfx.Alpha(Theme.SurfaceRaised, 0), Gfx.Alpha(Theme.Red, 40), lv), pr, pr.Height / 2);
            Gfx.StrokeRound(g, Gfx.Mix(Theme.Border, Gfx.Alpha(Theme.Red, 160), lv), Theme.Sf(1), pr, pr.Height / 2);
            using (var b = new SolidBrush(Gfx.Mix(Theme.TextFaint, Theme.RedSoft, lv)))
                g.DrawString(pill, pillFont, b, pr.X + Theme.Sf(9), pr.Y + (pr.Height - ps.Height) / 2, fmt);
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

        public Sidebar(AppConfig cfg, IEnumerable<MacroCategory> cats, Bitmap logo)
        {
            this.cfg = cfg;
            this.logo = logo;
            BackColor = Theme.Sidebar;
            Width = Theme.S(272);
            int y = Theme.S(246);
            foreach (var c in cats)
            {
                var item = new NavItem(c) { Width = Width, Top = y };
                var cc = c;
                item.Click += delegate { if (CategoryClicked != null) CategoryClicked(cc); };
                Controls.Add(item);
                Items.Add(item);
                y += item.Height + Theme.S(4);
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
            StopAll.SetBounds(Theme.S(24), Height - Theme.S(132), Width - Theme.S(48), Theme.S(38));
            int uw = Theme.S(130);
            UpdateButton.SetBounds(Width - Theme.S(24) - uw, Height - Theme.S(40), uw, Theme.S(28));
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

            // logo
            float ls = Theme.Sf(112);
            var lr = new RectangleF((Width - ls) / 2, Theme.Sf(24), ls, ls * logo.Height / logo.Width);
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

            // section label
            float labelY = (Items.Count > 0 ? Items[0].Top : Theme.Sf(246)) - Theme.Sf(24);
            Gfx.DrawSpaced(g, "CATEGORIES", labelFont, Theme.TextFaint, Theme.Sf(26), labelY, Theme.Sf(1.6f));

            // installed runtimes
            float ry = Height - Theme.Sf(84);
            Gfx.DrawSpaced(g, "RUNS WITH", labelFont, Theme.TextFaint, Theme.Sf(26), ry, Theme.Sf(1.6f));
            ry += Theme.Sf(22);
            DrawRuntime(g, cfg.AhkV2, ry);   // every macro now runs on AutoHotkey v2

            // App version, bottom-left corner.
            Gfx.DrawSpaced(g, "VERSION " + AppConfig.AppVersion, labelFont, Gfx.Mix(Theme.TextFaint, Theme.Red, 0.35f),
                           Theme.Sf(26), Height - Theme.Sf(30), Theme.Sf(1.6f));
        }

        private void DrawRuntime(Graphics g, RuntimeInfo rt, float y)
        {
            float d = Theme.Sf(6);
            using (var b = new SolidBrush(rt.Found ? Theme.Green : Theme.Amber))
                g.FillEllipse(b, Theme.Sf(27), y + Theme.Sf(5), d, d);
            string text = rt.Found ? rt.Label + "  " + rt.Version : rt.Label + "  not found";
            using (var b = new SolidBrush(rt.Found ? Theme.TextMuted : Theme.Amber))
                g.DrawString(text, rtFont, b, Theme.Sf(40), y);
        }
    }
}
