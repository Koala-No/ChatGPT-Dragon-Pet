using System.Drawing.Drawing2D;

namespace BailongPet;

internal static class LanxiPerch
{
    // The action sheets face forward. Composite only the moving parts over
    // the seated pose so the knee, both shoes and the seat crease stay put.
    internal static void Draw(Graphics g, Cel frame, Texture body, Texture action,
        SeatFrame seat, RectangleF bounds)
    {
        int columns = frame.Reacting ? 4 : 2;
        int index = frame.Reacting ? frame.Column % 8 : frame.Column - 1;
        int w = action.Width / columns, h = action.Height / 2;
        var cell = new Rectangle(index % columns * w, index / columns * h, w, h);
        var panel = new Rectangle(0, seat.Index / 2 * seat.Height, seat.Width, seat.Height);
        bool left = frame.Side == Wall.Left;
        float scale = bounds.Height / seat.Height;
        var pose = frame.Reacting ? (Gesture)frame.Column : Gesture.Wave;
        int sleeve = frame.Reacting ? frame.Column : (int)Gesture.Wave + frame.Column - 3;

        var state = g.Save();
        g.TranslateTransform(bounds.X, bounds.Y);
        g.ScaleTransform(scale, scale);
        g.SetClip(new Rectangle(Point.Empty, panel.Size), CombineMode.Intersect);
        g.CompositingMode = CompositingMode.SourceOver;
        body.Paint(g, new Rectangle(Point.Empty, panel.Size), panel, scale);
        if (Sleeves[sleeve] is Arm arm)
            FreeHand(g, pose, left, arm, body, action, panel, cell, scale);
        else
            BothHands(g, frame.Column < 8, left, body, action, panel, cell, scale);
        g.Restore(state);
    }

    private static void Clip(Graphics g, Point[] points, CombineMode mode = CombineMode.Intersect)
    {
        using var mask = new GraphicsPath();
        mask.AddPolygon(points);
        g.SetClip(mask, mode);
    }

    private static void FreeHand(Graphics g, Gesture pose, bool left, Arm arm, Texture body,
        Texture action, Rectangle panel, Rectangle cell, float scale)
    {
        if (pose is Gesture.Wink or Gesture.Toss or Gesture.Yawn or Gesture.HighFive)
        {
            var eyes = g.Save();
            var area = pose != Gesture.Wink ? new Rectangle(120,181,313,138)
                : left ? new Rectangle(222,233,98,82) : new Rectangle(248,231,95,83);
            g.SetClip(area, CombineMode.Intersect);
            body.Paint(g, new Rectangle(Point.Empty, panel.Size), panel with { X = panel.Width }, scale);
            g.Restore(eyes);
        }

        float zoom = pose == Gesture.Wave ? 1.10f : 1.48f;
        if (pose is Gesture.Toss or Gesture.Hush)
        {
            var mouth = g.Save();
            int x = left ? 350 : 234, y = left ? 326 : 337;
            var target = new RectangleF(x - 17*zoom, y - 14*zoom, 34*zoom, 28*zoom);
            using var oval = new GraphicsPath();
            oval.AddEllipse(target);
            g.SetClip(oval, CombineMode.Intersect);
            var sample = new Rectangle(cell.X + (pose == Gesture.Toss ? 168 : 145), cell.Y + 193, 34, 28);
            action.Paint(g, target, sample, scale);
            g.Restore(mouth);
        }

        var shoulder = pose switch
        {
            Gesture.Toss => left ? new Point(367,393) : new Point(196,396),
            Gesture.Yawn => left ? new Point(378,389) : new Point(193,403),
            Gesture.Ear => left ? new Point(358,389) : new Point(178,390),
            Gesture.Hush => left ? new Point(393,390) : new Point(191,401),
            _ => left ? new Point(352,408) : new Point(182,410)
        };
        bool reflect = left ^ (pose is Gesture.Horn or Gesture.Tail);
        g.TranslateTransform(shoulder.X, shoulder.Y);
        g.ScaleTransform(reflect ? -zoom : zoom, zoom);
        g.TranslateTransform(-arm.Shoulder.X, -arm.Shoulder.Y);
        Clip(g, arm.Edge);
        action.Paint(g, new Rectangle(Point.Empty, cell.Size), cell, scale * zoom);
    }

