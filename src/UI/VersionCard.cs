using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using RogueDemonMacros.Macros;
using RogueDemonMacros.Processes;

namespace RogueDemonMacros.UI
{
    /// <summary>One macro version: what it is, its keys, its live state and its on/off switch.</summary>
    public sealed class VersionCard : Canvas
    {
        public readonly MacroRunner Runner;
        public readonly ToggleSwitch Toggle = new ToggleSwitch();
        private readonly FlatButton folderButton = new FlatButton { Style = ButtonStyle.Ghost, Glyph = "folder" };
        private readonly FlatButton windowButton = new FlatButton { Style = ButtonStyle.Ghost, Glyph = "window" };
        private readonly Tween hover, active, pulse;
        private readonly ToolTip tips = new ToolTip();

        private readonly Font tagFont = Theme.BodySemi(7.25f);
        private readonly Font nameFont = Theme.Display(18f);
        private readonly Font metaFont = Theme.Body(8.25f);
        private readonly Font descFont = Theme.Body(9.25f);
        private readonly Font labelFont = Theme.BodySemi(7.25f);
        private readonly Font keyFont = Theme.BodySemi(8.25f);
        private readonly Font rowFont = Theme.Body(9f);
        private readonly Font statusFont = Theme.BodySemi(9.5f);
        private readonly Font msgFont = Theme.Body(8.5f);
        private readonly Font numeralFont = Theme.DisplayBold(64f);

        private RectangleF messageClose;
        private string availability;   // why it can't run here, or null

        /// <summary>Extra info line (for example a hotkey shared with a macro of the other category).</summary>
        public string Info;

        public event EventHandler OpenFolderClicked;
        public event EventHandler ShowWindowClicked;

        public VersionCard(MacroRunner runner)
        {
            Runner = runner;
            BackColor = Theme.Surface;
            hover = new Tween(this, 0, 160);
            active = new Tween(this, 0, 260);
            pulse = new Tween(this, 0, 900);

            Controls.Add(Toggle);
            Controls.Add(folderButton);
            folderButton.Size = new Size(Theme.S(34), Theme.S(34));
            tips.SetToolTip(folderButton, "Open the macro's folder");
            folderButton.Click += delegate { if (OpenFolderClicked != null) OpenFolderClicked(this, EventArgs.Empty); };
            if (runner.Def.HasWindow)
            {
                Controls.Add(windowButton);
                windowButton.Size = folderButton.Size;
                tips.SetToolTip(windowButton, "Show / hide its window (settings)");
                windowButton.Click += delegate { if (ShowWindowClicked != null) ShowWindowClicked(this, EventArgs.Empty); };
            }
            tips.SetToolTip(Toggle, "Turn " + runner.Def.Name + " on / off");
            availability = runner.Availability();
            Sync();
        }

        /// <summary>Copies the runner's real state onto the card.</summary>
        public void Sync()
        {
            var s = Runner.State;
            Toggle.On = Runner.IsActive && s != MacroState.Stopping;
            Toggle.Busy = s == MacroState.Starting || s == MacroState.Stopping;
            active.To(Runner.IsActive ? 1 : 0);
            windowButton.Enabled = s == MacroState.Running;
            if (s == MacroState.Off || s == MacroState.Error) availability = Runner.Availability();
            Invalidate();
        }

        /// <summary>Called by the main window a few times a second: running dot glow + uptime.</summary>
        public void Heartbeat()
        {
            if (!Runner.IsActive) return;
            pulse.To(pulse.Target > 0.5f ? 0 : 1);
        }

        protected override void OnMouseEnter(EventArgs e) { hover.To(1); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hover.To(0); base.OnMouseLeave(e); }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            Cursor = messageClose.Contains(e.Location) ? Cursors.Hand : Cursors.Default;
        }

        protected override void OnMouseClick(MouseEventArgs e)
        {
            base.OnMouseClick(e);
            if (messageClose.Contains(e.Location)) { Runner.ClearMessage(); return; }
        }

