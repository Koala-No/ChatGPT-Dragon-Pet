using System.Drawing.Drawing2D;

namespace BailongPet;

// A tap is a point and an instant. The stage, a still and an animation can
// sample it in any order without keeping a second animation clock.
internal readonly record struct SkyTouch(float X, float Y, double At)
{
    internal const double Life = 3.6;

    internal void Draw(Graphics g, Rectangle frame, StationBackdrop place, double seconds)
    {
        double elapsed = seconds - At;
        if (elapsed is not (>= 0 and < Life) || frame.Width <= 0 || frame.Height <= 0) return;
        float t = (float)elapsed;
        var saved = g.Save();
        try
        {
            g.SetClip(frame, CombineMode.Intersect);
            g.TranslateTransform(frame.X, frame.Y);
            g.ScaleTransform(frame.Width / 1536f, frame.Height / 1024f);
            g.CompositingMode = CompositingMode.SourceOver;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            // Start under the pointer. At the very edges the breeze carries
            // the burst a little way inwards, even on a narrow photo frame.
            float x = X * 1536, y = Y * 1024, enter = Ease(t * 4);
            g.TranslateTransform(x + (Math.Clamp(x, 230, 1306) - x) * enter,
                y + (Math.Clamp(y, 244, 788) - y) * enter);
            using var ink = new SolidBrush(Color.White);
            using var pen = new Pen(Color.White, 2)
                { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round };
            switch (place)
            {
                case StationBackdrop.Observatory: Firework(g, ink, pen, t); break;
                case StationBackdrop.Seaside: Bubbles(g, ink, pen, t); break;
                case StationBackdrop.Maple: Leaves(g, ink, pen, t); break;
                case StationBackdrop.Winter: Ice(g, ink, pen, t); break;
                default: throw new ArgumentOutOfRangeException(nameof(place));
            }
        }
        finally { g.Restore(saved); }
    }

    private static float Ease(float t) => 1 - MathF.Exp(-t);
    private static float Fade(float t, float end) => Math.Clamp(Math.Min(t * 7, (end - t) * 1.6f), 0, 1);
    private static Color Tint(Color color, float alpha) => Color.FromArgb((int)(255 * Math.Clamp(alpha, 0, 1)), color);

    private static void Dot(Graphics g, SolidBrush ink, PointF p, float r, Color color)
    {
        ink.Color = color;
        g.FillEllipse(ink, p.X - r, p.Y - r, 2 * r, 2 * r);
    }

    private static void Glow(Graphics g, PointF p, float r, Color hue, float alpha)
    {
        using var path = new GraphicsPath();
        path.AddEllipse(p.X - r, p.Y - r, 2 * r, 2 * r);
        using var glow = new PathGradientBrush(path)
        {
            CenterColor = Tint(hue, alpha),
            SurroundColors = [Tint(hue, 0)]
        };
        g.FillPath(glow, path);
    }

    private static void Spark(Graphics g, SolidBrush ink, PointF p, float r, Color color)
    {
        float x = p.X, y = p.Y, d = r * .18f;
        ink.Color = color;
        ReadOnlySpan<PointF> points =
        [
            new(x - r, y), new(x - d, y - d), new(x, y - r * 1.22f), new(x + d, y - d),
            new(x + r, y), new(x + d, y + d), new(x, y + r * 1.22f), new(x - d, y + d)
        ];
        g.FillPolygon(ink, points);
    }

    private static void Firework(Graphics g, SolidBrush ink, Pen pen, float t)
    {
        float core = Fade(t, 1.18f);
        if (core > .025f)
        {
            PointF launch = new(0, -46 * Ease(t * 12));
            Glow(g, launch, 66, Color.Gold, .49f * core);
            Spark(g, ink, launch, 33 * core, Tint(Color.LemonChiffon, core));
        }

        // A high peony and a delayed, smaller bloom. The tails sample the
        // same flight as their tips, shortening as the embers turn to ash.
        for (int i = 0; i < 34; i++)
        {
            bool inner = i >= 22;
            float age = t - (inner ? .38f : .105f) - i % 3 * .021f;
            float alpha = Fade(age, (inner ? 2 : 2.5f) + i % 6 * .156f);
            if (alpha <= .004f) continue;
            float angle = i * MathF.Tau / (inner ? 12 : 22) + .045f * MathF.Sin(i * 12.67f);
            float speed = (inner ? 122 : 219) + 22 * MathF.Sin(i * 5.81f);
            Color fire = (i % 5) switch
            {
                0 => Color.FromArgb(255, 138, 185),
                1 => Color.FromArgb(142, 237, 255),
                _ => Color.FromArgb(255, 195, 78)
            };
            PointF Flight(float s)
            {
                float r = speed * Ease(s * 2.9f);
                var (sin, cos) = MathF.SinCos(angle + s * (inner ? -.19f : .24f));
                return new(cos * r + s * 9, sin * r - 43 + 66 * s * s / (1 + .36f * s));
            }
            var head = Flight(age);
            float span = Math.Min(age * .94f, .87f / (1 + age * age * .18f));
            var tail = Flight(age - span);
            var mid = Flight(age - span * .55f);
            var tip = Flight(age - span * .17f);
            float glow = Math.Clamp(1.36f - age * .66f, .05f, 1);
            pen.Color = Tint(fire, alpha * (.04f + glow * .06f));
            pen.Width = 9;
            g.DrawBezier(pen, tail, mid, tip, head);
            pen.Color = Tint(fire, alpha * glow * .91f);
            pen.Width = 1.72f;
            g.DrawBezier(pen, tail, mid, tip, head);
            for (int k = 0; k < 4; k++)
            {
                var grit = Flight(age - span * (.16f + k * .18f));
                grit.X += MathF.Sin(i + k * 4) * 6;
                grit.Y += k * 3;
                float power = .6f + .38f * MathF.Sin(k + i + t * 6);
                Dot(g, ink, grit, 1.4f + power * 1.68f, Tint(Color.PaleGoldenrod, alpha * power));
            }
            Glow(g, head, 23, fire, alpha * .72f);
            Dot(g, ink, head, 4, Tint(fire, alpha));
            Dot(g, ink, head, 2.6f, Tint(Color.FloralWhite, alpha));
            if (i % 3 == 0) Spark(g, ink, head, 12 + 3 * MathF.Sin(t * 6 + i), Tint(Color.White, alpha));
        }
    }

    private static void Bubbles(Graphics g, SolidBrush ink, Pen pen, float t)
    {
        // The rim catches the blue sky, a rose reflection and a gold band
        // from the platform. Dark refraction keeps the film visible on clouds.
        ReadOnlySpan<(float x, float y, float size)> group =
        [
            (-25, 0, 73), (89, 59, 44), (-141, -55, 37), (79, -80, 52), (-103, 85, 41),
            (177, -29, 24), (-29, -141, 23), (14, 88, 21), (-177, 8, 16)
        ];
        for (int i = 0; i < group.Length; i++)
        {
            var (dx, dy, size) = group[i];
            float age = t - i * .061f;
            float alpha = Fade(age, 2.3f + i % 4 * .29f);
            if (alpha <= 0) continue;
            float r = size * Ease(age * 6);
            // A nearly zero circle is not a valid arc in GDI+.
            if (r < 2) continue;
            float spread = Ease(age * 4.6f);
            float x = dx * spread + 18 * MathF.Sin(age * 2.9f + i) * age;
            float y = dy * spread - age * (80 + 17 * MathF.Cos(i));
            float turn = 13 * MathF.Sin(2 * age + i);
            var box = new RectangleF(x - r, y - r, 2 * r, 2 * r);
            using var glass = new LinearGradientBrush(box, Tint(Color.DeepSkyBlue, .26f * alpha),
                Tint(Color.Orchid, .13f * alpha), 78 + turn);
            g.FillEllipse(glass, box);
            pen.Width = Math.Max(2, r * .07f);
            pen.Color = Tint(Color.RoyalBlue, alpha * .38f);
            g.DrawEllipse(pen, box);
            pen.Width = Math.Max(1.5f, r * .036f);
            pen.Color = Tint(Color.White, alpha * .93f);
            g.DrawEllipse(pen, box);

            glass.InterpolationColors = new ColorBlend
            {
                Colors =
                [
                    Tint(Color.Aqua, .82f * alpha), Tint(Color.Plum, .5f * alpha),
                    Tint(Color.LightPink, .83f * alpha), Tint(Color.Gold, .5f * alpha),
                    Tint(Color.Aquamarine, .8f * alpha), Tint(Color.PaleTurquoise, .32f * alpha)
                ],
                Positions = [0, .25f, .46f, .62f, .84f, 1]
            };
            box.Inflate(-.066f * r, -.066f * r);
            using var film = new Pen(glass, r * .092f);
            g.DrawEllipse(film, box);
            box.Inflate(-r * .125f, -r * .125f);
            pen.Width = Math.Max(2, r * .083f);
            pen.Color = Tint(Color.White, alpha);
            g.DrawArc(pen, box, 219 + turn, 28);
            pen.Width *= .49f;
            g.DrawArc(pen, box, 42 + turn, 33);
            Dot(g, ink, new(x + r * .53f, y + r * .47f), r * .059f, pen.Color);
            Dot(g, ink, new(x - r * .08f, y - r * .7f), r * .064f, pen.Color);
            float shine = .195f + .082f * MathF.Cos(age * 4 + i);
            Spark(g, ink, new(x - r * .68f, y - r * .73f), shine * r, pen.Color);
        }
    }

    private static void Leaves(Graphics g, SolidBrush ink, Pen pen, float t)
    {
        ReadOnlySpan<PointF> leaf =
        [
            new(0, -31), new(3, -17), new(6, -20), new(5, -8),
            new(12, -18), new(12, -15), new(21, -23), new(15, -9), new(18, -10),
            new(10, -1), new(21, -6), new(20, -3), new(29, -5), new(19, 3),
            new(21, 5), new(11, 6), new(19, 14), new(0, 10),
            new(-19, 14), new(-11, 6), new(-21, 5), new(-19, 3), new(-29, -5),
            new(-20, -3), new(-21, -6), new(-10, -1), new(-18, -10), new(-15, -9),
            new(-21, -23), new(-12, -15), new(-12, -18), new(-5, -8),
            new(-6, -20), new(-3, -17)
        ];
        for (int i = 0; i < 7; i++)
        {
            float age = t - .05f * i, alpha = Fade(age, 2.72f + i % 4 * .22f);
            if (alpha <= 0) continue;
            float size = (1.17f + .44f * (i % 3)) * Ease(age * 6);
            if (size < .01f) continue;
            float baseAngle = i * MathF.Tau / 7;
            PointF Swirl(float s)
            {
                float a = baseAngle + 5.4f * Ease(s);
                float radius = (139 + i * 43 % 77) * Ease(s * 3.4f);
                return new(radius * MathF.Cos(a) + 18 * s,
                    radius * MathF.Sin(a) * .74f - 68 * Ease(s * 4) + 34 * s * s);
            }
            var tip = Swirl(age);
            float span = Math.Min(.54f, age);
            var tail = Swirl(age - span);
            var mid = Swirl(age - span * .67f);
            var bend = Swirl(age - span * .3f);
            float light = alpha * Math.Clamp(1.65f - age * .72f, 0, 1);
            if (light > 0)
            {
                pen.Color = Tint(Color.Gold, light * .17f);
                pen.Width = 9;
                g.DrawBezier(pen, tail, mid, bend, tip);
                pen.Color = Tint(Color.LightYellow, light * .88f);
                pen.Width = 2.2f;
                g.DrawBezier(pen, tail, mid, bend, tip);
                Glow(g, mid, 24, Color.Gold, light * .57f);
                Spark(g, ink, mid, 10 + MathF.Sin(i + age * 6) * 4, pen.Color);
                Dot(g, ink, new(tail.X + 8, tail.Y - 5), 3.2f, pen.Color);
            }

            var state = g.Save();
            g.TranslateTransform(tip.X, tip.Y);
            g.RotateTransform((baseAngle + 5.4f * Ease(age)) * 180 / MathF.PI + 51 * MathF.Sin(age * 3 + i));
            g.ScaleTransform(size, size * (.74f + .24f * MathF.Sin(age * 4 + i)));
            bool amber = i % 3 == 2;
            using var gold = new LinearGradientBrush(new RectangleF(-30, -32, 60, 48),
                Tint(amber ? Color.Gold : Color.FromArgb(255, 88 + i * 15, 22), alpha),
                Tint(amber ? Color.OrangeRed : Color.FromArgb(180 + i * 9, 12, 22), alpha), 82);
            g.FillPolygon(gold, leaf);
            pen.Color = Tint(Color.Maroon, alpha * .42f);
            pen.Width = .8f;
            g.DrawPolygon(pen, leaf);
            g.DrawBezier(pen, 0, 9, 0, 15, 2, 20, 6, 24);
            pen.Color = Tint(Color.PeachPuff, alpha * .53f);
            g.DrawLine(pen, 0, 9, 0, -21);
            for (int side = -1; side <= 1; side += 2)
            {
                g.DrawLine(pen, 0, 8, 14 * side, -13);
                g.DrawLine(pen, 0, 8, 19 * side, 0);
            }
            g.Restore(state);
        }
    }

    private static void Ice(Graphics g, SolidBrush ink, Pen pen, float t)
    {
        // Rotate a single faceted branch six times. A continuous outline
        // keeps the fine forks crisp against the pale mountain ridge.
        ReadOnlySpan<PointF> branch =
        [
            new(.31f, -.179f), new(.46f, -.23f), new(.38f, -.055f), new(.55f, -.055f),
            new(.78f, -.27f), new(.76f, -.14f), new(.67f, -.04f), new(.84f, -.04f),
            new(.9f, -.1f), new(1.05f, 0), new(.9f, .1f), new(.84f, .04f), new(.67f, .04f),
            new(.76f, .14f), new(.78f, .27f), new(.55f, .055f), new(.38f, .055f), new(.46f, .23f)
        ];
        Span<PointF> outline = stackalloc PointF[6 * branch.Length];
        Span<PointF> inset = stackalloc PointF[12];
        for (int i = 0; i < 9; i++)
        {
            float age = t - .046f * i, alpha = Fade(age, 2.64f + i % 4 * .21f);
            if (alpha <= 0) continue;
            float a = i * MathF.Tau / 8 + .29f;
            float spread = (i == 0 ? 0 : 130 + i * 47 % 85) * Ease(age * 4);
            float x = spread * MathF.Cos(a) + 18 * MathF.Sin(age * 2.5f + i);
            float y = spread * MathF.Sin(a) * .8f + age * age * (25 + i % 3 * 5) - 54 * Ease(age * 3);
            float r = (i == 0 ? 72 : 28 + i * 13 % 21) * Ease(age * 7);
            if (r < 1) continue;
            float turn = a + age * (i % 2 == 0 ? .68f : -.7f);
            for (int k = 0; k < 6; k++)
            {
                var (s, c) = MathF.SinCos(turn + k * MathF.PI / 3);
                PointF At(float h, float w) => new(x + r * (h * c - w * s), y + r * (h * s + w * c));
                for (int j = 0; j < branch.Length; j++)
                    outline[k * branch.Length + j] = At(branch[j].X, branch[j].Y);
                inset[k * 2] = At(.245f, -.141f);
                inset[k * 2 + 1] = At(.59f, 0);
            }
            Glow(g, new(x, y), r * 1.34f, Color.Azure, alpha * .51f);
            pen.Color = Tint(Color.FromArgb(76, 118, 208), alpha * .57f);
            pen.Width = 2.6f;
            g.DrawPolygon(pen, outline);
            using var frost = new LinearGradientBrush(new RectangleF(x - r, y - r, 2 * r, 2 * r),
                Tint(Color.White, alpha), Tint(Color.PaleTurquoise, .84f * alpha), 72);
            g.FillPolygon(frost, outline);
            ink.Color = Tint(i % 2 == 0 ? Color.CornflowerBlue : Color.MediumPurple, alpha * .47f);
            g.FillPolygon(ink, inset);
            Spark(g, ink, new(x, y), r * .24f, Tint(Color.White, alpha));
            float shine = .5f + .45f * MathF.Sin(i + 5 * age);
            Spark(g, ink, outline[9], r * .36f * shine, Tint(Color.White, alpha));
            Dot(g, ink, new(x + r * .8f, y - r), 4, Tint(Color.LightCyan, alpha));
        }
    }
}
