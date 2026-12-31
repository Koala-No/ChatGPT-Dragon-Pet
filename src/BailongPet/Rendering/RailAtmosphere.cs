using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace BailongPet;

internal static class RailAtmosphere
{
    private static readonly Lazy<Bitmap> Puff = new(CreatePuff);
    private static readonly RectangleF Bounds = new(-50, -132, 1500, 760);

    // Coordinates are shared with the locomotive. The host supplies scale and translation.
    internal static void Draw(Graphics g, double seconds, bool animate, float route, bool paused)
    {
        // The host freezes its stopwatch when motion is disabled. Keep the same
        // phase as the wheels instead of snapping to the start on pause.
        double time = double.IsFinite(seconds) ? seconds : 0;
        var saved = g.Save();
        try
        {
            Prepare(g);
            using var ink = new SolidBrush(Color.White);
            using var pen = new Pen(Color.White) { StartCap = LineCap.Round, EndCap = LineCap.Round };
            Rails(g, ink, pen, time);
            if (route >= 0 && float.IsFinite(route))
                Progress(g, ink, pen, Math.Min(1, route), paused);
            Steam(g, ink, time);
        }
        finally { g.Restore(saved); }
    }

    private static void Prepare(Graphics g)
    {
        g.SetClip(Bounds, CombineMode.Intersect);
        g.CompositingMode = CompositingMode.SourceOver;
        g.SmoothingMode = SmoothingMode.AntiAlias;
    }

    private static float Cycle(double value) => (float)(value - Math.Floor(value));

    private static float Ease(float t)
    {
        t = Math.Clamp(t, 0, 1);
        return t * t * (3 - 2 * t);
    }

    private static Color Dye(int rgb, float a)
        => Color.FromArgb((int)Math.Clamp(a + 0.5f, 0, 255), (rgb >> 16) & 255, (rgb >> 8) & 255, rgb & 255);

    private static void Dot(Graphics g, SolidBrush ink, float x, float y, float radius, Color color)
    {
        ink.Color = color;
        g.FillEllipse(ink, x - radius, y - radius, 2 * radius, 2 * radius);
    }

    private static void Gem(Graphics g, SolidBrush ink, float x, float y, float r, Color color)
    {
        float a = r * .23f, w = r * .85f;
        ink.Color = color;
        ReadOnlySpan<PointF> points = stackalloc PointF[]
        {
            new(x, y - r), new(x + a, y - a), new(x + w, y), new(x + a, y + a),
            new(x, y + r), new(x - a, y + a), new(x - w, y), new(x - a, y - a)
        };
        g.FillPolygon(ink, points);
    }

    private static void Rails(Graphics g, SolidBrush ink, Pen pen, double time)
    {
        // A dark undercut keeps the bright rail legible on pale desktops.
        using var ramp = new LinearGradientBrush(new PointF(-40, 0), new PointF(1440, 0), Color.Transparent, Color.White);
        float[] positions = [0, .067f, .933f, 1];
        void Strip(float y, float height, int rgb, int alpha)
        {
            Color c = Dye(rgb, alpha), end = Dye(rgb, 0);
            ramp.InterpolationColors = new ColorBlend { Positions = positions, Colors = [end, c, c, end] };
            g.FillRectangle(ramp, -39, y - height / 2, 1478, height);
        }
        Strip(559, 34, 0xffb457, 18);
        Strip(559, 20, 0xffab53, 32);
        Strip(562, 13, 0x57344f, 188);
        Strip(558, 9, 0xef9845, 242);
        Strip(557, 4, 0xfff4bc, 255);
        Strip(568, 2, 0xffcf78, 222);
        Strip(577, 2, 0xffba74, 108);
        for (int i = 0; i < 43; i++)
        {
            float p = Cycle(time * (155.0 / 1460) + i * .61803398875);
            float x = 1420 - p * 1460;
            float k = Ease(p / .074f) * Ease((1 - p) / .076f);
            float y = i % 3 == 0 && i % 6 != 0 ? 557 : 545 + (i * 17 % 34);
            float light = (.78f + .22f * MathF.Cos(40 * p + i)) * k;
            if (i % 4 == 0)
            {
                pen.Color = Dye(0xffe5a0, light * 194);
                pen.Width = i % 3 == 0 ? 3 : 1.8f;
                g.DrawLine(pen, x, y, x + 18 + i % 7 * 4, y);
            }
            if (i % 6 == 0)
            {
                Dot(g, ink, x, y, 15, Dye(0xffac4b, 41 * light));
                Gem(g, ink, x, y, 16 + (i % 5), Dye(0xac5026, 164 * light));
                Gem(g, ink, x, y, 11 + (i % 5), Dye(0xfff8ca, 252 * light));
            }
            else Dot(g, ink, x, y, 1.9f + i % 4 * .57f, Dye(0xffedab, 220 * light));
        }
    }

