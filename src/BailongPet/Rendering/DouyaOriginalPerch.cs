using System.Drawing.Drawing2D;

namespace BailongPet;

internal static class DouyaOriginalPerch
{
    internal static void Draw(Graphics g, Cel frame, Texture body, Texture action, RectangleF bounds, int depth)
    {
        bool left = frame.Side == Wall.Left;
        int w = body.Width / 2, h = body.Height / 2;
        var panel = new Rectangle(0, left ? h : 0, w, h);
        float scale = bounds.Height / h;
        int index = frame.Column;
        bool wave = !frame.Reacting && index is 3 or 4;
        bool blink = !frame.Reacting && index == 2;

        if (wave || frame.Reacting && Poses[index].Arm.Length > 0)
        {
            var state = g.Save();
            using var canvas = g.Transform;
            g.TranslateTransform(bounds.X, bounds.Y);
            g.ScaleTransform(scale, scale);
            g.CompositingMode = CompositingMode.SourceOver;
            if (wave) Wave(g, action, left, index == 4, scale);
            else Gesture(g, action, left, index, scale);
            UncoverDoll(g, body, panel, left, scale);

            // Sample the lower body in exactly the idle canvas coordinates.
            Clip(g, left ? LeftHug : RightHug, CombineMode.Exclude);
            g.Transform = canvas;
            body.Paint(g, bounds, panel);
            g.Restore(state);
        }
        else body.Paint(g, bounds, panel);

        if (blink || frame.Reacting)
        {
            var state = g.Save();
            g.TranslateTransform(bounds.X, bounds.Y);
            g.ScaleTransform(scale, scale);
            g.CompositingMode = CompositingMode.SourceOver;
            if (blink || index == 6) Blink(g, body, panel, left, scale);
            if (frame.Reacting) Expression(g, action, left, index, scale);
            g.Restore(state);
        }

        if (depth > 0 && depth < (left ? 152 : 127) * scale)
            Lift(g, body, panel, left, bounds, depth / scale);
    }

    private static void Blink(Graphics g, Texture body, Rectangle panel, bool left, float scale)
    {
        var state = g.Save();
        using var eyes = new GraphicsPath();
        if (left) { eyes.AddEllipse(216, 89, 78, 52); eyes.AddEllipse(259, 175, 67, 52); }
        else { eyes.AddEllipse(259, 81, 81, 51); eyes.AddEllipse(211, 161, 69, 52); }
        g.SetClip(eyes, CombineMode.Intersect);
        g.TranslateTransform(left ? -8 : 31, left ? 0 : -3);
        body.Paint(g, new Rectangle(Point.Empty, panel.Size),
            new Rectangle(panel.Width, panel.Y, panel.Width, panel.Height), scale);
        g.Restore(state);
    }

    // The far arm lifts off the plush. Only this limb changes direction, so the
    // asymmetric hair, badge, socks and resting palm keep their painted sides.
    private static void Gesture(Graphics g, Texture action, bool left, int index, float scale, bool front = false)
    {
        var state = g.Save();
        ref readonly var pose = ref Poses[index];
        if (index is 8 or 10 or 12 or 15)
        {
            FaceOrigin(g, left);
            g.RotateTransform(pose.Turn);
            g.ScaleTransform(1.105f, 1.105f);
        }
        else
        {
            g.TranslateTransform(left ? 350 : 193, left ? 195 : 182);
            g.ScaleTransform(left ? 1.19f : -1.19f, 1.19f);
            g.RotateTransform(pose.ArmTurn);
        }
        g.TranslateTransform(-pose.ArmX, -pose.ArmY);
        Clip(g, front ? Finger : pose.Arm);
        Tile(g, action, index, scale);
        g.Restore(state);
    }

    private static void FaceOrigin(Graphics g, bool left)
    {
        g.TranslateTransform(left ? 254 : 300, left ? 116 : 106);
        g.ScaleTransform(left ? -1 : 1, 1);
    }

