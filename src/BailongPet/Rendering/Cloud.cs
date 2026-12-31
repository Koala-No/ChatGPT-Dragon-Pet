using System.Drawing.Drawing2D;

namespace BailongPet;

// Keep the crest just above the soles and the underside inside the work area.
internal static class Cloud
{
    internal static Rectangle Bounds(Rectangle pet, Rectangle area, bool compact)
    {
        int w = (int)MathF.Round(pet.Width * (compact ? .44f : .81f));
        int h = (int)MathF.Ceiling(pet.Width * (compact ? .092f : .15f));
        int top = pet.Bottom - (int)MathF.Round(pet.Height * .033f + h * .32f);
        return new Rectangle(pet.Left + (pet.Width - w) / 2, top, w, Math.Min(h, area.Bottom - top));
    }

    internal static void Draw(Graphics g, Size size, float growth, bool compact)
    {
        var state = g.Save();
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.PixelOffsetMode = PixelOffsetMode.Half;
        g.ScaleTransform(size.Width / 216f, size.Height / 44f);
        g.TranslateTransform(108, 14);
        g.ScaleTransform(.09f + .91f * growth, .08f + .92f * growth);
        g.TranslateTransform(-108, -14);
        using var edge = new Pen(Color.FromArgb(69,53,99), compact ? 2.45f : 1.85f)
            { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round };
        using var contour = new GraphicsPath();
        contour.AddBezier(19, 32, 5, 32, 4, 16, 20, 15);
        contour.AddBezier(20, 15, 23, 5, 36, 4, 43, 10);
        contour.AddBezier(43, 10, 48, -1, 70, 0, 78, 10);
        contour.AddBezier(78, 10, 85, 5, 99, 5, 106, 10);
        contour.AddBezier(106, 10, 115, 3, 129, 3, 138, 9);
        contour.AddBezier(138, 9, 146, -2, 167, 0, 171, 10);
        contour.AddBezier(171, 10, 180, 3, 195, 6, 195, 16);
        contour.AddBezier(195, 16, 213, 15, 213, 33, 194, 32);
        contour.AddBezier(194, 32, 187, 39, 174, 39, 166, 35);
        contour.AddBezier(166, 35, 157, 43, 141, 42, 133, 37);
        contour.AddBezier(133, 37, 123, 44, 97, 45, 85, 37);
        contour.AddBezier(85, 37, 74, 43, 57, 42, 50, 35);
        contour.AddBezier(50, 35, 41, 40, 25, 38, 19, 32);
        contour.CloseFigure();

        using var fill = new LinearGradientBrush(new PointF(0,1), new PointF(0,44), Color.White, Color.Lavender)
        {
            InterpolationColors = new ColorBlend
            {
                Positions = [0, .34f, .7f, 1],
                Colors = [Color.White, Color.FromArgb(249,247,255), Color.FromArgb(200,219,255), Color.FromArgb(159,150,230)]
            }
        };
        g.FillPath(fill, contour);
        using var shade = new SolidBrush(Color.FromArgb(98,167,150,224));
        using var shadow = new GraphicsPath();
        shadow.AddBezier(13,24,20,30,30,30,38,25);
        shadow.AddBezier(38,25,48,35,60,35,72,29);
        shadow.AddBezier(72,29,89,36,123,36,137,30);
        shadow.AddBezier(137,30,153,34,167,31,173,26);
        shadow.AddBezier(173,26,181,30,194,31,205,23);
        shadow.AddBezier(205,23,194,42,32,48,13,24);
        g.FillPath(shade,shadow);
        g.FillEllipse(shade,77,12,60,4);
        g.DrawPath(edge, contour);

        using var line = new Pen(Color.FromArgb(160,164,142,212),1.4f) { EndCap = LineCap.Round };
        g.DrawBezier(line, 26,21,32,19,39,19,44,25);
        g.DrawBezier(line, 155,21,163,17,171,17,175,22);
        g.FillEllipse(Brushes.White, 37,14,11,4);
        g.FillEllipse(Brushes.White, 167,14,8,3);
        g.FillEllipse(Brushes.White, 179,17,4,3);
        if (!compact)
        {
            g.FillEllipse(Brushes.White,2,25,4,4);
            g.DrawEllipse(line,2,25,4,4);
            g.FillEllipse(Brushes.White,209,11,5,5);
            g.DrawEllipse(line,209,11,5,5);
        }
        g.Restore(state);
    }
}
