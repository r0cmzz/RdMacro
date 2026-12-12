using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using RogueDemonMacros.Macros;
using RogueDemonMacros.Performance;

namespace RogueDemonMacros.UI
{
    /// <summary>
    /// PERFORMANCE: Fast Flags (the built-in RnmFastFlag preset, or your own), applied to Roblox for real.
    /// The switch shows the state read from Roblox's files (FlagEngine.Detect), never a remembered one.
    /// </summary>
    public sealed class PerformancePage : Canvas
    {
        public readonly MacroCategory Category;
        private readonly FlagEngine engine;
        private readonly ConfigStore store;
        private readonly Action<string, ToastKind> toast;
        private readonly string selectedFile;
        private List<FlagConfig> configs = new List<FlagConfig>();
        private FlagConfig current;
        private StateReport state = new StateReport { Headline = "INACTIVE" };
        private readonly List<string> importNotes = new List<string>();
        private string filter = "all";
        private bool busy;
        private readonly Timer poll = new Timer { Interval = 3000 };

        private readonly StatusCard status;
        private readonly Canvas flagsCard = new Canvas { BackColor = Theme.Surface };
        private readonly FlagList list;
        private readonly FlatButton configButton = new FlatButton { Style = ButtonStyle.Outline, Glyph = "chevron" };
        private readonly FlatButton reimport = new FlatButton { Style = ButtonStyle.Ghost, Text = "Re-import from VeloStrap" };
        private readonly List<Chip> chips = new List<Chip>();
        private readonly ToolTip tips = new ToolTip();

        private readonly Font kickerFont = Theme.BodySemi(7.5f);
        private readonly Font titleFont = Theme.DisplayBold(25f);
        private readonly Font subFont = Theme.Body(9.5f);
        private readonly Font smallLabel = Theme.BodySemi(7.25f);
        private readonly Font noteFont = Theme.Body(8.5f);

        public event Action StateChanged;
        public const int HeaderHeight = 100;

        public PerformancePage(MacroCategory cat, int index, FlagEngine engine, Action<string, ToastKind> toast)
        {
            Category = cat;
            this.engine = engine;
            this.toast = toast;
            store = new ConfigStore(engine.DataDir);
            selectedFile = Path.Combine(engine.DataDir, "selected.txt");
            BackColor = Theme.Bg;
            Index = index;

            status = new StatusCard(this);
            Controls.Add(status);
            Controls.Add(flagsCard);

            list = new FlagList(Classify);
            list.EnabledToggled += f => { f.Enabled = !f.Enabled; SaveCurrent(); UpdateCounts(); status.Invalidate(); };
            list.ValueEdited = EditValue;
            flagsCard.Controls.Add(list);

            configButton.Glyph = null;   // RnmFastFlag v.1 is the only configuration: nothing to choose
            configButton.Cursor = Cursors.Default;
            flagsCard.Controls.Add(configButton);
            tips.SetToolTip(configButton, "RnmFastFlag v.1: the app's own Fast Flags (the only configuration)");
            reimport.Click += delegate { Reimport(); };
            flagsCard.Controls.Add(reimport);
            foreach (var id in new[] { "all", "applies", "ignored", "invalid" })
            {
                var chip = new Chip { Id = id };
                chip.Click += delegate { filter = chip.Id; RefreshList(); };
                chips.Add(chip);
                flagsCard.Controls.Add(chip);
            }
            flagsCard.Paint += PaintFlagsCard;
            flagsCard.Resize += delegate { LayoutFlagsCard(); };

            poll.Tick += delegate { if (!busy) RefreshState(true); };
            poll.Start();

            LoadConfigs();
            RefreshState(false);
        }

        public readonly int Index;
        public StateReport State { get { return state; } }

        // ================================================================ data

        private FlagSupport Classify(FlagEntry f, out string why) { return engine.Rules.Check(f.Name, f.Raw, out why); }

