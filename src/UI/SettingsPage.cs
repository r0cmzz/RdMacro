using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;
using RogueDemonMacros.Core;
using RogueDemonMacros.Macros;

namespace RogueDemonMacros.UI
{
    /// <summary>
    /// SETTINGS page (sidebar, under APP): the keys each combat macro listens to and sends.
    /// One card per combat macro in a 2-column grid. Click a key, then press the mouse button,
    /// scroll or key you want; it is saved at once and a running macro restarts to use it.
    /// </summary>
    public sealed class SettingsPage : Canvas, IMessageFilter
    {
        public readonly MacroCategory Category;
        public readonly int Index;
        private readonly CombatControls cc;
        private readonly CombatControlWriter writer;
        private readonly List<MacroDefinition> macros;
        private readonly List<SettingsCard> cards = new List<SettingsCard>();
        private readonly List<BindingChip> chips = new List<BindingChip>();

        private BindingChip listening;
        private int swallowUpMsg;           // the release that belongs to the press just captured
        private bool filterOn;
        private string status;
        private bool statusIsError;
        private RectangleF statusBox;

        private readonly Font kickerFont = Theme.BodySemi(7.5f);
        private readonly Font titleFont = Theme.DisplayBold(25f);
        private readonly Font subFont = Theme.Body(9.5f);
        private readonly Font statusFont = Theme.Body(9f);

        public const int HeaderHeight = 100;

        public SettingsPage(MacroCategory cat, int index, CombatControls cc, IEnumerable<MacroDefinition> combatMacros, CombatControlWriter writer)
        {
            Category = cat;
            Index = index;
            this.cc = cc;
            this.writer = writer;
            BackColor = Theme.Bg;
            macros = combatMacros.Where(d => CombatControls.SlotsOf(d.Id).Any()).ToList();
            foreach (var def in macros)
            {
                var card = new SettingsCard(def, cc);
                foreach (var chip in card.Chips)
                {
                    var c = chip;
                    c.Requested += delegate { StartListening(c); };
                    chips.Add(c);
                }
                string id = def.Id;
                card.ResetButton.Click += delegate { ResetMacro(id); };
                cards.Add(card);
                Controls.Add(card);
            }
            SetStatus(cc.Problems.Count > 0
                ? "Some saved keys couldn't be used, so the original ones are used instead: " + string.Join(", ", cc.Problems.ToArray()) + "."
                : "Click a key, then press the mouse button, scroll or key you want. Esc cancels. Changes are saved right away.",
                cc.Problems.Count > 0);
        }

        /// <summary>Called when the page is shown: re-reads the saved keys (the AutoClicker may have changed its own).</summary>
        public void Reload()
        {
            cc.Reload();
            foreach (var card in cards) card.Sync();
        }

        protected override void OnVisibleChanged(EventArgs e)
        {
            base.OnVisibleChanged(e);
            // The key catcher only runs while this page is on screen.
            if (Visible && !filterOn) { Application.AddMessageFilter(this); filterOn = true; }
            if (!Visible && filterOn)
            {
                if (listening != null) StopListening("Cancelled. Nothing was changed.", false);
                Application.RemoveMessageFilter(this); filterOn = false;
            }
        }

        protected override void OnParentChanged(EventArgs e)
        {
            base.OnParentChanged(e);
            var f = FindForm();
            if (f != null) f.Deactivate += delegate { if (listening != null) StopListening("Cancelled: the window lost focus.", false); };
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && filterOn) { Application.RemoveMessageFilter(this); filterOn = false; }
            base.Dispose(disposing);
        }

        // ---------------- layout + paint ----------------

