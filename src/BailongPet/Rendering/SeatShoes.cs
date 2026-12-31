using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

namespace BailongPet;

// On a shallow taskbar the knees point forward. Reuse the character's own
// foreshortened landing pose and cache just the two legs at display size.
internal sealed class SeatShoes : IDisposable
{
    private readonly Bitmap boots;
    private readonly Point offset;
    internal int BodyHeight { get; }

    internal SeatShoes(Character id, int height)
    {
        BodyHeight = height;
        bool cat = id == Character.Liuguang;
        float scale = height * (cat ? .77f / 590 : .73f / 610);
        int joint = cat ? 263 : 211, baseline = cat ? 498 : 503;
        var area = cat ? new Rectangle(167, 481, 195, 113) : new Rectangle(85, 426, 219, 182);
        offset = new Point((int)MathF.Round((area.X - joint) * scale),
            (int)MathF.Round((area.Y - baseline) * scale));
        Point[] outline = cat
            ? [new(172,594),new(171,550),new(184,518),new(195,505),new(214,490),new(228,484),
               new(252,483),new(262,488),new(273,484),new(302,484),new(315,494),new(340,518),
               new(359,575),new(354,594)]
            : [new(122,470),new(130,456),new(139,442),new(151,434),new(161,430),new(178,428),
               new(195,432),new(205,439),new(213,448),new(218,442),new(225,439),new(242,443),
               new(259,442),new(270,439),new(279,448),new(287,474),new(289,499),new(295,517),
               new(302,608),new(86,608),new(90,507),new(119,493)];
        using var landing = new Texture(id + "Land");
        boots = new Bitmap((int)MathF.Ceiling(area.Width * scale), (int)MathF.Ceiling(area.Height * scale),
            PixelFormat.Format32bppPArgb);
        using var g = Graphics.FromImage(boots);
        g.PixelOffsetMode = PixelOffsetMode.Half;
        g.InterpolationMode = InterpolationMode.Bilinear;
        g.ScaleTransform(scale, scale);
        g.TranslateTransform(-area.X, -area.Y);
        using var mask = new GraphicsPath();
        mask.AddPolygon(outline);
        g.SetClip(mask);
        landing.Paint(g, area, area, scale);
    }

    // Centers of the knee pairs in each authored frame.
    private static int Joint(SeatFrame pose)
    {
        ReadOnlySpan<short> xs = (pose.Id, pose.Sheet) switch
        {
            (Character.Liuguang, "Seat") => [253,253,253,254],
            (Character.Liuguang, "SitA") => [195,194,194,193,196,204,194,195],
            (Character.Liuguang, "SitB") => [188,188,188,191,190,187,187,186],
            (Character.Liuguang, "LookSeat") => [193,194,194,194,194,193,193,193],
            (Character.Douya, "Seat") => [183,184,181,174],
            (Character.Douya, "SitA") => [153,153,160,153,151,151,152,153],
            (Character.Douya, "SitB") => [138,145,145,149,140,139,139,148],
            (Character.Douya, "LookSeat") => [138,142,143,146,139,153,144,151],
            _ => throw new ArgumentOutOfRangeException(nameof(pose))
        };
        return xs[pose.Index];
    }

    internal void Draw(Graphics g, Texture sheet, SeatFrame pose, RectangleF bounds, int line)
    {
        float scale = bounds.Height / pose.Height;
        int x = (int)MathF.Round(bounds.Left + Joint(pose) * scale);
        bool cat = pose.Id == Character.Liuguang;
        int gap = (int)MathF.Ceiling(scale * (pose.Sheet == "Seat" ? cat ? 68 : 64 : 54));
        var state = g.Save();
        g.ExcludeClip(new Rectangle(x - gap, line + (int)MathF.Round((cat ? 11 : 4) * scale), 2 * gap, BodyHeight));
        var source = new Rectangle(pose.Index % pose.Columns * pose.Width, pose.Index / pose.Columns * pose.Height,
            pose.Width, pose.Height);
        sheet.Paint(g, bounds, source);
        g.Restore(state);
        g.CompositingMode = CompositingMode.SourceOver;
        g.DrawImageUnscaled(boots, x + offset.X, line + offset.Y);
    }

    public void Dispose() => boots.Dispose();
}
