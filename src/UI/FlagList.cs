using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using RogueDemonMacros.Performance;

namespace RogueDemonMacros.UI
{
    /// <summary>
    /// Scrollable list of flags: switch (supported flags only), name, type, value and whether Roblox
    /// reads it. Double-click a supported value to edit it. Hover a row to see why a flag is ignored.
    /// </summary>
    public sealed class FlagList : Canvas
    {
        public delegate FlagSupport Classifier(FlagEntry f, out string why);

        private List<FlagEntry> items = new List<FlagEntry>();
        private readonly Classifier classify;
        private int scroll, hoverRow = -1;
        private bool draggingThumb;
        private int dragStartY, dragStartScroll;
        private readonly ToolTip tip = new ToolTip { InitialDelay = 250, ReshowDelay = 100, AutoPopDelay = 15000 };
        private string tipText;
        private TextBox editor;
        private FlagEntry editing;

        private readonly Font headFont = Theme.BodySemi(7.25f);
        private readonly Font nameFont = Theme.Mono(8.75f);
        private readonly Font valueFont = Theme.Mono(8.75f);
        private readonly Font typeFont = Theme.BodySemi(7f);
        private readonly Font pillFont = Theme.BodySemi(7f);

        public event Action<FlagEntry> EnabledToggled;
        /// <summary>Shown when the list is empty.</summary>
        public string EmptyText = "No flags to show here.";
        /// <summary>Return null to accept the new text, or the reason it's not allowed.</summary>
        public Func<FlagEntry, string, string> ValueEdited;

        public FlagList(Classifier classify)
        {
            this.classify = classify;
            BackColor = Theme.Surface;
        }

        private int RowH { get { return Theme.S(34); } }
        private int HeadH { get { return Theme.S(30); } }
        private int ViewH { get { return Height - HeadH; } }
        private int MaxScroll { get { return Math.Max(0, items.Count * RowH - ViewH); } }

        public void SetItems(List<FlagEntry> list)
        {
            EndEdit(false);
            items = list ?? new List<FlagEntry>();
            scroll = Math.Min(scroll, MaxScroll);
            Invalidate();
        }

        // ---------------------------------------------------------- layout helpers
        private int ColValue { get { return (int)(Width * 0.56); } }
        private int ColStatus { get { return Width - Theme.S(122); } }
        private Rectangle RowRect(int i) { return new Rectangle(0, HeadH + i * RowH - scroll, Width - Theme.S(10), RowH); }
        private Rectangle SwitchRect(int i) { var r = RowRect(i); return new Rectangle(Theme.S(14), r.Y + (RowH - Theme.S(18)) / 2, Theme.S(30), Theme.S(18)); }
        private Rectangle ValueRect(int i) { var r = RowRect(i); return new Rectangle(ColValue - Theme.S(8), r.Y + Theme.S(5), ColStatus - ColValue - Theme.S(8), RowH - Theme.S(10)); }

        private int RowAt(Point p)
        {
            if (p.Y < HeadH) return -1;
            int i = (p.Y - HeadH + scroll) / RowH;
            return i >= 0 && i < items.Count ? i : -1;
        }

        // ---------------------------------------------------------- input
        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
            EndEdit(true);
            scroll = Math.Max(0, Math.Min(MaxScroll, scroll - Math.Sign(e.Delta) * RowH * 3));
            Invalidate();
        }

        protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); Focus(); }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (draggingThumb)
            {
                int track = ViewH - ThumbH();
                if (track > 0) scroll = Math.Max(0, Math.Min(MaxScroll, dragStartScroll + (e.Y - dragStartY) * MaxScroll / track));
                Invalidate();
                return;
            }
            int row = RowAt(e.Location);
            if (row != hoverRow) { hoverRow = row; Invalidate(); }
            string t = null;
            if (row >= 0)
            {
                string why;
                var s = classify(items[row], out why);
                var it = items[row];
                string off = it.Enabled ? "" : " Switched off: it won't be applied.";
                if (s == FlagSupport.Supported)
                    t = it.Name + "\nRoblox reads this flag." + off + "\nDouble-click the value to edit it.";
                else if (it.Custom)
                    t = it.Name + "\nYour flag: written to Roblox when Fast Flags are ON, but Roblox ignores it (not on its allowlist)." + off + "\nDouble-click the value to edit it.";
                else
                    t = it.Name + "\n" + why;
            }
            if (t != tipText) { tipText = t; tip.SetToolTip(this, t); }
            bool hand = row >= 0 && (SwitchRect(row).Contains(e.Location) || ValueRect(row).Contains(e.Location)) && Supported(row);
            Cursor = hand ? Cursors.Hand : Cursors.Default;
        }

        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); hoverRow = -1; Invalidate(); }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (MaxScroll > 0 && e.X > Width - Theme.S(12) && e.Y > HeadH)
            {
                draggingThumb = true; dragStartY = e.Y; dragStartScroll = scroll; Capture = true;
                return;
            }
            int row = RowAt(e.Location);
            if (row < 0) return;
            if (SwitchRect(row).Contains(e.Location) && Supported(row))
            {
                EndEdit(true);
                if (EnabledToggled != null) EnabledToggled(items[row]);
                Invalidate();
            }
        }

        protected override void OnMouseUp(MouseEventArgs e) { base.OnMouseUp(e); draggingThumb = false; Capture = false; }

        protected override void OnMouseDoubleClick(MouseEventArgs e)
        {
            base.OnMouseDoubleClick(e);
            int row = RowAt(e.Location);
            if (row >= 0 && ValueRect(row).Contains(e.Location) && Supported(row)) BeginEdit(row);
        }

        /// <summary>Can this row be switched and edited? Supported flags, and every flag the user added.</summary>
        private bool Supported(int row) { return Usable(items[row]); }
        private bool Usable(FlagEntry f) { string why; return f.Custom || classify(f, out why) == FlagSupport.Supported; }

        // ---------------------------------------------------------- editing
        private void BeginEdit(int row)
        {
            EndEdit(true);
            editing = items[row];
            var r = ValueRect(row);
            editor = new TextBox
            {
                BorderStyle = BorderStyle.None,
                BackColor = Theme.SurfaceRaised,
                ForeColor = Theme.Text,
                Font = valueFont,
                Text = FlatJson.Display(editing.Raw),
            };
            editor.SetBounds(r.X + Theme.S(8), r.Y + (r.Height - editor.PreferredHeight) / 2, r.Width - Theme.S(16), editor.PreferredHeight);
            editor.KeyDown += delegate (object s, KeyEventArgs k)
            {
                if (k.KeyCode == Keys.Enter) { k.SuppressKeyPress = true; EndEdit(true); }
                else if (k.KeyCode == Keys.Escape) { k.SuppressKeyPress = true; EndEdit(false); }
            };
            editor.LostFocus += delegate { BeginInvoke((Action)delegate { EndEdit(true); }); };
            Controls.Add(editor);
            editor.Focus();
            editor.SelectAll();
            Invalidate();
        }

        private void EndEdit(bool commit)
        {
            if (editor == null) return;
            var ed = editor; var f = editing;
            editor = null; editing = null;
            if (commit && ValueEdited != null && ed.Text != FlatJson.Display(f.Raw))
            {
                string problem = ValueEdited(f, ed.Text);
                if (problem != null) { editor = ed; editing = f; ed.Focus(); ed.SelectAll(); return; }
            }
            Controls.Remove(ed);
            ed.Dispose();
            Invalidate();
        }

        // ---------------------------------------------------------- painting
        private int ThumbH() { return Math.Max(Theme.S(30), ViewH * ViewH / Math.Max(1, items.Count * RowH)); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            Theme.Quality(g);
            g.Clear(Theme.Surface);

            // column headings
            float hy = (HeadH - headFont.GetHeight(g)) / 2;
            Gfx.DrawSpaced(g, "FLAG", headFont, Theme.TextFaint, Theme.Sf(56), hy, Theme.Sf(1.4f));
            Gfx.DrawSpaced(g, "VALUE", headFont, Theme.TextFaint, ColValue, hy, Theme.Sf(1.4f));
            Gfx.DrawSpaced(g, "ROBLOX", headFont, Theme.TextFaint, ColStatus + Theme.Sf(6), hy, Theme.Sf(1.4f));
            using (var pen = new Pen(Theme.Border)) g.DrawLine(pen, 0, HeadH - 1, Width, HeadH - 1);

            g.SetClip(new Rectangle(0, HeadH, Width, ViewH));
            if (items.Count == 0)
            {
                using (var b = new SolidBrush(Theme.TextMuted))
                    g.DrawString(EmptyText, Theme.Body(9f), b, Theme.Sf(56), HeadH + Theme.Sf(14));
            }
            int first = Math.Max(0, scroll / RowH), last = Math.Min(items.Count - 1, (scroll + ViewH) / RowH);
            var fmt = StringFormat.GenericTypographic;
            for (int i = first; i <= last; i++)
            {
                var f = items[i];
                var r = RowRect(i);
                string why;
                var s = classify(f, out why);
                bool sup = Usable(f);   // drawn as active: supported flags and the user's own flags
                if (i == hoverRow) using (var b = new SolidBrush(Theme.SurfaceHover)) g.FillRectangle(b, r);
                using (var pen = new Pen(Gfx.Alpha(Theme.Border, 160))) g.DrawLine(pen, Theme.S(14), r.Bottom - 1, r.Right - Theme.S(6), r.Bottom - 1);

                // mini switch
                var sw = SwitchRect(i);
                bool on = sup && f.Enabled;
                Gfx.FillRound(g, sup ? (on ? Theme.Red : Theme.SurfaceRaised) : Gfx.Alpha(Theme.SurfaceRaised, 90), sw, sw.Height / 2f);
                if (!on) Gfx.StrokeRound(g, sup ? Theme.BorderStrong : Theme.Border, Theme.Sf(1), sw, sw.Height / 2f);
                float kd = sw.Height - Theme.Sf(6);
                using (var b = new SolidBrush(on ? Color.White : (sup ? Theme.TextMuted : Theme.TextFaint)))
                    g.FillEllipse(b, on ? sw.Right - kd - Theme.Sf(3) : sw.X + Theme.Sf(3), sw.Y + Theme.Sf(3), kd, kd);

                // name + type
                float ny = r.Y + (RowH - nameFont.GetHeight(g)) / 2;
                float nameMax = ColValue - Theme.Sf(56) - Theme.Sf(60);
                using (var b = new SolidBrush(sup ? (on ? Theme.Text : Theme.TextMuted) : Theme.TextFaint))
                using (var nf = new StringFormat(fmt) { Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap })
                    g.DrawString(f.Name, nameFont, b, new RectangleF(Theme.Sf(56), ny, nameMax, nameFont.GetHeight(g) + 2), nf);
                string type = FlagRules.TypeName(f.Name).ToUpperInvariant();
                SizeF ts = g.MeasureString(type, typeFont, 1000, fmt);
                var tr = new RectangleF(ColValue - Theme.Sf(16) - ts.Width - Theme.Sf(10), r.Y + (RowH - Theme.Sf(16)) / 2, ts.Width + Theme.Sf(10), Theme.Sf(16));
                Gfx.StrokeRound(g, Theme.Border, Theme.Sf(1), tr, Theme.Sf(4));
                using (var b = new SolidBrush(Theme.TextFaint)) g.DrawString(type, typeFont, b, tr.X + Theme.Sf(5), tr.Y + (tr.Height - ts.Height) / 2, fmt);

                // value
                var vr = ValueRect(i);
                if (sup && editing != f)
                {
                    Gfx.FillRound(g, i == hoverRow ? Theme.SurfaceRaised : Gfx.Alpha(Theme.SurfaceRaised, 120), vr, Theme.Sf(5));
                    if (f.ImportedRaw != null && f.Raw != f.ImportedRaw)
                        Gfx.StrokeRound(g, Gfx.Alpha(Theme.Red, 150), Theme.Sf(1), vr, Theme.Sf(5));
                }
                if (editing != f)
                {
                    string v = FlatJson.Display(f.Raw);
                    using (var b = new SolidBrush(sup ? Theme.Text : Theme.TextFaint))
                    using (var vf = new StringFormat(fmt) { Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap })
                        g.DrawString(v, valueFont, b, new RectangleF(vr.X + Theme.Sf(8), ny, vr.Width - Theme.Sf(16), valueFont.GetHeight(g) + 2), vf);
                }

                // status pill
                string pill; Color pc;
                bool reads = s == FlagSupport.Supported;
                if (reads) { pill = on ? "APPLIES" : "OFF"; pc = on ? Theme.Red : Theme.TextMuted; }
                else if (f.Custom) { pill = on ? "ADDED" : "OFF"; pc = on ? Theme.Amber : Theme.TextMuted; }
                else if (s == FlagSupport.NotAllowlisted) { pill = "IGNORED"; pc = Theme.TextFaint; }
                else { pill = "INVALID"; pc = Theme.Amber; }
                SizeF ps = g.MeasureString(pill, pillFont, 1000, fmt);
                var pr = new RectangleF(ColStatus + Theme.Sf(4), r.Y + (RowH - Theme.Sf(20)) / 2, ps.Width + Theme.Sf(16), Theme.Sf(20));
                Gfx.FillRound(g, Gfx.Alpha(pc, reads && on ? 38 : 18), pr, pr.Height / 2);
                Gfx.StrokeRound(g, Gfx.Alpha(pc, 140), Theme.Sf(1), pr, pr.Height / 2);
                using (var b = new SolidBrush(reads && on ? Theme.RedSoft : pc))
                    g.DrawString(pill, pillFont, b, pr.X + Theme.Sf(8), pr.Y + (pr.Height - ps.Height) / 2, fmt);
            }
            g.ResetClip();

            // scrollbar
            if (MaxScroll > 0)
            {
                int th = ThumbH();
                int ty = HeadH + (ViewH - th) * scroll / MaxScroll;
                Gfx.FillRound(g, Gfx.Alpha(Theme.TextMuted, draggingThumb ? 140 : 70), new RectangleF(Width - Theme.Sf(8), ty + 2, Theme.Sf(4), th - 4), Theme.Sf(2));
            }
        }

        protected override void Dispose(bool disposing) { if (disposing) tip.Dispose(); base.Dispose(disposing); }
    }
}