    // Lift the palm for two-handed gestures. Face the viewer with the bow
    // on its original side. Only the tail and the rear fold change direction.
    private static void BothHands(Graphics g, bool first, bool left, Texture body, Texture action,
        Rectangle panel, Rectangle cell, float scale)
    {
        var whole = new Rectangle(Point.Empty, panel.Size);
        // Paint the full cell first. Clipping before resampling shifts the
        // fractional sampling origin of the shoes in GDI+.
        Clip(g, left ? LeftHem : RightHem, CombineMode.Exclude);
        g.CompositingMode = CompositingMode.SourceCopy;
        g.FillRectangle(Brushes.Transparent, whole);
        g.CompositingMode = CompositingMode.SourceOver;
        if (left)
        {
            var hair = g.Save();
            g.SetClip(new Rectangle(356,348,156,120), CombineMode.Intersect);
            body.Paint(g, whole, panel, scale);
            g.Restore(hair);
        }

        float zoom = first ? 1.46f : 1.51f;
        var upper = g.Save();
        g.TranslateTransform(left ? 263 : 253, left ? 438 : 451);
        g.ScaleTransform(zoom, zoom);
        g.TranslateTransform(first ? -184 : -163, first ? -286 : -282);
        Clip(g, first ? TorsoA : TorsoB);
        action.Paint(g, new Rectangle(Point.Empty, cell.Size), cell, scale * zoom);
        g.Restore(upper);

        var back = g.Save();
        if (left)
        {
            g.TranslateTransform(panel.Width, 0);
            g.ScaleTransform(-1, 1);
        }
        var tail = g.Save();
        g.TranslateTransform(-145, -24);
        g.ScaleTransform(1.26f, 1);
        Clip(g, Fluke);
        body.Paint(g, whole, panel with { Y = 0 }, scale);
        g.Restore(tail);

        Clip(g, Fold);
        var rear = new Rectangle(cell.X + (first ? 236 : 218), cell.Y + (first ? 266 : 261), 71, 128);
        // Both action layers use the same decoder scale to reuse the torso tile.
        g.TranslateTransform(226, 383);
        g.ScaleTransform(141f/71, 209f/128);
        action.Paint(g, new Rectangle(Point.Empty, rear.Size), rear, scale * zoom);
        g.Restore(back);
    }

    // Torso outlines live in SitA / SitB cells, the rest in a 516 x 678 Perch cell.
    private static readonly Point[] TorsoA =
    [
        new(0,0), new(358,0), new(358,246), new(310,248), new(298,259), new(279,249), new(273,253),
        new(275,271), new(291,294), new(275,308), new(258,313), new(222,303), new(208,303), new(169,305),
        new(138,322), new(77,321), new(40,330), new(0,335)
    ];

    private static readonly Point[] TorsoB =
    [
        new(0,0), new(346,0), new(346,235), new(294,237), new(282,244), new(274,239), new(267,243),
        new(269,263), new(289,287), new(268,304), new(242,307), new(198,299), new(153,299), new(119,319),
        new(88,309), new(50,318), new(0,334)
    ];

    private static readonly Point[] Fluke =
    [
        new(392,431), new(398,417), new(403,412), new(414,417), new(435,426), new(450,440), new(458,427),
        new(516,383), new(516,610), new(403,591), new(393,570), new(372,562), new(356,548), new(344,521),
        new(343,500), new(373,491), new(403,480), new(390,457)
    ];

    private static readonly Point[] Fold =
    [
        new(228,462), new(268,465), new(306,481), new(343,507), new(373,547), new(351,571), new(274,592),
        new(222,571)
    ];

    private static readonly Point[] LeftHem =
    [
        new(515,465), new(466,438), new(443,429), new(408,431), new(370,444), new(347,447), new(283,458),
        new(283,467), new(264,474), new(257,484), new(240,526), new(230,551), new(219,572), new(210,589),
        new(210,678), new(516,678)
    ];

