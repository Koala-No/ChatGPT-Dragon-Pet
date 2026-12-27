using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using BailongPet;

internal static class ReadmeScene
{
    private const int Width = 1080, Height = 360, Seat = 320;
    private const int Fps = 30;

    public static void Run(string folder)
    {
        Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
        Directory.CreateDirectory(folder);
        using var background = TitlePlate();
        using var layer = new Layer();
        using var garden = new FlowerTrail(new Random(98));
        var area = new Rectangle(0, 0, Width, Seat);
        var pet = new Rectangle(554, Seat - 442, 408, 442);
        int depth = Layer.Overhang(pet.Width, Height - Seat);
        using var sprite = new Bitmap(pet.Width, pet.Height + depth, PixelFormat.Format32bppPArgb);
        garden.Settle(area, pet, Wall.None, 0);
        var motion = new Motion();
        motion.Play(Act.Idle, 0, pet.Left);
        Cel? last = null;

        for (int i = 0; i < 5 * Fps; i++)
        {
            long now = i * 1000 / Fps;
            if (i == 24) motion.React(Gesture.Cuddle, now);
            var pose = (motion.Busy ? motion.Step(now).pose : Cel.Neutral).AtTaskbar();
            if (pose != last)
            {
                layer.Render(pose, sprite, pet.Height);
                last = pose;
            }

            using var frame = (Bitmap)background.Clone();
            using (var g = Graphics.FromImage(frame))
            {
                g.DrawImageUnscaled(sprite, pet.Location);
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                g.SetClip(garden.Bounds);
                g.TranslateTransform(garden.Bounds.Left, garden.Bounds.Top);

                // Hold the blooms still, then skip seven full sway periods to
                // reach the real flower fade with the stems at the same angle.
                long flowers = i < 114 ? Math.Min(now, 1300) : 1300 + 17_593 + (i - 114) * 80;
                garden.Draw(g, flowers);
            }
            frame.Save(Path.Combine(folder, $"frame-{i:000}.png"), ImageFormat.Png);
        }
    }

    // These baselines, colours and rounded corners mirror assets/readme/hero.svg.
    private static Bitmap TitlePlate()
    {
        var plate = new Bitmap(Width, Height, PixelFormat.Format32bppPArgb);
        using var g = Graphics.FromImage(plate);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
        using var desktop = new SolidBrush(Color.FromArgb(55, 53, 70));
        using var taskbar = new SolidBrush(Color.FromArgb(39, 36, 55));
        using var edge = new SolidBrush(Color.FromArgb(88, 84, 108));
        using var panel = new GraphicsPath();
        const int d = 72;
        panel.AddArc(0, 0, d, d, 180, 90);
        panel.AddArc(Width - d, 0, d, d, 270, 90);
        panel.AddLine(Width, Seat, 0, Seat);
        panel.CloseFigure();
        g.FillPath(desktop, panel);
        panel.Reset();
        panel.AddLine(0, Seat, Width, Seat);
        panel.AddArc(Width - d, Height - d, d, d, 0, 90);
        panel.AddArc(0, Height - d, d, d, 90, 90);
        panel.CloseFigure();
        g.FillPath(taskbar, panel);
        g.FillRectangle(edge, 0, Seat, Width, 1);

        using var face = new FontFamily("Microsoft YaHei");
        using var title = new Font(face, 106, FontStyle.Bold, GraphicsUnit.Pixel);
        using var caption = new Font(face, 37, FontStyle.Regular, GraphicsUnit.Pixel);
        using var white = new SolidBrush(Color.FromArgb(255, 249, 255));
        using var lilac = new SolidBrush(Color.FromArgb(216, 199, 237));
        using var format = StringFormat.GenericTypographic;
        float Ascent(Font font) => font.Size * face.GetCellAscent(font.Style) / face.GetEmHeight(font.Style);
        for (int i = 0; i < 3; i++)
            g.DrawString("白龙娘"[i].ToString(), title, white, 110 + i * 114, 172 - Ascent(title), format);
        g.DrawString("ChatGPT 龙娘桌宠", caption, lilac, 119, 244 - Ascent(caption), format);
        return plate;
    }
}
