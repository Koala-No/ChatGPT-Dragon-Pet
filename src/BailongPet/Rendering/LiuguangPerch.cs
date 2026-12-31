using System.Drawing.Drawing2D;

namespace BailongPet;

// The perch keeps the load-bearing knee, skirt and dangling shoe throughout
// a sequence. Borrow only the wrists and expressions from each action cell.
internal static class LiuguangPerch
{
    internal static void Draw(Graphics g, Cel frame, Texture body, Texture action, SeatFrame seat, RectangleF bounds)
    {
        bool left = seat.Index >= 2;
        // 0–15 are Gesture indices. The last two are the in/out wave cels.
        int pose = frame.Reacting ? frame.Column : frame.Column - 3 + 16;
        int columns = frame.Reacting ? 4 : 2;
        int index = frame.Reacting ? frame.Column % 8 : frame.Column - 1;
        int w = action.Width / columns, h = action.Height / 2;
        var source = new Rectangle(index % columns * w, index / columns * h, w, h);
        float scale = bounds.Height / seat.Height;
        // All facial and hand layers in a cel share the same decoder bucket.
        float detail = scale * (frame.Reacting ? 1.48f : .98f);
        var state = g.Save();
        g.TranslateTransform(bounds.X, bounds.Y);
        g.ScaleTransform(scale, scale);
        bool closed = pose is 1 or 4 or 7 or 8 or 9 or 10 or 14;
        int row = left ? seat.Height : 0;
        var baseCell = new Rectangle(closed ? seat.Width : 0, row, seat.Width, seat.Height);
        var full = new Rectangle(0, 0, seat.Width, seat.Height);
        bool lift = pose is 1 or 4 or 6 or 9 or 10 or 12 or 14 || (!left && pose is 0 or 11);
        body.Paint(g, full, baseCell, scale);
        g.CompositingMode = CompositingMode.SourceOver;
        int cx = left ? 325 : 258;
        int cy = left ? 287 : 302;
        if (pose == 2)
        {
            var eyelid = g.Save();
            g.SetClip(new Rectangle(cx + 6, cy - 76, 113, 72), CombineMode.Intersect);
            body.Paint(g, full, new Rectangle(seat.Width, row, seat.Width, seat.Height), scale);
            g.Restore(eyelid);
        }
        if (lift) DrawHairLock(g, left, scale, body, full);
        if (pose is 1 or 2 or 3 or 4 or 7 or 8 or 10 or 13 or 14 or 17)
        {
            var (mx, my, rx, ry) = pose switch
            {
                1 => (193, 195, 12, 10),
                2 => (196, 194, 12, 8),
                3 => (194, 195, 12, 6),
                4 => (198, 192, 12, 10),
                7 => (193, 192, 11, 6),
                8 => (186, 196, 12, 12),
                10 => (185, 189, 14, 11),
                13 => (186, 197, 14, 11),
                14 => (186, 196, 13, 11),
                17 => (253, 263, 14, 12),
                _ => throw new ArgumentOutOfRangeException(nameof(frame))
            };
            float ratio = pose == 17 ? .96f : 1.23f;
            var mouth = g.Save();
            g.TranslateTransform(cx, cy - 1);
            g.ScaleTransform(ratio, ratio);
            g.TranslateTransform(-mx, -my);
            using var path = new GraphicsPath();
            path.AddEllipse(mx - rx, my - ry, 2 * rx, 2 * ry);
            g.SetClip(path, CombineMode.Intersect);
            action.Paint(g, new Rectangle(0, 0, w, h), source, detail);
            g.Restore(mouth);
        }
        if (pose != 3)
        {
            // Mirror a free hand only. The eyes, ear ornament and tail remain
            // on their authored sides.
            var (sx, sy, tx, ty, ratio, flip) = pose switch
            {
                0 => (254, 115, left ? 390 : 353, left ? 168 : 184, 1.48f, false),
                1 => (194, 210, cx, cy + 22, 1.19f, false),
                2 => (227, 220, left ? 337 : 224, cy + 36, 1.32f, !left),
                4 => (199, 215, cx, cy + 19, 1.28f, false),
                5 => (189, 235, left ? 336 : 233, cy + 47, 1.24f, left),
                6 => (196, 220, cx, cy + 41, 1.18f, false),
                7 => (169, 210, cx + (left ? 14 : -14), cy + 12, 1.31f, left),
                8 => (169, 207, cx + (left ? 8 : -8), cy + 9, 1.25f, left),
                9 => (168, 236, cx - 3, cy + 35, 1.15f, false),
                10 => (185, 222, cx, cy + 34, 1.21f, false),
                11 => (214, 230, left ? 333 : 293, cy + 48, 1.27f, false),
                12 => (186, 205, cx, cy + 15, 1.21f, false),
                13 => (212, 227, left ? 339 : 221, cy + 43, 1.29f, !left),
                14 => (186, 222, cx, cy + 37, 1.17f, false),
                15 => (183, 198, cx, cy + 4, 1.20f, left),
                16 => (284, 300, left ? 335 : 230, cy + 47, .98f, !left),
                17 => (284, 300, left ? 336 : 230, cy + 47, .97f, !left),
                _ => throw new ArgumentOutOfRangeException(nameof(frame))
            };
            g.TranslateTransform(tx, ty);
            if (pose == 0) g.RotateTransform(5);
            g.ScaleTransform(flip ? -ratio : ratio, ratio);
            g.TranslateTransform(-sx, -sy);
            if (pose is 0 or 11)
            {
                // The folded sleeve meets the far shoulder at the collar.
                g.SmoothingMode = SmoothingMode.AntiAlias;
                using var skin = new LinearGradientBrush(new Point(211, 223), new Point(221, 251),
                    Color.FromArgb(255, 229, 218), Color.FromArgb(238, 179, 184))
                { WrapMode = WrapMode.TileFlipXY };
                using var ink = new Pen(Color.FromArgb(54, 30, 48), 1.8f);
                using var shoulder = new GraphicsPath();
                if (pose == 0)
                {
                    shoulder.AddBezier(207, 220, 212, 217, 219, 214, 227, 213);
                    shoulder.AddLine(227, 213, 236, 231);
                    shoulder.AddBezier(236, 231, 222, 245, 215, 245, 209, 239);
                }
                else
                {
                    shoulder.AddBezier(202, 222, 216, 212, 229, 227, 234, 255);
                    shoulder.AddLine(234, 255, 217, 262);
                    shoulder.AddBezier(217, 262, 213, 250, 212, 244, 204, 244);
                }
                shoulder.CloseFigure();
                g.FillPath(skin, shoulder);
                g.DrawPath(ink, shoulder);
            }
            using var hand = new GraphicsPath();
            hand.AddPolygon(Hands[pose]);
            g.SetClip(hand, CombineMode.Intersect);
            action.Paint(g, new Rectangle(0, 0, w, h), source, detail);
        }
        g.Restore(state);
    }