        private void LoadConfigs()
        {
            importNotes.Clear();
            // RnmFastFlag v.1 is the ONLY configuration. Every other saved copy in the app (VeloStrap, the old
            // "Rogue Demon · Smooth", imports) is deleted. Only the app's own copies: VeloStrap's files and your
            // Desktop files are never touched, and nothing is imported from them any more.
            var all = store.LoadAll();
            var rnm = all.FirstOrDefault(c => c.Name == RogueDemonPreset.Name);
            if (rnm == null)
            {
                rnm = RogueDemonPreset.Create();
                try { store.Save(rnm); } catch (Exception ex) { importNotes.Add("Couldn't save RnmFastFlag v.1: " + ex.Message); }
            }
            foreach (var other in all.Where(c => c.Name != RogueDemonPreset.Name))
            {
                try { store.Delete(other.Name); } catch (Exception) { }
            }
            configs = new List<FlagConfig> { rnm };
            current = rnm;
            try { File.WriteAllText(selectedFile, rnm.Name); } catch (Exception) { }

            // Another configuration is applied to Roblox (an old one)? Switch it over: put Roblox's files back
            // exactly as they were before it, then apply RnmFastFlag v.1 instead.
            Ledger ledger = null;
            try { ledger = engine.LoadLedger(); } catch (Exception) { }
            if (ledger != null && ledger.ConfigName != rnm.Name)
            {
                var off = engine.Revert();
                if (!off.Ok)
                    importNotes.Add("The old flags \"" + ledger.ConfigName + "\" couldn't be switched off: " + off.Message);
                else
                {
                    var on = engine.Apply(rnm);
                    importNotes.Add(on.Ok
                        ? "Switched from \"" + ledger.ConfigName + "\" to RnmFastFlag v.1. Close Roblox completely and start it again."
                        : "The old flags were switched off, but RnmFastFlag v.1 couldn't be applied: " + on.Message);
                }
            }
            AfterConfigChange();
        }

