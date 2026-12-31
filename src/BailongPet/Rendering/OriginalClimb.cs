using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using V = System.Numerics.Vector2;

namespace BailongPet;

// Source landmarks are in a 600-unit side view. Distance from the wall grows
// towards the character so the same bone solver drives the two painted sides.
internal sealed class OriginalClimb : IDisposable
{
    internal Size Size { get; }
    internal Wall Side { get; }
    private readonly float scale;
    private readonly Projection view;
    private readonly float hand, foot;
    private readonly Limb arm, leg;
    private readonly Limb? alternateLeg;
    private readonly Bitmap body;
    private readonly ImageAttributes shade = new();
    private readonly record struct Bone(V Origin, V End, PointF[] Contour);
    private readonly record struct Anatomy(int Cell, PointF[] Trunk, Bone UpperArm, Bone Sleeve,
        Bone Hand, Bone Thigh, Bone Shin, Bone Shoe, float Palm, float Toe, ExtraLeg? Other = null);
    private readonly record struct ExtraLeg(int Cell, Bone Thigh, Bone Shin, Bone Shoe);

    internal OriginalClimb(Character character, Wall side, Texture source, Size size)
    {
        Size = size;
        Side = side;
        scale = ClimbCycle.Scale(size.Height);
        view = new Projection(side == Wall.Left ? 0 : size.Width, .075f * size.Height,
            side == Wall.Left ? scale : -scale, scale);
        var pose = Fit(character, side);
        hand = pose.Palm;
        foot = pose.Toe;
        using var cel = CutPose(source, pose.Cell, side);
        // Douya wears a different stocking and boot on each side. Keep both
        // paintings and their own ankle pivots, including on the return trip.
        if (pose.Other is { } other)
        {
            using var otherCel = CutPose(source, other.Cell, side);
            alternateLeg = new Limb(otherCel, other.Thigh, other.Shin, other.Shoe, 1);
        }
        shade.SetColorMatrix(new ColorMatrix { Matrix00 = .82f, Matrix11 = .79f, Matrix22 = .91f });
        arm = new Limb(cel, pose.UpperArm, pose.Sleeve, pose.Hand, -1);
        leg = new Limb(cel, pose.Thigh, pose.Shin, pose.Shoe, 1);
        body = new Bitmap((int)MathF.Ceiling(cel.Width * scale), (int)MathF.Ceiling(600 * scale),
            PixelFormat.Format32bppPArgb);
        using var paint = Graphics.FromImage(body);
        paint.PixelOffsetMode = PixelOffsetMode.Half;
        paint.InterpolationMode = InterpolationMode.HighQualityBicubic;
        if (side == Wall.Right)
        {
            paint.TranslateTransform(body.Width, 0);
            paint.ScaleTransform(-1, 1);
        }
        paint.ScaleTransform(scale, scale);
        using var path = new GraphicsPath();
        path.AddPolygon(pose.Trunk);
        paint.SetClip(path);
        paint.DrawImage(cel, 0, 0, cel.Width, cel.Height);
        if (character == Character.Douya)
        {
            paint.ResetClip();
            Vest(paint, side == Wall.Left ? 6 : 0);
        }
    }

    // The painted sleeve crosses the vest. Reconstruct the panel under it once
    // so the lifted arm exposes the original vest and its emblem.
    private static void Vest(Graphics g, int drop)
    {
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TranslateTransform(drop, drop);
        using var panel = new GraphicsPath();
        panel.AddBezier(115, 132, 111, 145, 82, 169, 91, 194);
        panel.AddBezier(91, 194, 95, 207, 98, 225, 102, 232);
        panel.AddLine(102, 232, 178, 214);
        panel.AddBezier(178, 214, 170, 200, 166, 183, 161, 166);
        panel.AddBezier(161, 166, 148, 150, 134, 138, 115, 132);
        using var satin = new LinearGradientBrush(new Point(126, 156), new Point(150, 223),
            Color.FromArgb(255, 253, 255), Color.FromArgb(172, 167, 220));
        using var seam = new Pen(Color.FromArgb(49, 31, 78), 1.8f);
        g.FillPath(satin, panel);
        g.DrawPath(seam, panel);
        using var trim = new SolidBrush(Color.FromArgb(58, 55, 171));
        g.FillPolygon(trim, stackalloc PointF[] { new(98, 215), new(103, 231), new(177, 214), new(149, 219) });
        using var ribbon = new LinearGradientBrush(new Point(105, 175), new Point(128, 195),
            Color.FromArgb(152, 83, 239), Color.FromArgb(22, 201, 216));
        using var logo = new Pen(ribbon, 5);
        g.DrawEllipse(logo, 106, 174, 16, 22);
    }

