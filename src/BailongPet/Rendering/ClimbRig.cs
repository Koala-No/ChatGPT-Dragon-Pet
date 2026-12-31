using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using V = System.Numerics.Vector2;

namespace BailongPet;

// The wall is x = 0. Layer mirrors the complete drawing for the other side.
internal sealed class ClimbRig : IDisposable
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
    private const float ShoeScale = .14f, ArmLength = 71;

    // One rig belongs to one layer. Rigid pieces rotate about their joints;
    // only the folds need new control points for each pose.
    private readonly Pen ink = new(Ink, 2.55f) { LineJoin = LineJoin.Round, EndCap = LineCap.Round };
    private readonly Pen fine = new(Fold, 1.45f) { EndCap = LineCap.Round };
    private readonly Pen diamond = new(Color.FromArgb(177, 132, 205), 1.7f);
    private readonly Pen legLine = new(Ink, 2.35f), armLine = new(Ink, 2.55f);
    private readonly Pen outline = new(Ink, 2.5f) { LineJoin = LineJoin.Round };
    private readonly Pen detail = new(Fold, 1.5f);
    private readonly SolidBrush glow = new(Light), pleatShade = new(Color.FromArgb(118, 151, 96, 171));
    private readonly SolidBrush nearFold = new(Lavender), farFold = new(Shadow);
    private readonly SolidBrush nearShine = new(Color.FromArgb(190, 255, 248, 236)), farShine = new(Color.FromArgb(78, 255, 248, 236));
    private readonly LinearGradientBrush nearLeg = new(new PointF(0, -86), new PointF(0, 7),
        Color.FromArgb(208, 132, 153), Color.FromArgb(255, 232, 217));
    private readonly LinearGradientBrush farLeg = new(new PointF(0, -86), new PointF(0, 7),
        Color.FromArgb(146, 90, 130), Color.FromArgb(230, 176, 178));
    private readonly Segment upperArm = new(16, 14, Color.FromArgb(255, 234, 223), Color.FromArgb(245, 179, 171),
        Color.FromArgb(244, 194, 184), Color.FromArgb(214, 143, 151));
    private readonly Segment forearm = new(15, 9, Light, Lavender, Lavender, Shadow);
    private readonly GraphicsPath calf = new(), sleeve = new(), fold = new();
    private readonly GraphicsPath lining = new(), pleat = new(), silk = new(), whole = new(), crease = new(), sweep = new();
    private readonly ImageAttributes tint = new();
    private readonly PointF[] corners = new PointF[3];
    private readonly ColorBlend liningBlend = new()
    {
        Colors = [Shadow, Color.FromArgb(158, 112, 181), Lavender, Color.FromArgb(243, 224, 251), Shadow],
        Positions = [0, .36f, .68f, .88f, 1]
    };
    private readonly ColorBlend fabricBlend = new()
    {
        Colors = [Lavender, Light, Color.FromArgb(235, 215, 246), Light, Light, Color.FromArgb(234, 215, 246)],
        Positions = [0, .14f, .32f, .52f, .78f, 1]
    };

    internal ClimbRig()
    {
        tint.SetColorMatrix(new ColorMatrix { Matrix00 = .83f, Matrix11 = .77f, Matrix22 = .91f });
        calf.AddBezier(-11, 6, -10, -22, -20, -38, -16, -75);
        calf.AddBezier(-16, -75, -15, -88, 15, -88, 16, -75);
        calf.AddBezier(16, -75, 17, -52, 9, -15, 11, 6);
    }

    public void Dispose()
    {
        ink.Dispose(); fine.Dispose(); diamond.Dispose();
        legLine.Dispose(); armLine.Dispose(); outline.Dispose(); detail.Dispose();
        glow.Dispose(); pleatShade.Dispose(); nearFold.Dispose(); farFold.Dispose();
        nearShine.Dispose(); farShine.Dispose(); nearLeg.Dispose(); farLeg.Dispose();
        upperArm.Dispose(); forearm.Dispose(); tint.Dispose();
        calf.Dispose(); sleeve.Dispose(); fold.Dispose();
        lining.Dispose(); pleat.Dispose(); silk.Dispose(); whole.Dispose(); crease.Dispose(); sweep.Dispose();
    }

    internal static float BodyLeft(ClimbCycle cycle)
    {
        float phase = cycle.Phase * MathF.PI;
        float transfer = (cycle.MovingNear ? 1 : -1) * MathF.Cos(phase);
        return -412 - 3 * MathF.Cos(2 * phase - .6f) + 2 * transfer + 3 * cycle.Panic;
    }

    // Intersection of the two bone circles. Knees fold forward, elbows back.
    internal static V Joint(V root, V end, float upper, float lower, int bend)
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

    internal void Draw(Graphics g, Bitmap core, Bitmap details, ClimbCycle cycle)
    {
        g.CompositingMode = CompositingMode.SourceOver;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.InterpolationMode = InterpolationMode.Bilinear;
        float x = BodyLeft(cycle);
        var near = Leg(cycle.Contact(true, true), new V(x + 292, 380), true);
        var far = Leg(cycle.Contact(false, true), new V(x + 306, 375), false);

        Arm(g, details, cycle.Contact(false, false), new V(x + 308, 285), false, cycle.Panic > .35f);
        g.DrawImage(core, new RectangleF(x, 0, 1086 * .42f, 1448 * .42f),
            new RectangleF(0, 0, core.Width, core.Height), GraphicsUnit.Pixel);
        Skirt(g, details, x, near, far);
        Arm(g, details, cycle.Contact(true, false), new V(x + 285, 288), true, cycle.Panic > .35f);
    }

    internal static V Toe(Hold hold, bool near) => new(-1 - 64 * hold.Release, 451 + hold.Y + (near ? 3 : -3));

    private readonly record struct Foot(V Knee, V Ankle, V Toe, float Angle, bool Near);

    private static Foot Leg(Hold hold, V hip, bool near)
    {
        V toe = Toe(hold, near);
        float angle = (near ? -40 : -44) + hold.Roll;
        var ankle = toe + Rotate(new V(-255, -135) * ShoeScale, angle);
        return new Foot(Joint(hip, ankle, 84, 85, -1), ankle, toe, angle, near);
    }

    private void Skirt(Graphics g, Bitmap details, float left, Foot near, Foot far)
    {
        float l = left + 260;
        float r = float.Lerp(Math.Max(near.Ankle.X, far.Ankle.X), Math.Max(near.Knee.X, far.Knee.X), .38f) + 25;
        float b = Math.Min(near.Ankle.Y - 35, far.Ankle.Y - 18);
        float hem = far.Ankle.Y - 34;
        float x = r - 34, y = Math.Min(Math.Min(near.Knee.Y, far.Knee.Y) - 20, Math.Min(b,hem) - 44);

        // Keep the near leg in front throughout the step. Each hem follows its
        // own ankle so the two layers slide past one another at the crossing.
        Calf(g, details, far);
        lining.Reset();
        lining.AddBezier(l + 58, 399, l + 92, 370, x - 10, y + 4, x + 8, y + 10);
        lining.AddBezier(x + 8, y + 10, x + 36, y + 27, r - 5, hem - 39, r - 1, hem + 7);
        lining.AddBezier(r - 1, hem + 7, r - 30, hem - 19, l + 80, hem + 2, l + 59, hem + 17);
        lining.AddBezier(l + 59, hem + 17, l + 27, hem + 36, l + 30, 510, l - 5, 521);
        using var liningColor = new LinearGradientBrush(new PointF(l, 376), new PointF(r, hem + 38), Shadow, Lavender);
        liningColor.InterpolationColors = liningBlend;
        g.FillPath(liningColor, lining);
        g.DrawPath(ink, lining);
        pleat.Reset();
        pleat.AddBezier(x + 5, y + 17, x + 18, hem - 34, x - 9, hem - 20, l + 59, hem + 17);
        pleat.AddBezier(l + 59, hem + 17, l + 62, hem - 9, x - 2, hem - 36, x + 5, y + 17);
        g.FillPath(pleatShade, pleat);
        g.DrawBezier(fine, x + 5, y + 17, x + 18, hem - 34, x - 9, hem - 20, l + 59, hem + 17);

        Calf(g, details, near);
        // The front panel is cut along the existing sash, tassel and train.
        silk.Reset();
        silk.AddBezier(l + 65, 350, l + 75, 349, x - 20, y - 2, x, y);
        silk.AddBezier(x, y, x + 30, y + 3, r - 8, b - 24, r + 3, b + 7);
        silk.AddBezier(r + 3, b + 7, r - 30, b - 20, r - 53, b + 14, l + 58, b + 11);
        silk.AddBezier(l + 58, b + 11, l + 38, b + 8, l + 47, b + 32, l + 32, b + 49);
        silk.AddBezier(l + 32, b + 49, l + 30, b + 68, l + 63, 544, l + 5, 550);
        silk.AddBezier(l + 5, 550, l - 17, 552, l - 44, 545, l - 47, 561);
        whole.Reset();
        whole.AddPath(silk, false);
        whole.AddBezier(l - 47, 561, l - 26, 510, l + 30, 469, l + 26, 406);
        whole.AddBezier(l + 26, 406, l + 26, 398, l + 34, 390, l + 31, 377);
        whole.AddBezier(l + 31, 377, l + 42, 369, l + 59, 357, l + 65, 350);
        using var fabric = new LinearGradientBrush(new PointF(l - 60, 370), new PointF(r + 22, 401), Light, Lavender);
        fabric.InterpolationColors = fabricBlend;
        g.FillPath(fabric, whole);
        g.DrawPath(ink, silk);

        crease.Reset();
        crease.AddBezier(x + 3, y + 9, x - 19, y + 12, r - 43, b + 2, r - 91, b + 11);
        crease.AddBezier(r - 91, b + 11, r - 50, b + 8, x + 4, y + 41, x + 3, y + 9);
        using var creaseColor = new LinearGradientBrush(new PointF(x, y), new PointF(r - 91, b + 12), Lavender, Light) { WrapMode = WrapMode.TileFlipXY };
        g.FillPath(creaseColor, crease);
        g.DrawBezier(fine, x + 3, y + 9, x - 19, y + 12, r - 43, b + 2, r - 91, b + 11);
        g.DrawBezier(fine, l + 26, 406, l + 65, 360, x - 64, y + 16, x - 16, y + 9);
        g.FillEllipse(glow, x + 7, y + 13, 8, 15);
        sweep.Reset();
        sweep.AddBezier(x - 25, y + 25, x - 56, y + 65, l + 30, b + 20, l - 21, 535);
        sweep.AddBezier(l - 21, 535, l + 9, b + 36, x - 69, y + 63, x - 25, y + 25);
        g.FillPath(creaseColor, sweep);
        g.DrawBezier(fine, x - 25, y + 25, x - 56, y + 65, l + 30, b + 20, l - 21, 535);
        g.DrawPolygon(diamond, stackalloc PointF[] { new(r - 75, b - 35), new(r - 67, b - 26), new(r - 75, b - 17), new(r - 83, b - 26) });
        g.DrawPolygon(diamond, stackalloc PointF[] { new(r - 75, b - 31), new(r - 71, b - 26), new(r - 75, b - 21), new(r - 79, b - 26) });
        Part(g, details, Knot, new V(941, 326), new V(r - 85, b - 4), .089f, 12);
        Part(g, details, Knot, new V(941, 326), new V(l - 6, 527), .106f, 4);
    }

    private void Calf(Graphics g, Bitmap details, Foot leg)
    {
        var state = g.Save();
        var d = leg.Ankle - leg.Knee;
        g.TranslateTransform(leg.Ankle.X, leg.Ankle.Y);
        g.RotateTransform(MathF.Atan2(-d.X, d.Y) * 180 / MathF.PI);
        g.FillPath(leg.Near ? nearLeg : farLeg, calf);
        g.DrawPath(legLine, calf);
        g.FillEllipse(leg.Near ? nearShine : farShine, 4, -31, 3.7f, 15);
        g.Restore(state);
        Part(g, details, Shoe, new V(506, 400), leg.Toe, ShoeScale, leg.Angle, !leg.Near);
    }

    private void Arm(Graphics g, Bitmap details, Hold hold, V shoulder, bool near, bool slipping)
    {
        V palm = new(-1 - 34 * hold.Release, 232 + hold.Y + (near ? 3 : -4));
        V wrist = palm + Rotate(new V(-25, 19), hold.Roll);
        V elbow = Joint(shoulder, wrist, ArmLength, ArmLength, 1);
        Limb(g, shoulder, elbow, near, upperArm);
        Limb(g, elbow, wrist, near, forearm);

        V cuff = V.Lerp(shoulder, elbow, .42f);
        sleeve.Reset();
        float x = elbow.X, y = elbow.Y;
        float tail = x - 38 + 10 * hold.Release;
        sleeve.AddBezier(cuff.X - 8, cuff.Y + 16, cuff.X - 14, cuff.Y - 14, cuff.X + 11, cuff.Y - 25, cuff.X + 22, cuff.Y - 16);
        sleeve.AddBezier(cuff.X + 22, cuff.Y - 16, x - 2, y - 18, x + 27, y - 11, x + 13, y + 14);
        sleeve.AddBezier(x + 13, y + 14, x - 1, y + 36, tail + 30, y + 36, tail, y + 70);
        sleeve.AddBezier(tail, y + 70, tail - 8, y + 78, tail - 11, y + 52, tail - 20, y + 53);
        sleeve.AddBezier(tail - 20, y + 53, tail - 31, y + 54, cuff.X - 6, cuff.Y + 36, cuff.X - 8, cuff.Y + 16);
        using var fill = new LinearGradientBrush(new PointF(x - 70, y + 14), new PointF(x + 18, y),
            near ? Lavender : Shadow, near ? Light : Lavender) { WrapMode = WrapMode.TileFlipXY };
        g.FillPath(fill, sleeve);
        fold.Reset();
        fold.AddBezier(x + 3, y - 4, x + 1, y + 14, tail + 18, y + 23, tail + 3, y + 48);
        fold.AddBezier(tail + 3, y + 48, tail + 5, y + 28, x - 10, y + 17, x + 3, y - 4);
        g.FillPath(near ? nearFold : farFold, fold);
        g.DrawPath(outline, sleeve);
        g.DrawBezier(detail, x + 3, y - 4, x + 1, y + 14, tail + 18, y + 23, tail + 3, y + 48);
        g.DrawBezier(detail, tail - 15, y + 47, tail - 7, y + 49, tail - 7, y + 55, tail, y + 62);
        g.DrawBezier(detail, cuff.X - 1, cuff.Y + 21, cuff.X - 2, cuff.Y + 1, cuff.X + 9, cuff.Y - 9, cuff.X + 21, cuff.Y - 9);
        if (slipping || hold.Release > .42f)
            Part(g, details, Reach, new V(1132, 921), palm, .132f, hold.Roll, !near);
        else
            Part(g, details, Fist, new V(444, 884), palm, .14f, hold.Roll, !near);
    }

    private sealed class Segment : IDisposable
    {
        internal readonly GraphicsPath Shape = new();
        internal readonly LinearGradientBrush Near, Far;

        internal Segment(float radius, float tip, Color nearLight, Color nearDark, Color farLight, Color farDark)
        {
            const float length = ArmLength;
            Shape.AddBezier(0, -radius, length * .32f, -radius, length * .72f, -radius + 2, length, -tip);
            Shape.AddBezier(length, -tip, length + 11, -tip, length + 11, tip, length, tip);
            Shape.AddBezier(length, tip, length * .7f, tip + 2, length * .6f, radius + 5, 0, radius);
            Shape.AddBezier(0, radius, -21, radius, -21, -radius, 0, -radius);
            var start = new PointF(0, -radius - 1);
            var end = new PointF(0, radius + 3);
            Near = new LinearGradientBrush(start, end, nearLight, nearDark);
            Far = new LinearGradientBrush(start, end, farLight, farDark);
            Near.SetSigmaBellShape(.96f);
            Far.SetSigmaBellShape(.96f);
        }

        public void Dispose()
        {
            Shape.Dispose();
            Near.Dispose();
            Far.Dispose();
        }
    }

    private void Limb(Graphics g, V from, V to, bool near, Segment segment)
    {
        var state = g.Save();
        var d = to - from;
        g.TranslateTransform(from.X, from.Y);
        g.RotateTransform(MathF.Atan2(d.Y, d.X) * 180 / MathF.PI);
        g.FillPath(near ? segment.Near : segment.Far, segment.Shape);
        g.DrawPath(armLine, segment.Shape);
        g.Restore(state);
    }

    private void Part(Graphics g, Bitmap art, RectangleF source, V pivot, V point, float scale, float angle, bool shade = false)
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
            corners[0] = target.Location;
            corners[1] = new(target.Right, target.Top);
            corners[2] = new(target.Left, target.Bottom);
            g.DrawImage(art, corners, source, GraphicsUnit.Pixel, tint);
        }
        else g.DrawImage(art, target, source, GraphicsUnit.Pixel);
        g.Restore(state);
    }
}