    // When both arms lift, the sidelock falls across the space previously
    // occupied by the supporting sleeve. Sample the original hair highlights.
    private static void DrawHairLock(Graphics g, bool left, float scale, Texture body, Rectangle full)
    {
        var state = g.Save();
        g.SmoothingMode = SmoothingMode.AntiAlias;
        if (!left)
        {
            g.TranslateTransform(550, 4);
            g.ScaleTransform(-.967f, 1.035f);
        }
        using var root = new GraphicsPath();
        root.AddBezier(242, 306, 213, 354, 200, 344, 191, 397);
        root.AddBezier(191, 397, 172, 444, 105, 470, 117, 504);
        root.AddBezier(117, 504, 130, 521, 161, 516, 190, 516);
        root.AddBezier(190, 516, 227, 517, 236, 512, 245, 493);
        root.AddBezier(245, 493, 266, 434, 276, 416, 280, 400);
        root.AddBezier(280, 400, 286, 375, 296, 340, 280, 316);
        root.AddBezier(280, 316, 267, 315, 253, 313, 242, 306);
        root.CloseFigure();
        using var line = new Pen(Color.FromArgb(36, 16, 60), 2.5f) { LineJoin = LineJoin.Round };
        using var fill = new LinearGradientBrush(new Point(140, 470), new Point(154, 518), Color.FromArgb(165, 109, 222), Color.FromArgb(99, 66, 158)) { WrapMode = WrapMode.TileFlipXY };
        g.FillPath(fill, root);
        var fillState = g.Save();
        g.SetClip(root, CombineMode.Intersect);
        g.TranslateTransform(81, -35);
        g.ScaleTransform(1.28f, 1.12f);
        body.Paint(g, full, new Rectangle(0, full.Height, full.Width, full.Height), scale);
        g.Restore(fillState);
        g.DrawPath(line, root);
        g.Restore(state);
    }