    private static void Expression(Graphics g, Texture action, bool left, int index, float scale)
    {
        ref readonly var pose = ref Poses[index];
        if (index != 12)
        {
            var face = g.Save();
            FaceOrigin(g, left);
            using var eyes = new GraphicsPath();
            eyes.AddPolygon(LeftEye);
            eyes.AddPolygon(RightEye);
            // A yawn or a quiet gesture has fingers directly across the mouth.
            if (index == 8) eyes.AddEllipse(-8, 17, 29, 22);
            g.SetClip(eyes, CombineMode.Intersect);
            g.RotateTransform(pose.Turn);
            g.ScaleTransform(1.105f, 1.105f);
            g.TranslateTransform(-pose.EyeX, -pose.EyeY);
            Tile(g, action, index, scale);
            g.Restore(face);

            if (index != 8)
            {
                var mouth = g.Save();
                FaceOrigin(g, left);
                g.TranslateTransform(7, 27);
                using var lips = new GraphicsPath();
                lips.AddEllipse(-14, -10, 27, 22);
                g.SetClip(lips, CombineMode.Intersect);
                g.RotateTransform(pose.Turn);
                g.ScaleTransform(1.064f, 1.064f);
                g.TranslateTransform(-pose.MouthX, -pose.MouthY);
                Tile(g, action, index, scale);
                g.Restore(mouth);
            }
        }

        if (index == 3) Gesture(g, action, left, index, scale, front: true);
        if (index is not (8 or 12 or 15)) return;
        Clip(g, left ? LeftDoll : RightDoll, CombineMode.Exclude);
        FaceOrigin(g, left);
        g.RotateTransform(pose.Turn);
        g.ScaleTransform(1.105f, 1.105f);
        g.TranslateTransform(-pose.EyeX, -pose.EyeY);
        if (index == 15)
        {
            g.TranslateTransform(174, 123);
            g.RotateTransform(22);
            g.TranslateTransform(-174, -123);
        }
        Clip(g, index == 8 ? Yawn : index == 12 ? Peek : Quiet);
        Tile(g, action, index, scale);
    }

    // Keep all layers of one gesture in the same native texture scale bucket.
    private static void Tile(Graphics g, Texture action, int index, float scale)
    {
        int w = action.Width / 4, h = action.Height / 2;
        action.Paint(g, new Rectangle(0, 0, w, h),
            new Rectangle(index % 4 * w, index % 8 / 4 * h, w, h), 1.19f * scale);
    }

    // The rotated outline follows y = heel.X * sin(a) + heel.Y * cos(a).
    // Both the toe and heel must clear the bottom of a shallow taskbar.
    private static float KneeAngle(bool left, float room)
    {
        float height = room + (left ? 91 : 100) - 2;
        float Reach(float x, float y) => MathF.Atan2(x, y) +
            MathF.Acos(MathF.Min(1, height / MathF.Sqrt(x * x + y * y)));
        return left ? -MathF.Max(Reach(17,240), Reach(59,215)) : MathF.Max(Reach(23,222), Reach(55,204));
    }

    // Move one complete shin around the painted knee. The rear foot and hand
    // stay on the taskbar. Under the shin, extend the existing skirt, band and lap.
    private static void Lift(Graphics g, Texture body, Rectangle panel, bool left, RectangleF bounds, float room)
    {
        var state = g.Save();
        float scale = bounds.Height / panel.Height;
        var cell = new Rectangle(Point.Empty, panel.Size);
        g.TranslateTransform(bounds.X, bounds.Y);
        g.ScaleTransform(scale, scale);

        var gap = g.Save();
        Clip(g, left ? LeftCut : RightCut);
        g.CompositingMode = CompositingMode.SourceCopy;
        g.FillRectangle(Brushes.Transparent, cell);
        var skirt = g.Save();
        Clip(g, left ? LeftCloth : RightCloth);
        g.TranslateTransform(left ? 319 : 205, 0);
        g.ScaleTransform(-2, 1);
        g.TranslateTransform(left ? -344 : -190, 0);
        body.Paint(g, cell, panel, scale);
        g.Restore(skirt);

        Clip(g, left ? LeftLap : RightLap);
        var stripe = g.Save();
        int seam = left ? 456 : 478;
        g.SetClip(new Rectangle(152, 0, 214, seam), CombineMode.Intersect);
        g.TranslateTransform(left ? 267 : 261, 0);
        g.ScaleTransform(left ? -1.9f : -1.39f, 1);
        g.TranslateTransform(left ? -267 : -261, 0);
        body.Paint(g, cell, panel, scale);
        g.Restore(stripe);

        g.SetClip(new Rectangle(152, seam, 214, 35), CombineMode.Intersect);
        g.CompositingMode = CompositingMode.SourceOver;
        using var lowerThigh = left ? new Matrix(2, -.35f, 0, 1, -215, 82.6f) :
                                      new Matrix(2, .2f, 0, 1, -321, -60.6f);
        g.MultiplyTransform(lowerThigh);
        body.Paint(g, cell, panel, scale);
        g.Restore(gap);

        int x = left ? 303 : 220, y = left ? 382 : 398;
        g.TranslateTransform(x, y);
        g.RotateTransform(KneeAngle(left, room) * (180 / MathF.PI));
        g.TranslateTransform(-x, -y);
        Clip(g, left ? LeftShin : RightShin);
        g.CompositingMode = CompositingMode.SourceOver;
        body.Paint(g, cell, panel, scale);
        g.Restore(state);
    }

