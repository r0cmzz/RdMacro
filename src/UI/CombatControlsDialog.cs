using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using RogueDemonMacros.Core;
using RogueDemonMacros.Macros;

namespace RogueDemonMacros.UI
{
    /// <summary>Saves a binding change and makes it take effect. Returns null when done, else the error.</summary>
    public delegate string CombatControlWriter(string macroId, Func<string> write, out bool restarted);

    /// <summary>A clickable chip that shows one binding ("Mouse 4") or "Press a button or key…" while listening.</summary>
    public sealed class BindingChip : Canvas
    {
        private readonly Tween hover;
        private bool listening;
        public readonly BindingSlot Slot;
        public event EventHandler Requested;

        public BindingChip(BindingSlot slot)
        {
            Slot = slot;
            hover = new Tween(this, 0, 140);
            Cursor = Cursors.Hand;
            Font = Theme.BodySemi(9f);
            BackColor = Theme.Surface;
            AccessibleRole = AccessibleRole.PushButton;
        }

        public bool Listening
        {
            get { return listening; }
            set { listening = value; AccessibleDescription = value ? "Listening" : null; Invalidate(); }
        }

        protected override void OnMouseEnter(EventArgs e) { hover.To(1); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hover.To(0); base.OnMouseLeave(e); }
        protected override void OnTextChanged(EventArgs e) { base.OnTextChanged(e); AccessibleName = Slot.Label + ": " + Text; Invalidate(); }
        protected override void OnEnabledChanged(EventArgs e) { Cursor = Enabled ? Cursors.Hand : Cursors.Default; base.OnEnabledChanged(e); Invalidate(); }