    private static void Progress(Graphics g, SolidBrush ink, Pen pen, float route, bool paused)
    {
        const float y = 599, start = 16, length = 1368;
        float x = start + length * route;
        int hot = paused ? 0x9edfe7 : 0xffce77;
        pen.Width = 13;
        pen.Color = Dye(0x291d40, 218);
        g.DrawLine(pen, start, y, start + length, y);
        pen.Width = 3;
        pen.Color = Dye(0xcebbda, 166);
        g.DrawLine(pen, start, y, start + length, y);
        if (x - start > .25f)
        {
            pen.Color = Dye(hot, 255);
            pen.Width = 6;
            g.DrawLine(pen, start, y, x, y);
        }
        for (int i = 0; i <= 4; i++)
        {
            float mark = start + length * i / 4;
            float reveal = Ease((Math.Abs(mark - x) - 10) / 20);
            if (reveal == 0) continue;
            Dot(g, ink, mark, y, 10, Dye(0x362846, 240 * reveal));
            Dot(g, ink, mark, y, 5, Dye(mark < x ? hot : 0xd8bed2, 247 * reveal));
        }
        Dot(g, ink, x, y, 24, Dye(hot, 55));
        Dot(g, ink, x, y, 18, Dye(0x241932, 255));
        Dot(g, ink, x, y, 15, Dye(hot, 255));
        if (paused)
        {
            pen.Width = 5;
            pen.Color = Dye(0x272540, 255);
            g.DrawLine(pen, x - 5, y - 6, x - 5, y + 6);
            g.DrawLine(pen, x + 5, y - 6, x + 5, y + 6);
        }
        else
        {
            Gem(g, ink, x, y, 14, Dye(0x8d4830, 255));
            Gem(g, ink, x, y, 9, Dye(0xfffee5, 255));
        }
    }

    // Cache opacity levels in one tiny atlas to avoid per-frame colour conversion.
    private const int Tile = 40, Levels = 32;

    private static Bitmap CreatePuff()
    {
        const int n = Tile;
        int[] pixels = new int[n * n * Levels];
        for (int row = 0; row < n; row++)
        for (int col = 0; col < n; col++)
        {
            float x = (col + .5f) * (2f / n) - 1;
            float y = (row + .5f) * (2f / n) - 1;
            float u = MathF.Atan2(y, x);
            float edge = .85f + .065f * MathF.Sin(5 * u) + .043f * MathF.Cos(7 * u);
            float d = MathF.Sqrt(x * x + y * y) / edge;
            float alpha = 155 * Ease((1 - d) * 1.42f);
            float k = Ease(.46f + .64f * y + .2f * d);
            int r = (int)(255 - 94 * k), g = (int)(239 - 105 * k), b = (int)(202 + 24 * k);
            for (int level = 0; level < Levels; level++)
            {
                int a = (int)(alpha * level / (Levels - 1));
                pixels[(row + level * n) * n + col] = (a << 24) | ((r * a / 255) << 16) | ((g * a / 255) << 8) | (b * a / 255);
            }
        }
        var image = new Bitmap(n, n * Levels, PixelFormat.Format32bppPArgb);
        var data = image.LockBits(new Rectangle(0, 0, n, n * Levels), ImageLockMode.WriteOnly, image.PixelFormat);
        try { Marshal.Copy(pixels, 0, data.Scan0, pixels.Length); }
        finally { image.UnlockBits(data); }
        return image;
    }

