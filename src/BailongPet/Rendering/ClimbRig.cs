using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using V = System.Numerics.Vector2;

namespace BailongPet;

// The wall is x = 0. Layer mirrors the complete drawing for the other side.
internal static class ClimbRig
{
    private static readonly Color Ink = Color.FromArgb(44, 24, 53);
    private static readonly Color Fold = Color.FromArgb(137, 91, 166);
    private static readonly Color Light = Color.FromArgb(255, 251, 255);
    private static readonly Color Lavender = Color.FromArgb(220, 192, 239);
    private static readonly Color Shadow = Color.FromArgb(164, 128, 191);
    private static readonly RectangleF Shoe = new(114, 226, 404, 205);
    private static readonly RectangleF Fist = new(153, 789, 296, 323);
    private static readonly RectangleF Reach = new(781, 770, 356, 361);
    private static readonly RectangleF Knot = new(781, 163, 321, 330);
    private static readonly ColorMatrix FarTint = new() { Matrix00 = .83f, Matrix11 = .77f, Matrix22 = .91f };
    private const float ShoeScale = .16f;

    // Intersection of the two bone circles. Knees fold forward, elbows back.
    private static V Joint(V root, V end, float upper, float lower, int bend)
    {
        V axis = end - root;
        float length = axis.Length();
        if (length <= MathF.Abs(upper - lower) || length >= upper + lower)
            throw new InvalidOperationException($"Contact at {end} is beyond reach from {root}.");
        axis /= length;
        float along = (upper * upper - lower * lower + length * length) / (2 * length);
        float height = MathF.Sqrt(upper * upper - along * along);
        return root + axis * along + new V(-axis.Y, axis.X) * (height * bend);
    }

    private static V Rotate(V point, float degrees) =>
        V.Transform(point, System.Numerics.Matrix3x2.CreateRotation(degrees * MathF.PI / 180));

    internal static void Draw(Graphics g, Bitmap core, Bitmap details, ClimbCycle cycle)
    {
        g.CompositingMode = CompositingMode.SourceOver;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.InterpolationMode = InterpolationMode.Bilinear;
        float phase = cycle.Phase * MathF.PI;
        float weight = (cycle.MovingNear ? 1 : -1) * MathF.Cos(phase);
        float x = -478 - 5 * MathF.Cos(2 * phase - .6f) + 4 * weight + 4 * cycle.Panic;
        var near = Leg(cycle.Contact(true, true), new V(x + 292, 380), true);
        var far = Leg(cycle.Contact(false, true), new V(x + 306, 375), false);

        Arm(g, details, cycle.Contact(false, false), new V(x + 308, 285), false, cycle.Panic > .35f);
        g.DrawImage(core, new RectangleF(x, 0, 1086 * .42f, 1448 * .42f),
            new RectangleF(0, 0, core.Width, core.Height), GraphicsUnit.Pixel);
        Skirt(g, details, x, near, far);
        Arm(g, details, cycle.Contact(true, false), new V(x + 285, 288), true, cycle.Panic > .35f);
    }

    internal static V Toe(Hold hold, bool near) => new(-1 - 69 * hold.Release, 490 + hold.Y + (near ? 5 : -5));

    private readonly record struct Foot(V Knee, V Ankle, V Toe, float Angle, bool Near);

    private static Foot Leg(Hold hold, V hip, bool near)
    {
        V toe = Toe(hold, near);
        float angle = (near ? -40 : -44) + hold.Roll;
        var ankle = toe + Rotate(new V(-255, -135) * ShoeScale, angle);
        return new Foot(Joint(hip, ankle, 128, 127, -1), ankle, toe, angle, near);
    }