    private static Bitmap CutPose(Texture source, int cell, Wall side)
    {
        Bitmap sheet = source.Quadrant(cell, 1);
        var cel = new Bitmap((int)MathF.Round(600f * sheet.Width / sheet.Height), 600,
            PixelFormat.Format32bppPArgb);
        using (var g = Graphics.FromImage(cel))
        {
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.PixelOffsetMode = PixelOffsetMode.Half;
            if (side == Wall.Right)
            {
                g.TranslateTransform(cel.Width, 0);
                g.ScaleTransform(-1, 1);
            }
            g.DrawImage(sheet, new Rectangle(Point.Empty, cel.Size));
        }
        return cel;
    }

    private readonly record struct Projection(float X, float Y, float ScaleX, float ScaleY)
    {
        internal PointF Map(float x, float y) => new(X + x * ScaleX, Y + y * ScaleY);
    }

    private V Pin(Hold h, bool near, bool shoe)
    {
        float depth = shoe ? 34 : 26;
        float y = (shoe ? foot : hand) + h.Y + (near ? 3 : -3);
        return new(1 + depth * h.Release, y);
    }

    internal V Support(ClimbCycle cycle, bool near, bool shoe)
    {
        V a = Pin(cycle.Contact(near, shoe), near, shoe);
        PointF point = view.Map(a.X, a.Y);
        return new V(point.X, point.Y);
    }

    internal void Draw(Graphics g, ClimbCycle cycle)
    {
        float beat = cycle.Phase * MathF.PI;
        float sway = (cycle.MovingNear ? 3 : -3) * MathF.Cos(beat)
            + 2 * MathF.Sin(beat) + 5 * cycle.Panic;
        var pixelOffset = g.PixelOffsetMode;
        var interpolation = g.InterpolationMode;
        var compositing = g.CompositingMode;
        try
        {
            g.PixelOffsetMode = PixelOffsetMode.Half;
            g.InterpolationMode = InterpolationMode.Bilinear;
            g.CompositingMode = CompositingMode.SourceOver;
            DrawLimb(g, cycle, Side == Wall.Right ? alternateLeg ?? leg : leg, false, true, sway);
            DrawLimb(g, cycle, arm, false, false, sway);
            DrawLimb(g, cycle, Side == Wall.Left ? alternateLeg ?? leg : leg, true, true, sway);
            int dx = (int)MathF.Round(sway * scale);
            int x = Side == Wall.Left ? dx : Size.Width - body.Width - dx;
            g.DrawImageUnscaled(body, x, (int)MathF.Round(view.Y));
            DrawLimb(g, cycle, arm, true, false, sway);
        }
        finally
        {
            g.PixelOffsetMode = pixelOffset;
            g.InterpolationMode = interpolation;
            g.CompositingMode = compositing;
        }
    }

    private void DrawLimb(Graphics g, ClimbCycle cycle, Limb limb, bool near, bool foot, float sway)
    {
        var hold = cycle.Contact(near, foot);
        V end = Pin(hold, near, foot);
        float angle = -hold.Roll * (foot ? .54f : .6f);
        limb.Paint(g, view, end, angle, new V(sway + (near ? 0 : -4), near ? 0 : 3), near ? null : shade);
    }

    private sealed class Limb(Bitmap cel, Bone first, Bone second, Bone end, int sign) : IDisposable
    {
        private readonly Part upper = new(cel, first);
        private readonly Part lower = new(cel, second);
        private readonly Part tip = new(cel, end);
        private readonly V start = first.Origin;
        private readonly V hinge = end.Origin - end.End;

        internal void Paint(Graphics g, Projection view, V point, float angle, V shift, ImageAttributes? shade)
        {
            var (sin, cos) = MathF.SinCos(angle * (MathF.PI / 180));
            V distal = point + new V(hinge.X * cos - hinge.Y * sin, hinge.Y * cos + hinge.X * sin);
            V root = start + shift;
            V bend = ClimbRig.Joint(root, distal, upper.Length, lower.Length, sign);
            upper.Draw(g, view, root, bend, shade);
            lower.Draw(g, view, bend, distal, shade);
            tip.Draw(g, view, distal, point, shade);
        }

