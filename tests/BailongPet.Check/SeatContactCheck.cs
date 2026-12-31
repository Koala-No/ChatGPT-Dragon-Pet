using BailongPet;
using System.Drawing.Imaging;

internal static class SeatContactCheck
{
    // 150% display scaling, 200% pet size, 48 DIP taskbar.
    private static readonly Size Size = new(576, 624);
    private const int Depth = 72;

    internal static void Run(string folder)
    {
        using var board = new Bitmap(Size.Width * 3 / 2, (Size.Height + Depth) * 2);
        using var g = Graphics.FromImage(board);
        using var edge = new Pen(Color.FromArgb(111, 199, 211), 1);
        using var bar = new SolidBrush(Color.FromArgb(78, 81, 98));
        g.Clear(Color.FromArgb(38, 41, 55));
        int checks = 0;
        foreach (var profile in CharacterProfile.All)
        {
            using var layer = new Layer(profile.Id);
            int top = (int)profile.Id * (Size.Height + Depth) / 2;
            int y = top + Size.Height / 2;
            g.FillRectangle(bar, 0, y, board.Width, Depth / 2);
            g.DrawLine(edge, 0, y, board.Width, y);
            Wall[] sides = [Wall.Left, Wall.None, Wall.Right];
            for (int i = 0; i < sides.Length; i++)
            {
                var side = sides[i];
                Cel[] poses = [Cel.Neutral, new(0,2), new(3,1), Cel.Expression(Gesture.Pat),
                    Cel.Expression(Gesture.HighFive), side == Wall.None ? Cel.Look(7) : Cel.Landing(side,2)];
                foreach (var source in poses)
                {
                    var pose = source.AtTaskbar(side);
                    int over = layer.SeatDepth(Size, pose, Depth);
                    if (over is <= 0 or > Depth) throw new InvalidOperationException($"Invalid hem depth {over}.");
                    using var sprite = new Bitmap(Size.Width, Size.Height + over, PixelFormat.Format32bppPArgb);
                    layer.Render(pose, sprite, Size.Height);
                    if (source == Cel.Neutral)
                        g.DrawImage(sprite, i * Size.Width / 2, top, Size.Width / 2, sprite.Height / 2f);

                    // Only the front leg crosses the lip when leaning against
                    // the wall. Sample the pelvis separately from both soles.
                    if (side != Wall.None && !(pose.Reacting && pose.Column >= 16))
                    {
                        var m = CornerDepthCheck.Measure(sprite, profile.Id, side);
                        if (m.Back is < -20 or > 1 || m.Front < 16 || m.Support < 12 || m.Margin < 1)
                            throw new InvalidOperationException($"{profile.Name} {pose} 后脚、前脚、坐面、下缘 {m}");
                        ++checks;
                        continue;
                    }
                    // Facing the viewer, the skirt and both legs drape over the lip.
                    int contact = 0;
                    for (int x = 0; x < sprite.Width; ++x)
                    {
                        if (sprite.GetPixel(x, Size.Height - 1).A >= 128 &&
                            sprite.GetPixel(x, Size.Height).A >= 128) contact++;
                        if (over == Depth && sprite.GetPixel(x, sprite.Height - 1).A >= 128)
                            throw new InvalidOperationException($"{profile.Name} {pose} 在屏幕下缘截断。");
                    }
                    int minimum = sprite.Width * (profile.Id == Character.Bailong ? 18 : 28) / 100;
                    if (contact < minimum)
                        throw new InvalidOperationException($"{profile.Name} {pose} 仅有 {contact}px 贴合任务栏。");
                    ++checks;
                }
            }
        }
        board.Save(Path.Combine(folder, "seat-contact.png"), ImageFormat.Png);
        Console.WriteLine($"Verified {checks} seated frames across the taskbar lip.");
    }
}
