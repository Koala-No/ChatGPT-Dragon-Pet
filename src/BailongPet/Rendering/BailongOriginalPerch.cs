using System.Drawing.Drawing2D;

namespace BailongPet;

internal static class BailongOriginalPerch
{
    internal static void Draw(Graphics g, Cel frame, Texture body, Texture action, RectangleF bounds)
    {
        bool left = frame.Side == Wall.Left;
        int w = body.Width / 2, h = body.Height / 2;
        var panel = new Rectangle(0, left ? h : 0, w, h);
        body.Paint(g, bounds, panel);
        var state = g.Save();
        float scale = bounds.Height / h;
        g.TranslateTransform(bounds.X, bounds.Y);
        g.ScaleTransform(scale, scale);
        g.CompositingMode = CompositingMode.SourceOver;
        if (frame.Reacting)
            React(g, body, action, panel, left, (Gesture)frame.Column, scale);
        else if (frame.Column == 2)
            Blink(g, body, panel, left, scale);
        else
            Wave(g, body, action, left, frame.Column == 4, scale);
        g.Restore(state);
    }

    // The separate blink drawing shifts the shoes and hem. Transfer the
    // eyelids at their own landmarks and leave both contacts on the base cel.
    private static void Blink(Graphics g, Texture body, Rectangle panel, bool left, float scale)
    {
        var eyes = left ? new Rectangle(177, 109, 71, 46) : new Rectangle(362, 103, 69, 42);
        var source = eyes;
        source.Offset(panel.Width + (left ? 0 : -4), panel.Y + (left ? 2 : 0));
        using var lids = new GraphicsPath();
        lids.AddEllipse(left ? new Rectangle(180, 114, 37, 27) : new Rectangle(362, 124, 29, 22));
        lids.AddEllipse(left ? new Rectangle(220, 124, 27, 27) : new Rectangle(396, 107, 35, 26));
        var state = g.Save();
        g.SetClip(lids, CombineMode.Intersect);
        body.Paint(g, eyes, source, scale);
        g.Restore(state);
    }