    // The hugging arm moves behind the doll to wave. Continue the doll's hair
    // under the lifted fingers with a reflected strip from the same frame.
    private static void UncoverDoll(Graphics g, Texture body, Rectangle panel, bool left, float scale)
    {
        var state = g.Save();
        Clip(g, left ? LeftHair : RightHair);
        g.TranslateTransform(left ? 341 : 194, left ? 218 : 208);
        using var lockOfHair = new Matrix(2.25f, 0, left ? 1.125f : -1.0575f, -2.3f, 0, 0);
        g.MultiplyTransform(lockOfHair);
        g.TranslateTransform(left ? -343 : -193, left ? -218 : -208);
        body.Paint(g, new Rectangle(Point.Empty, panel.Size), panel, scale);
        g.Restore(state);
    }

    private static void Wave(Graphics g, Texture action, bool left, bool open, float scale)
    {
        const float armScale = .94f;
        int w = action.Width / 2, h = action.Height / 2;
        var cell = new Rectangle(0, 0, w, h);
        var state = g.Save();
        g.TranslateTransform(left ? 350 : 193, left ? 195 : 182);
        g.ScaleTransform(left ? armScale : -armScale, armScale);
        g.RotateTransform(open ? -11 : -32);
        g.TranslateTransform(-390, -206);

        // Both poses share the outer shoulder. The bent sleeve and palm
        // pivot together at the elbow, with the front knee drawn over them.
        var upper = g.Save();
        Clip(g, open ? Open : Shoulder);
        action.Paint(g, cell, new Rectangle(w, h, w, h), armScale * scale);
        g.Restore(upper);
        if (!open)
        {
            g.TranslateTransform(412, 350);
            g.RotateTransform(29);
            g.TranslateTransform(-407, -337);
            Clip(g, Close);
            action.Paint(g, cell, new Rectangle(0, h, w, h), armScale * scale);
        }
        g.Restore(state);
    }

    private static void Clip(Graphics g, Point[] shape, CombineMode mode = CombineMode.Intersect)
    {
        using var path = new GraphicsPath();
        path.AddPolygon(shape);
        g.SetClip(path, mode);
    }