    private static void Steam(Graphics g, SolidBrush ink, double time)
    {
        g.InterpolationMode = InterpolationMode.Bilinear;
        Bitmap puff = Puff.Value;
        lock (puff)
        {
            g.DrawImage(puff, new RectangleF(1252, 6, 60, 45), new RectangleF(0, 28 * Tile, Tile, Tile), GraphicsUnit.Pixel);
            for (int i = 0; i < 22; i++)
            {
                float p = Cycle(time / 4.4 + i / 22.0);
                float k = Ease(p / .044f) * Ease((1 - p) / .58f);
                float x = 1282 - 625 * p * (1 - MathF.Exp(-8 * p));
                float y = 37 - 85 * (1 - MathF.Exp(-8 * p)) - 13 * p + 13 * MathF.Sin(12 * p + i * 1.72f) * p;
                float w = 33 + 56 * p + 7 * MathF.Sin(i * 2.7f);
                float h = 25 + 29 * p + 6 * MathF.Cos(i * 1.6f);
                int level = (int)MathF.Round(k * (25 + 5 * MathF.Cos(i)));
                var box = new RectangleF(x - w, y - h, 2 * w, 2 * h);
                if (level > 0) g.DrawImage(puff, box, new RectangleF(0, level * Tile, Tile, Tile), GraphicsUnit.Pixel);
                if (i % 3 == 0)
                {
                    float sy = y - h * .74f;
                    Gem(g, ink, x, sy, 10 + i % 5, Dye(0x855c7c, k * 146));
                    Gem(g, ink, x, sy, 6 + i % 5, Dye(0xffe595, k * 235));
                    Dot(g, ink, x + 15, sy - 6, 2.4f, Dye(0xfff8dc, k * 196));
                }
            }
        }
    }

    internal static void Chime(Graphics g, double sinceClick)
    {
        if (!(sinceClick > 0 && sinceClick < 1.8)) return;
        var saved = g.Save();
        try
        {
            Prepare(g);
            using var ink = new SolidBrush(Color.White);
            using var pen = new Pen(Color.White, 2.5f) { StartCap = LineCap.Round, EndCap = LineCap.Round };
            for (int i = 0; i < 15; i++)
            {
                float delay = i * 7 % 5 * .046f;
                float p = (float)((sinceClick - delay) / (1.8 - delay));
                if (p <= 0) continue;
                float angle = (i - 7) * .166f;
                float dx = 215 * MathF.Sin(angle), dy = (145 - i * 19 % 36) * MathF.Cos(angle);
                PointF At(float v)
                {
                    float f = 1 - MathF.Pow(1 - v, 3);
                    return new PointF(1090 + dx * f - 53 * v * v, 31 - dy * f + 74 * v * v);
                }
                var tip = At(p);
                float k = Ease(p / .12f) * Ease((1 - p) / .46f);
                int rgb = (i % 3) switch { 0 => 0xffcf6c, 1 => 0xffc7c0, _ => 0x98ddff };
                pen.Color = Dye(rgb, 170 * k);
                g.DrawLine(pen, At(Math.Max(0, p - .095f)), tip);
                float r = (i % 2 == 0 ? 13 : 8) * (.88f + .12f * MathF.Cos(i + p * 15));
                Dot(g, ink, tip.X, tip.Y, r * 1.54f, Dye(rgb, 31 * k));
                Gem(g, ink, tip.X, tip.Y, r * 1.48f, Dye(0x754669, 182 * k));
                Gem(g, ink, tip.X, tip.Y, r, Dye(rgb, 255 * k));
                Dot(g, ink, tip.X, tip.Y, 2.7f, Dye(0xfffee6, 255 * k));
            }
        }
        finally { g.Restore(saved); }
    }
}