    private static void React(Graphics g, Texture body, Texture action, Rectangle panel, bool left, Gesture gesture, float scale)
    {
        int i = (int)gesture % 8, w = action.Width / 4, h = action.Height / 2;
        var cell = new Rectangle(i % 4 * w, i / 4 * h, w, h);
        if (gesture is Gesture.Pat or Gesture.Cuddle or Gesture.Yawn or Gesture.Nap or Gesture.Stretch or Gesture.Peek or Gesture.Laugh or Gesture.Hush)
            Blink(g, body, panel, left, scale);
        if (gesture == Gesture.Wink)
        {
            var eye = g.Save();
            g.SetClip(left ? new Rectangle(215, 116, 36, 43) : new Rectangle(359, 112, 36, 36), CombineMode.Intersect);
            Blink(g, body, panel, left, scale);
            g.Restore(eye);
        }
        var arm = Arms[(int)gesture];
        // Keep both samples of the same movement tile in one decode bucket.
        float detail = scale * (gesture switch
        {
            Gesture.Tail => 1.7f,
            Gesture.Pat or Gesture.Laugh or Gesture.Cuddle or Gesture.Nap => 1,
            _ => Math.Abs(arm.Zoom)
        });
        var lips = Mouth[(int)gesture];
        var smile = g.Save();
        g.TranslateTransform(left ? 212 : 398, left ? 157 : 153);
        g.ScaleTransform(left ? -1 : 1, 1);
        g.TranslateTransform(-lips.X, -lips.Y);
        using var mouth = new GraphicsPath();
        int rx = lips.Width / 2, ry = lips.Height / 2;
        mouth.AddEllipse(lips.X - rx, lips.Y - ry, lips.Width, lips.Height);
        g.SetClip(mouth, CombineMode.Intersect);
        action.Paint(g, new Rectangle(Point.Empty, cell.Size), cell, detail);
        g.Restore(smile);
        if (gesture is Gesture.Pat or Gesture.Laugh) return;
        if (left)
        {
            g.TranslateTransform(599, 0);
            g.ScaleTransform(-1, 1);
        }

        if (gesture == Gesture.Tail)
        {
            Curl(g, action, cell, left, scale);
            return;
        }
        var moving = g.Save();
        using var knee = new GraphicsPath();
        knee.AddPolygon(left ? LeftArm : RightArm);
        g.SetClip(knee, CombineMode.Intersect);
        g.CompositingMode = CompositingMode.SourceCopy;
        g.FillRectangle(Brushes.Transparent, 140, 92, 192, 220);
        g.Restore(moving);
        var joint = g.Save();
        using var underarm = new GraphicsPath();
        underarm.AddPolygon(left ? LeftLining : RightLining);
        g.SetClip(underarm, CombineMode.Intersect);
        // Continue the cuff's original silk fold up to the bent elbow.
        body.Paint(g, new Rectangle(290, 242, 35, 45), new Rectangle(286, 282, 35, 35), scale * (35f / 45));
        g.SmoothingMode = SmoothingMode.AntiAlias;
        using var edge = new Pen(Color.FromArgb(57, 44, 71), 1.65f);
        if (left) g.DrawBezier(edge, 296, 252, 303, 247, 310, 242, 315, 246);
        else g.DrawBezier(edge, 296, 257, 303, 252, 313, 244, 319, 245);
        g.Restore(joint);
        if (gesture is Gesture.Cuddle or Gesture.Nap)
        {
            g.TranslateTransform(left ? 311 : 317, left ? 278 : 281);
            g.RotateTransform(gesture == Gesture.Cuddle ? 34 : 40);
            g.TranslateTransform(-317, -281);
            using var lift = new GraphicsPath();
            lift.AddPolygon(RaisedArm);
            g.SetClip(lift, CombineMode.Intersect);
            body.Paint(g, new Rectangle(Point.Empty, panel.Size), new Rectangle(Point.Empty, panel.Size), scale);
            return;
        }
        var pose = g.Save();
        using var front = new GraphicsPath();
        front.AddPolygon(left ? LeftKnee : RightKnee);
        g.SetClip(front, CombineMode.Intersect);
        if (gesture is Gesture.Horn or Gesture.Stretch)
        {
            using var collar = new GraphicsPath();
            collar.AddPolygon(left ? LeftCollar : RightCollar);
            g.SetClip(collar, CombineMode.Intersect);
        }
        g.TranslateTransform(arm.X + (left ? -6 : 0), arm.Y + (left ? -3 : 0));
        g.RotateTransform(arm.Rotation);
        g.ScaleTransform(arm.Zoom, Math.Abs(arm.Zoom));
        g.TranslateTransform(-arm.ElbowX, -arm.ElbowY);
        using var hand = new GraphicsPath();
        hand.AddPolygon(arm.Mask);
        g.SetClip(hand, CombineMode.Intersect);
        action.Paint(g, new Rectangle(Point.Empty, cell.Size), cell, detail);
        g.Restore(pose);
        if (gesture == Gesture.Stretch)
        {
            var palm = g.Save();
            g.TranslateTransform(left ? 273 : 279, left ? 83 : 86);
            g.RotateTransform(16);
            g.ScaleTransform(1.1f, 1.1f);
            g.TranslateTransform(-102, -171);
            using var raised = new GraphicsPath();
            raised.AddPolygon(OpenPalm);
            g.SetClip(raised, CombineMode.Intersect);
            action.Paint(g, new Rectangle(Point.Empty, cell.Size), new Rectangle(w, h, w, h), scale * 1.1f);
            g.Restore(palm);
        }
        if (gesture != Gesture.Toss)
        {
            var point = gesture switch
            {
                Gesture.Horn => new Point(193, 141),
                Gesture.Wings => new Point(210, 118),
                Gesture.HighFive => new Point(179, 136),
                Gesture.Stretch => new Point(196, 145),
                _ => new Point(235, 155)
            };
            FloatCloud(g, body, point.X, point.Y, scale);
        }
    }

