using System.Drawing.Drawing2D;

namespace BailongPet;

// A gesture lifts the palm it uses and leaves the other in place. All gestures share
// the same perch, including the leg over the edge and the shoe on the bar.
internal static class LiuguangOriginalPerch
{
    private const int Width = 558, Height = 528, Blink = 18;

    internal static void Draw(Graphics g, Cel frame, Texture body, Texture action, RectangleF bounds)
    {
        bool left = frame.Side == Wall.Left;
        // Gestures occupy cells 0–15. Normal seat cels use a separate range.
        int pose = frame.Reacting ? frame.Column : frame.Column switch
        {
            2 => Blink,
            3 => 16,
            4 => 17,
            _ => throw new ArgumentOutOfRangeException(nameof(frame))
        };
        int row = left ? Height : 0;
        bool closed = pose is 1 or 5 or 7 or 8 or 9 or 10 or 14 or Blink;
        var baseCell = new Rectangle(0, row, Width, Height);
        body.Paint(g, bounds, baseCell);
        var state = g.Save();
        float s = bounds.Height / Height;
        g.TranslateTransform(bounds.X, bounds.Y);
        g.ScaleTransform(s, s);
        g.CompositingMode = CompositingMode.SourceOver;
        if (closed || pose == 2)
        {
            var eyes = closed
                ? left ? new Rectangle(175, 107, 90, 55) : new Rectangle(301, 103, 90, 55)
                : left ? new Rectangle(221, 125, 44, 36) : new Rectangle(347, 105, 43, 37);
            body.Paint(g, eyes, new Rectangle(Width + eyes.X, row + eyes.Y, eyes.Width, eyes.Height), s);
        }
        if (pose != Blink) GestureLayers(g, pose, left, body, action, s);
        g.Restore(state);
    }

    private static void GestureLayers(Graphics g, int pose, bool left, Texture body, Texture action, float scale)
    {
        int index = pose < 16 ? pose % 8 : pose - 16 + 2;
        int cols = pose < 16 ? 4 : 2;
        int w = action.Width / cols, h = action.Height / 2;
        var source = new Rectangle(index % cols * w, index / cols * h, w, h);
        // Keep all pieces drawn from one tile in the same decoder bucket.
        float detail = pose < 16 ? scale * 1.38f : scale;
        if (pose is >= 1 and <= 8 or 10 or 13 or 14 or 17)
            Mouth(g, pose, left, action, source, detail);

        // Mirror just the arm layers. The eyes and hair ornament keep their authored sides.
        if (left)
        {
            g.TranslateTransform(563, 0);
            g.ScaleTransform(-1, 1);
        }
        if (pose is 0 or 1 or 3 or 4 or 5 or 6 or 9 or 10 or 11 or 12 or 14)
        {
            LiftSupportArm(g, body, scale, left);
            if (pose is not (1 or 6)) Shoulder(g, body, scale, pose);
        }
        if (pose is not (0 or 4 or 11)) FreeKnee(g, body, scale, pose == 10);
        Drapes(g, action, source, detail, pose);
        // Align each hand or pair of hands to its contact point on the perch.
        var (sx, sy, tx, ty, ratio, flip, turn) = pose switch
        {
            0 => (260, 77, 397, 75, 1.48f, false, -4),
            1 => (228, 132, 346, 165, 1.25f, false, -8),
            2 => (173, 155, 264, 171, 1.21f, false, -5),
            3 => (224, 127, 348, 155, 1.19f, false, -10),
            4 => (272, 52, 388, 49, 1.52f, false, -5),
            5 => (223, 180, 339, 226, 1.36f, false, -7),
            6 => (220, 164, 338, 211, 1.26f, false, -6),
            7 => (191, 149, 301, 181, 1.44f, false, 3),
            8 => (217, 123, 350, 156, 1.30f, false, -8),
            9 => (196, 133, 312, 159, 1.28f, false, -14),
            10 => (224, 135, 343, 194, 1.32f, false, -8),
            11 => (265, 124, 407, 126, 1.24f, false, -7),
            12 => (224, 119, 346, 153, 1.14f, false, -13),
            13 => (284, 155, 272, 189, 1.1f, true, 8),
            14 => (224, 153, 346, 194, 1.19f, false, -13),
            15 => (216, 123, 349, 155, 1.29f, false, -13),
            16 => (408, 240, 218, 179, .91f, true, 0),
            17 => (408, 240, 239, 179, .91f, true, 0),
            _ => throw new ArgumentOutOfRangeException(nameof(pose))
        };
        g.TranslateTransform(tx, ty);
        if (turn != 0) g.RotateTransform(turn);
        g.ScaleTransform(flip ? -ratio : ratio, ratio);
        g.TranslateTransform(-sx, -sy);
        using var sleeve = new GraphicsPath();
        foreach (var shape in Hands[pose]) sleeve.AddPolygon(shape);
        g.SetClip(sleeve, CombineMode.Intersect);
        action.Paint(g, new Rectangle(0, 0, w, h), source, detail);
    }