        public void Dispose() { upper.Dispose(); lower.Dispose(); tip.Dispose(); }
    }

    private sealed class Part : IDisposable
    {
        private readonly Bitmap pixels;
        private readonly V offset;
        private readonly V axis;
        private readonly PointF[] target = new PointF[3];
        internal readonly float Length;

        internal Part(Bitmap art, Bone bone)
        {
            V delta = bone.End - bone.Origin;
            Length = delta.Length();
            axis = delta / Length;
            using var path = new GraphicsPath();
            path.AddPolygon(bone.Contour);
            var box = Rectangle.Ceiling(path.GetBounds());
            pixels = new Bitmap(box.Width, box.Height, PixelFormat.Format32bppPArgb);
            offset = new V(box.X, box.Y) - bone.Origin;
            using var g = Graphics.FromImage(pixels);
            g.TranslateTransform(-box.X, -box.Y);
            g.SetClip(path);
            g.DrawImage(art, 0, 0, art.Width, art.Height);
        }

        // A rigid rotation about the original joint retains the drawn length,
        // shoe detail and cuff shape at every cadence and display density.
        internal void Draw(Graphics g, Projection view, V root, V end, ImageAttributes? shade)
        {
            V d = (end - root) / Length;
            float c = V.Dot(axis, d), s = d.Y * axis.X - d.X * axis.Y;
            float x = root.X + c * offset.X - s * offset.Y;
            float y = root.Y + s * offset.X + c * offset.Y;
            target[0] = view.Map(x, y);
            target[1] = view.Map(x + c * pixels.Width, y + s * pixels.Width);
            target[2] = view.Map(x - s * pixels.Height, y + c * pixels.Height);
            g.DrawImage(pixels, target, new RectangleF(0, 0, pixels.Width, pixels.Height), GraphicsUnit.Pixel, shade);
        }

        public void Dispose() => pixels.Dispose();
    }

    public void Dispose()
    {
        body.Dispose();
        shade.Dispose();
        arm.Dispose();
        leg.Dispose();
        alternateLeg?.Dispose();
    }

