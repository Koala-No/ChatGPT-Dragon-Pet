using System.Drawing.Drawing2D;

namespace BailongPet;

// Douya keeps the plush in one arm. Waves use the opposite shoulder, while
// reactions turn towards the viewer above a fixed pair of bent knees.
internal static class DouyaPerch
{
    internal static void Draw(Graphics g, Cel frame, Texture body, Texture action, SeatFrame seat, RectangleF bounds)
    {
        var state = g.Save();
        float zoom = bounds.Height / seat.Height;
        bool left = seat.Index >= 2;
        g.TranslateTransform(bounds.X, bounds.Y);
        g.ScaleTransform(zoom, zoom);
        g.CompositingMode = CompositingMode.SourceOver;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        using var edge = new Pen(Color.FromArgb(35, 18, 54), 2.4f);
        if (left) SkirtFold(g, edge);
        if (frame.Reacting) React(g, frame.Column, body, action, left, zoom, edge);
        else Wave(g, frame.Column == 4, body, action, left, zoom, edge);
        g.Restore(state);
    }

    private static void React(Graphics g, int column, Texture body, Texture action, bool left, float zoom, Pen edge)
    {
        bool tucked = column is 9 or 10;
        int x = left ? (tucked ? 210 : 214) : (tucked ? 197 : 219);
        int y = left ? 406 : tucked ? 369 : 376;
        var waist = column < 8 ? new Point(153, 253) : new Point(144, 266);
        float scale = column < 8 ? 1.454f : tucked && !left ? 1.401f : 1.381f;
        int w = action.Width / 4, h = action.Height / 2;
        var source = new Rectangle(column % 4 * w, column % 8 / 4 * h, w, h);

        PaintTorso(false);
        Perch(g, body, left, zoom, left ? NearRight : NearLeft);
        if (left)
        {
            g.DrawBezier(edge, 308,413, 308,434, 324,421, 343,410);
            g.DrawBezier(edge, 343,410, 362,398, 376,404, 390,418);
            g.DrawBezier(edge, 252,392, 268,375, 294,376, 306,395);
        }
        else
        {
            g.DrawBezier(edge, 301,379, 318,382, 340,454, 361,503);
            g.DrawBezier(edge, 78,414, 84,418, 95,412, 101,400);
            g.DrawBezier(edge, 360,503, 321,511, 251,504, 223,503);
        }
        if (column is 3 or 4) PaintTorso(true);

        void PaintTorso(bool foreground)
        {
            var state = g.Save();
            if (!foreground) Clip(g, left ? UpperLeft : UpperRight);
            g.TranslateTransform(x, y);
            g.ScaleTransform(scale, scale);
            g.TranslateTransform(-waist.X, -waist.Y);
            if (foreground) Clip(g, column == 3 ? Fist : LongSleeve);
            action.Paint(g, new Rectangle(0, 0, w, h), source, scale * zoom);
            g.Restore(state);
        }
    }

    private static void Wave(Graphics g, bool open, Texture body, Texture action, bool left, float zoom, Pen edge)
    {
        Perch(g, body, left, zoom, left ? WaveLeft : WaveRight);
        if (left) g.DrawBezier(edge, 151,423, 158,401, 153,385, 157,346);
        else
        {
            g.DrawBezier(edge, 301,379, 318,382, 340,454, 361,503);
            g.DrawBezier(edge, 312,378, 309,347, 312,331, 308,309);
        }

        // Only the raised arm turns over. The hair, badge and plush stay put.
        float scale = open ? (left ? 1.086f : 1.115f) : 1.207f;
        g.TranslateTransform(left ? 150 : 318, left ? 338 : 306);
        g.ScaleTransform(left ? -scale : scale, scale);
        g.RotateTransform(open ? (left ? -27 : -9) : -6);
        g.TranslateTransform(open ? -218 : -226, open ? -271 : -278);
        Clip(g, open ? HandOut : HandIn);
        action.Paint(g, new Rectangle(0, 0, 404, 610), new Rectangle(open ? 404 : 0, 610, 404, 610), scale * zoom);
    }

    private static void Perch(Graphics g, Texture body, bool left, float zoom, Point[] outline)
    {
        var state = g.Save();
        Clip(g, outline);
        body.Paint(g, new Rectangle(0, 0, 514, 554), new Rectangle(0, left ? 554 : 0, 514, 554), zoom);
        g.Restore(state);
    }

    private static void Clip(Graphics g, Point[] contour)
    {
        using var path = new GraphicsPath();
        path.AddPolygon(contour);
        g.SetClip(path, CombineMode.Intersect);
    }

