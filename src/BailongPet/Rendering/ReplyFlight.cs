using System.Drawing.Drawing2D;
using System.Numerics;

namespace BailongPet;

// The host supplies the normalized launch point and time since the reply.
// Sampling out of order does not advance an animation or mutate shared state.
internal static class ReplyFlight
{
    internal const double Life = 3.6;
    private const int Steps = 112;
    private static readonly PointF[] Route = MakeRoute();
    private static readonly Color Ink = Color.FromArgb(55, 48, 94);
    private static readonly Color Paper = Color.FromArgb(255, 250, 225);
    private static readonly Color Fold = Color.FromArgb(211, 219, 249);
    private static readonly Color Rose = Color.FromArgb(218, 66, 85);
    private static readonly Color Sea = Color.FromArgb(48, 111, 176);
    private static readonly Color Gold = Color.FromArgb(255, 196, 64);

    internal static void Draw(Graphics g, Rectangle picture, PointF origin, double seconds)
    {
        if (seconds is not (> 0 and < Life) || picture.Width <= 0 || picture.Height <= 0) return;
        if (!(origin.X is >= 0 and <= 1 && origin.Y is >= 0 and <= 1))
            throw new ArgumentOutOfRangeException(nameof(origin));
        float t = (float)seconds;
        float opacity = Smooth(0, .125f, t) * (1 - Smooth(3.11f, 3.59f, t));
        if (opacity < .005f) return;
        var saved = g.Save();
        try
        {
            g.SetClip(picture, CombineMode.Intersect);
            g.TranslateTransform(picture.Left, picture.Top);
            // Preserve the folds on both a small, wide note and a tall card.
            float scale = Math.Min((picture.Width + (float)picture.Height) / 2560,
                Math.Min(picture.Width / 900f, picture.Height / 660f));
            g.ScaleTransform(scale, scale);
            g.CompositingMode = CompositingMode.SourceOver;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            float width = picture.Width / scale, height = picture.Height / scale;
            float x = origin.X * width, y = origin.Y * height, room = Smooth(0, .47f, t);
            g.TranslateTransform(x + (Math.Clamp(x, 271, width - 271) - x) * room,
                y + (Math.Clamp(y, 366, height - 140) - y) * room);
            if (origin.X > .5f) g.ScaleTransform(-1, 1);

            using var ink = new SolidBrush(Ink);
            using var pen = new Pen(Ink, 4) { LineJoin = LineJoin.Round,
                StartCap = LineCap.Round, EndCap = LineCap.Round };
            float u = Math.Clamp((t - .26f) / 2.49f, 0, 1);
            float q = u * .62f + .38f * Smooth(0, 1, u);
            Trail(g, pen, ink, q, t, opacity);
            Glider(g, pen, ink, q, t);
            Letter(g, pen, ink, t, opacity);
            Stamp(g, pen, ink, t, opacity);
        }
        finally { g.Restore(saved); }
    }

    private static float Smooth(float start, float end, float v)
    {
        float p = Math.Clamp((v - start) / (end - start), 0, 1);
        return p * p * (3 - 2 * p);
    }

    private static Color Tint(Color c, float a) => Color.FromArgb((int)(Math.Clamp(a, 0, 1) * 255), c);

    // One half of a hand-drawn heart, then a reflected return journey. Cache
    // positions by distance, so the aircraft never stalls on the shoulders.
    private static PointF[] MakeRoute()
    {
        static Vector2 Cubic(Vector2 a, Vector2 b, Vector2 c, Vector2 d, float f)
        {
            float v = 1 - f;
            return v * v * v * a + 3 * v * v * f * b + 3 * v * f * f * c + f * f * f * d;
        }
        static Vector2 Half(float f)
        {
            if (f < .55f) return Cubic(new(0, 0), new(123, -45), new(209, -138), new(169, -218), f / .55f);
            if (f < .92f) return Cubic(new(169, -218), new(138, -280), new(70, -282), new(22, -241),
                (f - .55f) / .37f);
            return Cubic(new(22, -241), new(15, -235), new(7, -231), new(0, -231), (f - .92f) / .08f);
        }
        const int n = 192;
        Span<float> d = stackalloc float[n + 1];
        d[0] = 0;
        for (int i = 1; i <= n; i++) d[i] = d[i - 1] + Vector2.Distance(Half((i - 1f) / n), Half(i / (float)n));
        var route = new PointF[Steps + 1];
        for (int i = 0, j = 1; i <= Steps / 2; i++)
        {
            float distance = d[n] * i / (Steps / 2);
            while (j < n && d[j] < distance) j++;
            float fraction = (distance - d[j - 1]) / (d[j] - d[j - 1]);
            var p = Half((j - 1 + fraction) / n);
            route[i] = new(p.X, p.Y);
            route[Steps - i] = new(-p.X, p.Y);
        }
        return route;
    }

    private static PointF Position(float q)
    {
        float f = Math.Clamp(q, 0, 1) * Steps;
        int i = Math.Min((int)f, Steps - 1);
        return Mix(Route[i], Route[i + 1], f - i);
    }