    private static void Mouth(Graphics g, int pose, bool left, Texture action, Rectangle source, float detail)
    {
        var (mx, my, rx, ry, angle, mouthZoom) = pose switch
        {
            1 => (226, 122, 8, 5, -8, 1.31f),
            2 => (227, 123, 9, 6, -7, 1.30f),
            3 => (224, 123, 7, 5, -11, 1.35f),
            4 => (227, 122, 6, 6, -6, 1.35f),
            5 => (215, 123, 8, 4, -3, 1.31f),
            6 => (218, 121, 8, 6, -11, 1.32f),
            7 => (217, 123, 5, 5, -13, 1.31f),
            8 => (234, 120, 8, 8, -11, 1.23f),
            10 => (222, 120, 9, 6, -9, 1.35f),
            13 => (223, 119, 8, 6, -6, 1.35f),
            14 => (224, 113, 11, 8, -12, 1.28f),
            17 => (326, 170, 13, 9, -6, .84f),
            _ => throw new ArgumentOutOfRangeException(nameof(pose))
        };
        var mouth = g.Save();
        g.TranslateTransform(left ? 214 : 350, left ? 160 : 156);
        g.RotateTransform(left ? angle + 32 : angle);
        g.ScaleTransform(mouthZoom, mouthZoom);
        g.TranslateTransform(-mx, -my);
        using var cut = new GraphicsPath();
        cut.AddEllipse(mx - rx, my - ry, rx * 2, ry * 2);
        g.SetClip(cut, CombineMode.Intersect);
        var area = new Rectangle(mx - rx - 1, my - ry - 1, rx * 2 + 2, ry * 2 + 2);
        action.Paint(g, area, new Rectangle(source.X + area.X, source.Y + area.Y, area.Width, area.Height), detail);
        g.Restore(mouth);
    }

    // The resting fingertips overlap the knee. Restore the short arc underneath,
    // then put the raised sleeve behind that contour.
    private static void FreeKnee(Graphics g, Texture body, float s, bool stretch)
    {
        using var knee = new GraphicsPath();
        knee.AddBezier(151, 240, 161, 219, 172, 209, 186, 207);
        knee.AddBezier(186, 207, 211, 204, 220, 232, 244, 259);
        var hidden = g.Save();
        g.CompositingMode = CompositingMode.SourceCopy;
        using var remove = new GraphicsPath();
        remove.AddPolygon(RestingPalm);
        g.FillPath(Brushes.Transparent, remove);
        g.Restore(hidden);
        using var shade = new LinearGradientBrush(new Point(180, 205), new Point(184, 238),
            Color.FromArgb(253, 218, 206), Color.FromArgb(250, 216, 201))
        { WrapMode = WrapMode.TileFlipXY };
        using var contour = new Pen(Color.FromArgb(54, 28, 41), 1.7f);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        using var fill = (GraphicsPath)knee.Clone();
        fill.AddLine(244, 259, 187, 242);
        fill.AddLine(187, 240, 151, 240);
        g.FillPath(shade, fill);
        var inner = g.Save();
        using var lockOfHair = new GraphicsPath();
        lockOfHair.AddBezier(216, 226, 235, stretch ? 178 : 226, 248, stretch ? 184 : 214, 256, 217);
        lockOfHair.AddBezier(256, 217, 273, 224, 270, 248, 278, 271);
        lockOfHair.AddBezier(278, 271, 269, 262, 260, 259, 246, 259);
        lockOfHair.AddLine(246, 259, 216, 226);
        g.SetClip(lockOfHair, CombineMode.Intersect);
        g.TranslateTransform(275, stretch ? 188 : 216);
        g.ScaleTransform(-1.38f, stretch ? 1.26f : .96f);
        body.Paint(g, new Rectangle(0, 0, 75, 72), new Rectangle(433, 217, 75, 72), s);
        g.Restore(inner);
        g.DrawPath(contour, knee);
        using var occluded = new GraphicsPath();
        occluded.AddPath(knee, false);
        occluded.AddBezier(244, 259, 279, 259, 313, 306, 323, 362);
        occluded.AddLine(323, 362, 360, 528);
        occluded.AddLine(360, 528, 0, 528);
        occluded.AddLine(0, 528, 0, 259);
        occluded.CloseFigure();
        g.SetClip(occluded, CombineMode.Exclude);
    }

