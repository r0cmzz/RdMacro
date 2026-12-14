using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using RogueDemonMacros.Performance;

namespace RogueDemonMacros.UI
{
    /// <summary>Asks for one line of text (for example a configuration name).</summary>
    public sealed class TextInputDialog : Form
    {
        private readonly TextBox box = new TextBox();
        private readonly string title, prompt;
        private readonly Font titleFont = Theme.Display(15f);
        private readonly Font bodyFont = Theme.Body(9.5f);

        private TextInputDialog(string title, string prompt, string value)
        {
            this.title = title; this.prompt = prompt;
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.CenterParent;
            ShowInTaskbar = false;
            BackColor = Theme.Surface;
            DoubleBuffered = true;
            Size = new Size(Theme.S(440), Theme.S(196));
            box.BorderStyle = BorderStyle.FixedSingle;
            box.BackColor = Theme.SurfaceRaised;
            box.ForeColor = Theme.Text;
            box.Font = Theme.Body(10f);
            box.Text = value;
            box.SetBounds(Theme.S(26), Theme.S(86), Width - Theme.S(52), box.PreferredHeight);
            Controls.Add(box);
            var ok = new FlatButton { Style = ButtonStyle.Primary, Text = "Save", BackColor = Theme.Surface };
            ok.SetBounds(Width - Theme.S(26) - Theme.S(120), Height - Theme.S(56), Theme.S(120), Theme.S(34));
            ok.Click += delegate { if (box.Text.Trim().Length > 0) DialogResult = DialogResult.OK; };
            Controls.Add(ok);
            var no = new FlatButton { Style = ButtonStyle.Ghost, Text = "Cancel", BackColor = Theme.Surface };
            no.SetBounds(ok.Left - Theme.S(100), ok.Top, Theme.S(90), Theme.S(34));
            no.Click += delegate { DialogResult = DialogResult.Cancel; };
            Controls.Add(no);
            box.KeyDown += delegate (object s, KeyEventArgs e)
            {
                if (e.KeyCode == Keys.Enter && box.Text.Trim().Length > 0) { e.SuppressKeyPress = true; DialogResult = DialogResult.OK; }
                if (e.KeyCode == Keys.Escape) { e.SuppressKeyPress = true; DialogResult = DialogResult.Cancel; }
            };
        }

        protected override CreateParams CreateParams { get { var cp = base.CreateParams; cp.ClassStyle |= 0x20000; return cp; } }

        protected override void OnShown(EventArgs e) { base.OnShown(e); box.Focus(); box.SelectAll(); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            Theme.Quality(g);
            g.Clear(Theme.Surface);
            using (var pen = new Pen(Theme.BorderStrong)) g.DrawRectangle(pen, 0, 0, Width - 1, Height - 1);
            using (var b = new SolidBrush(Theme.Red)) g.FillRectangle(b, 0, 0, Width, Theme.S(3));
            using (var b = new SolidBrush(Theme.Text)) g.DrawString(title, titleFont, b, Theme.Sf(24), Theme.Sf(20));
            using (var b = new SolidBrush(Theme.TextMuted)) g.DrawString(prompt, bodyFont, b, Theme.Sf(26), Theme.Sf(56));
        }

        public static string Ask(IWin32Window owner, string title, string prompt, string value)
        {
            using (var d = new TextInputDialog(title, prompt, value))
                return d.ShowDialog(owner) == DialogResult.OK ? d.box.Text.Trim() : null;
        }
    }

    /// <summary>Read-only text in the app's style ("View configuration").</summary>
    public sealed class TextViewerDialog : Form
    {
        private readonly string title;
        private readonly Font titleFont = Theme.Display(15f);

        private TextViewerDialog(string title, string text)
        {
            this.title = title;
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.CenterParent;
            ShowInTaskbar = false;
            BackColor = Theme.Surface;
            Size = new Size(Theme.S(820), Theme.S(560));
            var box = new TextBox
            {
                Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Both, WordWrap = false,
                BorderStyle = BorderStyle.None, BackColor = Theme.Bg, ForeColor = Theme.Text,
                Font = Theme.Mono(9f), Text = text.Replace("\r\n", "\n").Replace("\n", "\r\n"),
            };
            box.SetBounds(Theme.S(20), Theme.S(60), Width - Theme.S(40), Height - Theme.S(130));
            Controls.Add(box);
            var close = new FlatButton { Style = ButtonStyle.Primary, Text = "Close", BackColor = Theme.Surface };
            close.SetBounds(Width - Theme.S(20) - Theme.S(110), Height - Theme.S(54), Theme.S(110), Theme.S(34));
            close.Click += delegate { Close(); };
            Controls.Add(close);
            var copy = new FlatButton { Style = ButtonStyle.Ghost, Text = "Copy", BackColor = Theme.Surface };
            copy.SetBounds(close.Left - Theme.S(100), close.Top, Theme.S(90), Theme.S(34));
            copy.Click += delegate { try { Clipboard.SetText(text); copy.Text = "Copied"; } catch (Exception) { } };
            Controls.Add(copy);
            KeyPreview = true;
            KeyDown += delegate (object s, KeyEventArgs e) { if (e.KeyCode == Keys.Escape) Close(); };
        }

