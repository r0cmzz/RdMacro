using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using RogueDemonMacros.Macros;
using RogueDemonMacros.Processes;

namespace RogueDemonMacros.UI
{
    /// <summary>The page for one category: a header and one card per version, side by side.</summary>
    public sealed class CategoryPage : Canvas
    {
        public readonly MacroCategory Category;
        public readonly int Index;
        public readonly List<VersionCard> Cards = new List<VersionCard>();
        private readonly Font kickerFont = Theme.BodySemi(7.5f);
        private readonly Font titleFont = Theme.DisplayBold(25f);
        private readonly Font subFont = Theme.Body(9.5f);
        private readonly Font activeLabel = Theme.BodySemi(7.25f);
        private readonly Font activeName = Theme.BodySemi(10f);
        private List<MacroRunner> running = new List<MacroRunner>();

        public const int HeaderHeight = 100;

        public CategoryPage(MacroCategory cat, int index, MacroManager manager)
        {
            Category = cat;
            Index = index;
            BackColor = Theme.Bg;
            foreach (var def in cat.Versions)
            {
                var card = new VersionCard(manager.Get(def.Id));
                Controls.Add(card);
                Cards.Add(card);
            }
        }

        /// <summary>Optional button at the top right of the header (Combat: "Combat controls").</summary>
        public FlatButton HeaderButton { get; private set; }

        private readonly ToolTip headerTip = new ToolTip();

        /// <summary>Icon-only button (the tooltip says what it opens).</summary>
        public FlatButton AddHeaderButton(string tooltip, string glyph)
        {
            HeaderButton = new FlatButton { Style = ButtonStyle.Ghost, Glyph = glyph, BackColor = Theme.Bg, AccessibleName = tooltip };
            HeaderButton.Size = new Size(Theme.S(36), Theme.S(36));
            headerTip.SetToolTip(HeaderButton, tooltip);
            Controls.Add(HeaderButton);
            PerformLayout();
            return HeaderButton;
        }

        public void SetRunning(List<MacroRunner> rs) { running = rs ?? new List<MacroRunner>(); Invalidate(new Rectangle(0, 0, Width, Theme.S(HeaderHeight))); }

        protected override void OnLayout(LayoutEventArgs e)
        {
            base.OnLayout(e);
            int pad = Theme.S(36), gap = Theme.S(22), top = Theme.S(HeaderHeight);
            if (HeaderButton != null) HeaderButton.Location = new Point(Width - pad - HeaderButton.Width, Theme.S(2));
            int n = Cards.Count;
            if (n == 0) return;
            int w = (Width - pad * 2 - gap * (Math.Max(n, 2) - 1)) / Math.Max(n, 2);   // a single card stays half width
            int h = Height - top - Theme.S(58);   // bottom strip is where notices (toasts) appear
            for (int i = 0; i < n; i++) Cards[i].SetBounds(pad + i * (w + gap), top, w, h);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            Theme.Quality(g);
            g.Clear(Theme.Bg);
            float pad = Theme.Sf(36);

            // Ink ring from the logo, cropped by the page edge: a quiet signature.
            float rs = Theme.Sf(300);
            Glyphs.InkRing(g, new RectangleF(Width - rs * 0.42f, -rs * 0.66f, rs, rs), Gfx.Alpha(Theme.Red, 22), Theme.Sf(10), 7 + Index);

            float y = Theme.Sf(6);
            Gfx.DrawSpaced(g, "CATEGORY  0" + (Index + 1), kickerFont, Theme.Red, pad, y, Theme.Sf(2f));
            y += Theme.Sf(14);
            using (var b = new SolidBrush(Theme.Text))
                g.DrawString(Category.Title.ToUpperInvariant(), titleFont, b, pad - Theme.Sf(4), y);
            y += titleFont.GetHeight(g);
            using (var b = new SolidBrush(Theme.TextMuted))
                g.DrawString(Category.Subtitle, subFont, b, pad, y);

            // What runs right now, top right.
            float rx = Width - pad;
            string name = running.Count == 0 ? "Nothing running" : string.Join("  +  ", running.Select(r => r.Def.Name).ToArray());
            var fmt = StringFormat.GenericTypographic;
            SizeF ns = g.MeasureString(name, activeName, 1000, fmt);
            float ly = Theme.Sf(40);
            float lw = Gfx.MeasureSpaced(g, "ACTIVE", activeLabel, Theme.Sf(1.6f));
            Gfx.DrawSpaced(g, "ACTIVE", activeLabel, Theme.TextFaint, rx - lw, ly, Theme.Sf(1.6f));
            using (var b = new SolidBrush(running.Count == 0 ? Theme.TextMuted : Theme.Text))
                g.DrawString(name, activeName, b, rx - ns.Width, ly + Theme.Sf(16), fmt);
            if (running.Count > 0)
            {
                float d = Theme.Sf(7);
                using (var b = new SolidBrush(Theme.Red))
                    g.FillEllipse(b, rx - ns.Width - d - Theme.Sf(8), ly + Theme.Sf(16) + (ns.Height - d) / 2, d, d);
            }
        }
    }
}
