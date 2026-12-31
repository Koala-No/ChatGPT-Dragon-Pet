using System.Drawing.Drawing2D;

namespace BailongPet;

internal static class LanxiOriginalPerch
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
        if (!frame.Reacting && frame.Column == 2)
        {
            g.SetClip(left ? new Rectangle(198, 139, 101, 52) : new Rectangle(295, 93, 85, 53), CombineMode.Intersect);
            body.Paint(g, new Rectangle(Point.Empty, panel.Size), panel with { X = w }, scale);
            g.Restore(state);
            return;
        }
        var gesture = (Gesture)frame.Column;
        if (!frame.Reacting || gesture is not (Gesture.Horn or Gesture.Tail)) LiftHand(g, body, panel, left, scale);
        g.CompositingMode = CompositingMode.SourceOver;
        if (frame.Reacting) React(g, gesture, left, body, panel, action, scale);
        else Wave(g, action, left, frame.Column == 4, scale);
        g.Restore(state);
    }

    // The free hand rests on the far knee. Reveal the matching folds from
    // the same skirt, keeping the supporting palm and the two shoes intact.
    private static void LiftHand(Graphics g, Texture body, Rectangle panel, bool left, float scale)
    {
        var knee = g.Save();
        Clip(g, left ? LeftHand : RightHand);
        g.CompositingMode = CompositingMode.SourceCopy;
        g.FillRectangle(Brushes.Transparent, new Rectangle(Point.Empty, panel.Size));
        using var shape = new GraphicsPath();
        shape.AddBeziers(left ? LeftKnee : RightKnee);
        shape.AddLine(left ? 483 : 245, 357, left ? 364 : 101, 357);
        shape.CloseFigure();

        var inside = g.Save();
        g.SetClip(shape, CombineMode.Intersect);
        var fabric = left ? new Rectangle(440, panel.Y + 317, 35, 32) : new Rectangle(107, 284, 106, 22);
        g.TranslateTransform(left ? 353 : 107, left ? 284 : 249);
        g.ScaleTransform(left ? 3.79f : 1, left ? 1.7f : 2.2f);
        body.Paint(g, new Rectangle(Point.Empty, fabric.Size), fabric, scale);
        g.Restore(inside);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        using var outline = new Pen(Color.FromArgb(27, 19, 42), 1.8f);
        g.DrawPath(outline, shape);
        g.Restore(knee);
    }

    private static void React(Graphics g, Gesture gesture, bool left, Texture body, Rectangle panel, Texture action, float scale)
    {
        bool first = (int)gesture < 8;
        // One-handed poses keep the near palm planted on the ledge.
        bool single = gesture is Gesture.Wink or Gesture.Toss or Gesture.Yawn or Gesture.Ear or Gesture.HighFive or Gesture.Hush;
        int w = action.Width / 4, h = action.Height / 2;
        int column = (int)gesture % 8;
        var cell = new Rectangle(column % 4 * w, column / 4 * h, w, h);
        var torso = g.Save();
        var head = g.Save();
        Clip(g, left ? HeadL : HeadR);
        g.CompositingMode = CompositingMode.SourceCopy;
        g.FillRectangle(Brushes.Transparent, new Rectangle(Point.Empty, panel.Size));
        g.Restore(head);
        g.CompositingMode = CompositingMode.SourceOver;
        if (!single)
            Back(g, gesture, left, body, panel, action, cell, scale);
        Clip(g, left ? BodyL : BodyR);
        float zoom = left ? (first ? 1.60f : 1.48f) : (first ? 1.65f : gesture == Gesture.Stretch ? 1.43f : 1.54f);
        g.TranslateTransform(left ? 285 : 328, left ? 359 : 320);
        g.RotateTransform(left ? -5 : 4);
        g.ScaleTransform(left ? -zoom : zoom, zoom);
        g.TranslateTransform(first ? -183 : -189, first ? -193 : gesture == Gesture.Stretch ? -220 : -210);
        Clip(g, GestureEdge(gesture));
        // The hair and the torso can share a tile. Use a single decode size
        // for that tile when the two layers meet at the shoulder.
        float detail = single ? zoom : first ? 1.65f : 1.54f;
        action.Paint(g, new Rectangle(Point.Empty, cell.Size), cell, scale * detail);
        g.Restore(torso);
        if (single)
        {
            var brace = g.Save();
            Clip(g, left ? BraceL : BraceR);
            body.Paint(g, new Rectangle(Point.Empty, panel.Size), panel, scale);
            g.Restore(brace);
        }
    }

    private static Point[] GestureEdge(Gesture gesture) => gesture switch
    {
        Gesture.Nap => NapEdge,
        Gesture.Toss => TossEdge,
        Gesture.Stretch => StretchEdge,
        Gesture.Wink => WinkEdge,
        Gesture.Wings => WingsEdge,
        Gesture.Pout or Gesture.Ear => PoutEdge,
        Gesture.HighFive => HighFiveEdge,
        Gesture.Tail => TailEdge,
        _ => RelaxedEdge,
    };

    // Fixed silhouettes in the two seated action sheets.
    private static readonly Point[] NapEdge =
    [
        new(78,0), new(292,0), new(286,176), new(227,208), new(196,238), new(143,222),
        new(126,192), new(129,164), new(132,149), new(144,131), new(124,125), new(116,124),
        new(122,117), new(136,110), new(130,96), new(121,91), new(105,88)
    ];
    private static readonly Point[] TossEdge =
    [
        new(90,0), new(306,0), new(306,232), new(149,215), new(128,180), new(126,154),
        new(134,130), new(113,114), new(108,109), new(110,105), new(135,104), new(123,98),
        new(99,96)
    ];
    private static readonly Point[] StretchEdge =
    [
        new(73,0), new(265,0), new(269,134), new(249,185), new(215,232), new(151,226),
        new(136,182), new(123,152), new(125,128), new(117,98), new(112,87), new(70,83)
    ];
    private static readonly Point[] WinkEdge =
    [
        new(95,0), new(321,0), new(320,228), new(133,240), new(143,184), new(141,160),
        new(126,162), new(112,172), new(98,175), new(88,174), new(88,163), new(95,138),
        new(99,130), new(106,117), new(116,112), new(119,98), new(130,91), new(132,77)
    ];
    private static readonly Point[] WingsEdge =
    [
        new(82,0), new(259,0), new(258,95), new(268,117), new(269,149), new(254,182),
        new(223,163), new(220,208), new(137,224), new(135,173), new(118,185), new(106,188),
        new(99,184), new(92,145), new(86,140), new(85,114), new(91,110), new(89,87)
    ];
    private static readonly Point[] PoutEdge =
    [
        new(90,0), new(270,0), new(256,194), new(216,203), new(177,229), new(135,219),
        new(127,195), new(118,205), new(111,207), new(103,194), new(100,153), new(95,135),
        new(103,119), new(113,116), new(118,104), new(132,100), new(111,99)
    ];
    private static readonly Point[] HighFiveEdge =
    [
        new(52,0), new(315,0), new(311,228), new(147,237), new(153,174), new(130,172),
        new(112,166), new(105,153), new(106,139), new(79,121), new(73,115), new(76,110),
        new(99,115), new(75,89)
    ];
    private static readonly Point[] TailEdge =
    [
        new(87,0), new(175,8), new(204,29), new(212,45), new(221,65), new(235,78),
        new(217,86), new(212,85), new(221,104), new(231,125), new(243,115), new(251,112),
        new(261,111), new(260,117), new(274,113), new(278,114), new(282,119), new(275,123),
        new(265,125), new(253,133), new(247,161), new(226,197), new(211,230), new(120,237),
        new(123,146), new(142,103), new(110,100)
    ];
    private static readonly Point[] RelaxedEdge =
    [
        new(90,0), new(253,0), new(260,82), new(254,116), new(251,146), new(242,163),
        new(234,175), new(225,189), new(221,196), new(133,226), new(131,201), new(127,192),
        new(126,170), new(124,159), new(130,148), new(137,128), new(142,106), new(140,96),
        new(118,102), new(106,98)
    ];
    private static readonly Point[] RaisedTail =
    [
        new(241,64), new(252,68), new(270,76), new(284,82), new(295,79), new(316,73),
        new(323,70), new(332,126), new(316,188), new(310,210), new(290,243), new(269,250),
        new(237,226), new(255,213), new(271,205), new(280,195), new(290,177), new(294,151),
        new(290,126), new(282,113), new(264,109), new(247,99), new(242,88)
    ];

    // Draw the locks hidden beneath the supporting arm before lifting both hands.
    private static void Back(Graphics g, Gesture gesture, bool left, Texture body, Rectangle panel, Texture action, Rectangle cell, float scale)
    {
        var back = g.Save();
        Clip(g, left ? BackL : BackR);
        g.CompositingMode = CompositingMode.SourceCopy;
        g.FillRectangle(Brushes.Transparent, new Rectangle(Point.Empty, panel.Size));
        g.CompositingMode = CompositingMode.SourceOver;
        if (left)
        {
            g.TranslateTransform(592, 48);
            g.ScaleTransform(-1, 1);
        }
        bool first = (int)gesture < 8;
        var source = new Rectangle(cell.Width, 0, cell.Width, cell.Height);
        var hair = g.Save();
        g.TranslateTransform(left ? 301 : 308, 235);
        g.RotateTransform(30);
        g.ScaleTransform(-2.75f, 1.44f);
        g.TranslateTransform(first ? -134 : -144, first ? -172 : -182);
        Clip(g, first ? HairA : HairB);
        action.Paint(g, new Rectangle(Point.Empty, source.Size), source, scale * (first ? 1.65f : 1.54f));
        g.Restore(hair);
        if (gesture == Gesture.Tail)
        {
            g.TranslateTransform(left ? 339 : 356, 456);
            g.ScaleTransform(2.25f, 1.47f);
            g.TranslateTransform(-228, -241);
            Clip(g, RaisedTail);
            action.Paint(g, new Rectangle(Point.Empty, cell.Size), cell, scale * 1.65f);
        }
        else
        {
            g.TranslateTransform(left ? 387 : 405, 436);
            g.RotateTransform(13);
            g.ScaleTransform(1.31f, 1.04f);
            g.TranslateTransform(-480, -461);
            Clip(g, Tail);
            body.Paint(g, new Rectangle(Point.Empty, panel.Size), panel with { Y = 0 }, scale);
        }
        g.Restore(back);
    }
    private static readonly Point[] HairA =
    [
        new(1,91),new(108,93),new(120,102),new(142,99),new(129,157),new(141,191),new(106,212),new(73,249),new(69,266),new(26,280),new(2,271)
    ];
    private static readonly Point[] HairB =
    [
        new(1,92),new(111,100),new(146,103),new(132,122),new(129,155),new(144,212),new(94,244),new(73,281),new(61,292),new(52,299),new(33,298),new(17,291),new(2,275)
    ];
    private static readonly Point[] Tail =
    [
        new(448,308),new(454,313),new(462,322),new(474,330),new(488,335),new(510,340),new(522,351),
        new(525,358),new(527,344),new(532,336),new(549,322),new(568,308),new(575,291),new(570,280),
        new(592,279),new(592,478),new(531,486),new(495,482),new(475,470),new(494,461),new(510,452),
        new(521,438),new(527,419),new(515,396),new(491,385),new(469,376),new(451,354)
    ];
    private static readonly Point[] HeadR =
    [
        new(200,0),new(433,0),new(456,85),new(475,103),new(476,133),new(441,138),new(390,136),
        new(368,131),new(319,150),new(298,173),new(242,182),new(213,163)
    ];
    private static readonly Point[] HeadL =
    [
        new(114,0),new(387,0),new(389,231),new(327,215),new(265,192),new(207,169),new(176,201),new(166,203),new(153,208),new(146,213),new(139,206),new(130,204),new(109,211),new(101,172)
    ];
    private static readonly Point[] BodyL =
    [
        new(90,0),new(517,0),new(516,187),new(463,285),new(420,287),new(386,309),new(358,325),new(345,336),new(321,357),
        new(267,362),new(212,362),new(155,343),new(115,337)
    ];
    private static readonly Point[] BodyR =
    [
        new(117,0),new(510,0),new(533,182),new(510,256),new(449,293),new(417,329),
        new(372,325),new(303,319),new(268,304),new(234,290),new(202,282),new(153,249),new(110,259)
    ];
    private static readonly Point[] BraceL =
    [
        new(189,321),new(197,312),new(224,323),new(228,338),new(228,370),new(165,370),new(172,354)
    ];
    private static readonly Point[] BraceR =
    [
        new(386,276),new(415,275),new(428,284),new(456,329),new(410,372),new(384,313),new(381,280)
    ];
    private static readonly Point[] BackL =
    [
        new(0,122),new(211,123),new(241,245),new(244,302),new(252,362),new(229,389),new(214,404),new(212,432),new(197,465),new(188,497),new(187,511),new(182,525),new(181,538),new(186,547),new(186,575),
        new(42,578),new(0,577)
    ];
    private static readonly Point[] BackR =
    [
        new(365,94),new(592,98),new(592,532),new(433,534),new(438,493),new(427,448),new(414,417),new(392,379),new(374,347),new(365,339)
    ];
    private static void Wave(Graphics g, Texture action, bool left, bool outer, float scale)
    {
        int w = action.Width / 2, h = action.Height / 2;
        var cell = new Rectangle(outer ? w : 0, h, w, h);
        float zoom = left ? .95f : 1;
        Clip(g, left ? LeftArm : RightArm);
        g.TranslateTransform(left ? 323 : 271, left ? 294 : 256);
        g.ScaleTransform(left ? -zoom : zoom, zoom);
        g.TranslateTransform(outer ? -201 : -217, outer ? -226 : -244);
        Clip(g, outer ? WaveOut : WaveIn);
        action.Paint(g, new Rectangle(Point.Empty, cell.Size), cell, scale * zoom);
    }

    private static void Clip(Graphics g, Point[] shape)
    {
        using var path = new GraphicsPath();
        path.AddPolygon(shape);
        g.SetClip(path, CombineMode.Intersect);
    }

    // Perch coordinates (592 x 592) except for the two Seat sleeves (508 x 710).
    private static readonly Point[] RightKnee =
    [
        new(101,298), new(125,250), new(148,244), new(177,258),
        new(206,272), new(224,292), new(245,311)
    ];
    private static readonly Point[] LeftKnee =
    [
        new(364,331), new(397,285), new(420,280), new(439,290),
        new(458,299), new(465,303), new(483,334)
    ];
    private static readonly Point[] RightArm =
    [
        new(48,95), new(276,95), new(267,229), new(260,243), new(260,256), new(265,268), new(279,277),
        new(298,282), new(294,380), new(48,380)
    ];
    private static readonly Point[] LeftArm =
    [
        new(308,100), new(493,100), new(493,400), new(302,400), new(302,327), new(326,319), new(336,311),
        new(339,297), new(331,281)
    ];
    private static readonly Point[] RightHand =
    [
        new(90,212), new(219,210), new(245,245), new(252,269), new(250,292), new(205,284), new(179,262),
        new(159,257), new(136,265), new(123,281), new(107,285)
    ];
    private static readonly Point[] LeftHand =
    [
        new(348,261), new(410,243), new(483,255), new(482,326), new(466,318), new(452,301), new(435,297),
        new(418,292), new(401,301), new(385,308), new(363,320), new(347,310)
    ];
    private static readonly Point[] WaveIn =
    [
        new(167,159), new(169,155), new(174,156), new(171,152), new(174,149), new(180,150), new(187,161),
        new(183,153), new(184,149), new(188,149), new(194,154), new(201,171), new(201,165), new(204,162),
        new(208,164), new(212,176), new(214,186), new(211,204), new(218,210), new(219,236), new(231,257),
        new(218,265), new(212,294), new(201,305), new(195,312), new(187,312), new(175,295), new(173,278),
        new(177,247), new(170,239), new(175,221), new(175,209), new(187,204), new(179,194), new(163,171),
        new(168,168), new(178,178)
    ];
    private static readonly Point[] WaveOut =
    [
        new(42,166), new(48,159), new(61,163), new(55,155), new(58,150), new(67,152), new(84,164),
        new(88,159), new(93,163), new(104,178), new(109,192), new(117,194), new(128,204), new(136,221),
        new(159,239), new(178,249), new(173,233), new(185,217), new(199,212), new(216,239), new(208,253),
        new(193,267), new(177,287), new(168,289), new(147,277), new(111,247), new(100,246), new(88,234),
        new(82,226), new(83,216), new(70,204), new(38,191), new(40,186), new(54,185), new(40,175),
        new(43,168)
    ];
}