    private static readonly Point[] RightHem =
    [
        new(0,455), new(59,448), new(93,435), new(116,435), new(170,453), new(214,460), new(262,469),
        new(263,481), new(277,493), new(290,515), new(303,547), new(313,567), new(327,582), new(325,678),
        new(0,678)
    ];

    private readonly record struct Arm(Point Shoulder, Point[] Edge);

    // In gesture order, followed by the two wave frames. A two-handed pose
    // takes its hands and face together from the same action cell.
    private static readonly Arm?[] Sleeves =
    [
        new(new(225,246), // Horn
        [
            new(214,243), new(250,220), new(265,189), new(270,163), new(271,151), new(278,143), new(288,142),
            new(300,149), new(299,173), new(294,194), new(267,234), new(219,270)
        ]),
        null, // Pat
        new(new(144,255), // Wink
        [
            new(109,242), new(106,235), new(111,231), new(107,214), new(110,209), new(116,209), new(123,218),
            new(125,208), new(130,204), new(136,208), new(137,225), new(144,233), new(149,249), new(153,272),
            new(148,286), new(141,291), new(126,292), new(115,280), new(111,260)
        ]),
        null, // Pout
        null, // Wings
        new(new(224,256), // Tail
        [
            new(210,258), new(226,251), new(235,257), new(249,246), new(263,242), new(279,244), new(279,250),
            new(293,262), new(291,267), new(277,269), new(266,273), new(260,283), new(243,293), new(226,292),
            new(215,286)
        ]),
        null, // Cuddle
        new(new(153,255), // Toss
        [
            new(109,232), new(113,226), new(128,227), new(135,220), new(145,220), new(159,225), new(167,238),
            new(168,253), new(164,274), new(158,288), new(145,294), new(133,287), new(127,278), new(125,267),
            new(125,244)
        ]),
        new(new(129,247), // Yawn
        [
            new(111,262), new(117,244), new(123,228), new(132,221), new(134,205), new(139,201), new(143,202),
            new(149,194), new(158,194), new(168,204), new(165,220), new(160,235), new(143,270), new(134,280),
            new(116,279)
        ]),
        null, // Nap
        null, // Stretch
        new(new(122,250), // Ear
        [
            new(37,244), new(44,232), new(52,227), new(64,235), new(67,247), new(81,252), new(101,264),
            new(117,247), new(124,249), new(134,272), new(126,289), new(108,297), new(82,295), new(52,282),
            new(43,270)
        ]),
        null, // Peek
        new(new(133,247), // HighFive
        [
            new(41,230), new(55,225), new(59,223), new(49,197), new(50,191), new(56,187), new(75,205),
            new(76,185), new(83,180), new(89,184), new(96,210), new(117,206), new(122,208), new(121,214),
            new(107,225), new(127,226), new(133,230), new(136,258), new(132,272), new(116,277), new(87,272),
            new(67,248), new(46,238), new(41,234)
        ]),
        null, // Laugh
        new(new(133,250), // Hush
        [
            new(113,261), new(125,242), new(141,231), new(153,227), new(158,210), new(164,209), new(168,217),
            new(166,229), new(176,237), new(171,253), new(160,272), new(142,287), new(126,287), new(116,278)
        ]),
        new(new(181,333), // Wave in
        [
            new(117,309), new(103,299), new(104,294), new(110,291), new(106,280), new(112,272), new(120,276),
            new(124,268), new(130,267), new(146,287), new(155,279), new(160,282), new(157,302), new(164,318),
            new(169,314), new(174,327), new(184,351), new(190,364), new(174,375), new(153,378), new(138,371),
            new(122,349), new(118,326)
        ]),
        new(new(186,328), // Wave out
        [
            new(72,289), new(81,285), new(83,283), new(77,275), new(81,267), new(106,273), new(107,260),
            new(115,258), new(125,277), new(143,281), new(157,289), new(176,299), new(188,306), new(194,342),
            new(191,359), new(160,347), new(131,335), new(110,323), new(87,318), new(82,314), new(86,305),
            new(89,302), new(75,300)
        ]),
    ];
}