        protected override void OnLayout(LayoutEventArgs e)
        {
            base.OnLayout(e);
            int p = Theme.S(20);
            Toggle.Location = new Point(Width - p - Toggle.Width, p - Theme.S(3));
            int by = Height - p - folderButton.Height + Theme.S(4);
            folderButton.Location = new Point(Width - p - folderButton.Width + Theme.S(6), by);
            windowButton.Location = new Point(folderButton.Left - windowButton.Width - Theme.S(2), by);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            Theme.Quality(g);
            g.Clear(Parent != null ? Parent.BackColor : Theme.Bg);
            var def = Runner.Def;
            float a = active.Value, h = hover.Value;
            float P = Theme.Sf(20), W = Width, H = Height;
            var card = new RectangleF(0.5f, 0.5f, W - 1, H - 1);
            float rad = Theme.Sf(14);

            // ---- surface, glow, border ----
            using (var path = Gfx.Round(card, rad))
            {
                using (var b = new SolidBrush(Gfx.Mix(Theme.Surface, Theme.SurfaceHover, h))) g.FillPath(b, path);
                if (a > 0.01f)
                {
                    var glow = new RectangleF(card.X, card.Y, card.Width, Theme.Sf(170));
                    using (var lg = new LinearGradientBrush(glow, Gfx.Alpha(Theme.Red, (int)(46 * a)), Gfx.Alpha(Theme.Red, 0), LinearGradientMode.Vertical))
                    {
                        var clip = g.Clip;
                        g.SetClip(path);
                        g.FillRectangle(lg, glow);
                        g.Clip = clip;
                    }
                }
                Color border = Gfx.Mix(Gfx.Mix(Theme.Border, Theme.BorderStrong, h), Theme.Red, a * 0.85f);
                using (var pen = new Pen(border, Theme.Sf(a > 0.5f ? 1.5f : 1f))) g.DrawPath(pen, path);
            }

            // Big faint version numeral, like a stamp.
            if (def.ShowNumber)
            using (var b = new SolidBrush(Gfx.Alpha(Gfx.Mix(Theme.Text, Theme.Red, a), (int)(10 + 12 * a))))
            {
                string num = "0" + def.Version;
                var fmt = StringFormat.GenericTypographic;
                SizeF ns = g.MeasureString(num, numeralFont, 1000, fmt);
                g.DrawString(num, numeralFont, b, W - ns.Width - P + Theme.Sf(6), Theme.Sf(46), fmt);
            }

            // ---- tag ----
            string tag = def.TagText;
            float tw = Gfx.MeasureSpaced(g, tag, tagFont, Theme.Sf(1.4f));
            var tagRect = new RectangleF(P, P, tw + Theme.Sf(18), Theme.Sf(22));
            Gfx.FillRound(g, Gfx.Mix(Theme.SurfaceRaised, Theme.Red, a), tagRect, tagRect.Height / 2);
            if (a < 0.99f) Gfx.StrokeRound(g, Gfx.Alpha(Theme.BorderStrong, (int)(255 * (1 - a))), Theme.Sf(1), tagRect, tagRect.Height / 2);
            float tagTextH = g.MeasureString("V", tagFont, 1000, StringFormat.GenericTypographic).Height;
            Gfx.DrawSpaced(g, tag, tagFont, Gfx.Mix(Theme.TextMuted, Color.White, a), tagRect.X + Theme.Sf(9), tagRect.Y + (tagRect.Height - tagTextH) / 2, Theme.Sf(1.4f));

            // ---- name + one short info line (what the macro is for) ----
            float y = P + Theme.Sf(32);
            float textW = W - P * 2;
            using (var b = new SolidBrush(Theme.Text)) g.DrawString(def.Name, nameFont, b, P - Theme.Sf(2), y);
            y += nameFont.GetHeight(g) + Theme.Sf(4);
            if (!string.IsNullOrEmpty(def.Info))
            {
                // Wraps to at most 3 lines; the faint version numeral stays behind it.
                float maxH = descFont.GetHeight(g) * 3 + 2;
                // On wide cards keep clear of the big faint number on the right.
                float infoW = def.ShowNumber && textW > Theme.Sf(300) ? textW - Theme.Sf(130) : textW;
                SizeF isz = g.MeasureString(def.Info, descFont, (int)infoW);
                var ir = new RectangleF(P, y, infoW, Math.Min(isz.Height, maxH));
                using (var b = new SolidBrush(Theme.TextMuted))
                using (var f = new StringFormat { Trimming = StringTrimming.EllipsisWord })
                    g.DrawString(def.Info, descFont, b, ir, f);
                y += ir.Height + Theme.Sf(18);
            }
            else y += Theme.Sf(18);

            // ---- bottom area (measured first so the key list knows its room) ----
            float statusY = H - P - Theme.Sf(26);
            float dividerY = statusY - Theme.Sf(12);
            string msg; Color msgColor; string msgIcon;
            PickMessage(out msg, out msgColor, out msgIcon);
            float msgH = 0;
            if (msg != null)
                msgH = g.MeasureString(msg, msgFont, (int)(textW - Theme.Sf(58))).Height + Theme.Sf(18);
            float listBottom = dividerY - Theme.Sf(10) - (msgH > 0 ? msgH + Theme.Sf(10) : 0);

            // ---- controls ----
            Gfx.DrawSpaced(g, "CONTROLS", labelFont, Theme.TextFaint, P, y, Theme.Sf(1.6f));
            y += Theme.Sf(20);
            float keyCol = 0;
            var kfmt = StringFormat.GenericTypographic;
            foreach (var k in def.Controls) keyCol = Math.Max(keyCol, g.MeasureString(k.Keys, keyFont, 1000, kfmt).Width + Theme.Sf(18));
            keyCol = Math.Min(keyCol, textW * 0.5f);
            float rowH = Theme.Sf(25);
            for (int i = 0; i < def.Controls.Length; i++)
            {
                if (y + rowH > listBottom + Theme.Sf(4)) break;   // never draw over the status area
                var k = def.Controls[i];
                SizeF ks = g.MeasureString(k.Keys, keyFont, 1000, kfmt);
                var chip = new RectangleF(P, y + Theme.Sf(2), Math.Min(ks.Width + Theme.Sf(18), keyCol), rowH - Theme.Sf(8));
                Gfx.FillRound(g, Theme.SurfaceRaised, chip, Theme.Sf(5));
                Gfx.StrokeRound(g, Theme.BorderStrong, Theme.Sf(1), chip, Theme.Sf(5));
                using (var b = new SolidBrush(Theme.Text))
                    g.DrawString(k.Keys, keyFont, b, chip.X + Theme.Sf(9), chip.Y + (chip.Height - ks.Height) / 2, kfmt);
                using (var b = new SolidBrush(Theme.TextMuted))
                {
                    float ah = g.MeasureString(k.Action, rowFont, 1000, kfmt).Height;
                    var ar = new RectangleF(P + keyCol + Theme.Sf(12), chip.Y + (chip.Height - ah) / 2, textW - keyCol - Theme.Sf(12), ah + 2);
                    using (var f = new StringFormat(kfmt) { Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap })
                        g.DrawString(k.Action, rowFont, b, ar, f);
                }
                y += rowH;
            }

            // ---- message box ----
            messageClose = RectangleF.Empty;
            if (msg != null)
            {
                var box = new RectangleF(P, dividerY - Theme.Sf(10) - msgH, textW, msgH);
                Gfx.FillRound(g, Gfx.Alpha(msgColor, 22), box, Theme.Sf(8));
                Gfx.StrokeRound(g, Gfx.Alpha(msgColor, 90), Theme.Sf(1), box, Theme.Sf(8));
                float isz = Theme.Sf(15);
                Glyphs.Draw(g, msgIcon, new RectangleF(box.X + Theme.Sf(11), box.Y + Theme.Sf(9), isz, isz), msgColor, Theme.Sf(1.5f));
                using (var b = new SolidBrush(Gfx.Mix(msgColor, Theme.Text, 0.35f)))
                    g.DrawString(msg, msgFont, b, new RectangleF(box.X + Theme.Sf(34), box.Y + Theme.Sf(9), box.Width - Theme.Sf(58), box.Height - Theme.Sf(12)));
                if (Runner.Message != null && msg == Runner.Message)
                {
                    float cs = Theme.Sf(14);
                    messageClose = new RectangleF(box.Right - cs - Theme.Sf(8), box.Y + Theme.Sf(8), cs, cs);
                    Glyphs.Draw(g, "close", messageClose, Theme.TextMuted, Theme.Sf(1.3f));
                }
            }

            // ---- divider + status ----
            using (var pen = new Pen(Theme.Border, Theme.Sf(1))) g.DrawLine(pen, P, dividerY, W - P, dividerY);
            DrawStatus(g, P, statusY);
        }