    private static PointF Mix(PointF a, PointF b, float f) =>
        new(a.X + (b.X - a.X) * f, a.Y + (b.Y - a.Y) * f);

    private static void Fill(Graphics g, SolidBrush ink, Color color, ReadOnlySpan<PointF> shape)
    {
        ink.Color = color;
        g.FillPolygon(ink, shape);
    }

    private static void Spark(Graphics g, SolidBrush ink, PointF p, float r, Color color)
    {
        float x = p.X, y = p.Y, d = r * .22f;
        Fill(g, ink, color, [new(x - r, y), new(x - d, y - d), new(x, y - r * 1.19f),
            new(x + d, y - d), new(x + r, y), new(x + d, y + d), new(x, y + r * 1.19f),
            new(x - d, y + d)]);
    }

    private static void Trail(Graphics g, Pen pen, SolidBrush ink, float q, float t, float alpha)
    {
        if (q < .014f) return;
        int count = (int)MathF.Ceiling(q * Steps);
        Span<PointF> path = stackalloc PointF[count + 1];
        Route.AsSpan(0, count).CopyTo(path);
        path[count] = Position(q);
        pen.Width = 8;
        pen.Color = Tint(Ink, alpha * .52f);
        pen.DashCap = DashCap.Round;
        pen.DashPattern = [1.65f, 1.6f];
        g.DrawLines(pen, path);
        pen.Width = 4;
        pen.Color = Tint(Color.FromArgb(255, 209, 105), alpha);
        pen.DashPattern = [3.3f, 3.2f];
        g.DrawLines(pen, path);
        pen.DashStyle = DashStyle.Solid;
        for (int i = 1; i <= 7; i++)
        {
            float age = q - i / 8f;
            if (age <= 0) break;
            float r = (10 + 3 * MathF.Sin(5 * t + 2.3f * i)) * Smooth(0, .026f, age);
            if (r < 1) continue;
            PointF p = Route[i * Steps / 8];
            Spark(g, ink, p, r * 1.49f, Tint(Ink, alpha * .62f));
            Spark(g, ink, p, r, Tint(Paper, alpha));
        }
    }

    private static void Glider(Graphics g, Pen pen, SolidBrush ink, float q, float t)
    {
        float alpha = Smooth(.26f, .47f, t) * (1 - Smooth(2.56f, 2.76f, t));
        if (alpha < .015f) return;
        PointF p = Position(q), before = Position(q - .045f), after = Position(q + .045f);
        float heading = MathF.Atan2(after.Y - before.Y, after.X - before.X);
        float lift = Smooth(.27f, .68f, t) * (1 - Smooth(2.29f, 2.73f, t));
        float scale = (.91f + .14f * MathF.Cos(MathF.Tau * (q - .1f))) * (.23f + .77f * lift);
        var saved = g.Save();
        g.TranslateTransform(p.X, p.Y - 25 * (1 - lift));
        g.RotateTransform(heading * 180 / MathF.PI);
        g.ScaleTransform(scale, scale);

        // Project two folded paper wings and the lower keel as the plane banks.
        float bank = .36f + .53f * MathF.Sin(4 * MathF.PI * q - 1.9f);
        var (s, c) = MathF.SinCos(bank);
        float unfold = .16f + .84f * Smooth(.28f, .61f, t) * (1 - Smooth(2.42f, 2.74f, t));
        PointF Sheet(float x, float y, float z) =>
            new(x + (y * s + z * c) * .25f, y * c * unfold + z * s);
        PointF tip = new(99, 0), far = Sheet(-79, -61, -9), top = Sheet(-51, -6, 0),
            keel = Sheet(-69, 0, 37), fold = Sheet(-48, 6, 0), near = Sheet(-75, 65, -11);
        pen.Width = 5;
        pen.Color = Tint(Ink, alpha);
        ReadOnlySpan<PointF> outline = [tip, far, top, keel, fold, near];
        g.DrawPolygon(pen, outline);
        using var upper = new LinearGradientBrush(new RectangleF(-100, -80, 205, 160),
            Tint(Color.FromArgb(171, 190, 235), alpha), Tint(Color.White, alpha), 60);
        g.FillPolygon(upper, [tip, far, top]);
        Fill(g, ink, Tint(Color.FromArgb(114, 130, 192), alpha), [tip, top, keel]);
        Fill(g, ink, Tint(Sea, alpha), [tip, keel, fold]);
        using var lower = new LinearGradientBrush(new RectangleF(-100, -80, 205, 160),
            Tint(Color.White, alpha), Tint(Color.FromArgb(255, 223, 169), alpha), 71);
        g.FillPolygon(lower, [tip, fold, near]);
        Fill(g, ink, Tint(Color.White, alpha * (.64f + .33f * c)),
            [tip, Mix(fold, near, .13f), fold]);
        pen.Color = Tint(Ink, alpha * .73f);
        pen.Width = 2.2f;
        g.DrawLine(pen, top, tip);
        g.DrawLine(pen, fold, tip);
        g.DrawLine(pen, tip, near);
        pen.Color = Tint(Color.White, alpha);
        pen.Width = 2.6f;
        g.DrawLine(pen, far, tip);
        // Airmail bands stay attached to the paper, including during a turn.
        void Stripe(PointF a, PointF b, Color color, float u)
        {
            Fill(g, ink, Tint(color, alpha), [Mix(a, tip, u), Mix(a, tip, u + .057f),
                Mix(b, tip, u + .057f), Mix(b, tip, u)]);
        }
        Stripe(far, top, Sea, .05f);
        Stripe(far, top, Rose, .14f);
        Stripe(near, fold, Rose, .05f);
        Stripe(near, fold, Sea, .14f);
        PointF mark = Mix(Mix(near, fold, .5f), tip, .315f);
        float r = Math.Clamp((near.Y - fold.Y) * .21f, 0, 12);
        if (r > 1)
        {
            Spark(g, ink, mark, r, Tint(Color.DarkGoldenrod, alpha));
            Spark(g, ink, mark, r * .68f, Tint(Gold, alpha));
        }
        ink.Color = Tint(Gold, alpha * .22f);
        g.FillEllipse(ink, tip.X - 13, tip.Y - 13, 26, 26);
        Spark(g, ink, tip, 9 + 4 * MathF.Sin(t * 9), Tint(Color.White, alpha));
        g.Restore(saved);
    }