    // The first eight gestures are in 410 × 470 SitA cells, the rest in 376 × 468 SitB cells.
    private readonly record struct ActionPose(int EyeX, int EyeY, int Turn, int MouthX, int MouthY,
        float ArmX, float ArmY, int ArmTurn, Point[] Arm);
    private static readonly ActionPose[] Poses =
    [
        new(209,96,1, 218,121, 267,172,-26, // Horn
        [
            new(252,163), new(261,154), new(277,151), new(291,155), new(302,148), new(307,130),
            new(306,105), new(287,104), new(294,98), new(289,87), new(288,65), new(280,55),
            new(269,51), new(268,45), new(274,46), new(269,40), new(269,35), new(274,36), new(268,32),
            new(268,28), new(275,30), new(277,26), new(291,33), new(302,48), new(305,58), new(306,83),
            new(314,91), new(326,113), new(364,126), new(382,163), new(362,207), new(340,223),
            new(306,218), new(290,199), new(268,198)
        ]),
        new(203,106,5, 211,125, 246,177,14, // Pat
        [
            new(241,170), new(246,181), new(254,190), new(266,185), new(277,185), new(289,188), new(293,194),
            new(298,202), new(305,226), new(300,252), new(285,280), new(271,284), new(263,278),
            new(247,237), new(232,227), new(226,210), new(219,177), new(219,165), new(218,148),
            new(237,126), new(237,116), new(246,107), new(251,107), new(259,120), new(257,137),
            new(236,157), new(243,170)
        ]),
        new(197,99,1, 208,124, 244,183,22, // Wink
        [
            new(269,189), new(278,188), new(294,191),
            new(301,194), new(302,201), new(310,209), new(311,219), new(320,240), new(319,248), new(302,274), new(285,283), new(265,276),
            new(245,238), new(257,222), new(248,190), new(243,186), new(240,177), new(231,158),
            new(231,135), new(235,130), new(240,136), new(249,102), new(253,99), new(256,101),
            new(254,108), new(252,128), new(270,103), new(275,102), new(278,106), new(263,129),
            new(267,136), new(270,141), new(269,149), new(260,161), new(260,168), new(263,170), new(267,183)
        ]),
        new(194,99,2, 201,127, 268.5f,188,-25, // Pout
        [
            new(245,161), new(259,151), new(269,152), new(249,147), new(247,137), new(259,130),
            new(231,122), new(232,119), new(242,121), new(253,123), new(264,126), new(287,140), new(298,158),
            new(304,179), new(311,184), new(320,195), new(360,210), new(360,257), new(331,288), new(306,278), new(291,271),
            new(278,263), new(268,218), new(264,199)
        ]),
        new(189,98,3, 200,124, 257,168,-6, // Wings
        [
            new(238,165), new(253,145), new(264,142), new(286,151), new(335,157), new(363,130),
            new(384,127), new(357,154), new(396,167), new(409,170), new(407,218),
            new(376,221), new(390,278), new(378,313), new(336,294), new(297,269), new(282,250),
            new(274,216), new(261,198), new(252,187)
        ]),
        new(182,86,8, 197,108, 265,173,-10, // Tail
        [
            new(235,152), new(254,148), new(263,150), new(277,166), new(284,191), new(290,196), new(300,207),
            new(308,176), new(311,163), new(316,154), new(330,145), new(338,127), new(343,130),
            new(345,138), new(347,129), new(352,124), new(355,122), new(356,128), new(360,124),
            new(364,122), new(366,124), new(365,129), new(371,128), new(375,126), new(377,128),
            new(372,130), new(366,136), new(362,144), new(354,153), new(342,161), new(332,169), new(323,209), new(346,257), new(334,290), new(322,298), new(309,300), new(297,285), new(287,282), new(273,269), new(267,237), new(270,206)
        ]),
        new(197,105,4, 208,126, 0,0,0, []), // Cuddle
        new(195,99,5, 206,124, 267,178,-9, // Toss
        [
            new(246,154), new(271,153), new(283,166), new(298,196), new(304,199), new(313,174),
            new(316,170), new(319,156), new(330,148), new(337,144), new(333,135), new(341,142),
            new(337,135), new(330,134), new(343,110), new(342,84), new(344,82), new(356,97),
            new(386,113), new(376,135), new(394,137), new(394,149), new(365,171), new(336,177),
            new(330,209), new(352,248), new(337,279), new(303,295), new(270,270), new(267,240), new(276,208)
        ]),
        new(188,89,0, 194,114, 219,109,0, // Yawn
        [
            new(120,168), new(129,151), new(132,176), new(121,192), new(132,223), new(148,244),
            new(122,267), new(96,267), new(79,229), new(89,201), new(110,181)
        ]),
        new(179,112,6, 190,132, 0,0,0, []), // Nap
        new(199,95,-2, 206,119, 199,95,0, // Stretch
        [
            new(164,179), new(151,177), new(137,161), new(122,151), new(96,120), new(79,46),
            new(134,17), new(151,23), new(188,4), new(215,3), new(226,9), new(227,16),
            new(202,21), new(161,39), new(150,51), new(136,71), new(131,100),
            new(144,123), new(182,146)
        ]),
        new(176,96,3, 184,120, 245,166,-6, // Ear
        [
            new(232,144), new(223,124), new(223,116), new(230,99), new(221,98), new(221,92),
            new(217,92), new(219,86), new(226,77), new(236,80), new(245,96), new(241,121),
            new(248,132), new(262,151), new(275,161), new(296,195), new(296,224),
            new(287,243), new(270,249), new(242,240), new(240,218), new(232,194), new(237,165)
        ]),
        new(180,96,1, 187,122, 213,116,0, // Peek
        [
            new(118,156), new(128,160), new(143,168), new(149,193), new(142,231), new(114,255),
            new(91,252), new(76,219), new(95,179)
        ]),
        new(160,95,2, 170,119, 221,165,1, // HighFive
        [
            new(210,154), new(222,146), new(232,149), new(210,128), new(211,123), new(218,121),
            new(232,131), new(239,135), new(243,132), new(246,125), new(251,93), new(256,84),
            new(261,85), new(262,94), new(258,122), new(262,123), new(283,91), new(288,91),
            new(290,95), new(273,130), new(303,110), new(310,113), new(309,117),
            new(282,140), new(309,140), new(311,145), new(307,148), new(283,154),
            new(279,161), new(286,179), new(279,199), new(265,213), new(250,217),
            new(238,214), new(229,203), new(219,190), new(215,176)
        ]),
        new(173,92,6, 184,114, 228,186,31, // Laugh
        [
            new(236,170), new(222,151), new(223,136), new(219,132), new(222,126), new(234,118),
            new(244,116), new(252,127), new(244,147), new(246,156), new(253,161), new(259,174),
            new(267,175), new(271,181), new(279,184), new(294,198), new(295,215), new(300,228), new(292,245), new(278,258),
            new(260,257), new(241,245), new(238,222), new(245,202)
        ]),
        new(175,98,2, 186,127, 215,118,0, // Hush
        [
            new(111,201), new(116,173), new(128,155), new(141,151), new(167,155),
            new(151,188), new(140,216), new(143,240), new(128,260), new(106,278),
            new(85,269), new(84,244), new(98,219)
        ])
    ];