    private static void Curl(Graphics g, Texture action, Rectangle cell, bool left, float scale)
    {
        using var rise = new GraphicsPath();
        rise.AddPolygon(left ? LeftKnee : RightKnee);
        g.SetClip(rise, CombineMode.Intersect);
        g.TranslateTransform(205, 258);
        g.ScaleTransform(-1.70f, 1.70f);
        g.TranslateTransform(-134, -117);
        using var tail = new GraphicsPath();
        tail.AddPolygon(Tail);
        g.SetClip(tail, CombineMode.Intersect);
        action.Paint(g, new Rectangle(Point.Empty, cell.Size), cell, scale * 1.70f);
    }

    private static readonly Rectangle[] Mouth = [
        new(214,112,10,9),new(212,111,11,6),new(214,112,14,11),new(213,113,13,7),
        new(210,111,11,9),new(215,114,13,10),new(214,111,12,7),new(198,103,16,12),
        new(175,116,16,16),new(157,126,12,7),new(164,121,15,9),new(149,126,13,9),
        new(171,117,16,14),new(170,117,17,9),new(164,104,19,18),new(169,118,12,6)
    ];
    private static readonly Point[] OpenPalm = [
        new(95,170),new(59,129),new(67,104),new(98,104),new(105,132),new(110,142),
        new(117,132),new(120,131),new(123,131),new(123,135),new(119,139),
        new(114,158),new(110,164),new(109,171),new(101,173)];
    private static readonly Point[] RaisedArm = [
        new(192,119),new(310,119),new(310,208),new(314,230),new(322,241),new(325,250),new(325,263),new(319,283),
        new(313,277),new(302,258),new(295,244),new(289,236),new(281,219),new(280,214),new(260,216),new(221,212)];
    private static readonly Point[] Tail = [
        new(118,127),new(117,115),new(120,104),new(126,96),new(134,92),new(142,89),new(150,89),new(159,93),
        new(166,99),new(171,106),new(172,116),new(169,124),new(164,128),new(155,130),new(149,128),new(145,123),
        new(144,119),new(149,121),new(153,121),new(156,118),new(157,112),new(154,107),new(148,105),new(144,106),
        new(140,109),new(137,114),new(138,124),new(130,120)];
    private static readonly Point[] LeftLining = [new(296, 252), new(310, 245), new(315, 246), new(317, 259), new(312, 283), new(301, 278), new(297, 267)];
    private static readonly Point[] RightLining = [new(296, 257), new(308, 249), new(318, 244), new(323, 250), new(324, 263), new(319, 286), new(307, 284)];

    private static readonly Point[] RightCollar = [
        new(100,0),new(450,0),new(450,174),new(358,204),new(338,224),new(335,234),
        new(337,249),new(345,260),new(343,295),new(326,322),new(100,334)];
    private static readonly Point[] LeftCollar = [
        new(100,0),new(450,0),new(450,174),new(344,209),new(325,224),new(321,236),
        new(324,249),new(334,262),new(332,291),new(314,321),new(100,330)];
    private static readonly Point[] RightKnee = [
        new(0,0),new(586,0),new(586,328),new(422,350),new(366,350),new(327,333),new(270,278),new(260,268),new(250,259),new(245,254),new(240,251),new(235,248),
        new(230,246),new(225,245),new(220,245),new(215,246),new(210,248),new(205,251),new(200,255),new(190,267),
        new(180,278),new(150,307),new(120,337),new(40,411)];
    private static readonly Point[] LeftKnee = [
        new(0,0),new(586,0),new(586,328),new(360,338),new(316,322),new(270,273),new(265,267),new(260,262),new(250,252),
        new(245,248),new(240,245),new(235,242),new(230,240),new(225,239),new(220,238),new(215,239),new(210,240),
        new(205,242),new(200,245),new(190,254),new(180,266),new(170,279),new(150,301),new(120,334),new(40,404)];
    private static readonly Point[] RightArm = [
        new(173,113),new(309,113),new(312,212),new(316,234),new(324,245),new(325,264),new(318,285),
        new(310,274),new(299,253),new(262,236),new(175,236)];
    private static readonly Point[] LeftArm = [
        new(172,106),new(306,106),new(315,216),new(318,244),new(317,263),new(312,282),
        new(302,270),new(298,250),new(262,232),new(175,232)];