        protected override void OnLayout(LayoutEventArgs e)
        {
            base.OnLayout(e);
            if (cards.Count == 0) return;
            int pad = Theme.S(36), gap = Theme.S(14), top = Theme.S(HeaderHeight);
            int cols = 2;
            int w = (Width - pad * 2 - gap * (cols - 1)) / cols;
            int h = cards.Max(c => c.PreferredHeight(w));
            for (int i = 0; i < cards.Count; i++)
            {
                int col = i % cols, row = i / cols;
                cards[i].SetBounds(pad + col * (w + gap), top + row * (h + gap), w, h);
            }
            int rows = (cards.Count + cols - 1) / cols;
            float sy = top + rows * (h + gap);
            statusBox = new RectangleF(pad, sy, Width - pad * 2, Theme.Sf(40));
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            Theme.Quality(g);
            g.Clear(Theme.Bg);
            float pad = Theme.Sf(36);
            float rs = Theme.Sf(300);
            Glyphs.InkRing(g, new RectangleF(Width - rs * 0.42f, -rs * 0.66f, rs, rs), Gfx.Alpha(Theme.Red, 22), Theme.Sf(10), 7 + Index);

            float y = Theme.Sf(6);
            Gfx.DrawSpaced(g, "CATEGORY  0" + (Index + 1), kickerFont, Theme.Red, pad, y, Theme.Sf(2f));
            y += Theme.Sf(14);
            using (var b = new SolidBrush(Theme.Text)) g.DrawString(Category.Title.ToUpperInvariant(), titleFont, b, pad - Theme.Sf(4), y);
            y += titleFont.GetHeight(g);
            using (var b = new SolidBrush(Theme.TextMuted))
                g.DrawString("The keys each combat macro listens to and sends. Every macro has its own.", subFont, b, pad, y);

            // status bar under the cards
            if (statusBox.Width > 0 && !string.IsNullOrEmpty(status))
            {
                bool live = listening != null;
                Color c = statusIsError ? Theme.Amber : live ? Theme.Red : Theme.TextMuted;
                Gfx.FillRound(g, Gfx.Alpha(c, live ? 26 : 16), statusBox, Theme.Sf(10));
                Gfx.StrokeRound(g, Gfx.Alpha(c, live ? 150 : 70), Theme.Sf(1), statusBox, Theme.Sf(10));
                float isz = Theme.Sf(16);
                Glyphs.Draw(g, statusIsError ? "warning" : "info", new RectangleF(statusBox.X + Theme.Sf(14), statusBox.Y + (statusBox.Height - isz) / 2, isz, isz), c, Theme.Sf(1.5f));
                using (var b = new SolidBrush(Gfx.Mix(c, Theme.Text, statusIsError || live ? 0.3f : 0.55f)))
                using (var f = new StringFormat { LineAlignment = StringAlignment.Center, Trimming = StringTrimming.EllipsisWord })
                    g.DrawString(status, statusFont, b, new RectangleF(statusBox.X + Theme.Sf(42), statusBox.Y, statusBox.Width - Theme.Sf(54), statusBox.Height), f);
            }
        }

        private void SetStatus(string text, bool error)
        {
            status = text; statusIsError = error;
            Invalidate(new Rectangle(0, (int)statusBox.Y - 2, Width, (int)statusBox.Height + 4));
        }

        // ---------------- listening for a key (same logic as before) ----------------

        private void StartListening(BindingChip chip)
        {
            if (listening != null) listening.Listening = false;
            listening = chip;
            chip.Listening = true;
            var def = macros.First(d => d.Id == chip.Slot.MacroId);
            SetStatus(def.Name + " · " + chip.Slot.Label + ": press the " + Allowed(chip.Slot.Allowed) + " you want. Esc cancels.", false);
        }

        private static string Allowed(InputKinds k)
        {
            if (k == InputKinds.MainButtons) return "mouse button (left, right or middle)";
            if ((k & InputKinds.Wheel) != 0) return "mouse button, scroll or key";
            return "mouse button or key";
        }

        private void StopListening(string message, bool error)
        {
            if (listening != null) listening.Listening = false;
            listening = null;
            SetStatus(message, error);
        }

        public bool PreFilterMessage(ref Message m)
        {
            int msg = m.Msg;
            if (listening == null)
            {
                if (swallowUpMsg != 0 && msg == swallowUpMsg) { swallowUpMsg = 0; return true; }
                return false;
            }
            long wp = m.WParam.ToInt64(), lp = m.LParam.ToInt64();
            switch (msg)
            {
                case 0x0100: case 0x0104:   // WM_KEYDOWN, WM_SYSKEYDOWN
                {
                    int vk = (int)(wp & 0xFF);
                    if (vk == InputBinding.VK_ESCAPE) { swallowUpMsg = 0x0101; StopListening("Cancelled. Nothing was changed.", false); return true; }
                    bool ext = ((lp >> 24) & 1) != 0;
                    if (vk == 0x10) vk = (int)Native.MapVirtualKey((uint)((lp >> 16) & 0xFF), 3 /* MAPVK_VSC_TO_VK_EX */) == 0xA1 ? 0xA1 : 0xA0;
                    else if (vk == 0x11) vk = ext ? 0xA3 : 0xA2;
                    else if (vk == 0x12) vk = ext ? 0xA5 : 0xA4;
                    swallowUpMsg = msg == 0x0104 ? 0x0105 : 0x0101;
                    Commit("vk" + vk.ToString("X2"));
                    return true;
                }
                case 0x0101: case 0x0105: case 0x0102: case 0x0106: return true;
                case 0x0201: case 0x0203: swallowUpMsg = 0x0202; Commit("LButton"); return true;
                case 0x0204: case 0x0206: swallowUpMsg = 0x0205; Commit("RButton"); return true;
                case 0x0207: case 0x0209: swallowUpMsg = 0x0208; Commit("MButton"); return true;
                case 0x020B: case 0x020D:
                    swallowUpMsg = 0x020C;
                    Commit(((wp >> 16) & 0xFFFF) == 2 ? "XButton2" : "XButton1");
                    return true;
                case 0x020A:
                    Commit((short)((wp >> 16) & 0xFFFF) > 0 ? "WheelUp" : "WheelDown");
                    return true;
                case 0x0202: case 0x0205: case 0x0208: case 0x020C: return true;
            }
            return false;
        }