        public static string DesktopFlagsFolder
        {
            get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), @"Macros\FastFlags"); }
        }

        private static IEnumerable<string> DesktopFlagFiles()
        {
            string dir = DesktopFlagsFolder;
            if (!Directory.Exists(dir)) return new string[0];
            return Directory.GetFiles(dir).Where(f => f.EndsWith(".txt", StringComparison.OrdinalIgnoreCase) || f.EndsWith(".json", StringComparison.OrdinalIgnoreCase));
        }

        private string Unique(string name)
        {
            string n = name; int i = 2;
            while (configs.Any(c => c.Name == n)) n = name + " (" + (i++) + ")";
            return n;
        }

        private void SaveCurrent()
        {
            if (current == null) return;
            try { store.Save(current); }
            catch (Exception ex) { toast("Couldn't save the configuration: " + ex.Message, ToastKind.Error); }
        }

        private string EditValue(FlagEntry f, string text)
        {
            string raw = FlatJson.ToRaw(text, f.Raw);
            string why;
            if (engine.Rules.Check(f.Name, raw, out why) != FlagSupport.Supported)
            {
                toast(why ?? "That value isn't allowed.", ToastKind.Error);
                return why ?? "not allowed";
            }
            f.Raw = raw;
            SaveCurrent();
            status.Invalidate();
            if (state.IsOn) toast(f.Name + " changed. Use Re-apply to put the new value into Roblox.", ToastKind.Info);
            return null;
        }

        private void AfterConfigChange()
        {
            if (current != null) try { File.WriteAllText(selectedFile, current.Name); } catch (Exception) { }
            configButton.Text = current == null ? "No configuration" : current.Name;
            UpdateReimport();
            UpdateCounts();
            RefreshList();
            status.Invalidate();
        }

        private void UpdateReimport()
        {
            reimport.Visible = false;   // VeloStrap is no longer used
        }

        private bool VeloSourceChanged(FlagConfig c)
        {
            if (c.SourceFile == null || !File.Exists(c.SourceFile)) return false;
            return FlagConfig.HashFile(c.SourceFile) != c.SourceHash;
        }

        private int Count(string kind)
        {
            if (current == null) return 0;
            string why;
            switch (kind)
            {
                case "applies": return current.Flags.Count(f => Classify(f, out why) == FlagSupport.Supported);
                case "ignored": return current.Flags.Count(f => Classify(f, out why) == FlagSupport.NotAllowlisted);
                case "invalid": return current.Flags.Count(f => Classify(f, out why) == FlagSupport.Invalid);
                default: return current.Flags.Count;
            }
        }

        private void UpdateCounts()
        {
            foreach (var c in chips)
            {
                string label = c.Id == "all" ? "All" : c.Id == "applies" ? "Roblox reads" : c.Id == "ignored" ? "Ignored" : "Invalid";
                c.Text = label + "  " + Count(c.Id);
                c.Selected = c.Id == filter;
            }
            LayoutFlagsCard();
        }

        private void RefreshList()
        {
            foreach (var c in chips) c.Selected = c.Id == filter;
            if (current == null) { list.SetItems(null); return; }
            string why;
            IEnumerable<FlagEntry> q = current.Flags;
            if (filter == "applies") q = q.Where(f => Classify(f, out why) == FlagSupport.Supported);
            else if (filter == "ignored") q = q.Where(f => Classify(f, out why) == FlagSupport.NotAllowlisted);
            else if (filter == "invalid") q = q.Where(f => Classify(f, out why) == FlagSupport.Invalid);
            // Flags Roblox reads first, then the rest, each in file order.
            list.SetItems(q.OrderBy(f => (int)Classify(f, out why)).ToList());
        }

        /// <summary>Reads the real state from disk. quiet = from the timer (only speak up if it changed by itself).</summary>
        public void RefreshState(bool quiet)
        {
            var before = state;
            try { state = engine.Detect(); }
            catch (Exception ex) { state = new StateReport { State = FlagState.ChangedOutside, Headline = "CAN'T READ STATE" }; state.Details.Add(ex.Message); }
            if (quiet && before != null && before.State != state.State)
            {
                if (state.State == FlagState.ChangedOutside) toast("Fast Flags: Roblox's flag file was changed outside the app. Check the Performance page.", ToastKind.Error);
                else if (state.State == FlagState.NeedsReapply) toast("Fast Flags: Roblox updated, so the new version needs Re-apply.", ToastKind.Info);
            }
            // (VeloStrap re-import removed)
            status.Sync();
            Invalidate(new Rectangle(0, 0, Width, Theme.S(HeaderHeight)));
            if (StateChanged != null) StateChanged();
        }

        /// <summary>The applied values differ from the selected configuration (edits since applying).</summary>
        private bool PendingChanges()
        {
            Ledger l;
            try { l = engine.LoadLedger(); } catch (Exception) { return false; }
            if (l == null || current == null || l.Targets.Count == 0) return false;
            if (l.ConfigName != current.Name) return true;
            var applied = l.Targets[0].Keys.ToDictionary(k => k.Name, k => k.Written);
            var want = engine.Applicable(current).ToDictionary(f => f.Name, f => f.Raw);
            return applied.Count != want.Count || want.Any(kv => !applied.ContainsKey(kv.Key) || applied[kv.Key] != kv.Value);
        }

        // ================================================================ actions

        private void Run(string what, Func<OperationResult> op)
        {
            if (busy) return;
            busy = true;
            status.SetBusy(true);
            Cursor = Cursors.WaitCursor;
            OperationResult r;
            try { r = op(); }
            catch (Exception ex) { r = new OperationResult { Ok = false, Message = ex.Message }; }
            finally { busy = false; status.SetBusy(false); Cursor = Cursors.Default; }
            RefreshState(false);
            Report(what, r);
        }

        private void Report(string what, OperationResult r)
        {
            var conflicts = r.Notes.Where(n => n.Contains("changed by something else") || n.Contains("deleted by something else")).ToList();
            if (!r.Ok)
                ThemedDialog.Tell(FindForm(), what + " didn't work", r.Message + (r.Notes.Count > 0 ? "\n\n" + string.Join("\n", r.Notes.ToArray()) : ""));
            else if (conflicts.Count > 0)
                ThemedDialog.Tell(FindForm(), what + ": done, with conflicts", r.Message + "\n\nNot overwritten (newer than what the app wrote):\n• " + string.Join("\n• ", conflicts.ToArray()));
            else
                toast(r.Message + (r.Notes.Count > 0 ? " " + string.Join(" ", r.Notes.Where(n => n.StartsWith("Roblox is open")).ToArray()) : ""), ToastKind.Success);
        }

        public void ToggleRequested()
        {
            if (state.IsOn) Run("Turning off", engine.Revert);
            else
            {
                if (current == null) { toast("Import a configuration first.", ToastKind.Error); return; }
                Run("Applying", () => engine.Apply(current));
            }
        }

        public void Reapply()
        {
            if (current == null) return;
            Run("Re-apply", delegate
            {
                var off = engine.Revert();
                if (!off.Ok) return off;
                var on = engine.Apply(current);
                on.Notes.InsertRange(0, off.Notes.Where(n => n.Contains("something else")));
                return on;
            });
        }

        private void ShowConfigMenu()
        {
            var m = DarkMenu.Create();
            foreach (var c in configs)
            {
                var cc = c;
                var item = new ToolStripMenuItem(c.Name + "   (" + c.Flags.Count + " flags)") { Checked = c == current };
                item.Click += delegate { current = cc; AfterConfigChange(); if (state.IsOn && PendingChanges()) toast("\"" + cc.Name + "\" is selected. Use Re-apply to switch Roblox to it.", ToastKind.Info); };
                m.Items.Add(item);
            }
            m.Items.Add(new ToolStripSeparator());
            var save = new ToolStripMenuItem("Save a copy as…");
            save.Click += delegate { SaveAs(); };
            m.Items.Add(save);
            var del = new ToolStripMenuItem("Delete this configuration") { Enabled = current != null && configs.Count > 1 };
            del.Click += delegate { DeleteCurrent(); };
            m.Items.Add(del);
            m.Show(configButton, new Point(0, configButton.Height + Theme.S(4)));
        }

        public void SaveAs()
        {
            if (current == null) return;
            string name = TextInputDialog.Ask(FindForm(), "Save configuration", "Name for a copy of \"" + current.Name + "\":", Unique(current.Name + " copy"));
            if (name == null) return;
            if (configs.Any(c => c.Name == name)) { toast("A configuration named \"" + name + "\" already exists.", ToastKind.Error); return; }
            var json = new System.Web.Script.Serialization.JavaScriptSerializer();
            var copy = json.Deserialize<FlagConfig>(json.Serialize(current));
            copy.Name = name;
            copy.SourceFile = null;
            store.Save(copy);
            configs.Add(copy);
            current = copy;
            AfterConfigChange();
            toast("Saved \"" + name + "\".", ToastKind.Success);
        }

        private void DeleteCurrent()
        {
            if (current == null) return;
            Ledger l = null;
            try { l = engine.LoadLedger(); } catch (Exception) { }
            if (l != null && l.ConfigName == current.Name) { toast("\"" + current.Name + "\" is applied right now. Turn it off first.", ToastKind.Error); return; }
            if (!ThemedDialog.Ask(FindForm(), "Delete configuration", "Delete \"" + current.Name + "\" from the app?\n\nOnly the app's saved copy is deleted. Your original files (VeloStrap, Desktop) are not touched.", "Delete", "Cancel")) return;
            store.Delete(current.Name);
            configs.Remove(current);
            current = configs.FirstOrDefault();
            AfterConfigChange();
        }

        private void Reimport()
        {
            if (current == null || current.SourceFile == null) return;
            try
            {
                var fresh = FlagConfig.FromFile(current.Name, current.SourceFile);
                // keep your on/off choices for flags that are still there
                foreach (var f in fresh.Flags)
                {
                    var old = current.Flags.FirstOrDefault(o => o.Name == f.Name);
                    if (old != null) f.Enabled = old.Enabled;
                }
                int i = configs.IndexOf(current);
                configs[i] = fresh;
                current = fresh;
                store.Save(fresh);
                AfterConfigChange();
                toast("Re-imported " + fresh.Flags.Count + " flags from " + fresh.SourceFile + "." + (state.IsOn ? " Use Re-apply to put them into Roblox." : ""), ToastKind.Success);
            }
            catch (Exception ex) { toast(ex.Message, ToastKind.Error); }
        }

        public void Import()
        {
            using (var d = new OpenFileDialog { Title = "Import a Fast Flags file", Filter = "Flag files (*.json;*.txt)|*.json;*.txt|All files (*.*)|*.*" })
            {
                d.InitialDirectory = Directory.Exists(DesktopFlagsFolder) ? DesktopFlagsFolder : Environment.GetFolderPath(Environment.SpecialFolder.Desktop);
                if (d.ShowDialog(FindForm()) != DialogResult.OK) return;
                try
                {
                    var c = FlagConfig.FromFile(Unique(Path.GetFileNameWithoutExtension(d.FileName)), d.FileName);
                    store.Save(c);
                    configs.Add(c);
                    current = c;
                    AfterConfigChange();
                    string why;
                    toast("Imported \"" + c.Name + "\": " + c.Flags.Count + " flags, " + c.Flags.Count(f => Classify(f, out why) == FlagSupport.Supported) + " that Roblox reads.", ToastKind.Success);
                }
                catch (Exception ex) { ThemedDialog.Tell(FindForm(), "Import didn't work", ex.Message); }
            }
        }

        public void Export()
        {
            if (current == null) return;
            using (var d = new SaveFileDialog { Title = "Export configuration", Filter = "JSON (*.json)|*.json", FileName = current.Name + ".json" })
            {
                if (d.ShowDialog(FindForm()) != DialogResult.OK) return;
                try
                {
                    File.WriteAllText(d.FileName, current.ToFlatJson(false));
                    toast("Exported " + current.Flags.Count + " flags (VeloStrap / Bloxstrap format) to " + d.FileName, ToastKind.Success);
                }
                catch (Exception ex) { toast("Export failed: " + ex.Message, ToastKind.Error); }
            }
        }

        public void BackupNow()
        {
            try { string id = engine.Backup("manual"); toast("Backup saved: " + id, ToastKind.Success); }
            catch (Exception ex) { toast("Backup failed: " + ex.Message, ToastKind.Error); }
        }

        public void RestoreMenu(Control anchor)
        {
            var m = DarkMenu.Create();
            var ids = engine.Backups().Take(15).ToList();
            if (ids.Count == 0) m.Items.Add(new ToolStripMenuItem("No backups yet") { Enabled = false });
            foreach (var id in ids)
            {
                var iid = id;
                var item = new ToolStripMenuItem(Pretty(id));
                item.Click += delegate
                {
                    if (!ThemedDialog.Ask(FindForm(), "Restore backup", "Put Roblox's flag files back exactly as they were at " + Pretty(iid) + "?\n\nA backup of the current files is made first.", "Restore", "Cancel")) return;
                    Run("Restore", () => engine.RestoreBackup(iid));
                };
                m.Items.Add(item);
            }
            m.Show(anchor, new Point(0, anchor.Height + Theme.S(4)));
        }

        private static string Pretty(string id)
        {
            // 20261211-173459-706-before-apply -> 2026-12-11 17:34:59  (before apply)
            if (id.Length < 15) return id;
            string label = id.Length > 20 ? id.Substring(20).Replace('-', ' ') : "";
            return id.Substring(0, 4) + "-" + id.Substring(4, 2) + "-" + id.Substring(6, 2) + " " + id.Substring(9, 2) + ":" + id.Substring(11, 2) + ":" + id.Substring(13, 2) + (label.Length > 0 ? "   (" + label + ")" : "");
        }

        public void Reset()
        {
            if (!ThemedDialog.Ask(FindForm(), "Reset to Roblox defaults",
                "This turns the app's flags off and removes ClientAppSettings.json from Roblox's folders, so Roblox uses its own defaults.\n\nA backup is made first (Restore can bring it back). VeloStrap's files are not touched.", "Reset", "Cancel")) return;
            Run("Reset", engine.ResetToDefault);
        }

        public void View()
        {
            TextViewerDialog.Show(FindForm(), "Current configuration", engine.Describe());
        }

        // ================================================================ layout + paint

        protected override void OnLayout(LayoutEventArgs e)
        {
            base.OnLayout(e);
            if (status == null) return;
            int pad = Theme.S(36), top = Theme.S(HeaderHeight);
            // Simple page: one card. The technical flag list is not shown (flagsCard stays hidden).
            status.SetBounds(pad, top, Width - pad * 2, Theme.S(300));
            flagsCard.Visible = false;
        }

        private void LayoutFlagsCard()
        {
            if (list == null || chips.Count < 4) return;   // still being built
            int p = Theme.S(16);
            configButton.Font = Theme.BodySemi(9f);
            using (var g = CreateGraphics())
                configButton.Width = (int)g.MeasureString(configButton.Text ?? "", configButton.Font).Width + Theme.S(52);
            configButton.Height = Theme.S(32);
            configButton.Location = new Point(p, p);
            reimport.SetBounds(configButton.Right + Theme.S(8), p, Theme.S(190), Theme.S(32));
            int x = flagsCard.Width - p;
            for (int i = chips.Count - 1; i >= 0; i--)
            {
                var c = chips[i];
                using (var g = CreateGraphics()) c.Width = (int)g.MeasureString(c.Text ?? "", c.Font).Width + Theme.S(22);
                c.Height = Theme.S(28);
                x -= c.Width;
                c.Location = new Point(x, p + Theme.S(2));
                x -= Theme.S(6);
            }
            list.SetBounds(Theme.S(2), p + Theme.S(46), flagsCard.Width - Theme.S(4), flagsCard.Height - p - Theme.S(46) - Theme.S(8));
        }

        private void PaintFlagsCard(object sender, PaintEventArgs e)
        {
            var g = e.Graphics;
            Theme.Quality(g);
            g.Clear(Theme.Bg);
            var r = new RectangleF(0.5f, 0.5f, flagsCard.Width - 1, flagsCard.Height - 1);
            Gfx.FillRound(g, Theme.Surface, r, Theme.Sf(14));
            Gfx.StrokeRound(g, Theme.Border, Theme.Sf(1), r, Theme.Sf(14));
            if (importNotes.Count > 0 && !reimport.Visible)
                using (var b = new SolidBrush(Theme.Amber))
                {
                    float x = configButton.Right + Theme.Sf(12);
                    float w = chips.Count > 0 ? chips.Min(c => c.Left) - x - Theme.Sf(10) : 300;
                    if (w > 60)
                        using (var f = new StringFormat { Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap })
                            g.DrawString(importNotes[0], noteFont, b, new RectangleF(x, configButton.Top + (configButton.Height - noteFont.GetHeight(g)) / 2, w, noteFont.GetHeight(g) + 2), f);
                }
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
                g.DrawString("RnmFastFlag v.1: the app's own Fast Flags for a smoother Rogue Demon.", subFont, b, pad, y);

            float rx = Width - pad, ly = Theme.Sf(40);
            float lw = Gfx.MeasureSpaced(g, "FAST FLAGS", smallLabel, Theme.Sf(1.6f));
            Gfx.DrawSpaced(g, "FAST FLAGS", smallLabel, Theme.TextFaint, rx - lw, ly, Theme.Sf(1.6f));
            using (var f = Theme.BodySemi(10f))
            using (var b = new SolidBrush(StateColor(state.State)))
            {
                var fmt = StringFormat.GenericTypographic;
                SizeF ns = g.MeasureString(state.Headline, f, 1000, fmt);
                g.DrawString(state.Headline, f, b, rx - ns.Width, ly + Theme.Sf(16), fmt);
            }
        }

        private static Color StateColor(FlagState s)
        {
            switch (s)
            {
                case FlagState.Active: return Theme.RedSoft;
                case FlagState.Inactive: return Theme.TextMuted;
                default: return Theme.Amber;
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) { poll.Dispose(); tips.Dispose(); }
            base.Dispose(disposing);
        }

        // ================================================================ status card

        /// <summary>The big card: real state, the ON/OFF switch, and the configuration actions.</summary>
        private sealed class StatusCard : Canvas
        {
            private readonly PerformancePage page;
            public readonly ToggleSwitch Toggle = new ToggleSwitch();
            private readonly FlatButton reapply = new FlatButton { Style = ButtonStyle.Outline, Text = "Re-apply", Glyph = "reset" };
            private readonly List<FlatButton> actions = new List<FlatButton>();
            private readonly Tween active;
            private readonly Font tagFont = Theme.BodySemi(7.25f);
            private readonly Font headFont = Theme.DisplayBold(21f);
            private readonly Font lineFont = Theme.Body(9f);
            private readonly Font infoFont = Theme.Body(9.75f);
            private readonly ToolTip tips = new ToolTip();

            public StatusCard(PerformancePage page)
            {
                this.page = page;
                BackColor = Theme.Surface;   // children (switch, buttons) sit on the card surface
                active = new Tween(this, 0, 260);
                Controls.Add(Toggle);
                Toggle.Requested += delegate { page.ToggleRequested(); };
                tips.SetToolTip(Toggle, "ON writes the supported flags into Roblox. OFF puts back what was there before.");
                reapply.Click += delegate { page.Reapply(); };
                reapply.BackColor = Theme.Surface;
                Controls.Add(reapply);
                // RnmFastFlag v.1 is the only configuration: no import, export, save-as, restore or view.
                Add("Reset to default", "reset", "Remove Roblox's flag files so Roblox uses its defaults", delegate { page.Reset(); });
            }

            private FlatButton Add(string text, string glyph, string tip, EventHandler click)
            {
                var b = new FlatButton { Style = ButtonStyle.Ghost, Text = text, Glyph = glyph, BackColor = Theme.Surface, Font = Theme.BodySemi(8.5f) };
                b.Click += click;
                tips.SetToolTip(b, tip);
                actions.Add(b);
                Controls.Add(b);
                return b;
            }

            public void SetBusy(bool b) { Toggle.Busy = b; reapply.Enabled = !b; foreach (var a in actions) a.Enabled = !b; }

            public void Sync()
            {
                var s = page.state;
                Toggle.On = s.IsOn;
                active.To(s.State == FlagState.Active ? 1 : 0);
                reapply.Visible = s.IsOn && (s.State != FlagState.Active || page.PendingChanges());
                Invalidate();
            }

            protected override void OnLayout(LayoutEventArgs e)
            {
                base.OnLayout(e);
                int p = Theme.S(20);
                Toggle.Location = new Point(Width - p - Toggle.Width, p);
                reapply.SetBounds(Toggle.Left - Theme.S(12) - Theme.S(118), p - Theme.S(2), Theme.S(118), Theme.S(32));
                int by = Height - Theme.S(44);
                int x = p - Theme.S(8);
                using (var g = CreateGraphics())
                    foreach (var a in actions)
                    {
                        int w = (int)g.MeasureString(a.Text, a.Font).Width + Theme.S(40);
                        a.SetBounds(x, by, w, Theme.S(34));
                        x += w + Theme.S(2);
                    }
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                var g = e.Graphics;
                Theme.Quality(g);
                g.Clear(Theme.Bg);
                var s = page.state;
                float a = active.Value, P = Theme.Sf(20);
                var card = new RectangleF(0.5f, 0.5f, Width - 1, Height - 1);
                using (var path = Gfx.Round(card, Theme.Sf(14)))
                {
                    using (var b = new SolidBrush(Theme.Surface)) g.FillPath(b, path);
                    if (a > 0.01f)
                    {
                        var glow = new RectangleF(0, 0, Width, Theme.Sf(110));
                        using (var lg = new System.Drawing.Drawing2D.LinearGradientBrush(glow, Gfx.Alpha(Theme.Red, (int)(40 * a)), Gfx.Alpha(Theme.Red, 0), System.Drawing.Drawing2D.LinearGradientMode.Vertical))
                        { var clip = g.Clip; g.SetClip(path); g.FillRectangle(lg, glow); g.Clip = clip; }
                    }
                    Color border = s.State == FlagState.Active ? Gfx.Mix(Theme.Border, Theme.Red, 0.85f * a)
                                 : s.State == FlagState.Inactive ? Theme.Border : Gfx.Alpha(Theme.Amber, 150);
                    using (var pen = new Pen(border, Theme.Sf(a > 0.5f ? 1.5f : 1f))) g.DrawPath(pen, path);
                }

                // tag
                string tag = "FAST FLAGS";
                float tw = Gfx.MeasureSpaced(g, tag, tagFont, Theme.Sf(1.4f));
                var tr = new RectangleF(P, P, tw + Theme.Sf(18), Theme.Sf(22));
                Gfx.FillRound(g, Gfx.Mix(Theme.SurfaceRaised, Theme.Red, a), tr, tr.Height / 2);
                float th = g.MeasureString("F", tagFont, 1000, StringFormat.GenericTypographic).Height;
                Gfx.DrawSpaced(g, tag, tagFont, Gfx.Mix(Theme.TextMuted, Color.White, a), tr.X + Theme.Sf(9), tr.Y + (tr.Height - th) / 2, Theme.Sf(1.4f));

                // name + simple state: ON / OFF (or the problem, in amber)
                // Name and state share one line with the pill: all three centred on the pill's middle.
                var tf = StringFormat.GenericTypographic;
                float hx = tr.Right + Theme.Sf(14);
                SizeF ns = g.MeasureString(RogueDemonPreset.Name, headFont, 1000, tf);
                float hy = tr.Y + (tr.Height - ns.Height) / 2;
                using (var b = new SolidBrush(Theme.Text))
                    g.DrawString(RogueDemonPreset.Name, headFont, b, hx, hy, tf);
                string st = s.State == FlagState.Active ? "ON" : s.State == FlagState.Inactive ? "OFF" : s.Headline;
                using (var b = new SolidBrush(StateColor(s.State)))
                    g.DrawString(st, headFont, b, hx + ns.Width + Theme.Sf(14), hy, tf);

                float y = P + Theme.Sf(50);
                float W = Width - P * 2;

                // info: what it is
                const string info = "The app's own Fast Flags, made for Rogue Demon. Lighter graphics and less work for your PC " +
                                    "during fights, so the game runs smoother and steadier. They only work through RD Macros.";
                using (var b = new SolidBrush(Theme.TextMuted))
                {
                    float ih = g.MeasureString(info, infoFont, (int)W).Height;
                    g.DrawString(info, infoFont, b, new RectangleF(P, y, W, ih + 2));
                    y += ih + Theme.Sf(14);
                }

                // what you get
                foreach (var point in new[]
                {
                    "Higher, steadier FPS: lighter graphics, textures and effects",
                    "Smoother fights: less lighting work for your CPU when things move",
                    "Your game's buttons and bars stay the same, so the breathing macro keeps working",
                })
                {
                    float d = Theme.Sf(6), lh = lineFont.GetHeight(g);
                    using (var b = new SolidBrush(Theme.Red)) g.FillEllipse(b, P + Theme.Sf(2), y + (lh - d) / 2, d, d);
                    DrawLine(g, point, Theme.Text, P + Theme.Sf(16), y, W - Theme.Sf(16));
                    y += lh + Theme.Sf(8);
                }
                y += Theme.Sf(8);

                // the note: restart Roblox after switching (amber while Roblox is open)
                bool open = s.RobloxRunning;
                Color nc = open ? Theme.Amber : Theme.TextMuted;
                string note = "Turn it on (or off), then close Roblox completely and open it again. Roblox only reads Fast Flags when it starts." +
                              (open ? "  Roblox is open right now." : "");
                float boxH = Theme.Sf(48);
                var box = new RectangleF(P, y, W, boxH);
                Gfx.FillRound(g, Gfx.Alpha(nc, 22), box, Theme.Sf(8));
                Gfx.StrokeRound(g, Gfx.Alpha(nc, 90), Theme.Sf(1), box, Theme.Sf(8));
                float isz = Theme.Sf(16);
                Glyphs.Draw(g, open ? "warning" : "info", new RectangleF(box.X + Theme.Sf(12), box.Y + (boxH - isz) / 2, isz, isz), nc, Theme.Sf(1.5f));
                using (var b = new SolidBrush(Gfx.Mix(nc, Theme.Text, 0.35f)))
                using (var f = new StringFormat { LineAlignment = StringAlignment.Center, Trimming = StringTrimming.EllipsisWord })
                    g.DrawString(note, lineFont, b, new RectangleF(box.X + Theme.Sf(38), box.Y, box.Width - Theme.Sf(50), boxH), f);
                y += boxH + Theme.Sf(8);

                // a real problem (Roblox updated, file changed by something else): say it plainly
                if (s.State != FlagState.Active && s.State != FlagState.Inactive && s.Details.Count > 0)
                    DrawLine(g, s.Details[0], Theme.Amber, P, y, W);

                using (var pen = new Pen(Theme.Border)) g.DrawLine(pen, P, Height - Theme.Sf(52), Width - P, Height - Theme.Sf(52));
            }

            private void DrawLine(Graphics g, string text, Color c, float x, float y, float w)
            {
                using (var b = new SolidBrush(c))
                using (var f = new StringFormat { Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap })
                    g.DrawString(text, lineFont, b, new RectangleF(x, y, w, lineFont.GetHeight(g) + 2), f);
            }

            protected override void Dispose(bool disposing) { if (disposing) tips.Dispose(); base.Dispose(disposing); }
        }
    }

    /// <summary>Small filter chip.</summary>
    public sealed class Chip : Canvas
    {
        public string Id;
        private bool selected;
        private readonly Tween hover;
        public bool Selected { get { return selected; } set { selected = value; Invalidate(); } }

        public Chip() { hover = new Tween(this, 0, 140); Cursor = Cursors.Hand; Font = Theme.BodySemi(8f); BackColor = Theme.Surface; }

        protected override void OnMouseEnter(EventArgs e) { hover.To(1); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hover.To(0); base.OnMouseLeave(e); }
        protected override void OnTextChanged(EventArgs e) { base.OnTextChanged(e); Invalidate(); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            Theme.Quality(g);
            g.Clear(Theme.Surface);
            var r = new RectangleF(0.5f, 0.5f, Width - 1, Height - 1);
            Gfx.FillRound(g, selected ? Theme.RedDeep : Gfx.Mix(Theme.Surface, Theme.SurfaceRaised, hover.Value), r, r.Height / 2);
            Gfx.StrokeRound(g, selected ? Gfx.Alpha(Theme.Red, 180) : Theme.Border, Theme.Sf(1), r, r.Height / 2);
            var fmt = StringFormat.GenericTypographic;
            SizeF s = g.MeasureString(Text ?? "", Font, 1000, fmt);
            using (var b = new SolidBrush(selected ? Color.White : Theme.TextMuted))
                g.DrawString(Text ?? "", Font, b, (Width - s.Width) / 2, (Height - s.Height) / 2, fmt);
        }
    }
}
