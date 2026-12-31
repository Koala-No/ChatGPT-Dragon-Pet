using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

namespace BailongPet;

internal static class Balloon
{
    // Coordinates in the 288px pet's frame, relative to the centre of the pearl.
    private const float Radius = 49, Crown = 57;
    private static readonly Color Ink = Color.FromArgb(55, 36, 76);
    private static readonly Bitmap Pearl = PaintPearl();

    private readonly record struct Rig(Rectangle Box, float Scale, float Drift, float Tether);

    private static Rig Layout(Point knot, int petWidth, bool left, float time, bool compact)
    {
        // In compact mode the crown fits below the ceiling even at the top of the
        // ascent. The short tether angles away from the face on either side.
        float tether = compact ? 85 : 133;
        float diameterScale = compact ? .62f : 1;
        int rise = (int)MathF.Round(petWidth * ((Crown + tether) * diameterScale / 288));
        float scale = rise / (Crown + tether);
        float drift = (left ? 1 : -1) * ((compact ? 32 : 17) + 9 * MathF.Sin(time * 1.36f)
            + 2.5f * MathF.Sin(time * 2.4f));
        int half = (int)MathF.Ceiling(Radius * scale) + 2;
        int offset = (int)MathF.Round(drift * scale);
        return new(new Rectangle(knot.X + offset - half, knot.Y - rise, 2 * half + 1, rise + 1),
            scale, drift, tether);
    }

    internal static Rectangle Bounds(Point knot, int petWidth, bool left, float time, bool compact = false) =>
        Layout(knot, petWidth, left, time, compact).Box;

    internal static void Draw(Graphics g, int petWidth, bool left, float time, bool compact = false)
    {
        var (local, scale, drift, tether) = Layout(Point.Empty, petWidth, left, time, compact);
        float reach = float.Hypot(drift, tether);
        var state = g.Save();
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        g.InterpolationMode = InterpolationMode.HighQualityBilinear;
        // Rotate about the grip, retaining the subpixel part of the window displacement.
        g.TranslateTransform(.5f - local.X, .5f - local.Y);
        g.ScaleTransform(scale, scale);
        g.RotateTransform(MathF.Atan2(drift, tether) * (180 / MathF.PI));
        g.TranslateTransform(0, -reach);

        float breeze = MathF.Sin(time * 2.9f);
        float bow = breeze * 5 - drift * .17f;
        using var edge = new Pen(Ink, 2.6f) { StartCap = LineCap.Round, EndCap = LineCap.Round };
        using var silk = new Pen(Color.FromArgb(255, 238, 255), 1.1f) { EndCap = LineCap.Round };
        float top = compact ? 65 : 81, bottom = reach - (compact ? 11 : 24);
        g.DrawBezier(edge, 0, 52, bow, top, -bow * .55f, bottom, 0, reach);
        g.DrawBezier(silk, 0, 52, bow, top, -bow * .55f, bottom, 0, reach);

        edge.Width = 1.35f;
        edge.LineJoin = LineJoin.Round;
        using var ribbon = new GraphicsPath();
        for (int sign = -1; sign <= 1; sign += 2)
        {
            float wave = MathF.Sin(time * 3.7f + sign) * 4 - drift * .28f;
            float x = sign * 14 + wave;
            float y = 74 + sign * 3 + 2 * breeze;
            ribbon.Reset();
            ribbon.AddBezier(sign, 54, sign * 12, 63, x - sign * 14, y - 1, x - sign * 3, y + 3);
            ribbon.AddLine(x - sign * 1.6f, y, x + sign * 2, y - 1);
            ribbon.AddBezier(x + sign * 2, y - 1, x - sign * 8, y - 5, sign * 17, 60, sign * 6, 54);
            ribbon.CloseFigure();
            g.FillPath(sign < 0 ? Brushes.Thistle : Brushes.LightSkyBlue, ribbon);
            g.DrawPath(edge, ribbon);
        }
        g.DrawImage(Pearl, new Rectangle(-50, -55, 100, 120), 0, 0, Pearl.Width, Pearl.Height, GraphicsUnit.Pixel);
        g.Restore(state);
    }