    private static readonly Point[] RightDoll =
    [
        new(170,196), new(177,174), new(191,153), new(207,143), new(222,138), new(243,138),
        new(264,145), new(281,161), new(289,180), new(287,197), new(242,237), new(193,224)
    ];

    private static readonly Point[] LeftDoll = Array.ConvertAll(RightDoll, p => new Point(545 - p.X, 16 + p.Y));
    private static readonly Point[] Yawn =
    [
        new(120,198), new(128,176), new(136,159), new(141,124), new(145,123), new(150,136),
        new(170,111), new(176,110), new(175,117), new(182,113), new(187,117), new(188,124), new(171,144),
        new(187,137), new(187,141), new(159,169), new(150,181), new(151,187), new(130,209)
    ];
    private static readonly Point[] Peek =
    [
        new(119,161), new(138,130), new(137,106), new(141,85), new(145,86), new(148,81),
        new(151,81), new(157,77), new(161,71), new(167,70), new(171,68), new(176,73),
        new(174,82), new(177,83), new(179,87), new(166,118), new(163,127), new(154,142), new(141,178)
    ];
    private static readonly Point[] Quiet =
    [
        new(137,187), new(155,173), new(168,152), new(170,129), new(168,125), new(171,122),
        new(176,124), new(177,132), new(176,155), new(188,155), new(193,167), new(185,180),
        new(173,191), new(156,201)
    ];

    private static readonly Point[] Finger =
    [
        new(248,141), new(259,130), new(231,122), new(232,119), new(242,121), new(253,123), new(264,126),
        new(287,140), new(298,158), new(304,179), new(313,200), new(309,215), new(300,229),
        new(289,185), new(278,169), new(273,162), new(263,159), new(251,153)
    ];

    private static readonly Point[] LeftEye =
    [
        new(-40,0), new(-32,-5), new(-19,-4), new(-12,0), new(-5,2), new(-6,12),
        new(-17,18), new(-29,18), new(-36,14), new(-40,10)
    ];
    private static readonly Point[] RightEye =
    [
        new(2,-17), new(12,-21), new(21,-21), new(32,-19), new(39,-15), new(39,-7),
        new(28,3), new(14,8), new(2,4)
    ];

