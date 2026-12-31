using System.Drawing.Drawing2D;

namespace BailongPet;

// Positions follow the 1536 × 1024 paintings. The portrait and the live stage
// can sample the same instant without sharing a timer or advancing a simulation.
internal static class Atmosphere
{
    internal static void Draw(Graphics g, Rectangle frame, StationBackdrop scene, double seconds, bool foreground)
    {
        if (frame.Width <= 0 || frame.Height <= 0) return;
        var state = g.Save();
        try
        {
            g.SetClip(frame, CombineMode.Intersect);
            g.TranslateTransform(frame.Left, frame.Top);
            g.ScaleTransform(frame.Width / 1536f, frame.Height / 1024f);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.CompositingMode = CompositingMode.SourceOver;
            using var ink = new SolidBrush(Color.White);
            switch (scene)
            {
                case StationBackdrop.Observatory: Night(g, ink, seconds, foreground); break;
                case StationBackdrop.Seaside: Sea(g, ink, seconds, foreground); break;
                case StationBackdrop.Maple: Autumn(g, ink, seconds, foreground); break;
                case StationBackdrop.Winter: Snow(g, ink, seconds, foreground); break;
                default: throw new ArgumentOutOfRangeException(nameof(scene), scene, null);
            }
        }
        finally { g.Restore(state); }
    }

    private static float Wave(double phase) => (float)Math.Sin(phase);
    private static float Cycle(double turns) => (float)(turns - Math.Floor(turns));
    private static float Fade(float phase) => Math.Min(1, 8 * Math.Min(phase, 1 - phase));

    private static void Light(Graphics g, float x, float y, float radius, float power)
    {
        // On a full-size export the broad light from the lamps needs a
        // continuous falloff, unlike the tiny specular highlights.
        using var shape = new GraphicsPath();
        shape.AddEllipse(x - radius, y - radius, 2 * radius, 2 * radius);
        using var glow = new PathGradientBrush(shape)
        {
            CenterColor = Color.FromArgb((int)(166 * power), 255, 236, 145),
            SurroundColors = [Color.FromArgb(0, 255, 151, 59)]
        };
        g.FillPath(glow, shape);
    }

    private static void Glint(Graphics g, SolidBrush ink, float x, float y, float size, float power)
    {
        if (power < .05f) return;
        float r = size * (.35f + power * .65f);
        float d = r * .12f;
        for (int i = 4; i > 0; i--)
        {
            float radius = i * r / 4;
            ink.Color = Color.FromArgb((int)((5 - i) * power * 8), 222, 230, 255);
            g.FillEllipse(ink, x - radius, y - radius, radius * 2, radius * 2);
        }
        ink.Color = Color.FromArgb((int)(240 * power), Color.White);
        ReadOnlySpan<PointF> star =
        [
            new(x - r, y), new(x - d, y - d), new(x, y - r), new(x + d, y - d),
            new(x + r, y), new(x + d, y + d), new(x, y + r), new(x - d, y + d)
        ];
        g.FillPolygon(ink, star);
    }

    private static void Night(Graphics g, SolidBrush ink, double t, bool front)
    {
        if (front)
        {
            Light(g, 1442, 718, 100, .6f + .25f * Wave(t * 2.3) + .12f * Wave(t * 5.2));
            Glint(g, ink, 92, 610, 18, Math.Max(0, Wave(t * 1.75)));
            return;
        }
        ReadOnlySpan<Point> sky =
        [
            new(365, 272), new(648, 254), new(785, 215), new(896, 86),
            new(995, 42), new(1293, 84), new(1456, 106), new(1140, 108)
        ];
        for (int i = 0; i < sky.Length; i++)
            Glint(g, ink, sky[i].X, sky[i].Y, 17 + i % 3 * 4, Math.Max(0, Wave(t * (1.6 + .14 * i) + i * 2.4)));

        // A short streak parallel to the two trails over the observatory.
        float p = Cycle((t + 6) / 11) * 9;
        if (p >= 1) return;
        float x = 1200 - 600 * p, y = 12 + 245 * p;
        float alpha = Wave(p * Math.PI);
        using var tail = new LinearGradientBrush(new PointF(x, y), new PointF(x + 250, y - 102),
            Color.FromArgb((int)(225 * alpha), 255, 248, 220), Color.FromArgb(0, 255, 177, 191));
        ReadOnlySpan<PointF> trail = [new(x - 1, y - 2), new(x + 250, y - 102), new(x + 1, y + 2)];
        g.FillPolygon(tail, trail);
        Glint(g, ink, x, y, 20, alpha);
    }