        protected override void OnMouseClick(MouseEventArgs e)
        {
            base.OnMouseClick(e);
            if (e.Button == MouseButtons.Left && Enabled && !listening && Requested != null) Requested(this, EventArgs.Empty);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            Theme.Quality(g);
            g.Clear(Parent != null ? Parent.BackColor : Theme.Surface);
            var r = new RectangleF(0.5f, 0.5f, Width - 1, Height - 1);
            float rad = Theme.Sf(7), h = Enabled ? hover.Value : 0;
            Gfx.FillRound(g, listening ? Gfx.Alpha(Theme.Red, 34) : Gfx.Mix(Theme.SurfaceRaised, Theme.BorderStrong, h * 0.35f), r, rad);
            Gfx.StrokeRound(g, listening ? Theme.Red : Gfx.Mix(Theme.BorderStrong, Gfx.Alpha(Theme.Red, 170), h), Theme.Sf(listening ? 1.5f : 1f), r, rad);
            string text = listening ? "Press a button or key…" : Text;
            Color fg = !Enabled ? Theme.TextFaint : listening ? Theme.RedSoft : Theme.Text;
            using (var b = new SolidBrush(fg))
            using (var f = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center, Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap })
                g.DrawString(text, Font, b, new RectangleF(Theme.Sf(8), 0, Width - Theme.Sf(16), Height), f);
        }
    }

    /// <summary>
    /// Combat Controls: one section per combat macro with its inputs. Click a binding, then press the
    /// mouse button, scroll, or key you want; it's saved right away and a running macro is restarted
    /// so it uses it. Esc cancels listening.
    /// </summary>
    public sealed class CombatControlsDialog : Form, IMessageFilter
    {
        private readonly CombatControls cc;
        private readonly CombatControlWriter writer;
        private readonly List<MacroDefinition> macros;
        private readonly List<BindingChip> chips = new List<BindingChip>();
        private readonly Dictionary<string, FlatButton> resets = new Dictionary<string, FlatButton>();
        private readonly Font titleFont = Theme.Display(17f);
        private readonly Font bodyFont = Theme.Body(9.25f);
        private readonly Font sectionFont = Theme.BodySemi(7.5f);
        private readonly Font labelFont = Theme.BodySemi(9.5f);
        private readonly Font helpFont = Theme.Body(8.25f);
        private readonly List<Action<Graphics>> painters = new List<Action<Graphics>>();

        private BindingChip listening;
        private int swallowUpMsg;        // the button/key release that belongs to the press just captured
        private string status;
        private bool statusIsError;

        private const int Pad = 28, ChipW = 190, ChipH = 34, RowH = 54, SectionH = 40, SectionGap = 14;

        public CombatControlsDialog(CombatControls cc, IEnumerable<MacroDefinition> combatMacros, CombatControlWriter writer)
        {
            this.cc = cc;
            this.writer = writer;
            macros = combatMacros.Where(d => CombatControls.SlotsOf(d.Id).Any()).ToList();
            Text = "Combat settings";
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.CenterParent;
            ShowInTaskbar = false;
            BackColor = Theme.Surface;
            DoubleBuffered = true;
            KeyPreview = true;
            // One column for up to 3 macros, two columns (side by side) beyond that so the
            // window never gets taller than the screen.
            int cols = macros.Count > 3 ? 2 : 1;
            int colW = Theme.S(584), colGap = Theme.S(36);
            Width = Theme.S(Pad) * 2 + colW * cols + colGap * (cols - 1);
            int perCol = (macros.Count + cols - 1) / cols;

            int top = Theme.S(104), bottom = top;
            int y = top;
            for (int mi = 0; mi < macros.Count; mi++)
            {
                var def = macros[mi];
                int col = mi / perCol;
                if (mi % perCol == 0) y = top;              // new column starts at the top
                int left = Theme.S(Pad) + col * (colW + colGap), right = left + colW;
                string id = def.Id;
                int sy = y;
                string name = def.Name.ToUpperInvariant();
                painters.Add(g =>
                {
                    using (var pen = new Pen(Theme.Border, Theme.Sf(1))) g.DrawLine(pen, left, sy, right, sy);
                    Gfx.DrawSpaced(g, name, sectionFont, Theme.Red, left, sy + Theme.Sf(15), Theme.Sf(1.8f));
                });
                var reset = new FlatButton { Style = ButtonStyle.Ghost, Glyph = "reset", Text = "Reset to default", BackColor = Theme.Surface, Font = Theme.BodySemi(8.5f) };
                reset.SetBounds(right - Theme.S(150) + Theme.S(8), sy + Theme.S(7), Theme.S(150), Theme.S(28));
                reset.Click += delegate { ResetMacro(id); };
                Controls.Add(reset);
                resets[id] = reset;
                y += Theme.S(SectionH);

                foreach (var slot in CombatControls.SlotsOf(id))
                {
                    int ry = y;
                    var s = slot;
                    bool clickerMissing = id == CombatControls.ClickerId && !cc.ClickerConfigExists;
                    string help = clickerMissing ? "Turn the AutoClicker on once so it creates its settings, then set this." : s.Help;
                    painters.Add(g =>
                    {
                        using (var b = new SolidBrush(Theme.Text)) g.DrawString(s.Label, labelFont, b, left - Theme.Sf(1), ry + Theme.Sf(6));
                        using (var b = new SolidBrush(clickerMissing ? Theme.Amber : Theme.TextMuted))
                            g.DrawString(help, helpFont, b, new RectangleF(left, ry + Theme.Sf(26), colW - Theme.S(ChipW + 16), Theme.Sf(20)),
                                         new StringFormat { Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap });
                    });
                    var chip = new BindingChip(s) { Text = InputBinding.DisplayName(cc.Get(s.MacroId, s.Key)), Enabled = !clickerMissing };
                    chip.SetBounds(right - Theme.S(ChipW), ry + Theme.S(7), Theme.S(ChipW), Theme.S(ChipH));
                    chip.Requested += delegate { StartListening(chip); };
                    Controls.Add(chip);
                    chips.Add(chip);
                    y += Theme.S(RowH);
                }
                y += Theme.S(SectionGap);
                bottom = Math.Max(bottom, y);
            }
            y = bottom + Theme.S(4);
            int statusY = y;
            painters.Add(g => DrawStatus(g, statusY));
            Height = y + Theme.S(32) + Theme.S(70);

            var done = new FlatButton { Style = ButtonStyle.Primary, Text = "Done", BackColor = Theme.Surface };
            done.SetBounds(Width - Theme.S(Pad) - Theme.S(120), Height - Theme.S(58), Theme.S(120), Theme.S(36));
            done.Click += delegate { Close(); };
            Controls.Add(done);

            if (cc.Problems.Count > 0)
                SetStatus("Some saved controls couldn't be used, so the original buttons are used instead: " + string.Join(", ", cc.Problems.ToArray()) + ".", true);
            else
                SetStatus("Click a control, then press the mouse button, scroll, or key you want. Esc cancels.", false);
            SyncResets();
        }

        protected override CreateParams CreateParams
        {
            get { var cp = base.CreateParams; cp.ClassStyle |= 0x20000; /* CS_DROPSHADOW */ return cp; }
        }

        protected override void OnShown(EventArgs e) { base.OnShown(e); Application.AddMessageFilter(this); }
        protected override void OnFormClosed(FormClosedEventArgs e) { Application.RemoveMessageFilter(this); base.OnFormClosed(e); }
        protected override void OnDeactivate(EventArgs e) { base.OnDeactivate(e); if (listening != null) StopListening("Cancelled: the window lost focus.", false); }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (listening == null && e.KeyCode == Keys.Escape) Close();
        }

        // ---------------- listening ----------------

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
            if ((k & InputKinds.Wheel) != 0) return "mouse button, scroll, or key";
            return "mouse button or key";
        }

        private void StopListening(string message, bool error)
        {
            if (listening != null) listening.Listening = false;
            listening = null;
            SetStatus(message, error);
        }

        /// <summary>Catches the next button / key / scroll anywhere in this window while a chip is listening.</summary>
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
                case 0x0101: case 0x0105: case 0x0102: case 0x0106: return true;   // key up / chars while listening
                case 0x0201: case 0x0203: swallowUpMsg = 0x0202; Commit("LButton"); return true;
                case 0x0204: case 0x0206: swallowUpMsg = 0x0205; Commit("RButton"); return true;
                case 0x0207: case 0x0209: swallowUpMsg = 0x0208; Commit("MButton"); return true;
                case 0x020B: case 0x020D:   // WM_XBUTTONDOWN / DBLCLK: HIWORD(wParam) = 1 (Mouse 4) or 2 (Mouse 5)
                    swallowUpMsg = 0x020C;
                    Commit(((wp >> 16) & 0xFFFF) == 2 ? "XButton2" : "XButton1");
                    return true;
                case 0x020A:                // WM_MOUSEWHEEL: HIWORD(wParam) = signed delta
                    Commit((short)((wp >> 16) & 0xFFFF) > 0 ? "WheelUp" : "WheelDown");
                    return true;
                case 0x0202: case 0x0205: case 0x0208: case 0x020C: return true;   // stray releases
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
            Apply(macroId, () => cc.Reset(macroId), def.Name + " is back to its original controls. Saved.");
        }

        private void Apply(string macroId, Func<string> write, string okText)
        {
            bool restarted;
            Cursor = Cursors.WaitCursor;
            string err;
            try { err = writer(macroId, write, out restarted); }
            finally { Cursor = Cursors.Default; }
            foreach (var c in chips) c.Text = InputBinding.DisplayName(cc.Get(c.Slot.MacroId, c.Slot.Key));
            SyncResets();
            if (err != null) SetStatus(err, true);
            else SetStatus(okText + (restarted ? " It was running, so it was restarted to use it." : ""), false);
        }

        private void SyncResets()
        {
            foreach (var kv in resets)
                kv.Value.Enabled = !cc.IsDefault(kv.Key) && (kv.Key != CombatControls.ClickerId || cc.ClickerConfigExists);
        }

        // ---------------- painting ----------------

        private void SetStatus(string text, bool error) { status = text; statusIsError = error; Invalidate(); }

        private void DrawStatus(Graphics g, int y)
        {
            if (string.IsNullOrEmpty(status)) return;
            Color c = statusIsError ? Theme.Amber : Theme.TextMuted;
            float isz = Theme.Sf(15);
            Glyphs.Draw(g, statusIsError ? "warning" : "info", new RectangleF(Theme.S(Pad), y + Theme.Sf(1), isz, isz), c, Theme.Sf(1.5f));
            using (var b = new SolidBrush(statusIsError ? Gfx.Mix(Theme.Amber, Theme.Text, 0.35f) : Theme.TextMuted))
                g.DrawString(status, helpFont, b, new RectangleF(Theme.S(Pad) + isz + Theme.Sf(10), y, Width - Theme.S(Pad * 2) - isz - Theme.Sf(10), Theme.Sf(34)));
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            Theme.Quality(g);
            g.Clear(Theme.Surface);
            using (var pen = new Pen(Theme.BorderStrong)) g.DrawRectangle(pen, 0, 0, Width - 1, Height - 1);
            using (var b = new SolidBrush(Theme.Red)) g.FillRectangle(b, 0, 0, Width, Theme.S(3));
            float isz = Theme.Sf(22);
            Glyphs.Draw(g, "combat", new RectangleF(Theme.S(Pad), Theme.Sf(28), isz, isz), Theme.Red, Theme.Sf(1.8f));
            using (var b = new SolidBrush(Theme.Text)) g.DrawString("Combat settings", titleFont, b, Theme.S(Pad) + isz + Theme.Sf(12), Theme.Sf(22));
            using (var b = new SolidBrush(Theme.TextMuted))
                g.DrawString("The buttons each combat macro listens to and sends. Each macro has its own; changes are saved right away.",
                             bodyFont, b, new RectangleF(Theme.S(Pad), Theme.Sf(62), Width - Theme.S(Pad * 2), Theme.Sf(40)));
            foreach (var p in painters) p(g);
        }

        public static void Show(IWin32Window owner, CombatControls cc, IEnumerable<MacroDefinition> combatMacros, CombatControlWriter writer)
        {
            cc.Reload();   // pick up changes made in the AutoClicker's own window
            using (var d = new CombatControlsDialog(cc, combatMacros, writer)) d.ShowDialog(owner);
        }
    }
}