    // The resting sleeve covers this fold in the left-wall pose.
    private static void SkirtFold(Graphics g, Pen edge)
    {
        using var fold = new GraphicsPath();
        fold.AddBezier(58,507, 67,475, 108,435, 162,410);
        fold.AddLine(162,410, 126,512);
        fold.AddBezier(126,512, 96,512, 77,489, 58,507);
        using var fill = new LinearGradientBrush(new Point(85,465), new Point(131,500),
            Color.FromArgb(95,68,182), Color.FromArgb(51,134,220));
        g.FillPath(fill, fold);
        g.DrawPath(edge, fold);
        using var trim = new Pen(Color.FromArgb(153,216,253), 3);
        g.DrawBezier(trim, 62,501, 82,491, 86,496, 105,499);
    }

    // Contours in the 514 x 554 Perch cells. NearLeft and NearRight describe
    // the direction of the toes. UpperLeft and UpperRight follow the wall.
    private static readonly Point[] NearLeft =
    [
        new(0,420), new(83,413), new(104,395), new(134,361), new(154,343), new(168,338), new(181,338),
        new(193,343), new(210,354), new(222,367), new(249,360), new(276,371), new(292,378), new(304,380),
        new(316,399), new(326,420), new(345,465), new(362,504), new(362,554), new(0,554)
    ];
    private static readonly Point[] NearRight =
    [
        new(93,554), new(93,511), new(123,469), new(151,432), new(156,418), new(166,401), new(178,395),
        new(195,390), new(216,394), new(239,395), new(265,382), new(280,380), new(298,386), new(307,395),
        new(308,423), new(315,430), new(334,418), new(348,409), new(362,404), new(371,405), new(386,413),
        new(404,431), new(514,435), new(514,554)
    ];
    private static readonly Point[] UpperLeft =
    [
        new(0,0), new(514,0), new(514,374), new(336,407), new(254,412), new(156,427), new(120,459),
        new(76,466), new(68,455), new(45,450), new(0,440)
    ];
    private static readonly Point[] UpperRight =
    [
        new(0,0), new(514,0), new(514,363), new(292,384), new(259,371), new(241,367), new(180,364),
        new(125,401), new(105,414), new(80,421), new(60,420), new(0,421)
    ];

    // The fist and extended sleeve in SitA cross the knees in the foreground.
    private static readonly Point[] Fist =
    [
        new(163,258), new(170,247), new(178,237), new(180,220), new(192,206), new(213,220), new(220,253),
        new(219,270), new(214,277), new(205,283), new(196,282), new(192,281), new(187,286), new(169,286),
        new(156,281), new(154,276), new(155,270)
    ];
    private static readonly Point[] LongSleeve =
    [
        new(176,244), new(175,222), new(198,194), new(282,145), new(320,250), new(310,267), new(291,278),
        new(280,308), new(265,294), new(246,279), new(223,265), new(205,257), new(189,251), new(180,249)
    ];

    // Keep the entire seated figure except the arm which leaves the floor.
    private static readonly Point[] WaveLeft =
    [
        new(0,0), new(514,0), new(514,554), new(94,554), new(94,512), new(152,423), new(156,398),
        new(152,381), new(157,351), new(146,343), new(132,335), new(0,328)
    ];
    private static readonly Point[] WaveRight =
    [
        new(0,0), new(514,0), new(514,381), new(398,378), new(356,336), new(346,304), new(330,302),
        new(318,310), new(313,323), new(311,344), new(312,359), new(313,380), new(320,406), new(362,504),
        new(362,554), new(0,554)
    ];

    // Sleeve, palm and fingers traced in the two 404 x 610 wave cells.
    private static readonly Point[] HandOut =
    [
        new(214,259), new(217,253), new(223,252), new(231,254), new(238,247), new(262,242), new(277,231),
        new(292,225), new(306,225), new(317,213), new(330,200), new(336,201), new(337,212), new(331,222),
        new(350,217), new(359,215), new(362,221), new(355,227), new(342,232), new(363,234), new(369,237),
        new(366,244), new(345,245), new(362,253), new(362,261), new(345,257), new(350,266), new(347,274),
        new(338,271), new(328,264), new(322,263), new(321,280), new(313,298), new(256,312), new(230,302),
        new(222,289), new(218,284), new(214,275)
    ];
    private static readonly Point[] HandIn =
    [
        new(219,270), new(221,265), new(233,265), new(241,274), new(253,271), new(256,263), new(250,255),
        new(245,238), new(249,235), new(259,243), new(271,218), new(277,220), new(274,233), new(282,221),
        new(290,220), new(291,227), new(296,227), new(298,232), new(291,245), new(299,240), new(305,244),
        new(302,251), new(291,260), new(278,274), new(278,281), new(286,292), new(294,310), new(288,328),
        new(271,351), new(244,356), new(230,348), new(221,335), new(219,304), new(221,288)
    ];
}
