using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using RogueDemonMacros.Config;
using RogueDemonMacros.Macros;

namespace RogueDemonMacros.UI
{
    /// <summary>
    /// ABOUT: what RD Macros is, how to use it, that it is still being worked on, and who made it.
    /// Static text, drawn in cards like the other pages; the area scrolls when the window is short.
    /// </summary>
    public sealed class AboutPage : Canvas
    {
        public readonly MacroCategory Category;
        public readonly int Index;
        public const int HeaderHeight = 100;
        public const string GitHubUrl = "https://github.com/r0cmzz/RdMacro-dist/releases/latest";

        private readonly PerformancePage.ScrollArea scroller = new PerformancePage.ScrollArea();
        private readonly Body body;
        private readonly Font kickerFont = Theme.BodySemi(7.5f);
        private readonly Font titleFont = Theme.DisplayBold(25f);
        private readonly Font subFont = Theme.Body(9.5f);

        public AboutPage(MacroCategory cat, int index)
        {
            Category = cat;
            Index = index;
            BackColor = Theme.Bg;
            body = new Body();
            scroller.Controls.Add(body);
            scroller.Resize += delegate { LayoutBody(); };
            Controls.Add(scroller);
        }

        protected override void OnLayout(LayoutEventArgs e)
        {
            base.OnLayout(e);
            if (body == null) return;
            int top = Theme.S(HeaderHeight);
            scroller.SetBounds(0, top, Width, Math.Max(0, Height - top));
            LayoutBody();
        }

        private void LayoutBody()
        {
            int pad = Theme.S(36);
            int w = scroller.ClientSize.Width - pad * 2;
            if (w < Theme.S(240)) return;
            body.Width = w;
            body.Height = body.Measure(w);
            body.Location = new Point(pad, scroller.AutoScrollPosition.Y);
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
                g.DrawString("How to use RD Macros, and what it is.", subFont, b, pad, y);
        }

        // ------------------------------------------------------------------ the cards

        private sealed class Body : Canvas
        {
            private readonly Font tagFont = Theme.BodySemi(7.25f);
            private readonly Font headFont = Theme.DisplayBold(17f);
            private readonly Font bigFont = Theme.DisplayBold(30f);
            private readonly Font textFont = Theme.Body(9.5f);
            private readonly Font boldFont = Theme.BodySemi(9.5f);
            private readonly Font stepFont = Theme.BodySemi(10f);
            private readonly Font numFont = Theme.DisplayBold(13f);
            private readonly FlatButton github = new FlatButton { Style = ButtonStyle.Outline, Text = "Open the GitHub page", Glyph = "export" };
            private readonly ToolTip tips = new ToolTip();

            private static readonly string[][] Steps =
            {
                new[] { "Install AutoHotkey v2", "The macros run on it. If it's missing, the app tells you and links the download. Keep the RD Macros folder together." },
                new[] { "Pick a macro", "Open Combat or Breathing on the left and switch a version on. One version per category runs at a time: turning another one on switches over." },
                new[] { "Use it in Roblox", "Macros only react while Roblox is the active window. Each card lists its keys; most macros quit with F6." },
                new[] { "Set your keys", "Settings changes the buttons each combat macro listens to and presses. Every macro has its own." },
                new[] { "Smoother FPS with FastFlag", "Switch RnmFastFlag on, then close Roblox completely and open it again: Roblox only reads Fast Flags when it starts. Add your own with \"Add your flags\": each set gets its own card and switch." },
                new[] { "Stop everything", "\"Stop all macros\" at the bottom left turns every macro off. Closing the app stops them too." },
            };

            /// <summary>Why the app is allowed: what it does and doesn't do.</summary>
            private static readonly string[][] Allowed =
            {
                new[] { "No hacks, no exploits, no injecting", "RD Macros never touches the game itself: it doesn't read or change Roblox's memory, doesn't run scripts inside Roblox and doesn't modify any game file." },
                new[] { "It presses keys like you do", "The macros only send normal key presses and mouse clicks, the same ones you could press yourself. Roblox sees an ordinary keyboard and mouse." },
                new[] { "It only looks at the screen", "Breathing V2 reads the breathing bar from the picture on your screen, the same way your eyes do." },
                new[] { "Fast Flags are Roblox's own feature", "FastFlag writes Roblox's official settings file (ClientAppSettings.json). Roblox only reads the flags on its own allowlist, so nothing can unlock what Roblox doesn't allow. RnmFastFlag uses only allowlisted flags." },
                new[] { "Within Rogue Demon's rules", "Rogue Demon's rules don't list macros as bannable, and Fast Flags on Roblox's allowlist are allowed. Rules can change, so keep an eye on the game's announcements." },
            };

            private static readonly string[] GoodToKnow =
            {
                "Get RD Macros only from its GitHub page. Copies from anywhere else aren't official.",
                "Some antivirus programs flag AutoHotkey tools by mistake. If yours does, allow RD Macros.",
                "Roblox only reads Fast Flags on its allowlist. Other flags are written but do nothing.",
                "Use macros responsibly and follow the game's rules.",
            };