    // 558 × 628 Perch coordinates.
    private static readonly Point[] RightCut =
    [
        new(193,402), new(205,395), new(243,396), new(251,414), new(258,437), new(261,454), new(261,476), new(267,481), new(274,490), new(265,504),
        new(287,537), new(287,628), new(175,628), new(175,511), new(210,498), new(205,480), new(196,442), new(192,410)
    ];
    private static readonly Point[] LeftCut =
    [
        new(334,385), new(318,379), new(283,383), new(276,406), new(269,431), new(267,453), new(261,461), new(256,470),
        new(268,480), new(232,531), new(232,628), new(360,628), new(360,486), new(320,478), new(327,450), new(331,420)
    ];
    private static readonly Point[] RightShin =
    [
        new(191,397), new(193,386), new(201,375), new(211,369), new(221,369), new(230,373),
        new(242,390), new(245,411), new(253,429), new(258,450), new(259,484),
        new(270,518), new(290,559), new(290,628), new(170,628), new(170,522), new(215,506),
        new(208,483), new(200,447), new(194,419)
    ];
    private static readonly Point[] LeftShin =
    [
        new(334,382), new(331,371), new(326,363), new(319,357), new(310,355), new(299,357),
        new(291,360), new(284,371), new(284,399), new(277,421), new(272,438), new(270,457), new(270,475),
        new(232,499), new(232,628), new(362,628), new(362,492), new(314,484), new(321,452), new(328,420)
    ];
    private static readonly Point[] RightCloth =
    [
        new(183,400), new(242,406), new(281,472), new(270,488), new(242,490), new(229,486), new(217,486), new(195,490), new(186,445)
    ];
    private static readonly Point[] LeftCloth =
    [
        new(271,379), new(335,387), new(350,477), new(320,478), new(303,474), new(293,472), new(282,467), new(268,470)
    ];
    private static readonly Point[] RightLap =
    [
        new(209,394), new(242,386), new(281,401), new(283,492), new(261,492), new(238,490), new(220,478), new(216,465)
    ];
    private static readonly Point[] LeftLap =
    [
        new(318,382), new(256,386), new(248,474), new(287,474), new(311,460), new(315,448), new(317,442)
    ];
    private static readonly Point[] LeftHair =
    [
        new(286,242), new(321,226), new(357,202), new(357,221), new(352,240), new(342,255),
        new(328,270), new(307,274), new(289,263)
    ];
    private static readonly Point[] RightHair =
    [
        new(175,191), new(221,211), new(253,237), new(235,268), new(203,259), new(188,239), new(180,217), new(177,203)
    ];
    private static readonly Point[] RightHug =
    [
        new(126,170), new(174,186), new(176,201), new(181,208), new(193,213), new(208,217), new(222,220), new(236,234),
        new(241,247), new(239,256), new(220,262), new(201,253), new(181,241), new(170,239),
        new(160,240), new(151,248), new(145,259), new(121,255)
    ];
    private static readonly Point[] LeftHug =
    [
        new(408,184), new(359,190), new(356,222), new(345,221), new(332,223), new(319,228), new(310,235),
        new(298,248), new(296,263), new(309,270), new(329,269), new(347,254),
        new(364,244), new(376,244), new(385,247), new(394,255), new(409,257)
    ];

    // 554 × 626 Seat coordinates.
    private static readonly Point[] Shoulder =
    [
        new(364,205), new(391,201), new(409,216), new(417,253), new(412,272), new(404,319),
        new(402,334), new(375,347), new(378,332), new(389,302), new(388,270), new(370,237)
    ];
    private static readonly Point[] Open =
    [
        new(364,205), new(391,201), new(409,216), new(419,255), new(421,243), new(418,240),
        new(419,229), new(422,226), new(418,219), new(413,209), new(413,176), new(409,164),
        new(411,160), new(418,164), new(423,174), new(425,185), new(431,182), new(450,137),
        new(453,138), new(447,173), new(472,136), new(477,137), new(475,146), new(457,178),
        new(488,148), new(491,152), new(489,159), new(464,188), new(494,175), new(498,181),
        new(468,199), new(448,223), new(450,230), new(450,244), new(447,246), new(448,284),
        new(466,320), new(458,348), new(437,374), new(423,385), new(405,381), new(387,369), new(375,359),
        new(378,332), new(389,302), new(388,270), new(370,237)
    ];
    private static readonly Point[] Close =
    [
        new(364,202), new(383,177), new(384,154), new(373,133),
        new(369,134), new(368,138), new(359,141), new(357,149), new(361,160), new(358,170),
        new(340,194), new(345,218), new(343,222), new(348,234), new(352,233), new(378,295),
        new(365,341), new(387,354), new(404,363), new(419,369), new(431,362), new(443,339),
        new(455,316), new(454,303), new(452,292), new(442,275), new(428,269), new(397,246), new(392,247), new(377,218), new(369,207)
    ];
}