    // Local coordinates in the corresponding SitA, SitB or Seat frame.
    private static readonly Point[][] Hands =
    [
        // Star
        [new(224,214),new(226,211),new(245,193),new(266,162),new(271,154),new(263,145),
         new(261,134),new(263,127),new(267,126),new(279,130),new(287,140),new(293,157),
         new(291,177),new(302,190),new(309,208),new(306,220),new(293,229),new(278,230),
         new(254,226),new(242,226),new(232,236),new(224,236)],
        // Pat
        [new(193,217),new(188,212),new(182,208),new(172,203),new(162,203),new(157,208),
         new(156,220),new(152,221),new(147,232),new(141,250),new(139,261),new(149,275),
         new(159,284),new(168,287),new(177,283),new(187,262),new(192,242),new(195,261),
         new(202,276),new(214,285),new(223,286),new(235,278),new(243,263),new(241,250),
         new(232,226),new(229,218),new(227,209),new(220,204),new(214,204),new(199,209),
         new(195,218)],
        // Wink
        [new(219,221),new(224,218),new(227,205),new(230,201),new(235,199),new(241,179),
         new(245,175),new(248,176),new(249,180),new(245,193),new(257,183),new(261,181),
         new(264,184),new(261,190),new(254,198),new(257,205),new(252,215),new(261,225),
         new(270,240),new(270,251),new(254,266),new(235,273),new(227,270),new(221,260)],
        // Pout
        [],
        // Cat ears
        [new(166,218),new(165,209),new(156,201),new(143,199),new(132,201),new(118,213),
         new(111,233),new(114,248),new(125,267),new(138,280),new(153,282),new(165,274),
         new(173,255),new(179,230),new(182,221),new(201,220),new(209,236),new(217,265),
         new(234,280),new(251,281),new(266,271),new(277,251),new(279,228),new(272,211),
         new(260,201),new(247,197),new(233,201),new(225,211),new(221,219)],
        // Tail
        [new(190,218),new(181,218),new(175,221),new(169,226),new(166,225),new(160,226),
         new(135,211),new(128,210),new(117,200),new(113,201),new(113,205),new(106,202),
         new(100,205),new(106,215),new(93,216),new(88,219),new(89,222),new(85,227),
         new(88,230),new(89,234),new(97,234),new(96,239),new(112,238),new(123,235),
         new(127,264),new(139,282),new(151,280),new(173,260),new(184,257),new(193,243)],
        // Heart
        [new(195,219),new(190,214),new(185,213),new(178,214),new(166,218),new(159,226),
         new(147,236),new(128,255),new(125,272),new(137,282),new(155,292),new(171,295),
         new(180,290),new(186,264),new(186,247),new(170,255),new(170,246),new(180,243),
         new(194,245),new(195,242),new(196,237),new(184,228),new(184,223),new(190,225),
         new(196,225),new(201,223),new(205,225),new(205,230),new(196,237),new(196,243),
         new(211,244),new(218,247),new(217,254),new(207,249),new(206,275),new(213,293),
         new(227,295),new(244,290),new(259,279),new(267,266),new(261,251),new(241,231),
         new(225,222),new(210,212),new(202,212)],
        // Kiss
        [new(142,220),new(125,213),new(123,208),new(125,205),new(125,201),new(132,198),
         new(149,200),new(164,202),new(174,209),new(181,220),new(190,238),new(190,254),
         new(179,277),new(164,284),new(148,285),new(139,273),new(128,251),new(132,235)],
        // Yawn
        [new(143,209),new(149,209),new(155,199),new(160,194),new(165,198),new(172,195),
         new(179,198),new(184,205),new(185,215),new(178,222),new(165,233),new(173,243),
         new(175,260),new(174,274),new(164,276),new(130,274),new(118,272),new(109,262),
         new(111,252)],
        // Nap
        [new(139,243),new(129,234),new(125,227),new(134,220),new(149,221),new(162,226),
         new(170,232),new(172,230),new(196,245),new(208,250),new(214,230),new(223,224),
         new(237,231),new(233,255),new(226,263),new(221,278),new(195,289),new(162,297),
         new(159,294),new(130,295),new(110,288),new(113,273),new(119,253),new(126,242)],
        // Stretch
        [new(166,224),new(155,218),new(147,202),new(135,192),new(124,188),new(99,166),
         new(90,159),new(82,159),new(74,152),new(63,154),new(58,164),new(55,179),
         new(61,186),new(75,190),new(74,212),new(83,234),new(91,235),new(118,226),
         new(138,227),new(151,233),new(158,242),new(165,245),new(203,245),new(217,233),
         new(233,231),new(245,226),new(274,235),new(283,234),new(289,214),new(290,190),
         new(303,188),new(306,178),new(303,163),new(296,155),new(285,152),new(278,159),
         new(271,158),new(242,182),new(228,188),new(219,197),new(214,212),new(205,218)],
        // Hair
        [new(222,250),new(227,248),new(231,250),new(240,253),new(257,250),
         new(270,232),new(281,222),new(294,219),new(305,222),new(314,229),new(317,242),
         new(315,253),new(306,264),new(302,275),new(295,299),new(282,307),new(267,303),
         new(261,292),new(265,285),new(251,285),new(222,279),new(218,271),new(217,254)],
        // Peek
        [new(181,203),new(177,200),new(169,198),new(160,200),new(154,207),new(142,214),
         new(130,244),new(130,258),new(155,277),new(170,284),new(175,281),new(187,237),
         new(194,271),new(202,284),new(211,284),new(235,269),new(244,256),new(243,240),
         new(229,216),new(216,204),new(205,198),new(198,200),new(192,205)],
        // High five
        [new(211,218),new(218,217),new(220,210),new(221,205),new(227,205),new(237,209),
         new(242,204),new(247,181),new(251,178),new(255,181),new(252,196),new(268,182),
         new(275,185),new(274,190),new(263,207),new(284,200),new(288,201),new(284,210),
         new(271,217),new(284,222),new(287,227),new(281,231),new(264,229),new(257,235),
         new(261,252),new(247,271),new(239,278),new(229,275),new(213,259),new(206,242)],
        // Laugh
        [new(184,244),new(167,247),new(162,239),new(167,231),new(163,224),new(151,215),
         new(142,214),new(134,219),new(133,226),new(136,236),new(131,246),new(115,276),
         new(112,289),new(119,299),new(133,302),new(161,294),new(172,286),new(171,262),
         new(170,247),new(201,247),new(199,276),new(199,286),new(214,294),new(240,300),
         new(252,298),new(259,284),new(254,267),new(236,238),new(234,233),new(236,220),
         new(228,214),new(220,214),new(212,220),new(204,226),new(205,234),new(202,242)],
        // Hush
        [new(173,215),new(178,206),new(179,198),new(182,195),new(186,197),new(188,218),
         new(193,221),new(199,235),new(197,241),new(185,250),new(192,264),new(195,288),
         new(182,293),new(148,293),new(135,286),new(131,274),new(134,262),new(162,225)],
        // Wave in
        [new(282,296),new(294,300),new(305,312),new(316,304),new(327,294),new(326,274),
         new(329,270),new(334,272),new(338,279),new(349,259),new(355,260),new(353,276),
         new(365,264),new(370,266),new(368,278),new(375,278),new(379,283),new(355,304),
         new(350,317),new(356,333),new(360,358),new(354,374),new(337,375),new(314,373),
         new(303,359),new(299,343),new(292,340),new(284,323)],
        // Wave out
        [new(282,296),new(299,293),new(307,286),new(318,287),new(354,263),new(371,256),
         new(382,242),new(391,243),new(393,256),new(412,245),new(417,248),new(411,259),
         new(427,261),new(430,266),new(426,271),new(409,274),new(428,280),new(431,285),
         new(423,288),new(409,288),new(420,298),new(418,301),new(409,299),new(395,292),
         new(379,295),new(387,315),new(388,346),new(375,361),new(356,353),new(329,332),
         new(316,330),new(304,320),new(285,322)],
    ];
}