    private static void LiftSupportArm(Graphics g, Texture body, float s, bool left)
    {
        var restore = g.Save();
        if (left) g.TranslateTransform(-4, 2);
        // Lift the arm and let the hair fall against the tail.
        g.SmoothingMode = SmoothingMode.AntiAlias;
        using var edge = new Pen(Color.FromArgb(35, 21, 60), 1.5f) { LineJoin = LineJoin.Round };
        using var tail = new GraphicsPath();
        tail.AddBezier(385, 420, 380, 387, 374, 347, 452, 354);
        tail.AddBezier(452, 354, 502, 351, 541, 363, 540, 399);
        tail.AddBezier(540, 399, 540, 441, 504, 447, 445, 446);
        tail.AddBezier(445, 446, 394, 446, 390, 439, 385, 420);
        g.CompositingMode = CompositingMode.SourceCopy;
        g.FillRectangle(Brushes.Transparent, 425, 417, 108, 36);
        g.CompositingMode = CompositingMode.SourceOver;
        var clip = g.Save();
        g.SetClip(tail, CombineMode.Intersect);
        g.TranslateTransform(457, 402);
        g.ScaleTransform(3.65f, 1.62f);
        g.TranslateTransform(-510, -395);
        body.Paint(g, new Rectangle(479, 360, 62, 72), new Rectangle(479, 360, 62, 72), s);
        g.Restore(clip);
        g.DrawPath(edge, tail);
        using var hair = new GraphicsPath();
        hair.AddBezier(399, 179, 409, 171, 430, 205, 446, 225);
        hair.AddBezier(446, 225, 458, 238, 483, 267, 479, 284);
        hair.AddBezier(479, 284, 472, 315, 513, 322, 485, 357);
        hair.AddBezier(485, 357, 459, 382, 441, 407, 453, 419);
        hair.AddBezier(453, 419, 437, 417, 436, 412, 437, 404);
        hair.AddBezier(437, 404, 424, 427, 396, 426, 414, 440);
        hair.AddBezier(414, 440, 402, 444, 398, 440, 393, 440);
        hair.AddBezier(393, 440, 376, 401, 390, 374, 377, 343);
        hair.AddBezier(377, 343, 388, 302, 378, 257, 379, 208);
        hair.AddBezier(379, 208, 380, 199, 388, 185, 399, 179);
        using var root = new LinearGradientBrush(new Point(390, 390), new Point(449, 399),
            Color.FromArgb(68, 56, 142), Color.FromArgb(141, 125, 221)) { WrapMode = WrapMode.TileFlipXY };
        g.FillPath(root, hair);
        clip = g.Save();
        g.SetClip(hair, CombineMode.Intersect);
        using var transform = new Matrix(1.24f, 0, -.18f, 1.52f, -131, -87);
        g.MultiplyTransform(transform);
        var lockSection = new Rectangle(418, 163, 140, 192);
        body.Paint(g, lockSection, lockSection, s);
        g.Restore(clip);
        g.DrawPath(edge, hair);
        g.Restore(restore);
    }

