using System.Drawing.Imaging;
using BailongPet;

internal static class CornerDepthCheck
{
    private static readonly Size Body = new(576, 624);
    private const int Depth = 72;

    // Percentages of the visible silhouette, measured from the wall outwards.
    // Keep the sole samples clear of hair, skirt trim and loose accessories.
    private readonly record struct Band(int Start, int End);
    private readonly record struct Markers(Band Hip, Band Hanging, Band Resting);
    private static Markers Regions(Character id, Wall side) => (id, side) switch
    {
        (Character.Bailong, Wall.Left) => new(new(31, 43), new(55, 68), new(86, 97)),
        (Character.Bailong, Wall.Right) => new(new(37, 53), new(61, 74), new(86, 97)),
        (Character.Lanxi, _) => new(new(44, 63), new(68, 82), new(86, 97)),
        (Character.Liuguang, Wall.Left) => new(new(35, 54), new(56, 69), new(77, 92)),
        (Character.Liuguang, Wall.Right) => new(new(37, 57), new(63, 77), new(82, 94)),
        (Character.Douya, Wall.Left) => new(new(25, 43), new(51, 65), new(76, 94)),
        (Character.Douya, Wall.Right) => new(new(32, 51), new(60, 74), new(81, 96)),
        _ => throw new ArgumentOutOfRangeException(nameof(id))
    };

    // Signed pixel distance from the taskbar lip. Zero means the last opaque
    // pixel is immediately above the lip, positive values hang over its front.
    internal static (int Back, int Front, int Support, int Margin) Measure(Bitmap sprite, Character id, Wall side)
    {
        int[] bottom = new int[sprite.Width];
        for (int u = 0; u < bottom.Length; ++u)
        {
            int x = side == Wall.Left ? u : sprite.Width - 1 - u;
            int y = sprite.Height;
            while (y > 0 && sprite.GetPixel(x, y - 1).A < 128) --y;
            bottom[u] = y;
        }
        int start = Array.FindIndex(bottom, y => y > 0);
        int width = Array.FindLastIndex(bottom, y => y > 0) - start + 1;
        if (width < Body.Width / 3) throw new InvalidOperationException($"Missing corner sprite for {id}/{side}.");
        int Index(int percent) => start + percent * width / 100;
        int Sole(Band band)
        {
            // A tip must span at least four columns. Ignore stray opaque dots.
            var samples = bottom[Index(band.Start)..Index(band.End)];
            Array.Sort(samples);
            return samples[^4] - Body.Height;
        }
        var regions = Regions(id, side);
        int support = 0;
        for (int u = Index(regions.Hip.Start); u < Index(regions.Hip.End); ++u)
        {
            int x = side == Wall.Left ? u : sprite.Width - 1 - u;
            int y = Body.Height;
            while (y > Body.Height - 6 && sprite.GetPixel(x, y - 1).A >= 128) --y;
            if (y == Body.Height - 6) ++support;
        }
        return (Sole(regions.Resting), Sole(regions.Hanging), support, sprite.Height - bottom.Max());
    }

    internal static void Run(string folder)
    {
        int height = Body.Height + Depth;
        using var board = new Bitmap(Body.Width * 4, height * CharacterProfile.All.Length);
        using var g = Graphics.FromImage(board);
        using var edge = new Pen(Color.FromArgb(127, 202, 217));
        using var bar = new SolidBrush(Color.FromArgb(76, 81, 101));
        using var font = new Font("Microsoft YaHei UI", 20, GraphicsUnit.Pixel);
        g.Clear(Color.FromArgb(38, 41, 55));
        var rows = new List<string> { "Character,Wall,Pose,RestingDropPx,HangingDropPx,SeatContactPx,BottomMarginPx" };
        var errors = new List<string>();
        foreach (var profile in CharacterProfile.All)
        {
            using var layer = new Layer(profile.Id);
            int top = (int)profile.Id * height;
            int line = top + Body.Height;
            g.FillRectangle(bar, 0, line, board.Width, Depth);
            g.DrawLine(edge, 0, line, board.Width, line);
            foreach (var side in new[] { Wall.Left, Wall.Right })
            {
                int left = side == Wall.Left ? 0 : Body.Width * 2;
                foreach (var source in new[] { Cel.Neutral, new Cel(0, 2) })
                {
                    var pose = source.AtTaskbar(side);
                    int over = layer.SeatDepth(Body, pose, Depth);
                    if (over is < 0 or > Depth) throw new InvalidOperationException($"Invalid hem depth {over}.");
                    using var sprite = new Bitmap(Body.Width, Body.Height + over, PixelFormat.Format32bppPArgb);
                    layer.Render(pose, sprite, Body.Height);
                    var m = Measure(sprite, profile.Id, side);
                    string name = source == Cel.Neutral ? "open" : "blink";
                    string row = $"{profile.Id},{side},{name},{m.Back},{m.Front},{m.Support},{m.Margin}";
                    rows.Add(row);
                    if (m.Back is < -20 or > 1 || m.Front < 16 || m.Support < 12 || m.Margin < 1)
                        errors.Add(row);
                    g.DrawImageUnscaled(sprite, left, top);
                    string label = $"{profile.Name}   {(side == Wall.Left ? "左靠" : "右靠")} · {(source == Cel.Neutral ? "睁眼" : "眨眼")}";
                    g.DrawString(label, font, Brushes.White, left + 20, top + 16);
                    left += Body.Width;
                }
            }
        }
        board.Save(Path.Combine(folder, "corner-depth.png"), ImageFormat.Png);
        File.WriteAllLines(Path.Combine(folder, "corner-depth.csv"), rows);
        if (errors.Count > 0) throw new InvalidOperationException(string.Join(Environment.NewLine, errors.Prepend(rows[0])));
        Console.WriteLine($"Verified {rows.Count - 1} side seats with separate shoe levels, supported hips and visible toes.");
    }
}
