using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;

namespace BailongPet;

// A focus clock belongs to the pet, but even its opaque pixels pass clicks
// through to the current document. The session owns the only timer.
internal sealed class FocusRibbon : PassThroughSurface
{
    private readonly DibSurface buffer = new();
    private readonly record struct Face(int Dpi, string Display, double Progress, bool Paused, bool Contrast);
    private Face? rendered;

    internal void UpdateFor(Companion owner, string display, double progress, bool paused, Rectangle? avoid,
        int? crown, int? center = null)
    {
        if (!owner.Visible)
        {
            Hide();
            return;
        }
        var work = Screen.FromRectangle(owner.Bounds).WorkingArea;
        int dpi = owner.DeviceDpi;
        var size = Dimensions(dpi);
        var position = Place(work, owner.Bounds, size, dpi, avoid, crown, center);
        var bounds = new Rectangle(position, size);
        if (Bounds != bounds) Bounds = bounds;
        var face = new Face(dpi, display, progress, paused, SystemInformation.HighContrast);
        if (rendered != face)
        {
            Draw(buffer.Prepare(size), face);
            AccessibleName = (paused ? "已暂停，剩余 " : "专注剩余 ") + display;
        }
        if (rendered != face || !Visible) buffer.Present(Handle, position, size, Point.Empty);
        rendered = face;
        if (!Visible) Show(owner);
        LayerPosition.Sync(this, owner);
    }

    internal static Point Place(Rectangle work, Rectangle pet, Size size, int dpi, Rectangle? avoid,
        int? crown, int? center = null)
    {
        int top = crown ?? pet.Height / 8;
        var anchor = new Point(center ?? pet.Width / 2, top);
        var first = UsageBadge.Place(work, pet, anchor, size, dpi);
        if (avoid is not { } quota) return first;

        int gap = dpi / 32;
        quota.Inflate(gap, gap);
        if (!new Rectangle(first, size).IntersectsWith(quota)) return first;

        // Usually the two labels stack. At the top edge either one may need
        // to sit beside the character, so also try the opposite shoulder.
        int x = Math.Clamp(pet.Left + anchor.X - size.Width / 2, work.Left, work.Right - size.Width);
        int y = Math.Clamp(pet.Top + top, work.Top, work.Bottom - size.Height);
        int left = pet.Left - gap - size.Width;
        int right = pet.Right + gap;
        var character = Rectangle.FromLTRB(pet.Left, pet.Top + top, pet.Right, pet.Bottom);
        ReadOnlySpan<Point> candidates =
        [
            new(x, quota.Top - size.Height), new(right, y), new(left, y),
            new(right, quota.Bottom), new(left, quota.Bottom), new(x, pet.Bottom + gap)
        ];
        foreach (var p in candidates)
        {
            var box = new Rectangle(p, size);
            if (work.Contains(box) && !box.IntersectsWith(quota) && !box.IntersectsWith(character)) return p;
        }
        return first;
    }

    private static Size Dimensions(int dpi) => new((88 * dpi + 48) / 96, (32 * dpi + 48) / 96);

    internal static Bitmap RenderRibbon(int dpi, string display, double progress, bool paused)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(dpi);
        var size = Dimensions(dpi);
        var image = new Bitmap(size.Width, size.Height, PixelFormat.Format32bppPArgb);
        Draw(image, new Face(dpi, display, progress, paused, SystemInformation.HighContrast));
        return image;
    }

    private static void Draw(Bitmap image, Face face)
    {
        using var g = Graphics.FromImage(image);
        g.Clear(Color.Transparent);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
        g.ScaleTransform(image.Width / 88f, image.Height / 32f);
        var ink = face.Contrast ? SystemColors.WindowText : Color.FromArgb(251, 249, 255);
        var accent = face.Contrast ? ink : Color.FromArgb(200, 178, 255);
        var gold = face.Contrast ? ink : Color.FromArgb(255, 214, 123);
        var body = new RectangleF(1.5f, 1.5f, 85, 28);
        var corners = new SizeF(28, 28);
        using var shadow = new Pen(Color.FromArgb(54, 29, 24, 59), 2.2f);
        g.DrawRoundedRectangle(shadow, new RectangleF(1.5f, 2.25f, 85, 28), corners);
        using var fill = new LinearGradientBrush(new Point(0, 1), new Point(0, 31),
            face.Contrast ? SystemColors.Window : Color.FromArgb(249, 53, 48, 89),
            face.Contrast ? SystemColors.Window : Color.FromArgb(249, 29, 30, 59));
        using var edge = new Pen(face.Contrast ? ink : Color.FromArgb(199, 190, 177, 239), 1.1f);
        g.FillRoundedRectangle(fill, body, corners);
        g.DrawRoundedRectangle(edge, body, corners);

        var orbit = new RectangleF(7.5f, 6.5f, 18, 18);
        using var arc = new Pen(Color.FromArgb(70, accent), 2) { StartCap = LineCap.Round, EndCap = LineCap.Round };
        // Leave the bottom-left of the ring open for the cloud. The full
        // progress range remains visible, even at 100% desktop scaling.
        const float start = 151, span = 299;
        g.DrawArc(arc, orbit, start, span);
        arc.Color = accent;
        ClockHand.Draw(g,arc,orbit,start,(float)face.Progress*span);
        using var light = new SolidBrush(gold);
        if (face.Paused)
        {
            var cap = new SizeF(2.3f, 2.3f);
            g.FillRoundedRectangle(light, new RectangleF(13, 11.3f, 2.4f, 8.4f), cap);
            g.FillRoundedRectangle(light, new RectangleF(17.6f, 11.3f, 2.4f, 8.4f), cap);
        }
        else
        {
            PointF[] star =
            [
                new(16.5f, 9.6f), new(18.4f, 13.4f), new(22.6f, 14.1f), new(19.6f, 17),
                new(20.3f, 21.2f), new(16.5f, 19.2f), new(12.7f, 21.2f), new(13.4f, 17),
                new(10.4f, 14.1f), new(14.6f, 13.4f)
            ];
            g.FillPolygon(light, star);
        }

        if (!face.Contrast)
        {
            // A cloud peeks up from below the dial, clear of both the star
            // and the smallest time display.
            using var cloud = new GraphicsPath();
            cloud.AddBezier(3.8f, 29.4f, .4f, 29.2f, .3f, 24, 4.2f, 24);
            cloud.AddBezier(4.2f, 24, 5, 19.4f, 11.9f, 19.6f, 12.8f, 24.6f);
            cloud.AddBezier(12.8f, 24.6f, 17.2f, 23.6f, 18.4f, 29, 14.2f, 29.4f);
            cloud.CloseFigure();
            using var silk = new LinearGradientBrush(new Point(0, 21), new Point(0, 30),
                Color.White, Color.FromArgb(194, 179, 252));
            using var rim = new Pen(Color.FromArgb(115, 102, 169), 1);
            g.FillPath(silk, cloud);
            g.DrawPath(rim, cloud);
        }

        using var font = new Font("Segoe UI Semibold", 15.5f, GraphicsUnit.Pixel);
        using var text = new SolidBrush(ink);
        using var centered = StringFormat.GenericTypographic;
        centered.Alignment = centered.LineAlignment = StringAlignment.Center;
        centered.FormatFlags |= StringFormatFlags.NoWrap;
        g.DrawString(face.Display, font, text, new RectangleF(27, 0, 54, 30), centered);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing && !IsDisposed) buffer.Dispose();
        base.Dispose(disposing);
    }
}