    // Place the upper arm between the torso and the raised sleeve.
    private static void Shoulder(Graphics g, Texture body, float s, int pose)
    {
        g.SmoothingMode = SmoothingMode.AntiAlias;
        if (pose is not (0 or 4 or 10))
        {
            int end = pose is 3 or 5 ? 275 : 263;
            using var joint = new GraphicsPath();
            joint.AddBezier(378, 205, 385, 170, 425, 173, 423, 220);
            joint.AddLine(423, 220, 434, 232);
            joint.AddLine(434, 232, 422, 249);
            joint.AddLine(422, 249, 424, end);
            joint.AddLine(424, end, 401, end);
            joint.AddBezier(401, end, 391, 254, 377, 242, 378, 205);
            var prior = g.Save();
            g.SetClip(joint, CombineMode.Intersect);
            var shoulder = new Rectangle(374, 172, 64, 108);
            body.Paint(g, shoulder, shoulder, s);
            g.Restore(prior);
            return;
        }
        using var skin = new LinearGradientBrush(new Point(391, 193), new Point(400, 235),
            Color.FromArgb(255, 226, 213), Color.FromArgb(249, 200, 193))
        { WrapMode = WrapMode.TileFlipXY };
        using var contour = new Pen(Color.FromArgb(54, 28, 41), 1.7f);
        using var arm = new GraphicsPath();
        if (pose == 0)
        {
            arm.AddBezier(381, 211, 383, 173, 405, 168, 436, 181);
            arm.AddLine(436, 181, 428, 215);
            arm.AddBezier(428, 215, 408, 199, 409, 232, 391, 240);
            arm.AddBezier(391, 240, 385, 233, 382, 222, 381, 211);
        }
        else if (pose == 4)
        {
            arm.AddBezier(380, 201, 383, 176, 403, 175, 423, 166);
            arm.AddLine(423, 166, 427, 190);
            arm.AddBezier(427, 190, 412, 202, 404, 218, 391, 229);
            arm.AddBezier(391, 229, 383, 225, 379, 208, 380, 201);
        }
        else
        {
            arm.AddBezier(379, 206, 383, 183, 390, 179, 404, 170);
            arm.AddLine(404, 170, 422, 196);
            arm.AddBezier(422, 196, 404, 206, 405, 217, 390, 228);
            arm.AddBezier(391, 228, 384, 225, 380, 215, 379, 206);
        }
        g.FillPath(skin, arm);
        g.DrawPath(contour, arm);
    }

    // A straight-on sitting pose can hide a cuff behind a knee. Each sheet
    // has a matching fully visible sleeve that can follow that wrist.
    private static void Drapes(Graphics g, Texture action, Rectangle source, float scale, int pose)
    {
        void Sleeve(int x, int y, float zoom, float turn, bool flip = false)
        {
            bool first = pose < 8;
            int offset = first ? 0 : 3 * source.Width;
            var saved = g.Save();
            g.TranslateTransform(x, y);
            g.RotateTransform(turn);
            g.ScaleTransform(flip ? -zoom : zoom, zoom);
            g.TranslateTransform(first ? -298 : -265, first ? -135 : -167);
            using var cloth = new GraphicsPath();
            cloth.AddPolygon(first ? FirstCuff : SecondCuff);
            g.SetClip(cloth, CombineMode.Intersect);
            var clothArea = first ? new Rectangle(274, 118, 64, 124) : new Rectangle(249, 152, 65, 111);
            action.Paint(g, clothArea, new Rectangle(offset + clothArea.X, clothArea.Y, clothArea.Width, clothArea.Height), scale);
            g.Restore(saved);
        }
        switch (pose)
        {
            case 3: Sleeve(428, 194, 1.12f, 13); break;
            case 5: Sleeve(340, 255, 1.21f, -56); break;
            case 7: Sleeve(310, 209, 1.16f, 28, true); break;
            case 9: Sleeve(331, 198, 1.13f, 5, true); Sleeve(364, 190, 1.26f, -9); break;
            case 12: Sleeve(331, 191, 1.16f, 11, true); Sleeve(375, 184, 1.28f, -6); break;
            case 14: Sleeve(329, 242, 1.12f, 16, true); Sleeve(403, 228, 1.11f, -6); break;
            case 15: Sleeve(345, 231, 1.18f, 13, true); break;
        }
    }