    private readonly record struct Arm(int X, int Y, int ElbowX, int ElbowY, float Zoom, float Rotation, Point[] Mask);
    private static readonly Arm[] Arms = [
        new(289,202,121,139,1.42f,0,[new(97,134),new(131,61),new(157,39),new(174,40),new(179,42),new(179,57),new(168,61),new(161,71),new(151,81),new(136,112),new(144,124),new(176,130),new(178,146),new(167,174),new(159,214),new(160,249),new(145,278),new(121,274),new(122,176),new(102,155)]),
        default,
        new(317,286,133,204,1.29f,-9,[new(126,198),new(125,183),new(136,151),new(139,142),new(139,127),new(146,112),new(155,112),new(168,89),new(172,90),new(165,115),new(186,104),new(188,107),new(168,124),new(164,136),new(151,148),new(151,160),new(146,185),new(143,196),new(135,204),new(129,205)]),
        new(315,286,149,216,1.29f,4,[new(143,217),new(141,197),new(149,153),new(155,137),new(166,126),new(191,112),new(191,117),new(180,127),new(188,133),new(181,148),new(169,151),new(166,169),new(165,198),new(161,209),new(152,217)]),
        new(317,285,139,216,1.34f,-8,[new(0,342),new(0,110),new(96,117),new(105,146),new(110,155),new(118,164),new(126,178),new(140,193),new(145,207),new(140,225),new(91,241),new(75,234),new(40,237),new(26,256),new(4,288),new(0,326)]),
        default,
        default,
        new(317,284,133,174,1.40f,-6,[new(80,73),new(88,37),new(135,37),new(144,76),new(132,90),new(131,116),new(143,147),new(144,170),new(140,176),new(131,175),new(120,156),new(115,105)]),
        new(317,284,123,224,1.38f,10,[new(115,214),new(113,202),new(127,174),new(140,134),new(164,111),new(170,111),new(173,116),new(172,129),new(163,143),new(151,163),new(139,210),new(127,224),new(117,224)]),
        default,
        new(291,213,100,125,1.35f,-18,[new(85,78),new(91,62),new(103,46),new(111,36),new(119,26),new(130,32),new(125,45),new(108,85),new(118,108),new(124,131),new(133,172),new(126,208),new(87,215),new(69,160),new(90,133),new(84,118),new(90,99)]),
        new(318,284,231,194,-1.43f,1,[new(229,195),new(218,189),new(202,137),new(194,130),new(192,116),new(188,111),new(189,109),new(193,110),new(197,115),new(198,108),new(194,104),new(197,101),new(202,98),new(207,99),new(214,109),new(214,122),new(216,130),new(235,167),new(240,180),new(238,195)]),
        new(317,284,106,200,1.38f,1,[new(98,199),new(98,177),new(119,132),new(137,98),new(156,86),new(162,86),new(164,96),new(145,119),new(139,138),new(127,189),new(115,201)]),
        new(317,284,108,227,1.36f,-17,[new(99,223),new(93,171),new(59,129),new(67,104),new(98,104),new(105,132),new(110,142),new(117,132),new(120,131),new(123,131),new(123,135),new(119,139),new(114,158),new(110,164),new(112,180),new(121,204),new(116,225)]),
        default,
        new(317,284,134,237,1.24f,16,[new(128,235),new(128,214),new(146,182),new(160,142),new(165,118),new(169,117),new(172,143),new(181,142),new(178,164),new(164,176),new(151,223),new(138,237)])
    ];

