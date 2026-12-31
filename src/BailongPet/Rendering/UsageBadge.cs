using System.Drawing.Drawing2D;
using System.Drawing.Text;

namespace BailongPet;

internal sealed class UsageBadge : PassThroughSurface
{
    private readonly DibSurface buffer = new();
    private Face? rendered;
    private Size painted;

    internal void UpdateFor(Form pet, Point anchor, string codex, string deepSeek,
        string antigravity)
    {
        var work = Screen.FromRectangle(pet.Bounds).WorkingArea;
        var face = new Face(codex, deepSeek, antigravity, pet.DeviceDpi, work.Width, FluentPalette.Current);
        bool changed = face != rendered;
        if (changed) Render(face);

        var origin = Place(work, pet.Bounds, anchor, painted, pet.DeviceDpi);
        var frame = new Rectangle(origin, painted);
        if (Bounds != frame) Bounds = frame;
        if (changed || !Visible) buffer.Present(Handle, origin, painted, Point.Empty);
        LayerPosition.ShowOwned(this, pet);
    }

    internal static Point Place(Rectangle work, Rectangle pet, Point anchor, Size badge, int dpi)
    {
        int gap = dpi / 32;
        int center = pet.Left + anchor.X;
        int crown = pet.Top + anchor.Y;
        int x = Math.Clamp(center - badge.Width / 2, work.Left, work.Right - badge.Width);
        int y = crown - gap - badge.Height;
        if (y >= work.Top) return new Point(x, y);

        int left = pet.Left - work.Left, right = work.Right - pet.Right;
        if (Math.Max(left, right) >= badge.Width + gap)
        {
            x = right >= left ? pet.Right + gap : pet.Left - gap - badge.Width;
            y = crown + (pet.Bottom - crown) / 4 - badge.Height / 2;
        }
        else y = pet.Bottom + gap;
        return new Point(x, Math.Clamp(y, work.Top, work.Bottom - badge.Height));
    }

    private readonly record struct Face(string Codex, string DeepSeek, string Antigravity, int Dpi, int MaxWidth, FluentPalette Colors);

    private void Render(Face face)
    {
        painted = Draw(buffer, face);
        rendered = face;
    }

    private static Size Draw(DibSurface surface, Face face)
    {
        float scale = face.Dpi / 96f;
        int Px(int dip) => (int)MathF.Round(dip * scale);
        int rows = (face.Codex.Length > 0 ? 1 : 0) + (face.DeepSeek.Length > 0 ? 1 : 0)
            + (face.Antigravity.Length > 0 ? 1 : 0);
        int margin = Px(5), line = Px(20), pad = Px(5), inset = Px(24);
        int height = rows * line + 2 * pad;
        // Reserve one strip per DPI and row count. Present just the measured prefix.
        var pixels = surface.Prepare(new Size(Math.Min(face.MaxWidth, Px(340)), height + 2 * margin));
        using var g = Graphics.FromImage(pixels);
        g.Clear(Color.Transparent);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
        using var font = new Font("Segoe UI", 13f * scale, FontStyle.Regular, GraphicsUnit.Pixel);
        using var format = StringFormat.GenericTypographic;
        format.FormatFlags |= StringFormatFlags.NoWrap;
        format.Trimming = StringTrimming.EllipsisCharacter;
        format.LineAlignment = StringAlignment.Center;
        int Measure(string text) => (int)MathF.Ceiling(g.MeasureString(text, font, PointF.Empty, format).Width);
        int longest = Math.Max(Measure(face.Antigravity), Math.Max(Measure(face.Codex), Measure(face.DeepSeek)));
        int width = Math.Min(pixels.Width - 2 * margin, inset + longest + Px(13));

        var palette = face.Colors;
        var box = new Rectangle(margin, margin, width, height);
        int diameter = Math.Min(height, Px(34));
        var corners = new Size(diameter, diameter);
        using var shade = new SolidBrush(Color.Transparent);
        for (int spread = 3; spread >= 0; spread--)
        {
            var shadow = Rectangle.Inflate(box, Px(spread), Px(spread));
            shadow.Offset(0, Px(1));
            shade.Color = Color.FromArgb(16 - 4 * spread, 15, 16, 28);
            var rim = corners + new Size(2 * Px(spread), 2 * Px(spread));
            g.FillRoundedRectangle(shade, shadow, rim);
        }
        using var fill = new SolidBrush(Color.FromArgb(248, palette.Card));
        using var edge = new Pen(palette.Stroke, scale);
        g.FillRoundedRectangle(fill, box, corners);
        g.DrawRoundedRectangle(edge, box, corners);

        using var ink = new SolidBrush(palette.Text);
        int y = box.Top + pad;
        void Row(string text, Color color)
        {
            using var dot = new SolidBrush(SystemInformation.HighContrast ? palette.Accent : color);
            g.FillEllipse(dot, box.Left + Px(11), y + (line - Px(6)) * .5f, Px(6), Px(6));
            g.DrawString(text, font, ink, new RectangleF(box.Left + inset, y, width - inset - Px(10), line), format);
            y += line;
        }
        if (face.Codex.Length > 0)
            Row(face.Codex, palette.Dark ? Color.FromArgb(92, 221, 188) : Color.FromArgb(15, 151, 123));
        if (face.DeepSeek.Length > 0)
            Row(face.DeepSeek, palette.Dark ? Color.FromArgb(133, 176, 255) : Color.FromArgb(61, 112, 224));
        if (face.Antigravity.Length > 0)
            Row(face.Antigravity, palette.Dark ? Color.FromArgb(204, 174, 255) : Color.FromArgb(124, 72, 200));
        return new Size(width + 2 * margin, pixels.Height);
    }

    protected override void WndProc(ref Message m)
    {
        base.WndProc(ref m);
        const int settingChange = 0x1a, themeChanged = 0x31a, systemColorChange = 0x15;
        if (m.Msg is settingChange or themeChanged or systemColorChange && Visible && rendered is { } old)
        {
            var colors = FluentPalette.Current;
            if (colors == old.Colors) return;
            Render(old with { Colors = colors });
            buffer.Present(Handle, Location, painted, Point.Empty);
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing && !IsDisposed) buffer.Dispose();
        base.Dispose(disposing);
    }
}