        protected override CreateParams CreateParams { get { var cp = base.CreateParams; cp.ClassStyle |= 0x20000; return cp; } }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            Theme.Quality(g);
            g.Clear(Theme.Surface);
            using (var pen = new Pen(Theme.BorderStrong)) g.DrawRectangle(pen, 0, 0, Width - 1, Height - 1);
            using (var b = new SolidBrush(Theme.Red)) g.FillRectangle(b, 0, 0, Width, Theme.S(3));
            using (var b = new SolidBrush(Theme.Text)) g.DrawString(title, titleFont, b, Theme.Sf(20), Theme.Sf(18));
        }

        public static void Show(IWin32Window owner, string title, string text)
        {
            using (var d = new TextViewerDialog(title, text)) d.ShowDialog(owner);
        }
    }

    /// <summary>
    /// Lets the user add their own Fast Flags on top of the built-in RnmFastFlag preset, edited as the
    /// flat JSON format everyone shares. Returns the custom flags to keep, or null if cancelled.
    /// </summary>
    public sealed class CustomFlagsDialog : Form
    {
        private readonly FlagRules rules;
        private readonly TextBox box;
        private readonly Label statusLabel;
        private readonly Font titleFont = Theme.Display(15f);
        private readonly Font bodyFont = Theme.Body(9f);
        private List<FlagEntry> result;

        private CustomFlagsDialog(FlagRules rules, List<FlagEntry> existing)
        {
            this.rules = rules;
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.CenterParent;
            ShowInTaskbar = false;
            BackColor = Theme.Surface;
            DoubleBuffered = true;
            Size = new Size(Theme.S(820), Theme.S(600));

            box = new TextBox
            {
                Multiline = true, ScrollBars = ScrollBars.Both, WordWrap = false, AcceptsTab = true,
                BorderStyle = BorderStyle.FixedSingle, BackColor = Theme.Bg, ForeColor = Theme.Text,
                Font = Theme.Mono(9.5f),
            };
            string pre = existing != null && existing.Count > 0
                ? FlatJson.Write(existing.Select(f => new FlatJson.Entry(f.Name, f.Raw)))
                : "";
            box.Text = pre.Replace("\r\n", "\n").Replace("\n", "\r\n");
            box.SetBounds(Theme.S(24), Theme.S(96), Width - Theme.S(48), Height - Theme.S(176));
            box.TextChanged += delegate { UpdateStatus(); };
            Controls.Add(box);

            statusLabel = new Label { AutoSize = false, Font = Theme.Body(8.75f), ForeColor = Theme.TextMuted, BackColor = Theme.Surface };
            statusLabel.SetBounds(Theme.S(24), Height - Theme.S(64), Width - Theme.S(300), Theme.S(44));
            Controls.Add(statusLabel);

            var ok = new FlatButton { Style = ButtonStyle.Primary, Text = "Save", BackColor = Theme.Surface };
            ok.SetBounds(Width - Theme.S(24) - Theme.S(120), Height - Theme.S(56), Theme.S(120), Theme.S(34));
            ok.Click += delegate { Save(); };
            Controls.Add(ok);
            var no = new FlatButton { Style = ButtonStyle.Ghost, Text = "Cancel", BackColor = Theme.Surface };
            no.SetBounds(ok.Left - Theme.S(100), ok.Top, Theme.S(90), Theme.S(34));
            no.Click += delegate { DialogResult = DialogResult.Cancel; };
            Controls.Add(no);

            KeyPreview = true;
            KeyDown += delegate (object s, KeyEventArgs e) { if (e.KeyCode == Keys.Escape) DialogResult = DialogResult.Cancel; };
            UpdateStatus();
        }

        protected override CreateParams CreateParams { get { var cp = base.CreateParams; cp.ClassStyle |= 0x20000; return cp; } }
        protected override void OnShown(EventArgs e) { base.OnShown(e); box.Focus(); }

        private List<FlatJson.Entry> TryParse(out string error)
        {
            error = null;
            string text = (box.Text ?? "").Trim();
            if (text.Length == 0) return new List<FlatJson.Entry>();
            try { return FlatJson.Parse(text); }
            catch (Exception ex) { error = ex.Message; return null; }
        }

        private void UpdateStatus()
        {
            string err;
            var entries = TryParse(out err);
            if (entries == null)
            {
                statusLabel.ForeColor = Theme.Amber;
                statusLabel.Text = "Not valid JSON yet: " + err;
                return;
            }
            // Every flag is kept and written; this only tells the user which ones Roblox will actually read.
            int reads = 0;
            foreach (var e in entries)
            {
                string why;
                if (rules.Check(e.Key, e.Raw, out why) == FlagSupport.Supported) reads++;
            }
            statusLabel.ForeColor = Theme.TextMuted;
            statusLabel.Text = entries.Count + " flag" + (entries.Count == 1 ? "" : "s") + " will be written   ·   "
                + reads + " Roblox reads   ·   " + (entries.Count - reads) + " Roblox ignores";
        }

        private void Save()
        {
            string err;
            var entries = TryParse(out err);
            if (entries == null) { ThemedDialog.Tell(this, "Can't save yet", "Your flags aren't valid JSON:\n\n" + err + "\n\nUse the format:\n{\n  \"FFlagExample\": \"True\"\n}"); return; }
            // Keep every flag exactly as written: the user decides what goes into Roblox.
            result = entries.Select(e => new FlagEntry { Name = e.Key, Raw = e.Raw, ImportedRaw = e.Raw, Enabled = true, Custom = true }).ToList();
            DialogResult = DialogResult.OK;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            Theme.Quality(g);
            g.Clear(Theme.Surface);
            using (var pen = new Pen(Theme.BorderStrong)) g.DrawRectangle(pen, 0, 0, Width - 1, Height - 1);
            using (var b = new SolidBrush(Theme.Red)) g.FillRectangle(b, 0, 0, Width, Theme.S(3));
            using (var b = new SolidBrush(Theme.Text)) g.DrawString("Your Fast Flags", titleFont, b, Theme.Sf(24), Theme.Sf(18));
            using (var b = new SolidBrush(Theme.TextMuted))
            {
                g.DrawString("Paste or type Fast Flags in the usual JSON format. They become a set with its own card and switch.", bodyFont, b, Theme.Sf(24), Theme.Sf(52));
                g.DrawString("Every flag is written. Roblox only reads flags on its allowlist; it ignores the others.", bodyFont, b, Theme.Sf(24), Theme.Sf(70));
            }
        }

        /// <summary>Shows the editor. Returns the custom flags to keep, or null if cancelled.</summary>
        public static List<FlagEntry> Edit(IWin32Window owner, FlagRules rules, List<FlagEntry> existing)
        {
            using (var d = new CustomFlagsDialog(rules, existing))
                return d.ShowDialog(owner) == DialogResult.OK ? d.result : null;
        }
    }

    /// <summary>Dark drop-down menus that match the app.</summary>
    public static class DarkMenu
    {
        private sealed class Colors : ProfessionalColorTable
        {
            public override Color ToolStripDropDownBackground { get { return Theme.SurfaceRaised; } }
            public override Color ImageMarginGradientBegin { get { return Theme.SurfaceRaised; } }
            public override Color ImageMarginGradientMiddle { get { return Theme.SurfaceRaised; } }
            public override Color ImageMarginGradientEnd { get { return Theme.SurfaceRaised; } }
            public override Color MenuBorder { get { return Theme.BorderStrong; } }
            public override Color MenuItemBorder { get { return Theme.Red; } }
            public override Color MenuItemSelected { get { return Theme.RedDeep; } }
            public override Color SeparatorDark { get { return Theme.Border; } }
            public override Color SeparatorLight { get { return Theme.Border; } }
            public override Color CheckBackground { get { return Theme.RedDeep; } }
            public override Color CheckSelectedBackground { get { return Theme.RedDeep; } }
            public override Color CheckPressedBackground { get { return Theme.RedDeep; } }
        }

        private sealed class Renderer : ToolStripProfessionalRenderer
        {
            public Renderer() : base(new Colors()) { RoundedEdges = false; }
            protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
            {
                e.TextColor = e.Item.Enabled ? Theme.Text : Theme.TextFaint;
                base.OnRenderItemText(e);
            }
            protected override void OnRenderItemCheck(ToolStripItemImageRenderEventArgs e)
            {
                var r = e.ImageRectangle;
                Glyphs.Draw(e.Graphics, "check", new RectangleF(r.X, r.Y, r.Width, r.Height), Theme.RedSoft, Theme.Sf(1.6f));
            }
        }

        public static ContextMenuStrip Create()
        {
            return new ContextMenuStrip { Renderer = new Renderer(), Font = Theme.Body(9.5f), ShowImageMargin = true, BackColor = Theme.SurfaceRaised };
        }
    }
}