    private static Anatomy Fit(Character character, Wall side) => (character, side) switch
    {
        (Character.Liuguang, Wall.Left) => new(1,
            [new(60,0), new(415,0), new(415,600), new(145,600), new(143,370), new(147,351), new(139,338),
                 new(116,327), new(113,309), new(126,281), new(122,263), new(116,251), new(99,246), new(98,223),
                 new(96,208), new(90,190), new(97,177), new(107,156), new(90,134), new(81,126), new(77,91)],
            new(new(125, 171), new(87, 228),
                [new(106,151), new(120,142), new(136,148), new(147,157), new(148,189), new(124,200), new(114,211),
                 new(105,235), new(91,246), new(74,244), new(60,232), new(70,211), new(88,196), new(104,174)]),
            new(new(87, 228), new(32, 190),
                [new(31,184), new(49,183), new(55,197), new(81,198), new(104,201), new(113,224), new(102,248),
                 new(71,248), new(59,255), new(46,290), new(32,272), new(23,244), new(23,210)]),
            new(new(32, 190), new(8, 163),
                [new(0,126), new(24,129), new(31,164), new(36,178), new(41,191), new(28,203), new(9,192),
                 new(1,161)]),
            new(new(144, 326), new(98, 411),
                [new(113,321), new(139,323), new(153,335), new(159,349), new(151,369), new(119,408), new(111,422),
                 new(103,424), new(95,424), new(88,420), new(84,412), new(85,398), new(101,369)]),
            new(new(98, 411), new(104, 556),
                [new(87,399), new(95,397), new(108,399), new(115,403), new(118,421), new(128,451), new(137,475),
                 new(142,487), new(129,519), new(141,558), new(108,568), new(82,555), new(85,531), new(92,481),
                 new(81,408)]),
            new(new(104, 556), new(53, 568),
                [new(52, 548), new(79, 551), new(116, 543), new(130, 550), new(138, 598), new(47, 598), new(44, 558)]),
            111, 510),
        (Character.Liuguang, Wall.Right) => new(1,
            [new(38,0), new(348,0), new(348,600), new(228,600), new(212,512), new(202,482), new(171,458),
                 new(164,390), new(161,351), new(132,335), new(115,327), new(103,294), new(98,260), new(103,246),
                 new(88,225), new(73,209), new(59,192), new(61,171), new(75,160), new(72,146), new(59,135),
                 new(50,110)],
            new(new(107, 166), new(92, 232),
                [new(87,151), new(104,140), new(128,148), new(124,203), new(111,235), new(97,248), new(76,242),
                 new(70,224), new(81,192), new(82,165)]),
            new(new(92, 232), new(35, 200),
                [new(32,196), new(46,194), new(71,210), new(99,216), new(108,229), new(105,243), new(97,269),
                 new(45,261), new(32,244), new(29,222)]),
            new(new(35, 200), new(8, 175),
                [new(0, 143), new(25, 146), new(32, 181), new(41, 198), new(30, 213), new(14, 208), new(2, 193)]),
            new(new(153, 340), new(136, 419),
                [new(127,338), new(144,343), new(159,350), new(162,375), new(155,401), new(151,425), new(143,434),
                 new(131,437), new(120,429), new(118,411)]),
            new(new(136, 419), new(166, 556),
                [new(119,413), new(126,407), new(138,405), new(148,410), new(165,435), new(175,472), new(199,479),
                 new(200,534), new(189,570), new(158,566), new(147,554), new(148,520), new(137,483), new(116,437)]),
            new(new(166, 556), new(128, 570),
                [new(118, 550), new(149, 549), new(168, 547), new(193, 540), new(218, 581), new(209, 598), new(119, 598)]),
            104, 497),
        (Character.Douya, Wall.Left) => new(3,
            [new(61,0), new(337,0), new(337,600), new(202,600), new(188,500), new(159,416), new(164,377),
                 new(170,354), new(135,344), new(122,309), new(113,271), new(115,245), new(106,222), new(100,198),
                 new(107,179), new(113,142), new(113,122), new(101,103), new(89,92), new(80,68)],
            new(new(143, 143), new(143, 211),
                [new(120,124), new(130,117), new(143,117), new(157,121), new(166,136), new(169,157), new(167,182),
                 new(160,218), new(149,222), new(132,219), new(125,206), new(125,175), new(120,159)]),
            new(new(143, 211), new(81, 184),
                [new(84,175), new(99,182), new(119,181), new(142,178), new(158,184), new(165,197), new(167,217),
                 new(160,236), new(141,241), new(115,230), new(92,216), new(73,200), new(76,190)]),
            new(new(81, 184), new(44, 155),
                [new(37,124), new(64,125), new(80,149), new(85,169), new(92,182), new(81,193), new(64,181),
                 new(49,171), new(38,157)]),
            new(new(137, 324), new(108, 412),
                [new(117,320), new(146,321), new(159,329), new(162,343), new(158,358), new(125,419), new(107,425),
                 new(98,427), new(89,417), new(86,409), new(91,389)]),
            new(new(108, 412), new(135, 545),
                [new(88,405), new(96,399), new(113,399), new(122,408), new(157,476), new(170,539), new(149,558),
                 new(117,547), new(101,471), new(85,429)]),
            new(new(135, 545), new(70, 577),
                [new(59, 539), new(89, 539), new(110, 530), new(164, 527), new(175, 598), new(54, 598)]),
            93, 520, new ExtraLeg(2,
                new(new(142, 326), new(98, 420),
                    [new(120,334), new(138,328), new(154,334), new(165,349), new(158,364), new(114,418), new(104,433),
                 new(95,437), new(76,426), new(76,401), new(104,357)]),
                new(new(98, 420), new(130, 547),
                    [new(75,411), new(84,402), new(94,401), new(115,406), new(129,444), new(154,517), new(154,548),
                 new(115,558), new(89,475), new(75,437)]),
                new(new(130, 547), new(60, 578),
                    [new(48, 538), new(92, 548), new(102, 526), new(151, 518), new(161, 598), new(48, 598)]))),
        (Character.Douya, Wall.Right) => new(3,
            [new(65,0), new(340,0), new(340,600), new(231,600), new(196,492), new(168,448), new(163,401),
                 new(165,363), new(143,346), new(119,336), new(107,320), new(100,293), new(98,258), new(105,229),
                 new(103,208), new(100,175), new(109,127), new(108,109), new(78,98)],
            new(new(135, 139), new(137, 202),
                [new(115,121), new(125,115), new(139,116), new(148,122), new(158,137), new(159,189), new(153,204),
                 new(144,216), new(122,211), new(118,163)]),
            new(new(137, 202), new(74, 187),
                [new(75,176), new(94,182), new(119,178), new(146,180), new(158,202), new(147,222), new(129,232),
                 new(90,225), new(75,213), new(65,195)]),
            new(new(74, 187), new(39, 164),
                [new(28,138), new(55,139), new(67,147), new(73,162), new(81,177), new(85,187), new(74,200),
                 new(53,191), new(31,168)]),
            new(new(137, 328), new(102, 414),
                [new(118,328), new(131,324), new(151,329), new(161,346), new(158,363), new(119,420), new(106,428),
                 new(96,431), new(85,422), new(82,412), new(86,392)]),
            new(new(102, 414), new(158, 548),
                [new(82,404), new(91,398), new(108,399), new(122,407), new(155,451), new(186,540), new(177,559),
                 new(137,556), new(98,454), new(81,430)]),
            new(new(158, 548), new(108, 576),
                [new(103, 552), new(129, 543), new(136, 527), new(185, 521), new(197, 598), new(93, 598)]),
            94, 515, new ExtraLeg(2,
                new(new(150, 320), new(130, 422),
                    [new(128,310), new(151,316), new(189,336), new(174,359), new(147,416), new(138,431), new(123,435),
                 new(106,423), new(113,390)]),
                new(new(130, 422), new(164, 547),
                    [new(110,409), new(123,403), new(141,400), new(164,435), new(188,515), new(183,551), new(147,551),
                 new(108,438)]),
                new(new(164, 547), new(108, 575),
                    [new(95, 547), new(135, 551), new(137, 527), new(182, 519), new(202, 597), new(95, 597)]))),
        (Character.Lanxi, Wall.Left) => new(1,
            [new(54,0), new(373,0), new(373,600), new(109,600), new(105,548), new(111,504), new(106,486),
                 new(83,462), new(79,425), new(92,404), new(97,395), new(94,370), new(102,325), new(95,287),
                 new(82,267), new(118,248), new(117,214), new(88,208), new(71,192), new(74,176), new(84,161),
                 new(108,139), new(119,128), new(96,123), new(79,120), new(80,82)],
            new(new(132, 168), new(111, 237),
                [new(109,173), new(128,149), new(143,148), new(151,165), new(151,195), new(126,233), new(118,248),
                 new(104,251), new(88,244), new(105,203), new(105,185)]),
            new(new(111, 237), new(41, 223),
                [new(41,210), new(62,219), new(97,224), new(114,213), new(122,239), new(114,253), new(62,250),
                 new(34,245), new(34,234)]),
            new(new(41, 223), new(19, 204),
                [new(10,177), new(29,178), new(38,196), new(43,211), new(48,220), new(43,234), new(24,233),
                 new(11,215)]),
            new(new(145, 296), new(44, 308),
                [new(9,267), new(65,267), new(91,283), new(115,309), new(133,321), new(156,328), new(146,360),
                 new(105,362), new(71,348), new(28,337), new(12,324)]),
            new(new(44, 308), new(58, 448),
                [new(0,319), new(23,306), new(57,301), new(86,319), new(100,365), new(106,407), new(82,427),
                 new(80,452), new(75,463), new(43,469), new(29,444), new(3,394)]),
            new(new(58, 448), new(17, 456),
                [new(7,438), new(38,430), new(63,436), new(75,439), new(78,461), new(73,475), new(56,483),
                 new(12,482)]),
            128, 470),
        (Character.Lanxi, Wall.Right) => new(1,
            [new(55,0), new(335,0), new(335,600), new(114,600), new(104,558), new(105,532), new(104,510),
                 new(84,496), new(80,474), new(92,453), new(92,432), new(75,399), new(68,342), new(70,299),
                 new(93,281), new(92,256), new(70,243), new(62,228), new(57,216), new(76,199), new(86,179),
                 new(91,163), new(68,155)],
            new(new(114, 191), new(88, 270),
                [new(101,178), new(115,171), new(123,178), new(136,216), new(118,252), new(96,284), new(76,283),
                 new(73,255), new(96,217), new(95,204)]),
            new(new(88, 270), new(34, 248),
                [new(20,237), new(42,227), new(52,239), new(80,253), new(96,253), new(100,272), new(93,285),
                 new(81,287), new(55,277), new(34,266), new(22,262)]),
            new(new(34, 248), new(9, 216),
                [new(0, 189), new(24, 190), new(34, 214), new(39, 246), new(26, 257), new(13, 243)]),
            new(new(124, 304), new(36, 310),
                [new(15,273), new(77,293), new(112,310), new(133,327), new(115,345), new(76,362), new(30,346),
                 new(9,333)]),
            new(new(36, 310), new(51, 452),
                [new(1,306), new(29,296), new(59,306), new(69,348), new(79,398), new(87,455), new(56,465),
                 new(16,450), new(8,414), new(1,337)]),
            new(new(51, 452), new(14, 432),
                [new(0, 418), new(24, 421), new(42, 435), new(56, 447), new(58, 470), new(47, 481), new(18, 472)]),
            164, 443),
        (Character.Bailong, Wall.Left) => new(2,
            [new(40,0), new(302,0), new(302,600), new(109,600), new(109,524), new(103,487), new(92,478),
                 new(97,444), new(89,438), new(72,421), new(68,394), new(71,347), new(84,332), new(96,273),
                 new(89,239), new(79,221), new(69,189), new(63,170), new(65,148), new(80,128), new(84,111),
                 new(58,111)],
            new(new(110, 144), new(109, 210),
                [new(95,131), new(103,122), new(117,126), new(127,149), new(132,169), new(122,198), new(116,218),
                 new(90,218), new(95,195), new(96,152)]),
            new(new(109, 210), new(49, 197),
                [new(44,185), new(61,194), new(81,198), new(101,194), new(121,202), new(128,226), new(109,221),
                 new(93,230), new(65,217), new(45,217), new(36,201)]),
            new(new(49, 197), new(23, 173),
                [new(15, 148), new(37, 147), new(46, 163), new(49, 190), new(55, 197), new(45, 207), new(29, 197)]),
            new(new(119, 257), new(35, 235),
                [new(16,213), new(38,208), new(72,222), new(107,225), new(130,226), new(135,267), new(126,285),
                 new(82,282), new(63,287), new(49,271), new(22,256), new(8,252)]),
            new(new(35, 235), new(43, 369),
                [new(10,220), new(32,216), new(46,217), new(56,248), new(53,268), new(51,288), new(51,330),
                 new(56,340), new(54,361), new(45,377), new(18,379), new(19,329), new(12,287)]),
            new(new(43, 369), new(9, 397),
                [new(0, 370), new(18, 363), new(25, 335), new(54, 335), new(66, 376), new(64, 408), new(0, 408)]),
            101, 437),
        (Character.Bailong, Wall.Right) => new(1,
            [new(33,0), new(320,0), new(320,600), new(114,600), new(117,551), new(124,506), new(133,475),
                 new(123,448), new(94,417), new(95,384), new(88,341), new(102,304), new(98,268), new(91,248),
                 new(92,224), new(80,210), new(68,197), new(59,184), new(63,158), new(69,141), new(75,128),
                 new(71,110), new(48,106), new(35,96)],
            new(new(103, 143), new(107, 193),
                [new(85,138), new(94,125), new(109,123), new(121,137), new(125,160), new(122,190), new(112,208),
                 new(98,207), new(92,184), new(90,151)]),
            new(new(107, 193), new(56, 170),
                [new(54,152), new(71,163), new(91,179), new(113,181), new(124,198), new(128,222), new(105,219),
                 new(91,204), new(60,182), new(48,170)]),
            new(new(56, 170), new(24, 145),
                [new(15,127), new(41,128), new(48,135), new(56,149), new(68,164), new(58,175), new(43,170),
                 new(34,152), new(13,150)]),
            new(new(118, 244), new(39, 215),
                [new(23,188), new(50,193), new(88,217), new(120,226), new(131,241), new(122,277), new(107,292),
                 new(88,288), new(71,284), new(55,261), new(20,248), new(11,247), new(6,219)]),
            new(new(39, 215), new(50, 348),
                [new(8,203), new(32,202), new(53,225), new(66,257), new(80,279), new(66,318), new(67,349),
                 new(60,359), new(43,363), new(32,323), new(11,291), new(4,263)]),
            new(new(50, 348), new(9, 357),
                [new(2,347), new(30,346), new(37,316), new(63,320), new(74,338), new(74,396), new(47,396),
                 new(32,381), new(4,382)]),
            100, 404),
        _ => throw new ArgumentOutOfRangeException(nameof(side))
    };
}