    // Rasterise the translucent layers once. Only the thread and streamers flex in flight.
    private static Bitmap PaintPearl()
    {
        const int density = 3;
        var image = new Bitmap(100 * density, 120 * density, PixelFormat.Format32bppPArgb);
        using var g = Graphics.FromImage(image);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.ScaleTransform(density, density);
        g.TranslateTransform(50, 55);
        using var outline = new Pen(Ink, 2.1f) { LineJoin = LineJoin.Round };
        using var body = new GraphicsPath();
        body.AddBezier(0, -53, 27, -53, 46, -33, 46, -6);
        body.AddBezier(46, -6, 46, 20, 24, 46, 3, 51);
        body.AddBezier(3, 51, 2, 53, -2, 53, -3, 51);
        body.AddBezier(-3, 51, -24, 46, -46, 20, -46, -6);
        body.AddBezier(-46, -6, -46, -33, -27, -53, 0, -53);
        using var glass = new LinearGradientBrush(new Point(24, -45), new Point(-18, 47), Color.White, Ink)
        {
            InterpolationColors = new ColorBlend
            {
                Positions = [0, .27f, .54f, .83f, 1],
                Colors = [Color.FromArgb(240, 150, 221, 255), Color.FromArgb(218, 186, 165, 255),
                    Color.FromArgb(176, 252, 210, 255), Color.FromArgb(224, 144, 188, 255),
                    Color.FromArgb(248, 147, 101, 212)]
            }
        };
        g.FillPath(glass, body);
        using var nacre = new PathGradientBrush(body)
        {
            CenterPoint = new PointF(-10, -15),
            InterpolationColors = new ColorBlend
            {
                Positions = [0, .045f, .13f, .30f, .68f, 1],
                Colors = [Color.FromArgb(161, 109, 75, 166), Color.FromArgb(208, 255, 253, 255),
                    Color.FromArgb(119, 222, 195, 255), Color.FromArgb(43, 147, 104, 232),
                    Color.FromArgb(0, 255, 255, 255), Color.FromArgb(77, 237, 249, 255)]
            }
        };
        g.FillPath(nacre, body);
        g.DrawPath(outline, body);

        using var arc = new GraphicsPath();
        arc.AddBezier(-41, 0, -27, 34, 26, 18, 41, -15);
        arc.AddBezier(41, -15, 44, 17, -21, 63, -41, 0);
        using var rainbow = new LinearGradientBrush(new Point(-41, 0), new Point(41, 0), Color.White, Ink)
        {
            InterpolationColors = new ColorBlend
            {
                Positions = [0, .18f, .37f, .56f, .76f, 1],
                Colors = [Color.FromArgb(83, 251, 212, 255), Color.FromArgb(200, 255, 183, 227),
                    Color.FromArgb(149, 255, 235, 168), Color.FromArgb(166, 138, 255, 235),
                    Color.FromArgb(211, 166, 221, 255), Color.FromArgb(30, 239, 215, 255)]
            }
        };
        g.FillPath(rainbow, arc);
        using var gleam = new Pen(Color.FromArgb(156, 255, 255, 255), 1) { EndCap = LineCap.Round };
        g.DrawBezier(gleam, -37, 10, -32, 24, -18, 26, -8, 24);
        g.DrawBezier(gleam, 13, -46, 22, -44, 35, -35, 38, -23);
        using var glow = new SolidBrush(Color.FromArgb(93, 255, 255, 255));
        using var cap = new GraphicsPath();
        cap.AddBezier(-38, -21, -23, -61, 24, -49, 35, -27);
        cap.AddBezier(35, -27, 8, -41, -14, -9, -38, -21);
        g.FillPath(glow, cap);
        using var light = new Pen(Color.White, 6) { StartCap = LineCap.Round, EndCap = LineCap.Round };
        g.DrawBezier(light, -34, -19, -32, -27, -25, -34, -18, -37);
        g.FillEllipse(Brushes.White, -13, -42, 6, 5);
        g.FillEllipse(Brushes.White, -38, -12, 3, 4);
        light.Width = 1.6f;
        g.DrawBezier(light, 13, 35, 26, 28, 33, 19, 37, 8);
        g.FillEllipse(Brushes.White, 34, -1, 4, 5);
        g.FillPolygon(Brushes.White, [new Point(21,-24), new(23,-17), new(29,-15), new(23,-13),
            new(21,-6), new(19,-13), new(13,-15), new(19,-17)]);

        outline.Width = 1.65f;
        using var knot = new GraphicsPath();
        knot.AddBezier(0, 54, -6, 46, -16, 46, -15, 55);
        knot.AddBezier(-15, 55, -15, 63, -6, 59, 0, 54);
        knot.AddBezier(0, 54, 6, 46, 16, 46, 15, 55);
        knot.AddBezier(15, 55, 15, 63, 6, 59, 0, 54);
        using var satin = new LinearGradientBrush(new Point(0, 48), new Point(0, 60),
            Color.FromArgb(255, 244, 255), Color.FromArgb(168, 131, 229));
        g.FillPath(satin, knot);
        g.DrawPath(outline, knot);
        using var crease = new Pen(Color.FromArgb(133, 85, 174), 1.2f);
        g.DrawBezier(crease, -10, 55, -6, 52, -4, 55, 0, 55);
        g.DrawBezier(crease, 10, 55, 6, 52, 4, 55, 0, 55);
        g.FillEllipse(Brushes.White, -13, 50, 4, 2.5f);
        g.FillEllipse(Brushes.White, 9, 50, 4, 2.5f);
        g.FillEllipse(Brushes.Lavender, -4, 50, 8, 9);
        g.DrawEllipse(outline, -4, 50, 8, 9);
        g.FillEllipse(Brushes.White, -2.8f, 51.2f, 4, 4);
        return image;
    }
}