            public Body()
            {
                BackColor = Theme.Bg;
                github.BackColor = Theme.Surface;
                github.Font = Theme.BodySemi(9f);
                github.Click += delegate
                {
                    try { System.Diagnostics.Process.Start(GitHubUrl); }
                    catch (Exception) { /* no browser: nothing to do */ }
                };
                tips.SetToolTip(github, GitHubUrl);
                Controls.Add(github);
            }

            /// <summary>The height everything needs at this width.</summary>
            public int Measure(int width)
            {
                using (var bmp = new Bitmap(1, 1))
                using (var g = Graphics.FromImage(bmp))
                    return (int)Math.Ceiling(Render(g, width, false)) + Theme.S(8);
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                var g = e.Graphics;
                Theme.Quality(g);
                g.Clear(Theme.Bg);
                Render(g, Width, true);
            }

            protected override void Dispose(bool disposing) { if (disposing) tips.Dispose(); base.Dispose(disposing); }

            /// <summary>Draws (or only measures) every card; returns the bottom.</summary>
            private float Render(Graphics g, int width, bool draw)
            {
                float P = Theme.Sf(22), gap = Theme.Sf(14), W = width;
                float y = 0;

                // 1) Still being worked on (amber)
                y = Card(g, draw, y, W, "WORK IN PROGRESS", Theme.Amber, delegate (float cy, float iw)
                {
                    cy = Line(g, draw, "RD Macros is still being worked on.", headFont, Theme.Text, P, cy, iw) + Theme.Sf(6);
                    cy = Line(g, draw, "New features and fixes come often, so things can change between versions and you may run into bugs. " +
                                       "When a new version is out, an \"Update to …\" button shows at the bottom left: one click installs it and keeps your settings.",
                              textFont, Theme.TextMuted, P, cy, iw);
                    return cy;
                }) + gap;

                // 2) What it is
                y = Card(g, draw, y, W, "WHAT IT IS", Theme.Red, delegate (float cy, float iw)
                {
                    return Line(g, draw, "RD Macros is a free helper app for the Roblox game Rogue Demon. It runs combat and breathing macros " +
                                         "and applies Fast Flags for smoother FPS, all from one window. The macros run inside the app: " +
                                         "close it and every macro stops.", textFont, Theme.TextMuted, P, cy, iw);
                }) + gap;

                // 3) Is it allowed? Why the app is legal (green)
                y = Card(g, draw, y, W, "IS IT ALLOWED?", Theme.Green, delegate (float cy, float iw)
                {
                    cy = Line(g, draw, "Yes. RD Macros is not a hack or an exploit.", headFont, Theme.Text, P, cy, iw) + Theme.Sf(12);
                    float d = Theme.Sf(7), tx = P + Theme.Sf(18), tw = iw - Theme.Sf(18);
                    for (int i = 0; i < Allowed.Length; i++)
                    {
                        float lh = stepFont.GetHeight(g);
                        if (drawing)
                            using (var b = new SolidBrush(Theme.Green)) g.FillEllipse(b, P + Theme.Sf(2), cy + (lh - d) / 2 + Theme.Sf(1), d, d);
                        float sy = Line(g, draw, Allowed[i][0], stepFont, Theme.Text, tx, cy, tw) + Theme.Sf(2);
                        cy = Line(g, draw, Allowed[i][1], textFont, Theme.TextMuted, tx, sy, tw) + Theme.Sf(i == Allowed.Length - 1 ? 0 : 12);
                    }
                    return cy;
                }) + gap;

                // 4) How to use: numbered steps
                y = Card(g, draw, y, W, "HOW TO USE", Theme.Red, delegate (float cy, float iw)
                {
                    float nd = Theme.Sf(26), tx = P + nd + Theme.Sf(14), tw = iw - nd - Theme.Sf(14);
                    for (int i = 0; i < Steps.Length; i++)
                    {
                        if (drawing)
                        {
                            var badge = new RectangleF(P, cy, nd, nd);
                            Gfx.FillRound(g, Theme.RedDeep, badge, nd / 2);
                            Gfx.StrokeRound(g, Gfx.Alpha(Theme.Red, 140), Theme.Sf(1), badge, nd / 2);
                            string n = (i + 1).ToString();
                            SizeF ns = g.MeasureString(n, numFont, 100, StringFormat.GenericTypographic);
                            using (var b = new SolidBrush(Color.White))
                                g.DrawString(n, numFont, b, badge.X + (nd - ns.Width) / 2, badge.Y + (nd - ns.Height) / 2, StringFormat.GenericTypographic);
                        }
                        float sy = Line(g, draw, Steps[i][0], stepFont, Theme.Text, tx, cy + Theme.Sf(2), tw) + Theme.Sf(2);
                        sy = Line(g, draw, Steps[i][1], textFont, Theme.TextMuted, tx, sy, tw);
                        cy = Math.Max(sy, cy + nd) + Theme.Sf(i == Steps.Length - 1 ? 0 : 14);
                    }
                    return cy;
                }) + gap;

                // 4) Good to know: bullets
                y = Card(g, draw, y, W, "GOOD TO KNOW", Theme.Red, delegate (float cy, float iw)
                {
                    float d = Theme.Sf(6), tx = P + Theme.Sf(16);
                    for (int i = 0; i < GoodToKnow.Length; i++)
                    {
                        float lh = textFont.GetHeight(g);
                        if (drawing) using (var b = new SolidBrush(Theme.Red)) g.FillEllipse(b, P + Theme.Sf(2), cy + (lh - d) / 2, d, d);
                        cy = Line(g, draw, GoodToKnow[i], textFont, Theme.Text, tx, cy, iw - Theme.Sf(16)) + Theme.Sf(i == GoodToKnow.Length - 1 ? 0 : 8);
                    }
                    return cy;
                }) + gap;

                // 5) Made by rnm
                y = Card(g, draw, y, W, "MADE BY", Theme.Red, delegate (float cy, float iw)
                {
                    if (drawing) using (var b = new SolidBrush(Theme.Text)) g.DrawString("rnm", bigFont, b, P - Theme.Sf(3), cy, StringFormat.GenericTypographic);
                    cy += bigFont.GetHeight(g) + Theme.Sf(2);
                    cy = Line(g, draw, "RD Macros  ·  version " + AppConfig.AppVersion + "  ·  github.com/r0cmzz", boldFont, Gfx.Mix(Theme.TextMuted, Theme.Red, 0.35f), P, cy, iw) + Theme.Sf(4);
                    cy = Line(g, draw, "Thanks for using it. Ideas and bug reports are welcome on GitHub.", textFont, Theme.TextMuted, P, cy, iw) + Theme.Sf(14);
                    int bw = Theme.S(210), bh = Theme.S(36);
                    if (!drawing && (github.Left != (int)P || github.Top != (int)cy)) github.SetBounds((int)P, (int)cy, bw, bh);
                    return cy + bh;
                });
                return y;
            }