        private void Commit(string token)
        {
            var chip = listening;
            listening = null;
            chip.Listening = false;
            var s = chip.Slot;
            var def = macros.First(d => d.Id == s.MacroId);
            string why = InputBinding.Problem(token, s.Allowed);
            if (why != null) { SetStatus(InputBinding.DisplayName(token) + " can't be used for " + def.Name + " · " + s.Label + ". " + why, true); return; }
            if (cc.Get(s.MacroId, s.Key) == InputBinding.Normalize(token))
            {
                SetStatus(def.Name + " · " + s.Label + " is already " + InputBinding.DisplayName(token) + ".", false);
                return;
            }
            Apply(s.MacroId, () => cc.Set(s.MacroId, s.Key, token),
                  def.Name + " · " + s.Label + " is now " + InputBinding.DisplayName(token) + ". Saved.");
        }

        private void ResetMacro(string macroId)
        {
            if (listening != null) StopListening("", false);
            var def = macros.First(d => d.Id == macroId);
            Apply(macroId, () => cc.Reset(macroId), def.Name + " is back to its original keys. Saved.");
        }

        private void Apply(string macroId, Func<string> write, string okText)
        {
            bool restarted;
            Cursor = Cursors.WaitCursor;
            string err;
            try { err = writer(macroId, write, out restarted); }
            finally { Cursor = Cursors.Default; }
            foreach (var card in cards) card.Sync();
            if (err != null) SetStatus(err, true);
            else SetStatus(okText + (restarted ? " It was running, so it restarted to use it." : ""), false);
        }
    }

    /// <summary>One combat macro on the Settings page: its name, what it's for, and its keys.</summary>
    public sealed class SettingsCard : Canvas
    {
        public readonly MacroDefinition Def;
        public readonly List<BindingChip> Chips = new List<BindingChip>();
        public readonly FlatButton ResetButton = new FlatButton { Style = ButtonStyle.Ghost, Glyph = "reset", Text = "Reset" };
        private readonly CombatControls cc;
        private readonly Tween hover;

        private readonly Font tagFont = Theme.BodySemi(7.25f);
        private readonly Font nameFont = Theme.Display(15.5f);
        private readonly Font infoFont = Theme.Body(8.75f);
        private readonly Font labelFont = Theme.BodySemi(9.5f);
        private readonly Font helpFont = Theme.Body(8.25f);

        private const int P = 16, ChipW = 180, ChipH = 32, RowH = 46;

        public SettingsCard(MacroDefinition def, CombatControls cc)
        {
            Def = def;
            this.cc = cc;
            BackColor = Theme.Surface;   // children (chips, reset) sit on the card face; corners are cleared with the page colour
            hover = new Tween(this, 0, 160);
            foreach (var slot in CombatControls.SlotsOf(def.Id))
            {
                var chip = new BindingChip(slot);
                Chips.Add(chip);
                Controls.Add(chip);
            }
            ResetButton.BackColor = Theme.Surface;
            ResetButton.Font = Theme.BodySemi(8.25f);
            Controls.Add(ResetButton);
            Sync();
        }

        private bool ClickerMissing { get { return Def.Id == CombatControls.ClickerId && !cc.ClickerConfigExists; } }

        /// <summary>Copies the saved keys onto the chips.</summary>
        public void Sync()
        {
            foreach (var c in Chips)
            {
                c.Text = InputBinding.DisplayName(cc.Get(c.Slot.MacroId, c.Slot.Key));
                c.Enabled = !ClickerMissing;
                c.BackColor = Theme.Surface;
            }
            ResetButton.Enabled = !cc.IsDefault(Def.Id) && !ClickerMissing;
            Invalidate();
        }

        private float InfoHeight(Graphics g, int width)
        {
            if (string.IsNullOrEmpty(Def.Info)) return 0;
            float w = width - Theme.Sf(P * 2);
            return Math.Min(g.MeasureString(Def.Info, infoFont, (int)w).Height, infoFont.GetHeight(g) * 2 + 2);
        }

        public int PreferredHeight(int width)
        {
            using (var g = CreateGraphics())
                return (int)(Theme.Sf(P) + Theme.Sf(26) + nameFont.GetHeight(g) + Theme.Sf(2) + InfoHeight(g, width) + Theme.Sf(12)
                             + Theme.Sf(RowH) * Chips.Count + Theme.Sf(6));
        }

        private float RowsTop(Graphics g)
        {
            return Theme.Sf(P) + Theme.Sf(26) + nameFont.GetHeight(g) + Theme.Sf(2) + InfoHeight(g, Width) + Theme.Sf(12);
        }

        protected override void OnMouseEnter(EventArgs e) { hover.To(1); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hover.To(0); base.OnMouseLeave(e); }

        protected override void OnLayout(LayoutEventArgs e)
        {
            base.OnLayout(e);
            int p = Theme.S(P);
            int rw = Theme.S(96);
            ResetButton.SetBounds(Width - p - rw + Theme.S(8), p - Theme.S(4), rw, Theme.S(30));
            float top;
            using (var g = CreateGraphics()) top = RowsTop(g);
            for (int i = 0; i < Chips.Count; i++)
            {
                int ry = (int)(top + Theme.Sf(RowH) * i);
                Chips[i].SetBounds(Width - p - Theme.S(ChipW), ry + (Theme.S(RowH) - Theme.S(ChipH)) / 2, Theme.S(ChipW), Theme.S(ChipH));
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            Theme.Quality(g);
            g.Clear(Parent != null ? Parent.BackColor : Theme.Bg);
            float h = hover.Value, p = Theme.Sf(P);
            var card = new RectangleF(0.5f, 0.5f, Width - 1, Height - 1);
            using (var path = Gfx.Round(card, Theme.Sf(14)))
            {
                using (var b = new SolidBrush(Gfx.Mix(Theme.Surface, Theme.SurfaceHover, h))) g.FillPath(b, path);
                // a thin red accent along the top edge
                using (var lg = new LinearGradientBrush(new RectangleF(0, 0, Width, Theme.Sf(3)), Gfx.Alpha(Theme.Red, 200), Gfx.Alpha(Theme.Red, 0), LinearGradientMode.Horizontal))
                {
                    var clip = g.Clip; g.SetClip(path);
                    g.FillRectangle(lg, 0, 0, Width * 0.6f, Theme.Sf(3));
                    g.Clip = clip;
                }
                using (var pen = new Pen(Gfx.Mix(Theme.Border, Theme.BorderStrong, h), Theme.Sf(1))) g.DrawPath(pen, path);
            }

            // tag + name + info
            string tag = Def.TagText;
            float tw = Gfx.MeasureSpaced(g, tag, tagFont, Theme.Sf(1.4f));
            var tr = new RectangleF(p, p, tw + Theme.Sf(18), Theme.Sf(22));
            Gfx.FillRound(g, Theme.SurfaceRaised, tr, tr.Height / 2);
            Gfx.StrokeRound(g, Theme.BorderStrong, Theme.Sf(1), tr, tr.Height / 2);
            float th = g.MeasureString("V", tagFont, 1000, StringFormat.GenericTypographic).Height;
            Gfx.DrawSpaced(g, tag, tagFont, Theme.TextMuted, tr.X + Theme.Sf(9), tr.Y + (tr.Height - th) / 2, Theme.Sf(1.4f));

            float y = p + Theme.Sf(26);
            using (var b = new SolidBrush(Theme.Text)) g.DrawString(Def.Name, nameFont, b, p - Theme.Sf(2), y);
            y += nameFont.GetHeight(g) + Theme.Sf(2);
            float ih = InfoHeight(g, Width);
            if (ih > 0)
                using (var b = new SolidBrush(Theme.TextMuted))
                using (var f = new StringFormat { Trimming = StringTrimming.EllipsisWord })
                    g.DrawString(Def.Info, infoFont, b, new RectangleF(p, y, Width - p * 2, ih), f);

            // rows: label + help on the left, the key chip on the right
            float top = RowsTop(g);
            using (var pen = new Pen(Theme.Border, Theme.Sf(1))) g.DrawLine(pen, p, top - Theme.Sf(6), Width - p, top - Theme.Sf(6));
            for (int i = 0; i < Chips.Count; i++)
            {
                var s = Chips[i].Slot;
                float ry = top + Theme.Sf(RowH) * i;
                float textW = Width - p * 2 - Theme.Sf(ChipW) - Theme.Sf(16);
                using (var b = new SolidBrush(Theme.Text)) g.DrawString(s.Label, labelFont, b, p - Theme.Sf(1), ry + Theme.Sf(5));
                string help = ClickerMissing ? "Turn the AutoClicker on once so it creates its settings, then set this." : s.Help;
                using (var b = new SolidBrush(ClickerMissing ? Theme.Amber : Theme.TextFaint))
                using (var f = new StringFormat { Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap })
                    g.DrawString(help, helpFont, b, new RectangleF(p, ry + Theme.Sf(24), textW, helpFont.GetHeight(g) + 2), f);
            }
        }
    }
}