    private static void Skirt(Graphics g, Bitmap details, float left, Foot near, Foot far)
    {
        var (high, low) = near.Ankle.Y < far.Ankle.Y ? (near, far) : (far, near);
        float l = left + 260;
        float r = float.Lerp(Math.Max(near.Ankle.X, far.Ankle.X), Math.Max(near.Knee.X, far.Knee.X), .38f) + 25;
        float x = r - 34, y = Math.Min(near.Knee.Y, far.Knee.Y) - 23;
        float b = high.Ankle.Y - 46;
        float hem = low.Ankle.Y - 46;
        using var ink = new Pen(Ink, 2.55f) { LineJoin = LineJoin.Round, EndCap = LineCap.Round };
        using var fine = new Pen(Fold, 1.45f) { EndCap = LineCap.Round };
        using var glow = new SolidBrush(Light);

        Calf(g, details, low);
        // The lining flows over the lower leg and the lifted one emerges through
        // the slit. At the passing pose both hems meet and the feet trade places.
        using var lining = new GraphicsPath();
        lining.AddBezier(l + 58, 399, l + 92, 370, x - 10, y + 4, x + 8, y + 10);
        lining.AddBezier(x + 8, y + 10, x + 36, y + 27, r - 5, hem - 39, r - 1, hem + 7);
        lining.AddBezier(r - 1, hem + 7, r - 30, hem - 19, r - 67, hem + 2, r - 86, hem + 17);
        lining.AddBezier(r - 86, hem + 17, r - 113, hem + 42, l + 91, hem + 14, l + 58, hem + 25);
        lining.AddBezier(l + 58, hem + 25, l + 32, hem + 32, l + 34, 530, l - 5, 521);
        using var liningColor = new LinearGradientBrush(new PointF(l, 376), new PointF(r, hem + 38), Shadow, Lavender);
        liningColor.InterpolationColors = new ColorBlend
        {
            Colors = [Shadow, Color.FromArgb(158, 112, 181), Lavender, Color.FromArgb(243, 224, 251), Shadow],
            Positions = [0, .36f, .68f, .88f, 1]
        };
        g.FillPath(liningColor, lining);
        g.DrawPath(ink, lining);
        using var pleat = new GraphicsPath();
        pleat.AddBezier(x + 5, y + 30, x + 18, hem - 41, x - 14, hem - 46, r - 86, hem + 17);
        pleat.AddBezier(r - 86, hem + 17, r - 111, hem + 40, l + 92, hem + 18, l + 70, hem + 22);
        pleat.AddBezier(l + 70, hem + 22, r - 91, hem - 16, x - 2, hem - 65, x + 5, y + 30);
        using var shade = new SolidBrush(Color.FromArgb(118, 151, 96, 171));
        g.FillPath(shade, pleat);
        g.DrawBezier(fine, x + 5, y + 30, x + 18, hem - 41, x - 14, hem - 46, r - 86, hem + 17);

        Calf(g, details, high);
        // The front panel is cut along the existing sash, tassel and train.
        using var silk = new GraphicsPath();
        silk.AddBezier(l + 65, 350, l + 106, 353, x - 47, y - 6, x, y);
        silk.AddBezier(x, y, x + 43, y + 5, r - 6, b - 47, r + 3, b + 7);
        silk.AddBezier(r + 3, b + 7, r - 30, b - 20, r - 61, b + 17, r - 91, b + 11);
        silk.AddBezier(r - 91, b + 11, r - 118, b + 6, r - 99, b + 40, r - 135, b + 46);
        silk.AddBezier(r - 135, b + 46, l + 20, b + 51, l + 63, 544, l + 5, 550);
        silk.AddBezier(l + 5, 550, l - 17, 552, l - 44, 545, l - 47, 561);
        using var whole = (GraphicsPath)silk.Clone();
        whole.AddBezier(l - 47, 561, l - 26, 510, l + 30, 469, l + 26, 406);
        whole.AddBezier(l + 26, 406, l + 26, 398, l + 34, 390, l + 31, 377);
        whole.AddBezier(l + 31, 377, l + 42, 369, l + 59, 357, l + 65, 350);
        using var fabric = new LinearGradientBrush(new PointF(l - 60, 370), new PointF(r + 22, 401), Light, Lavender);
        fabric.InterpolationColors = new ColorBlend
        {
            Colors = [Lavender, Light, Color.FromArgb(235, 215, 246), Light, Light, Color.FromArgb(234, 215, 246)],
            Positions = [0, .14f, .32f, .52f, .78f, 1]
        };
        g.FillPath(fabric, whole);
        g.DrawPath(ink, silk);

        using var crease = new GraphicsPath();
        crease.AddBezier(x + 3, y + 9, x - 19, y + 12, r - 43, b + 2, r - 91, b + 11);
        crease.AddBezier(r - 91, b + 11, r - 50, b + 8, x + 4, y + 41, x + 3, y + 9);
        using var creaseColor = new LinearGradientBrush(new PointF(x, y), new PointF(r - 91, b + 12), Lavender, Light) { WrapMode = WrapMode.TileFlipXY };
        g.FillPath(creaseColor, crease);
        g.DrawBezier(fine, x + 3, y + 9, x - 19, y + 12, r - 43, b + 2, r - 91, b + 11);
        g.DrawBezier(fine, l + 26, 406, l + 65, 360, x - 64, y + 16, x - 16, y + 9);
        g.FillEllipse(glow, x + 7, y + 13, 8, 15);
        using var sweep = new GraphicsPath();
        sweep.AddBezier(x - 25, y + 25, x - 56, y + 65, l + 30, b + 20, l - 21, 535);
        sweep.AddBezier(l - 21, 535, l + 9, b + 36, x - 69, y + 63, x - 25, y + 25);
        g.FillPath(creaseColor, sweep);
        g.DrawBezier(fine, x - 25, y + 25, x - 56, y + 65, l + 30, b + 20, l - 21, 535);
        using var diamond = new Pen(Color.FromArgb(177, 132, 205), 1.7f);
        g.DrawPolygon(diamond, new PointF[] { new(r - 75, b - 35), new(r - 67, b - 26), new(r - 75, b - 17), new(r - 83, b - 26) });
        g.DrawPolygon(diamond, new PointF[] { new(r - 75, b - 31), new(r - 71, b - 26), new(r - 75, b - 21), new(r - 79, b - 26) });
        Part(g, details, Knot, new V(941, 326), new V(r - 85, b - 4), .089f, 12);
        Part(g, details, Knot, new V(941, 326), new V(l - 6, 527), .106f, 4);
    }