    private static void Letter(Graphics g, Pen pen, SolidBrush ink, float t, float alpha)
    {
        float flap = Smooth(.13f, .39f, t) * (1 - Smooth(2.61f, 2.9f, t));
        float scale = (.55f + .45f * Smooth(0, .16f, t)) * (1 - .41f * flap);
        var saved = g.Save();
        g.ScaleTransform(scale, scale);
        g.RotateTransform(-7);
        PointF a = new(-65, -40), b = new(65, -40), c = new(65, 40), d = new(-65, 40);
        PointF end = new(0, 7 - 97 * flap);
        pen.Width = 5;
        pen.Color = Tint(Ink, alpha);
        if (end.Y < -40)
        {
            Fill(g, ink, Tint(Fold, alpha), [a, end, b]);
            g.DrawLines(pen, [a, end, b]);
        }
        Fill(g, ink, Tint(Sea, alpha), [a, b, c, d]);
        Fill(g, ink, Tint(Fold, alpha), [a, new(0, 11), b, c, d]);
        PointF left = new(-16, -2), right = new(16, -2);
        Fill(g, ink, Tint(Paper, alpha), [d, left, new(0, 11), right, c]);
        pen.Color = Tint(Ink, alpha * .66f);
        pen.Width = 2.8f;
        g.DrawLine(pen, d, left);
        g.DrawLine(pen, c, right);
        if (end.Y > -40)
        {
            Fill(g, ink, Tint(Paper, alpha), [a, end, b]);
            g.DrawLines(pen, [a, end, b]);
        }
        pen.Color = Tint(Ink, alpha);
        pen.Width = 5 + 1.5f * flap;
        g.DrawPolygon(pen, [a, b, c, d]);
        for (int side = -1; side <= 1; side += 2)
        {
            for (int j = -1; j <= 1; j++)
            {
                float x = side * 56, y = 20 * j;
                pen.Width = 7;
                pen.Color = Tint(j == 0 ? Sea : Rose, alpha);
                g.DrawLine(pen, x - 2, y + 3, x + 2, y - 3);
            }
        }
        float seal = 1 - Smooth(.06f, .45f, flap);
        if (seal > 0)
        {
            ink.Color = Tint(Color.FromArgb(135, 43, 76), alpha * seal);
            g.FillEllipse(ink, -16, -8, 32, 32);
            ink.Color = Tint(Rose, alpha * seal);
            g.FillEllipse(ink, -16, -10, 32, 30);
            pen.Color = Tint(Gold, .88f * alpha * seal);
            pen.Width = 1.7f;
            g.DrawEllipse(pen, -13, -8, 26, 26);
            Spark(g, ink, new(0, 5), 10, Tint(Paper, alpha * seal));
        }
        g.Restore(saved);
    }

    private static void Stamp(Graphics g, Pen pen, SolidBrush ink, float t, float alpha)
    {
        float p = Smooth(2.73f, 3.01f, t);
        if (p < .02f) return;
        float r = 120 - 24 * p;
        RectangleF box = new(-r, -r, 2 * r, 2 * r);
        for (int i = 0; i < 2; i++)
        {
            pen.Width = i == 0 ? 8 : 4;
            pen.Color = Tint(i == 0 ? Ink : Gold, alpha * p * (i == 0 ? .53f : 1));
            g.DrawArc(pen, box, 3, 160);
            g.DrawArc(pen, box, 183, 160);
        }
        for (int i = -1; i <= 1; i += 2)
        {
            Spark(g, ink, new(i * r, -i * 12), 14, Tint(Paper, alpha * p));
            Spark(g, ink, new(i * (148 - 14 * p), -i * 52), 8, Tint(Gold, alpha * p));
        }
    }
}
