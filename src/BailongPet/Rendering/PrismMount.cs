using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.CompilerServices;

namespace BailongPet;

// The rider and the crystal share one contact plane. Only the wake and the
// moving reflections are painted between frames of the flight.
internal static class PrismMount
{
    private sealed record Seat(Bitmap Image, bool Left);
    private static readonly ConditionalWeakTable<Bitmap, Seat> Seats = new();
    private static readonly Color Ink = Rgb(0x31214d);

    private static Color Rgb(int rgb) => Color.FromArgb(rgb | unchecked((int)0xff000000));

    internal static void Draw(Graphics g, Size size, Bitmap rider, bool left, int phase, float contact)
    {
        var state = g.Save();
        g.CompositingMode = CompositingMode.SourceOver;
        g.PixelOffsetMode = PixelOffsetMode.Half;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        float angle = phase * (MathF.Tau / 12);
        var flight = g.Save();
        Orient(g, size, left);
        Wake(g, angle);
        g.Restore(flight);
        g.DrawImageUnscaled(Body(size, rider, left, contact), 0, 0);
        Orient(g, size, left);
        float glint = 12 + 3 * MathF.Cos(angle);
        Spark(g, 250, 436, glint, Color.White);
        Spark(g, 350 + 16 * MathF.Sin(angle), 398 + 2 * MathF.Sin(angle), 7 - 3 * MathF.Cos(angle), Color.White);
        g.Restore(state);
    }

    private static void Orient(Graphics g, Size size, bool left)
    {
        float scale = Math.Min(size.Width / 576f, size.Height / 624f);
        g.TranslateTransform(size.Width * .5f, size.Height * .5f);
        g.ScaleTransform(left ? scale : -scale, scale);
        g.TranslateTransform(-288, -312);
    }

    private static Bitmap Body(Size size, Bitmap rider, bool left, float contact)
    {
        if (Seats.TryGetValue(rider, out var previous))
        {
            if (previous.Image.Size == size && previous.Left == left) return previous.Image;
            Seats.Remove(rider);
            previous.Image.Dispose();
        }
        var image = new Bitmap(size.Width, size.Height, PixelFormat.Format32bppPArgb);
        using var g = Graphics.FromImage(image);
        g.PixelOffsetMode = PixelOffsetMode.Half;
        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        Orient(g, size, left);

        // The far rim sits behind her hand and both shoes. The near point of
        // the gem comes in front of the skirt, hiding the join at the seat.
        using var rim = new LinearGradientBrush(new Point(0, 364), new Point(0, 415),
            Rgb(0xfde6ff), Rgb(0x7257d7));
        using var contour = new Pen(Ink, 4) { LineJoin = LineJoin.Round };
        g.FillEllipse(rim, 51, 365, 397, 73);
        g.DrawEllipse(contour, 51, 365, 397, 73);
        using (var shadow = new SolidBrush(Color.FromArgb(86, 62, 35, 125)))
            g.FillEllipse(shadow, 78, 370, 310, 39);
        var body = g.Save();
        // These are two separately drawn poses. Keep the hair ornament and
        // the pink/gold eyes on their original sides on the return journey.
        if (!left)
        {
            g.TranslateTransform(500, 0);
            g.ScaleTransform(-1, 1);
        }
        float width = 382f * rider.Width / rider.Height;
        g.DrawImage(rider, new RectangleF(250 - width / 2, 16 + (.94f - contact) * 382, width, 382),
            new RectangleF(0, 0, rider.Width, rider.Height), GraphicsUnit.Pixel);
        g.Restore(body);
        Jewel(g);
        Seats.Add(rider, new Seat(image, left));
        return image;
    }