    private static void Calf(Graphics g, Bitmap details, Foot leg)
    {
        var state = g.Save();
        var d = leg.Ankle - leg.Knee;
        g.TranslateTransform(leg.Ankle.X, leg.Ankle.Y);
        g.RotateTransform(MathF.Atan2(-d.X, d.Y) * 180 / MathF.PI);
        using var shape = new GraphicsPath();
        shape.AddBezier(-11, 6, -10, -22, -21, -38, -18, -90);
        shape.AddLine(-18, -90, 16, -90);
        shape.AddBezier(16, -90, 17, -60, 9, -15, 11, 6);
        using var fill = new LinearGradientBrush(new PointF(0, -90), new PointF(0, 7),
            leg.Near ? Color.FromArgb(208, 132, 153) : Color.FromArgb(146, 90, 130),
            leg.Near ? Color.FromArgb(255, 232, 217) : Color.FromArgb(230, 176, 178));
        using var line = new Pen(Ink, 2.35f);
        g.FillPath(fill, shape);
        g.DrawPath(line, shape);
        using var shine = new SolidBrush(Color.FromArgb(leg.Near ? 190 : 78, 255, 248, 236));
        g.FillEllipse(shine, 4, -31, 3.7f, 15);
        g.Restore(state);
        Part(g, details, Shoe, new V(506, 400), leg.Toe, ShoeScale, leg.Angle, !leg.Near);
    }