    private static void Sea(Graphics g, SolidBrush ink, double t, bool front)
    {
        if (front)
        {
            Glint(g, ink, 1365, 104, 20, Math.Max(0, Wave(t * 1.3 + 1)));
            Glint(g, ink, 193, 709, 13, Math.Max(0, Wave(t * 1.8 - 1)));
            return;
        }
        for (int i = 0; i < 28; i++)
        {
            float sheen = Wave(t * (2.5 + i % 5 * .45) + i * 7.9);
            if (sheen <= 0) continue;
            float x = 590 + i * 237 % 620 + 9 * Wave(t + i);
            float y = 531 + i * 67 % 151 + 3 * Wave(t * 1.9 + i);
            ink.Color = Color.FromArgb((int)(220 * sheen), 238, 255, 255);
            g.FillEllipse(ink, x - 13 * sheen, y - 2, 26 * sheen, 4);
            if (i % 3 == 0) Glint(g, ink, x, y, 15, sheen);
        }

        // Three gulls glide between short, slightly offset wing beats.
        using var wings = new GraphicsPath();
        using var edge = new Pen(Color.SteelBlue, 1.6f) { LineJoin = LineJoin.Round };
        for (int i = 0; i < 3; i++)
        {
            float p = Cycle(t / 21 + .23 - i * .059);
            float x = 1370 - 1210 * p;
            float y = 127 + i * 30 + 30 * Wave(t * .65 + i * 2);
            float beat = Wave(t * 6 + i) * Math.Max(0, Wave(t * 1.5 + i * .45));
            float span = (37 - i * 5) * (1 - .16f * beat * beat);
            float wrist = y - 13 - 14 * beat;
            float tip = y - 8 - 27 * beat;
            float bank = 5 * Wave(t * 1.2 + i);
            wings.Reset();
            for (int side = -1; side <= 1; side += 2)
            {
                float dx = side * span, end = tip + side * bank;
                wings.AddBezier(x, y - 3, x + .3f * dx, wrist, x + .58f * dx, wrist, x + dx, end);
                wings.AddBezier(x + dx, end, x + .5f * dx, wrist + 6, x + .3f * dx, wrist + 7, x, y + 4);
                wings.CloseFigure();
            }
            edge.Color = Color.FromArgb((int)(120 * Fade(p)), 38, 94, 154);
            g.DrawPath(edge, wings);
            ink.Color = Color.FromArgb((int)(246 * Fade(p)), Color.White);
            g.FillPath(ink, wings);
            g.FillEllipse(ink, x - 5, y - 4, 9, 8);
        }
    }

    private static void Autumn(Graphics g, SolidBrush ink, double t, bool front)
    {
        if (front)
        {
            Light(g, 1418, 520, 68, .55f + .21f * Wave(t * 3) + .18f * Wave(t * 5.4));
            return;
        }
        // In a group portrait the leftmost guest sits just in front of the tea.
        float drift = 18 * Wave(t * 1.35);
        using var steam = new Pen(Color.FromArgb((int)(66 + 28 * Wave(t * 2)), Color.White), 6)
            { EndCap = LineCap.Round };
        g.DrawBezier(steam, 178, 678, 147 + drift, 642, 257 - drift, 634, 191 + drift, 569);
        for (int i = 0; i < 20; i++)
        {
            float p = Cycle(t / (9 + i % 6) + i * .618);
            float x = 150 + i * 127 % 560 + 68 * p + 20 * Wave(t * .8 + i);
            float y = 670 - p * 550;
            float r = 3 + 1.8f * Wave(t * 1.8 + i);
            ink.Color = Color.FromArgb((int)(170 * Fade(p)), 255, 252, 205);
            g.FillEllipse(ink, x - r, y - r, r * 2, r * 2);
        }
        using var vein = new Pen(Color.FromArgb(185, 140, 49, 16), 1.7f);
        for (int i = 0; i < 4; i++)
        {
            float p = Cycle(t / (8 + i * 1.65) + i * .29);
            float sway = Wave(p * 15 + i * 1.7);
            float x = (i % 2 == 0 ? 315 + p * 140 : 1260 - p * 235) + 105 * sway;
            float y = 75 + 660 * p + 15 * Wave(p * 30 + i);
            float size = .64f + i * .23f;
            var state = g.Save();
            g.TranslateTransform(x, y);
            g.RotateTransform(285 * p + 65 * sway + i * 90);
            g.ScaleTransform(size, size * (.66f + .33f * Wave(p * 27 + i)));
            ink.Color = Color.FromArgb((int)(215 * Fade(p)), 212 + i * 12, 53 + i * 22, 21);
            ReadOnlySpan<PointF> leaf =
            [
                new(0, -26), new(5, -6), new(18, -17), new(11, -1), new(27, -4),
                new(10, 6), new(17, 13), new(0, 9), new(-17, 13), new(-10, 6),
                new(-27, -4), new(-11, -1), new(-18, -17), new(-5, -6)
            ];
            g.FillPolygon(ink, leaf);
            vein.Color = Color.FromArgb((int)(185 * Fade(p)), 140, 49, 16);
            g.DrawLine(vein, 0, -13, 0, 23);
            g.DrawLine(vein, 0, 6, -10, -6);
            g.DrawLine(vein, 0, 6, 10, -6);
            g.Restore(state);
        }
    }

    private static void Snow(Graphics g, SolidBrush ink, double t, bool front)
    {
        if (front)
        {
            ReadOnlySpan<Point> lights = [new(81, 425), new(138, 354), new(1470, 266), new(1443, 398)];
            for (int i = 0; i < lights.Length; i++)
                Light(g, lights[i].X, lights[i].Y, 63, .53f + .44f * Wave(t * 1.85 + i));
            return;
        }
        // Stagger twelve flakes per depth band. Independent offsets prevent
        // the different fall speeds from briefly aligning into horizontal rows.
        const int bands = 5, count = 12 * bands;
        for (int i = 0; i < count; i++)
        {
            int depth = i % bands;
            float p = Cycle(t / (9 + 2.35 * depth) + i / (double)count + .034 * Wave(i * i * 2.06));
            float x = 210 + i * 317 % 1100 + 44 * Wave(t * .72 + i) + 25 * Wave(t * .3);
            float y = 730 * p;
            float r = 5.7f - depth * .9f;
            if (depth == 0)
            {
                ink.Color = Color.FromArgb((int)(43 * Fade(p)), Color.White);
                g.FillEllipse(ink, x - r * 1.6f, y - r * 1.6f, 3.2f * r, 3.2f * r);
            }
            ink.Color = Color.FromArgb((int)((166 - depth * 11) * Fade(p)), Color.White);
            g.FillEllipse(ink, x - r, y - r, r * 2, r * 2);
        }
    }
}