    private static void Jewel(Graphics g)
    {
        using var star = new GraphicsPath();
        star.AddBezier(250, 305, 279, 385, 320, 397, 462, 401);
        star.AddBezier(462, 401, 299, 447, 290, 472, 250, 587);
        star.AddBezier(250, 587, 208, 470, 192, 444, 28, 401);
        star.AddBezier(28, 401, 169, 397, 222, 385, 250, 305);
        star.CloseFigure();
        using var line = new Pen(Ink, 15) { LineJoin = LineJoin.Round };
        using var gold = new LinearGradientBrush(new Point(22, 381), new Point(451, 531),
            Rgb(0xfff2b5), Rgb(0xeaa674));
        using var bevel = new Pen(gold, 8) { LineJoin = LineJoin.Round };
        var baseLayer = g.Save();
        g.TranslateTransform(0, 16);
        line.Width = 10;
        using (var underside = new LinearGradientBrush(new Point(12, 0), new Point(472, 0),
            Rgb(0x3d9ace), Rgb(0x8351af))) g.FillPath(underside, star);
        g.DrawPath(line, star);
        g.Restore(baseLayer);
        line.Width = 15;
        g.DrawPath(line, star);
        g.DrawPath(bevel, star);
        using (var core = new SolidBrush(Rgb(0xbfd2ff))) g.FillPath(core, star);

        // Each curved quadrant has a broad facet and a smaller refracting
        // facet. Both terminate at a shared optical centre below the seat.
        var clip = g.Save();
        g.SetClip(star, CombineMode.Intersect);
        Face(18, 400, 250, 296, 0xfff3b3, 0xfa82e6);
        Face(250, 296, 472, 400, 0xf99fef, 0x7760fb);
        Face(472, 400, 250, 595, 0xab79fc, 0x3398ef);
        Face(250, 595, 18, 400, 0x39d5ef, 0xa7ffde);
        Face(250, 436, 180, 365, 0xffffff, 0xffdadc, 18, 400);
        Face(250, 436, 314, 369, 0xffdcfb, 0x9a89f9, 250, 296);
        Face(250, 436, 364, 466, 0xa9c4ff, 0x565cd9, 472, 400);
        Face(250, 436, 142, 466, 0xb6ffff, 0x4ea2ed, 250, 595);
        using var gleam = new LinearGradientBrush(new Point(0, 353), new Point(0, 532),
            Color.FromArgb(153, Color.White), Color.FromArgb(0, Color.White));
        g.FillPolygon(gleam, new Point[] { new(319,365), new(351,370), new(231,537), new(201,530) });
        g.FillPolygon(gleam, new Point[] { new(364,370), new(375,371), new(251,532), new(242,532) });
        using var edge = new Pen(Color.FromArgb(176, Color.White), 3.5f);
        g.DrawBezier(edge, 25, 407, 173, 403, 220, 386, 250, 312);
        g.DrawBezier(edge, 250, 312, 280, 390, 334, 404, 458, 407);
        g.DrawBezier(edge, 69, 419, 173, 449, 208, 465, 230, 521);
        g.DrawBezier(edge, 264, 536, 295, 453, 338, 447, 411, 421);
        g.Restore(clip);
        line.Width = 2.6f;
        line.Color = Rgb(0x654570);
        g.DrawPath(line, star);

        void Face(int x, int y, int x2, int y2, int a, int b, int x3 = 250, int y3 = 436)
        {
            using var facet = new LinearGradientBrush(new Point(x, y), new Point(x2, y2), Rgb(a), Rgb(b));
            facet.WrapMode = WrapMode.TileFlipXY;
            g.FillPolygon(facet, new Point[] { new(x, y), new(x2, y2), new(x3, y3) });
        }
    }

    private static void Wake(Graphics g, float angle)
    {
        var (s, c) = MathF.SinCos(angle);
        using var path = new GraphicsPath();
        using var ink = new Pen(Color.FromArgb(185, Ink), 2.5f);
        using var glint = new Pen(Color.FromArgb(175, Color.White), 3.2f);
        Ribbon(363, 268 + 13 * s, 0xe7a4ff, 0xfe8ff8);
        Ribbon(386, 346 - 18 * c, 0xa6eaff, 0x8b8af9);
        Ribbon(410, 459 - 16 * s, 0x9effef, 0x60d7fc);
        Spark(g, 477 + 7 * c, 277 + 12 * s, 22 + 3 * c, Rgb(0xffacff));
        Spark(g, 532 - 5 * s, 353 - 16 * c, 15 - 3 * s, Rgb(0xffe69f));
        Spark(g, 456 - 7 * c, 502 - 8 * s, 17 - 3 * c, Rgb(0x9af8ff));

        void Ribbon(float start, float end, int inner, int outer)
        {
            path.Reset();
            path.AddBezier(336, start, 441, start + 17, 475, end + 42, 557, end);
            path.AddBezier(557, end, 492, end + 61, 442, start + 63, 336, start + 29);
            using var fill = new LinearGradientBrush(new Point(343, 0), new Point(560, 0),
                Rgb(inner), Color.FromArgb(152, Rgb(outer)));
            g.FillPath(fill, path);
            g.DrawBezier(glint, 336, start + 9, 441, start + 32, 480, end + 48, 557, end);
            g.DrawPath(ink, path);
        }
    }

    private static void Spark(Graphics g, float x, float y, float radius, Color color)
    {
        using var star = new GraphicsPath();
        float w = radius * .84f, k = radius * .18f;
        star.AddBezier(x, y-radius, x+k, y-k, x+k, y-k, x+w, y);
        star.AddBezier(x+w, y, x+k, y+k, x+k, y+k, x, y+radius);
        star.AddBezier(x, y+radius, x-k, y+k, x-k, y+k, x-w, y);
        star.AddBezier(x-w, y, x-k, y-k, x-k, y-k, x, y-radius);
        star.CloseFigure();
        using var fill = new SolidBrush(color);
        if (color != Color.White)
        {
            using var outline = new Pen(Ink, 6) { LineJoin = LineJoin.Round };
            g.DrawPath(outline, star);
        }
        g.FillPath(fill, star);
    }
}
