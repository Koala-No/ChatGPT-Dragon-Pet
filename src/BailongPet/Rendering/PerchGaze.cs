using System.Drawing.Drawing2D;

namespace BailongPet;

internal static class PerchGaze
{
    // In the packed open-eye cells. The two angles are independent drawings,
    // and the far iris is narrower. Keep each mask inside the painted lids.
    private readonly record struct Iris(int X, int Y, int Rx, int Ry);

    private static (Iris, Iris) Eyes(Character id, bool original, Wall side) => (id, original, side) switch
    {
        (Character.Bailong, true, Wall.Left) => (new(198, 127, 6, 5), new(228, 138, 4, 4)),
        (Character.Bailong, true, Wall.Right) => (new(379, 134, 4, 4), new(413, 122, 6, 5)),
        (Character.Lanxi, true, Wall.Left) => (new(226, 178, 7, 6), new(270, 168, 6, 6)),
        (Character.Lanxi, true, Wall.Right) => (new(318, 131, 6, 6), new(360, 115, 7, 6)),
        (Character.Liuguang, true, Wall.Left) => (new(196, 127, 7, 6), new(239, 144, 6, 5)),
        (Character.Liuguang, true, Wall.Right) => (new(325, 143, 6, 5), new(366, 125, 7, 6)),
        (Character.Douya, true, Wall.Left) => (new(235, 109, 7, 6), new(275, 125, 6, 6)),
        (Character.Douya, true, Wall.Right) => (new(281, 115, 6, 5), new(321, 100, 7, 6)),
        (Character.Lanxi, false, Wall.Left) => (new(282, 286, 22, 19), new(381, 272, 14, 18)),
        (Character.Lanxi, false, Wall.Right) => (new(179, 295, 16, 19), new(283, 283, 21, 20)),
        (Character.Liuguang, false, Wall.Left) => (new(267, 257, 20, 17), new(358, 249, 14, 16)),
        (Character.Liuguang, false, Wall.Right) => (new(215, 271, 15, 17), new(307, 265, 20, 18)),
        (Character.Douya, false, Wall.Left) => (new(187, 235, 16, 16), new(262, 216, 10, 16)),
        (Character.Douya, false, Wall.Right) => (new(214, 204, 10, 15), new(292, 194, 15, 16)),
        _ => throw new ArgumentOutOfRangeException(nameof(side))
    };

    internal static Point Focus(Character id, Wall side)
    {
        var (a, b) = Eyes(id, true, side);
        return new Point((a.X + b.X) / 2, (a.Y + b.Y) / 2);
    }

    internal static void Draw(Graphics g, Cel frame, Character id, bool original, Texture body, RectangleF bounds)
    {
        if (frame.Reacting || frame.Column < 5) return;
        var (a, b) = Eyes(id, original, frame.Side);
        var (sin, cos) = MathF.SinCos((frame.Column - 5) * (MathF.PI / 8));
        int w = body.Width / 2, h = body.Height / 2;
        float sx = bounds.Width / w, sy = bounds.Height / h;
        Shift(a);
        Shift(b);

        void Shift(Iris eye)
        {
            var state = g.Save();
            using var mask = new GraphicsPath();
            float x = bounds.X + eye.X * sx, y = bounds.Y + eye.Y * sy;
            float rx = eye.Rx * sx, ry = eye.Ry * sy;
            var panel = new Rectangle(0, frame.Side == Wall.Left ? h : 0, w, h);
            // Taper the shift to zero at the rim so the painted iris outline
            // stays single even as the highlight moves across a large eye.
            int steps = Math.Clamp((int)MathF.Ceiling(rx * .36f), 2, 8);
            for (int i = 1; i <= steps; i++)
            {
                float amount = (float)i / steps;
                float radius = 1 - .55f * amount;
                mask.Reset();
                mask.AddEllipse(x - rx * radius, y - ry * radius, 2 * rx * radius, 2 * ry * radius);
                g.SetClip(mask, CombineMode.Intersect);
                var moved = bounds;
                moved.Offset(.29f * rx * sin * amount, -.20f * ry * cos * amount);
                body.Paint(g, moved, panel);
            }
            g.Restore(state);
        }
    }
}