            private delegate float CardContent(float y, float innerWidth);

            /// <summary>While false, Text and the content only measure (nothing is drawn).</summary>
            private bool drawing;

            /// <summary>A rounded card with a tag pill; the content draws from below the tag. Returns the card's bottom.</summary>
            private float Card(Graphics g, bool draw, float top, float W, string tag, Color accent, CardContent content)
            {
                float P = Theme.Sf(22);
                float contentTop = top + P + Theme.Sf(22) + Theme.Sf(14);
                // First measure the content (to size the card), then paint the card and draw the content on it.
                drawing = false;
                float bottom = content(contentTop, W - P * 2) + P;
                if (!draw) return bottom;

                var r = new RectangleF(0.5f, top + 0.5f, W - 1, bottom - top - 1);
                using (var path = Gfx.Round(r, Theme.Sf(14)))
                {
                    using (var b = new SolidBrush(Theme.Surface)) g.FillPath(b, path);
                    // Red = a plain card; amber (work in progress) and green (allowed) cards are tinted.
                    bool tinted = accent != Theme.Red;
                    using (var pen = new Pen(tinted ? Gfx.Alpha(accent, 120) : Theme.Border, Theme.Sf(1))) g.DrawPath(pen, path);
                    if (tinted)
                        using (var b = new SolidBrush(Gfx.Alpha(accent, 14))) g.FillPath(b, path);
                }
                bool tint = accent != Theme.Red;
                float tw = Gfx.MeasureSpaced(g, tag, tagFont, Theme.Sf(1.4f));
                var tr = new RectangleF(P, top + P, tw + Theme.Sf(18), Theme.Sf(22));
                Gfx.FillRound(g, tint ? Gfx.Alpha(accent, 40) : Theme.SurfaceRaised, tr, tr.Height / 2);
                float th = g.MeasureString("F", tagFont, 1000, StringFormat.GenericTypographic).Height;
                Gfx.DrawSpaced(g, tag, tagFont, tint ? accent : Theme.TextMuted, tr.X + Theme.Sf(9), tr.Y + (tr.Height - th) / 2, Theme.Sf(1.4f));
                drawing = true;
                content(contentTop, W - P * 2);
                drawing = false;
                return bottom;
            }

            /// <summary>Wrapped text; returns the y below it. Draws only in the drawing pass.</summary>
            private float Line(Graphics g, bool unused, string text, Font font, Color color, float x, float y, float w)
            {
                SizeF s = g.MeasureString(text, font, (int)Math.Max(10, w));
                if (drawing) using (var b = new SolidBrush(color)) g.DrawString(text, font, b, new RectangleF(x, y, w, s.Height + 2));
                return y + s.Height;
            }
        }
    }
}