    private static readonly Point[] RestingPalm = [
        new(136,170), new(221,170), new(235,192), new(243,208), new(253,220), new(258,251),
        new(240,251), new(214,223), new(177,224), new(164,239), new(144,239)];
    private static readonly Point[] FirstCuff = [
        new(286,140), new(292,131), new(301,135), new(312,122), new(316,129), new(326,141),
        new(334,159), new(333,177), new(328,193), new(321,214), new(313,236), new(302,226), new(289,214), new(282,208), new(278,181)];
    private static readonly Point[] SecondCuff = [
        new(253,177), new(253,166), new(258,162), new(262,170), new(275,157), new(286,179),
        new(302,195), new(309,221), new(307,248), new(305,257), new(296,252), new(268,228), new(262,211)];

    // Each contour belongs to its native SitA, SitB or Seat cell.
    private static readonly Point[][][] Hands =
    [
        // Star
        [
            [new(259,75), new(273,78), new(285,85), new(293,92), new(302,111), new(308,114), new(312,117),
             new(313,124), new(319,128), new(325,141), new(334,160), new(332,183), new(323,209), new(312,239),
             new(303,231), new(288,214), new(283,214), new(280,204), new(277,177), new(272,171), new(273,158),
             new(281,151), new(284,137), new(282,134), new(290,130), new(294,133), new(287,119), new(281,114),
             new(277,105), new(274,98), new(269,93), new(261,88)]
        ],
        // Pat
        [
            [new(191,144), new(194,138), new(198,132), new(204,131), new(213,134), new(219,138), new(221,145),
             new(220,157), new(216,168), new(220,174), new(217,199), new(212,205), new(200,210), new(192,215),
             new(179,220), new(176,218), new(177,209), new(173,204), new(169,207), new(166,208), new(165,201),
             new(168,191), new(167,185), new(170,176), new(174,172), new(177,156), new(181,150), new(187,145)],
            [new(234,141), new(242,134), new(250,130), new(255,131), new(260,137), new(263,145), new(269,146),
             new(276,153), new(280,162), new(281,171), new(288,176), new(291,183), new(286,189), new(287,196),
             new(284,200), new(282,204), new(280,207), new(281,216), new(278,219), new(267,216), new(254,209),
             new(242,204), new(236,197), new(233,177), new(238,168), new(233,158), new(232,150), new(234,141)]
        ],
        // Wink
        [
            [new(150,175), new(157,169), new(159,160), new(164,148), new(168,141), new(174,139), new(180,139),
             new(183,126), new(187,116), new(189,116), new(190,122), new(187,139), new(202,126), new(206,125),
             new(207,129), new(192,145), new(195,151), new(193,158), new(187,162), new(181,166), new(176,174),
             new(187,180), new(184,194), new(179,184), new(180,215), new(178,232), new(166,243), new(143,259),
             new(137,259), new(130,241), new(128,221), new(135,198), new(143,187), new(144,179)]
        ],
        // Pout
        [
            [new(204,127), new(207,130), new(190,145), new(194,148), new(195,155), new(193,162), new(188,164),
             new(181,161), new(174,167), new(168,172), new(164,179), new(172,183), new(173,192), new(168,204),
             new(172,223), new(147,249), new(139,260), new(135,260), new(124,238), new(119,221), new(132,192),
             new(139,179), new(143,169), new(149,164), new(158,155), new(176,142), new(190,136)],
            [new(243,128), new(246,127), new(261,137), new(272,143), new(289,155), new(296,165), new(299,166),
             new(295,179), new(286,181), new(279,171), new(270,169), new(263,165), new(261,161), new(256,163),
             new(252,156), new(255,146), new(258,143), new(243,128)]
        ],
        // Ear
        [
            [new(268,50), new(274,48), new(282,47), new(293,51), new(300,59), new(305,74), new(311,85),
             new(315,92), new(317,103), new(325,116), new(332,125), new(341,145), new(341,159), new(327,218),
             new(311,233), new(300,208), new(290,183), new(285,165), new(277,165), new(272,157), new(274,147),
             new(280,143), new(288,140), new(291,120), new(296,111), new(293,104), new(298,99), new(294,92),
             new(286,88), new(274,77), new(273,73), new(278,72), new(285,77), new(286,69), new(281,65),
             new(271,63), new(270,59)]
        ],
        // Tail
        [
            [new(77,299), new(83,275), new(98,257), new(124,233), new(124,220), new(129,212), new(130,197),
             new(138,178), new(147,166), new(157,159), new(161,149), new(173,138), new(191,129), new(201,130),
             new(214,135), new(221,143), new(222,150), new(224,168), new(217,176), new(211,171), new(201,165),
             new(195,168), new(193,172), new(203,171), new(221,183), new(224,193), new(225,200), new(219,207),
             new(211,207), new(193,207), new(186,222), new(167,244), new(152,260), new(119,283), new(105,300),
             new(82,317), new(79,315)]
        ],
        // Heart
        [
            [new(158,181), new(164,178), new(166,165), new(171,155), new(178,149), new(185,147), new(192,150),
             new(201,145), new(209,144), new(215,149), new(220,156), new(226,148), new(230,144), new(238,144),
             new(249,151), new(256,147), new(265,148), new(271,152), new(278,164), new(281,178), new(286,181),
             new(295,193), new(305,202), new(314,223), new(313,244), new(308,256), new(298,266), new(286,257),
             new(264,235), new(260,222), new(261,202), new(257,191), new(250,185), new(239,181), new(220,181),
             new(211,179), new(200,177), new(188,182), new(179,188), new(173,198), new(176,210), new(174,230),
             new(145,252), new(125,268), new(122,265), new(123,242), new(128,224), new(140,205), new(151,192),
             new(155,181)],
            [new(220,176), new(229,170), new(237,164), new(234,157), new(229,158), new(220,162), new(212,158),
             new(207,158), new(204,164), new(212,168)]
        ],
        // Kiss
        [
            [new(145,132), new(150,130), new(163,132), new(162,130), new(174,131), new(186,137), new(197,141),
             new(203,147), new(204,152), new(201,158), new(200,176), new(181,170), new(183,164), new(177,150),
             new(165,146), new(159,143), new(154,140), new(150,137)]
        ],
        // Yawn
        [
            [new(164,178), new(172,165), new(179,161), new(181,149), new(187,138), new(191,127), new(192,122),
             new(195,122), new(195,131), new(209,117), new(211,118), new(212,121), new(215,117), new(216,120),
             new(215,124), new(219,122), new(220,124), new(213,137), new(219,135), new(220,138), new(207,146),
             new(202,156), new(192,162), new(196,175), new(192,184), new(193,204), new(193,220), new(179,241),
             new(163,253), new(154,261), new(147,254), new(140,222), new(145,208), new(153,193)]
        ],
        // Nap
        [
            [new(173,124), new(177,123), new(186,129), new(197,134), new(214,139), new(222,142), new(233,155),
             new(237,162), new(223,178), new(217,169), new(214,174), new(197,167), new(194,164), new(181,152),
             new(180,138)]
        ],
        // Stretch
        [
            [new(109,68), new(117,62), new(128,60), new(140,63), new(151,68), new(159,77), new(165,86),
             new(158,104), new(164,110), new(173,113), new(180,119), new(177,126), new(184,128), new(192,136),
             new(193,142), new(189,154), new(177,169), new(172,175), new(165,156), new(160,154), new(154,147),
             new(151,142), new(146,139), new(150,149), new(148,154), new(146,162), new(141,172), new(135,188),
             new(119,212), new(115,215), new(110,206), new(100,151), new(89,104), new(86,78), new(100,67)],
            [new(280,78), new(290,70), new(300,64), new(316,59), new(329,59), new(337,63), new(339,71),
             new(329,132), new(318,172), new(316,202), new(314,215), new(313,219), new(305,212), new(292,189),
             new(282,167), new(281,154), new(281,144), new(278,152), new(276,149), new(272,141), new(269,136),
             new(263,131), new(262,126), new(262,122), new(271,114), new(280,109), new(285,102), new(280,94),
             new(280,78)]
        ],
        // Hair
        [
            [new(251,116), new(252,108), new(258,111), new(255,98), new(260,99), new(260,93), new(264,94),
             new(273,101), new(279,111), new(280,125), new(273,139), new(270,149), new(276,150), new(278,163),
             new(299,186), new(308,215), new(310,237), new(305,259), new(298,253), new(281,239), new(263,220),
             new(261,202), new(256,184), new(251,172), new(256,162), new(254,146), new(260,128), new(257,119)]
        ],
        // Peek
        [
            [new(189,114), new(188,100), new(191,98), new(192,89), new(196,90), new(196,87), new(201,90),
             new(206,97), new(209,98), new(211,105), new(214,102), new(217,106), new(217,126), new(211,145),
             new(212,159), new(195,150), new(197,151), new(196,136)],
            [new(229,123), new(231,109), new(233,98), new(238,100), new(240,106), new(242,98), new(248,94),
             new(250,100), new(254,95), new(257,103), new(257,117), new(254,134), new(251,145), new(251,153),
             new(239,159), new(233,147), new(229,123)]
        ],
        // High five
        [
            [new(240,140), new(248,138), new(261,143), new(265,136), new(262,93), new(264,91), new(269,91),
             new(278,120), new(281,121), new(291,91), new(296,86), new(298,88), new(298,94), new(291,126),
             new(294,127), new(312,100), new(317,99), new(319,102), new(318,107), new(301,133), new(309,136),
             new(326,129), new(330,130), new(330,134), new(307,147), new(300,160), new(307,176), new(308,218),
             new(301,233), new(297,235), new(270,216), new(261,206), new(260,192), new(260,163), new(248,150),
             new(241,147)]
        ],
        // Laugh
        [
            [new(178,157), new(182,149), new(188,145), new(195,142), new(201,147), new(204,158), new(208,164),
             new(202,191), new(199,200), new(187,193), new(187,181), new(180,170)],
            [new(253,158), new(255,149), new(268,143), new(275,145), new(281,153), new(284,162), new(278,177),
             new(269,187), new(266,194), new(254,198), new(252,177), new(253,158)]
        ],
        // Hush
        [
            [new(195,176), new(200,164), new(210,150), new(213,139), new(214,121), new(216,119), new(219,121),
             new(219,145), new(225,147), new(225,153), new(222,158), new(228,164), new(225,169), new(217,172),
             new(211,182), new(206,190), new(192,180)]
        ],
        // Wave in
        [[
        new(364,184), new(367,182), new(371,184), new(379,196), new(393,163), new(397,160), new(402,161), new(398,179),
        new(407,163), new(411,161), new(414,165), new(407,185), new(417,171), new(421,170), new(422,175), new(412,199),
        new(425,191), new(429,193), new(427,198), new(413,213), new(407,223), new(417,231), new(425,246), new(432,261),
        new(463,293), new(477,325), new(475,347), new(455,393), new(446,388), new(415,337), new(395,309),
        new(387,289), new(378,246), new(376,228), new(370,221)]],
        // Wave out
        [[
        new(403,283), new(414,241), new(425,210), new(436,201), new(447,187), new(457,169),
        new(463,168), new(471,169), new(465,185), new(454,199), new(501,185), new(507,190), new(496,198),
        new(513,198), new(521,206), new(515,210), new(483,209), new(515,214), new(520,224), new(478,224),
        new(497,231), new(504,241), new(490,243), new(475,235), new(451,236), new(459,261), new(456,268),
        new(470,295), new(481,344), new(464,378), new(447,386), new(422,353), new(403,315), new(400,291)]]
    ];
}