        private void PickMessage(out string msg, out Color color, out string icon)
        {
            msg = null; color = Theme.TextMuted; icon = "info";
            if (Runner.Message != null)
            {
                msg = Runner.Message;
                color = Runner.MessageIsError ? Theme.Amber : Theme.TextMuted;
                icon = Runner.MessageIsError ? "warning" : "info";
            }
            else if (!Runner.IsActive && availability != null)
            {
                msg = availability; color = Theme.Amber; icon = "warning";
            }
            else if (Info != null && Runner.IsActive)
            {
                msg = Info; color = Theme.Amber; icon = "info";
            }
        }

        private void DrawStatus(Graphics g, float x, float y)
        {
            var s = Runner.State;
            string label; Color dot;
            switch (s)
            {
                case MacroState.Running:
                    var up = DateTime.Now - Runner.StartedAt;
                    label = "Running   " + (up.TotalHours >= 1 ? ((int)up.TotalHours) + ":" + up.ToString("mm\\:ss") : up.ToString("m\\:ss"));
                    dot = Theme.Red; break;
                case MacroState.Starting: label = "Starting…"; dot = Theme.TextMuted; break;
                case MacroState.Stopping: label = "Stopping…"; dot = Theme.TextMuted; break;
                case MacroState.Error: label = "Couldn't run"; dot = Theme.Amber; break;
                default: label = "Off"; dot = Theme.TextFaint; break;
            }
            float d = Theme.Sf(8);
            float cy = y + Theme.Sf(13);
            if (s == MacroState.Running)
            {
                float gw = d * (1.8f + pulse.Value * 1.2f);
                using (var b = new SolidBrush(Gfx.Alpha(Theme.Red, (int)(70 - pulse.Value * 45))))
                    g.FillEllipse(b, x + d / 2 - gw / 2, cy - gw / 2, gw, gw);
            }
            using (var b = new SolidBrush(dot)) g.FillEllipse(b, x, cy - d / 2, d, d);
            using (var b = new SolidBrush(s == MacroState.Off ? Theme.TextMuted : Theme.Text))
            {
                float th = statusFont.GetHeight(g);
                g.DrawString(label, statusFont, b, x + d + Theme.Sf(10), cy - th / 2);
                if (s == MacroState.Running && Runner.Pid != 0)
                {
                    float lw = g.MeasureString(label, statusFont).Width;
                    using (var fb = new SolidBrush(Theme.TextFaint))
                        g.DrawString("PID " + Runner.Pid, metaFont, fb, x + d + Theme.Sf(10) + lw + Theme.Sf(4), cy - metaFont.GetHeight(g) / 2);
                }
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) tips.Dispose();
            base.Dispose(disposing);
        }
    }
}
