using System;
using System.Drawing;
using System.Drawing.Drawing2D;

namespace RogueDemonMacros.UI
{
    /// <summary>Line icons drawn with code, so they stay sharp at any screen scale.</summary>
    public static class Glyphs
    {
        public static void Draw(Graphics g, string name, RectangleF r, Color c, float stroke)
        {
            using (var pen = new Pen(c, stroke) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
            using (var brush = new SolidBrush(c))
            {
                float x = r.X, y = r.Y, w = r.Width, h = r.Height, cx = x + w / 2, cy = y + h / 2;
                switch (name)
                {
                    case "m1": // mouse with the left button lit
                    {
                        var body = new RectangleF(x + w * 0.24f, y + h * 0.08f, w * 0.52f, h * 0.84f);
                        using (var p = Gfx.Round(body, w * 0.26f)) g.DrawPath(pen, p);
                        using (var left = new GraphicsPath())
                        {
                            left.AddArc(body.X, body.Y, body.Width, body.Width, 180, 90);
                            left.AddLine(cx, body.Y, cx, body.Y + body.Height * 0.38f);
                            left.AddLine(cx, body.Y + body.Height * 0.38f, body.X, body.Y + body.Height * 0.38f);
                            left.CloseFigure();
                            g.FillPath(brush, left);
                        }
                        g.DrawLine(pen, cx, body.Y, cx, body.Y + body.Height * 0.38f);
                        break;
                    }
                    case "combat": // two crossed swords
                    {
                        g.DrawLine(pen, x + w * 0.16f, y + h * 0.16f, x + w * 0.76f, y + h * 0.76f);
                        g.DrawLine(pen, x + w * 0.84f, y + h * 0.16f, x + w * 0.24f, y + h * 0.76f);
                        g.DrawLine(pen, x + w * 0.58f, y + h * 0.84f, x + w * 0.84f, y + h * 0.58f);
                        g.DrawLine(pen, x + w * 0.16f, y + h * 0.58f, x + w * 0.42f, y + h * 0.84f);
                        g.DrawLine(pen, x + w * 0.76f, y + h * 0.76f, x + w * 0.9f, y + h * 0.9f);
                        g.DrawLine(pen, x + w * 0.24f, y + h * 0.76f, x + w * 0.1f, y + h * 0.9f);
                        break;
                    }
                    case "m2": // mouse with the right button lit
                    {
                        var body = new RectangleF(x + w * 0.24f, y + h * 0.08f, w * 0.52f, h * 0.84f);
                        using (var p = Gfx.Round(body, w * 0.26f)) g.DrawPath(pen, p);
                        using (var left = new GraphicsPath())
                        {
                            left.AddArc(body.X, body.Y, body.Width, body.Width, 270, 90);
                            left.AddLine(body.Right, body.Y + body.Width / 2, body.Right, body.Y + body.Height * 0.38f);
                            left.AddLine(body.Right, body.Y + body.Height * 0.38f, cx, body.Y + body.Height * 0.38f);
                            left.AddLine(cx, body.Y + body.Height * 0.38f, cx, body.Y);
                            left.CloseFigure();
                            g.FillPath(brush, left);
                        }
                        g.DrawLine(pen, cx, body.Y, cx, body.Y + body.Height * 0.38f);
                        break;
                    }
                    case "breathing": // three wind strokes
                    {
                        DrawWind(g, pen, x + w * 0.08f, y + h * 0.28f, w * 0.62f, h * 0.16f, true);
                        DrawWind(g, pen, x + w * 0.08f, y + h * 0.52f, w * 0.84f, h * 0.18f, true);
                        DrawWind(g, pen, x + w * 0.08f, y + h * 0.76f, w * 0.46f, h * 0.14f, false);
                        break;
                    }
                    case "performance": // speed gauge
                    {
                        g.DrawArc(pen, x + w * 0.1f, y + h * 0.18f, w * 0.8f, h * 0.8f, 160, 220);
                        double a = -50 * Math.PI / 180;
                        float nr = w * 0.32f, gx = cx, gy = y + h * 0.58f;
                        g.DrawLine(pen, gx, gy, gx + (float)Math.Cos(a) * nr, gy + (float)Math.Sin(a) * nr);
                        g.FillEllipse(brush, gx - stroke * 1.4f, gy - stroke * 1.4f, stroke * 2.8f, stroke * 2.8f);
                        break;
                    }
                    case "import":
                        g.DrawLine(pen, cx, y + h * 0.12f, cx, y + h * 0.62f);
                        g.DrawLines(pen, new[] { new PointF(x + w * 0.3f, y + h * 0.42f), new PointF(cx, y + h * 0.64f), new PointF(x + w * 0.7f, y + h * 0.42f) });
                        g.DrawLines(pen, new[] { new PointF(x + w * 0.14f, y + h * 0.66f), new PointF(x + w * 0.14f, y + h * 0.86f), new PointF(x + w * 0.86f, y + h * 0.86f), new PointF(x + w * 0.86f, y + h * 0.66f) });
                        break;
                    case "export":
                        g.DrawLine(pen, cx, y + h * 0.64f, cx, y + h * 0.14f);
                        g.DrawLines(pen, new[] { new PointF(x + w * 0.3f, y + h * 0.36f), new PointF(cx, y + h * 0.14f), new PointF(x + w * 0.7f, y + h * 0.36f) });
                        g.DrawLines(pen, new[] { new PointF(x + w * 0.14f, y + h * 0.66f), new PointF(x + w * 0.14f, y + h * 0.86f), new PointF(x + w * 0.86f, y + h * 0.86f), new PointF(x + w * 0.86f, y + h * 0.66f) });
                        break;
                    case "save":
                        g.DrawRectangle(pen, x + w * 0.16f, y + h * 0.14f, w * 0.68f, h * 0.72f);
                        g.DrawRectangle(pen, x + w * 0.32f, y + h * 0.14f, w * 0.36f, h * 0.22f);
                        g.DrawRectangle(pen, x + w * 0.3f, y + h * 0.54f, w * 0.4f, h * 0.32f);
                        break;
                    case "restore":
                        g.DrawArc(pen, x + w * 0.16f, y + h * 0.16f, w * 0.68f, h * 0.68f, 200, 290);
                        g.DrawLines(pen, new[] { new PointF(x + w * 0.1f, y + h * 0.3f), new PointF(x + w * 0.2f, y + h * 0.46f), new PointF(x + w * 0.36f, y + h * 0.36f) });
                        g.DrawLines(pen, new[] { new PointF(cx, y + h * 0.34f), new PointF(cx, cy), new PointF(x + w * 0.64f, y + h * 0.6f) });
                        break;
                    case "reset":
                        g.DrawArc(pen, x + w * 0.16f, y + h * 0.16f, w * 0.68f, h * 0.68f, -60, 300);
                        g.DrawLines(pen, new[] { new PointF(x + w * 0.66f, y + h * 0.1f), new PointF(x + w * 0.68f, y + h * 0.26f), new PointF(x + w * 0.52f, y + h * 0.28f) });
                        break;
                    case "eye":
                        using (var p2 = new GraphicsPath())
                        {
                            p2.AddBezier(x + w * 0.06f, cy, x + w * 0.3f, y + h * 0.2f, x + w * 0.7f, y + h * 0.2f, x + w * 0.94f, cy);
                            p2.AddBezier(x + w * 0.94f, cy, x + w * 0.7f, y + h * 0.8f, x + w * 0.3f, y + h * 0.8f, x + w * 0.06f, cy);
                            g.DrawPath(pen, p2);
                        }
                        g.DrawEllipse(pen, cx - w * 0.13f, cy - h * 0.13f, w * 0.26f, h * 0.26f);
                        break;
                    case "chevron":
                        g.DrawLines(pen, new[] { new PointF(x + w * 0.28f, y + h * 0.4f), new PointF(cx, y + h * 0.62f), new PointF(x + w * 0.72f, y + h * 0.4f) });
                        break;
                    case "power":
                        g.DrawArc(pen, x + w * 0.16f, y + h * 0.2f, w * 0.68f, h * 0.68f, -50, 280);
                        g.DrawLine(pen, cx, y + h * 0.1f, cx, y + h * 0.48f);
                        break;
                    case "folder":
                    {
                        using (var p = new GraphicsPath())
                        {
                            p.AddLines(new[] {
                                new PointF(x + w * 0.1f, y + h * 0.78f), new PointF(x + w * 0.1f, y + h * 0.24f),
                                new PointF(x + w * 0.4f, y + h * 0.24f), new PointF(x + w * 0.5f, y + h * 0.34f),
                                new PointF(x + w * 0.9f, y + h * 0.34f), new PointF(x + w * 0.9f, y + h * 0.78f) });
                            p.CloseFigure();
                            g.DrawPath(pen, p);
                        }
                        break;
                    }
                    case "window":
                        g.DrawRectangle(pen, x + w * 0.12f, y + h * 0.2f, w * 0.76f, h * 0.6f);
                        g.DrawLine(pen, x + w * 0.12f, y + h * 0.36f, x + w * 0.88f, y + h * 0.36f);
                        break;
                    case "settings": // gear: ring, centre hole, 8 teeth
                    {
                        float ro = w * 0.30f, ri = w * 0.12f, rt = w * 0.43f;
                        g.DrawEllipse(pen, cx - ro, cy - ro, ro * 2, ro * 2);
                        g.DrawEllipse(pen, cx - ri, cy - ri, ri * 2, ri * 2);
                        using (var tooth = new Pen(c, stroke * 1.9f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                            for (int i = 0; i < 8; i++)
                            {
                                double a = Math.PI / 4 * i;
                                float dx = (float)Math.Cos(a), dy = (float)Math.Sin(a);
                                g.DrawLine(tooth, cx + dx * ro, cy + dy * ro, cx + dx * rt, cy + dy * rt);
                            }
                        break;
                    }
                    case "close":
                        g.DrawLine(pen, x + w * 0.28f, y + h * 0.28f, x + w * 0.72f, y + h * 0.72f);
                        g.DrawLine(pen, x + w * 0.72f, y + h * 0.28f, x + w * 0.28f, y + h * 0.72f);
                        break;
                    case "minimize":
                        g.DrawLine(pen, x + w * 0.28f, cy, x + w * 0.72f, cy);
                        break;
                    case "warning":
                    {
                        using (var p = new GraphicsPath())
                        {
                            p.AddLines(new[] { new PointF(cx, y + h * 0.1f), new PointF(x + w * 0.92f, y + h * 0.86f), new PointF(x + w * 0.08f, y + h * 0.86f) });
                            p.CloseFigure();
                            g.DrawPath(pen, p);
                        }
                        g.DrawLine(pen, cx, y + h * 0.4f, cx, y + h * 0.6f);
                        g.FillEllipse(brush, cx - stroke * 0.8f, y + h * 0.71f - stroke * 0.8f, stroke * 1.6f, stroke * 1.6f);
                        break;
                    }
                    case "info":
                        g.DrawEllipse(pen, x + w * 0.1f, y + h * 0.1f, w * 0.8f, h * 0.8f);
                        g.DrawLine(pen, cx, y + h * 0.46f, cx, y + h * 0.7f);
                        g.FillEllipse(brush, cx - stroke * 0.8f, y + h * 0.31f - stroke * 0.8f, stroke * 1.6f, stroke * 1.6f);
                        break;
                    case "check":
                        g.DrawLines(pen, new[] { new PointF(x + w * 0.2f, cy), new PointF(x + w * 0.42f, y + h * 0.72f), new PointF(x + w * 0.8f, y + h * 0.3f) });
                        break;
                }
            }
        }

        private static void DrawWind(Graphics g, Pen pen, float x, float y, float len, float curl, bool up)
        {
            float d = curl * 2;
            g.DrawLine(pen, x, y, x + len, y);
            if (up) g.DrawArc(pen, x + len - curl, y - d, d, d, 90, -270);
            else g.DrawArc(pen, x + len - curl, y, d, d, 270, 270);
        }

        /// <summary>
        /// The ink-brush ring from the logo: many thin arcs with uneven width and gaps,
        /// used as a quiet decoration behind headers.
        /// </summary>
        public static void InkRing(Graphics g, RectangleF r, Color c, float weight, int seed)
        {
            var rnd = new Random(seed);
            for (int i = 0; i < 26; i++)
            {
                float inset = (float)(rnd.NextDouble() * weight * 1.6);
                float start = (float)(rnd.NextDouble() * 360);
                float sweep = 40 + (float)(rnd.NextDouble() * 230);
                float wpx = weight * (0.18f + (float)rnd.NextDouble() * 0.55f);
                int a = (int)(c.A * (0.35 + rnd.NextDouble() * 0.65));
                using (var pen = new Pen(Color.FromArgb(a, c), wpx) { StartCap = LineCap.Triangle, EndCap = LineCap.Triangle })
                    g.DrawArc(pen, r.X + inset, r.Y + inset, r.Width - inset * 2, r.Height - inset * 2, start, sweep);
            }
        }
    }
}