    private static void Arm(Graphics g, Bitmap details, Hold hold, V shoulder, bool near, bool slipping)
    {
        V palm = new(-1 - 44 * hold.Release, 204 + hold.Y + (near ? 3 : -4));
        V wrist = palm + Rotate(new V(-27, 20), hold.Roll);
        V elbow = Joint(shoulder, wrist, 105, 108, 1);
        Limb(g, shoulder, elbow, near, true);
        Limb(g, elbow, wrist, near, false);

        V cuff = V.Lerp(shoulder, elbow, .42f);
        using var sleeve = new GraphicsPath();
        float x = elbow.X, y = elbow.Y;
        float tail = x - 50 + 14 * hold.Release;
        sleeve.AddBezier(cuff.X - 8, cuff.Y + 16, cuff.X - 14, cuff.Y - 14, cuff.X + 11, cuff.Y - 25, cuff.X + 22, cuff.Y - 16);
        sleeve.AddBezier(cuff.X + 22, cuff.Y - 16, x - 2, y - 18, x + 27, y - 11, x + 13, y + 14);
        sleeve.AddBezier(x + 13, y + 14, x - 1, y + 36, tail + 30, y + 36, tail, y + 70);
        sleeve.AddBezier(tail, y + 70, tail - 8, y + 78, tail - 11, y + 52, tail - 20, y + 53);
        sleeve.AddBezier(tail - 20, y + 53, tail - 31, y + 54, cuff.X - 6, cuff.Y + 36, cuff.X - 8, cuff.Y + 16);
        using var fill = new LinearGradientBrush(new PointF(x - 70, y + 14), new PointF(x + 18, y),
            near ? Lavender : Shadow, near ? Light : Lavender) { WrapMode = WrapMode.TileFlipXY };
        using var outline = new Pen(Ink, 2.5f) { LineJoin = LineJoin.Round };
        using var detail = new Pen(Fold, 1.5f);
        g.FillPath(fill, sleeve);
        using var fold = new GraphicsPath();
        fold.AddBezier(x + 3, y - 4, x + 1, y + 14, tail + 18, y + 23, tail + 3, y + 48);
        fold.AddBezier(tail + 3, y + 48, tail + 5, y + 28, x - 10, y + 17, x + 3, y - 4);
        using var pleat = new SolidBrush(near ? Lavender : Shadow);
        g.FillPath(pleat, fold);
        g.DrawPath(outline, sleeve);
        g.DrawBezier(detail, x + 3, y - 4, x + 1, y + 14, tail + 18, y + 23, tail + 3, y + 48);
        g.DrawBezier(detail, tail - 15, y + 47, tail - 7, y + 49, tail - 7, y + 55, tail, y + 62);
        g.DrawBezier(detail, cuff.X - 1, cuff.Y + 21, cuff.X - 2, cuff.Y + 1, cuff.X + 9, cuff.Y - 9, cuff.X + 21, cuff.Y - 9);
        if (slipping || hold.Release > .42f)
            Part(g, details, Reach, new V(1132, 921), palm, .132f, hold.Roll, !near);
        else
            Part(g, details, Fist, new V(444, 884), palm, .14f, hold.Roll, !near);
    }

    private static void Limb(Graphics g, V from, V to, bool near, bool skin)
    {
        var state = g.Save();
        var d = to - from;
        float length = d.Length();
        g.TranslateTransform(from.X, from.Y);
        g.RotateTransform(MathF.Atan2(d.Y, d.X) * 180 / MathF.PI);
        float radius = skin ? 16 : 15;
        float tip = skin ? 14 : 9;
        using var path = new GraphicsPath();
        path.AddBezier(0, -radius, length * .32f, -radius, length * .72f, -radius + 2, length, -tip);
        path.AddBezier(length, -tip, length + 11, -tip, length + 11, tip, length, tip);
        path.AddBezier(length, tip, length * .7f, tip + 2, length * .6f, radius + 5, 0, radius);
        path.AddBezier(0, radius, -21, radius, -21, -radius, 0, -radius);
        using var line = new Pen(Ink, 2.55f);
        var light = skin ? near ? Color.FromArgb(255, 234, 223) : Color.FromArgb(244, 194, 184)
                         : near ? Light : Lavender;
        var dark = skin ? near ? Color.FromArgb(245, 179, 171) : Color.FromArgb(214, 143, 151)
                        : near ? Lavender : Shadow;
        using var paint = new LinearGradientBrush(new PointF(0, -radius - 1), new PointF(0, radius + 3), light, dark);
        paint.SetSigmaBellShape(.96f);
        g.FillPath(paint, path);
        g.DrawPath(line, path);
        g.Restore(state);
    }

    private static void Part(Graphics g, Bitmap art, RectangleF source, V pivot, V point, float scale, float angle, bool shade = false)
    {
        var state = g.Save();
        g.TranslateTransform(point.X, point.Y);
        g.RotateTransform(angle);
        var target = new RectangleF((source.Left - pivot.X) * scale, (source.Top - pivot.Y) * scale,
            source.Width * scale, source.Height * scale);
        float ratio = art.Width / 1254f;
        source = new RectangleF(source.X * ratio, source.Y * ratio, source.Width * ratio, source.Height * ratio);
        if (shade)
        {
            using var tint = new ImageAttributes();
            tint.SetColorMatrix(FarTint);
            g.DrawImage(art, new PointF[] { target.Location, new(target.Right, target.Top), new(target.Left, target.Bottom) },
                source, GraphicsUnit.Pixel, tint);
        }
        else g.DrawImage(art, target, source, GraphicsUnit.Pixel);
        g.Restore(state);
    }
}
