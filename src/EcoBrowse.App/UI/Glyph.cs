using System.Drawing;
using System.Drawing.Drawing2D;

namespace EcoBrowse.UI;

internal enum GlyphKind
{
    None,
    Back,
    Forward,
    Reload,
    Home,
    Menu,
    Extensions,
    Search,
    Lock,
    Info,
    Warning,
    Close,
    Plus,
    Shield,
    ImageOff,
    Star
}

/// <summary>
/// Tiny vector icon set. Drawing the icons ourselves keeps the executable free of
/// image resources and guarantees they scale with DPI without blurry bitmaps.
/// </summary>
internal static class Glyph
{
    public static void Draw(Graphics g, GlyphKind kind, RectangleF box, Color color, float stroke = 1.8f)
    {
        if (kind == GlyphKind.None) return;

        var state = g.Save();
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;

        using var pen = new Pen(color, stroke)
        {
            StartCap = LineCap.Round,
            EndCap = LineCap.Round,
            LineJoin = LineJoin.Round
        };
        using var brush = new SolidBrush(color);

        var w = box.Width;
        var h = box.Height;
        float X(float f) => box.Left + w * f;
        float Y(float f) => box.Top + h * f;

        switch (kind)
        {
            case GlyphKind.Back:
                g.DrawLine(pen, X(0.62f), Y(0.18f), X(0.30f), Y(0.50f));
                g.DrawLine(pen, X(0.30f), Y(0.50f), X(0.62f), Y(0.82f));
                break;
            case GlyphKind.Forward:
                g.DrawLine(pen, X(0.38f), Y(0.18f), X(0.70f), Y(0.50f));
                g.DrawLine(pen, X(0.70f), Y(0.50f), X(0.38f), Y(0.82f));
                break;
            case GlyphKind.Reload:
            {
                var r = new RectangleF(X(0.16f), Y(0.16f), w * 0.68f, h * 0.68f);
                g.DrawArc(pen, r, -55, 285);
                // Arrow head at the open end of the arc.
                var ax = X(0.74f);
                var ay = Y(0.28f);
                g.DrawLine(pen, ax, ay, ax - w * 0.18f, ay - h * 0.01f);
                g.DrawLine(pen, ax, ay, ax + w * 0.01f, ay + h * 0.18f);
                break;
            }
            case GlyphKind.Home:
                g.DrawLine(pen, X(0.14f), Y(0.48f), X(0.50f), Y(0.16f));
                g.DrawLine(pen, X(0.50f), Y(0.16f), X(0.86f), Y(0.48f));
                g.DrawLine(pen, X(0.24f), Y(0.42f), X(0.24f), Y(0.84f));
                g.DrawLine(pen, X(0.76f), Y(0.42f), X(0.76f), Y(0.84f));
                g.DrawLine(pen, X(0.24f), Y(0.84f), X(0.76f), Y(0.84f));
                break;
            case GlyphKind.Menu:
                g.FillEllipse(brush, X(0.44f), Y(0.20f), w * 0.12f, h * 0.12f);
                g.FillEllipse(brush, X(0.44f), Y(0.44f), w * 0.12f, h * 0.12f);
                g.FillEllipse(brush, X(0.44f), Y(0.68f), w * 0.12f, h * 0.12f);
                break;
            case GlyphKind.Extensions:
            {
                var s = w * 0.32f;
                var gap = w * 0.12f;
                var left = X(0.09f);
                var top = Y(0.09f);
                using (var p1 = Theme.RoundedRect(new RectangleF(left, top, s, s), w * 0.07f))
                using (var p2 = Theme.RoundedRect(new RectangleF(left + s + gap, top, s, s), w * 0.07f))
                using (var p3 = Theme.RoundedRect(new RectangleF(left, top + s + gap, s, s), w * 0.07f))
                using (var p4 = Theme.RoundedRect(new RectangleF(left + s + gap, top + s + gap, s, s), w * 0.07f))
                {
                    g.DrawPath(pen, p1);
                    g.DrawPath(pen, p2);
                    g.DrawPath(pen, p3);
                    g.DrawPath(pen, p4);
                }
                break;
            }
            case GlyphKind.Search:
                g.DrawEllipse(pen, X(0.14f), Y(0.14f), w * 0.52f, h * 0.52f);
                g.DrawLine(pen, X(0.60f), Y(0.60f), X(0.86f), Y(0.86f));
                break;
            case GlyphKind.Lock:
                g.DrawArc(pen, X(0.26f), Y(0.10f), w * 0.48f, h * 0.48f, 180, 180);
                using (var body = Theme.RoundedRect(new RectangleF(X(0.18f), Y(0.42f), w * 0.64f, h * 0.44f), w * 0.08f))
                    g.DrawPath(pen, body);
                break;
            case GlyphKind.Info:
                g.DrawEllipse(pen, X(0.12f), Y(0.12f), w * 0.76f, h * 0.76f);
                g.FillEllipse(brush, X(0.44f), Y(0.28f), w * 0.12f, h * 0.12f);
                g.DrawLine(pen, X(0.50f), Y(0.46f), X(0.50f), Y(0.72f));
                break;
            case GlyphKind.Warning:
                g.DrawLine(pen, X(0.50f), Y(0.12f), X(0.10f), Y(0.86f));
                g.DrawLine(pen, X(0.10f), Y(0.86f), X(0.90f), Y(0.86f));
                g.DrawLine(pen, X(0.90f), Y(0.86f), X(0.50f), Y(0.12f));
                g.DrawLine(pen, X(0.50f), Y(0.40f), X(0.50f), Y(0.62f));
                g.FillEllipse(brush, X(0.44f), Y(0.70f), w * 0.12f, h * 0.12f);
                break;
            case GlyphKind.Close:
                g.DrawLine(pen, X(0.24f), Y(0.24f), X(0.76f), Y(0.76f));
                g.DrawLine(pen, X(0.76f), Y(0.24f), X(0.24f), Y(0.76f));
                break;
            case GlyphKind.Plus:
                g.DrawLine(pen, X(0.50f), Y(0.20f), X(0.50f), Y(0.80f));
                g.DrawLine(pen, X(0.20f), Y(0.50f), X(0.80f), Y(0.50f));
                break;
            case GlyphKind.Shield:
            {
                using var shield = new GraphicsPath();
                shield.AddLine(X(0.50f), Y(0.10f), X(0.84f), Y(0.24f));
                shield.AddLine(X(0.84f), Y(0.24f), X(0.82f), Y(0.56f));
                shield.AddBezier(X(0.82f), Y(0.56f), X(0.80f), Y(0.74f), X(0.66f), Y(0.86f), X(0.50f), Y(0.90f));
                shield.AddBezier(X(0.50f), Y(0.90f), X(0.34f), Y(0.86f), X(0.20f), Y(0.74f), X(0.18f), Y(0.56f));
                shield.AddLine(X(0.18f), Y(0.56f), X(0.16f), Y(0.24f));
                shield.CloseFigure();
                g.DrawPath(pen, shield);
                break;
            }
            case GlyphKind.ImageOff:
                g.DrawRectangle(pen, X(0.14f), Y(0.20f), w * 0.66f, h * 0.58f);
                g.DrawLine(pen, X(0.16f), Y(0.72f), X(0.38f), Y(0.50f));
                g.DrawLine(pen, X(0.38f), Y(0.50f), X(0.54f), Y(0.66f));
                g.DrawLine(pen, X(0.54f), Y(0.66f), X(0.64f), Y(0.56f));
                g.DrawLine(pen, X(0.14f), Y(0.86f), X(0.86f), Y(0.14f));
                break;
            case GlyphKind.Star:
            {
                // Five-pointed star
                var points = new PointF[10];
                var outerR = w * 0.42f;
                var innerR = w * 0.16f;
                var cx = X(0.50f);
                var cy = Y(0.50f);
                for (int i = 0; i < 10; i++)
                {
                    var r = (i % 2 == 0) ? outerR : innerR;
                    var ang = -MathF.PI / 2 + i * MathF.PI / 5;
                    points[i] = new PointF(cx + MathF.Cos(ang) * r, cy + MathF.Sin(ang) * r);
                }
                g.FillPolygon(brush, points);
                break;}
        }

        g.Restore(state);
    }
}