    private static void Wave(Graphics g, Texture body, Texture action, bool left, bool outer, float scale)
    {
        var smile = g.Save();
        g.TranslateTransform(left ? 212 : 398, left ? 157 : 153);
        g.ScaleTransform(left ? -.8f : .8f, .8f);
        g.TranslateTransform(-247, -149);
        using var mouth = new GraphicsPath();
        mouth.AddEllipse(235, 143, 24, 13);
        g.SetClip(mouth, CombineMode.Intersect);
        action.Paint(g, new Rectangle(235, 143, 24, 13), new Rectangle(235, action.Height / 2 + 143, 24, 13), scale);
        g.Restore(smile);
        // The hand pivots at the cuff. The cloud drifts up during the greeting.
        g.CompositingMode = CompositingMode.SourceCopy;
        g.FillPolygon(Brushes.Transparent, left ? LeftPalm : RightPalm);
        g.CompositingMode = CompositingMode.SourceOver;
        if (left)
        {
            g.TranslateTransform(599, 0);
            g.ScaleTransform(-1, 1);
        }
        int w = action.Width / 2, h = action.Height / 2;
        var cell = new Rectangle(outer ? w : 0, h, w, h);
        var state = g.Save();
        g.TranslateTransform(outer ? 291 : 292, outer ? 213 : 215);
        g.RotateTransform(outer ? 7 : -16);
        g.ScaleTransform(.94f, .94f);
        g.TranslateTransform(outer ? -123 : -174, outer ? -216 : -229);
        using var hand = new GraphicsPath();
        hand.AddPolygon(outer ? WaveOut : WaveIn);
        g.SetClip(hand, CombineMode.Intersect);
        action.Paint(g, new Rectangle(Point.Empty, cell.Size), cell, scale);
        g.Restore(state);

        FloatCloud(g, body, outer ? 188 : 199, outer ? 117 : 131, scale);
    }

    private static void FloatCloud(Graphics g, Texture body, int x, int y, float scale)
    {
        g.TranslateTransform(x, y);
        g.TranslateTransform(-264, -168);
        var region = new Rectangle(222, 136, 85, 60);
        var crest = g.Save();
        using var top = new GraphicsPath();
        top.AddPolygon(Cloud);
        g.SetClip(top, CombineMode.Intersect);
        body.Paint(g, region, region, scale);
        g.Restore(crest);
        // Recover the occluded edge from the other side of the cloud.
        g.TranslateTransform(528, 0);
        g.ScaleTransform(-1, 1);
        using var lower = new GraphicsPath();
        lower.AddPolygon(CloudEdge);
        g.SetClip(lower, CombineMode.Intersect);
        body.Paint(g, region, region, scale);
    }

    private static readonly Point[] LeftPalm = [
        new(293,120),new(401,120),new(401,233),new(332,233),new(316,215),
        new(310,214),new(302,211),new(298,207),new(293,202)];
    private static readonly Point[] RightPalm = [
        new(189,119),new(311,119),new(311,201),new(302,205),new(298,210),
        new(292,214),new(284,215),new(262,234),new(189,234)];
    private static readonly Point[] WaveIn = [
        new(151,143),new(159,147),new(164,154),new(170,167),new(175,181),new(180,193),new(183,182),
        new(187,178),new(189,180),new(188,191),new(189,208),new(184,218),new(182,228),new(173,231),new(165,229),
        new(163,221),new(154,208),new(124,179)];
    private static readonly Point[] WaveOut = [
        new(53,151),new(112,151),new(135,185),new(132,198),new(134,209),
        new(128,216),new(121,219),new(115,220),new(111,214),new(94,208),new(51,207)];
    private static readonly Point[] Cloud = [
        new(222,136),new(305,136),new(305,185),new(284,186),new(278,189),new(270,189),
        new(259,190),new(253,189),new(253,177),new(244,175),new(235,171),new(222,170)];
    private static readonly Point[] CloudEdge = [
        new(273,176),new(285,174),new(295,170),new(302,170),new(302,186),
        new(284,186),new(279,189),new(273,189)];
}
