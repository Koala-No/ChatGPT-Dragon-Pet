using BailongPet;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

internal static class SideGazeCheck
{
    internal static void Run()
    {
        var body = new Size(384, 416);
        int views = 0;
        foreach (var actor in CharacterProfile.All)
        foreach (bool original in new[] { true, false })
        {
            if (!original && actor.Id == Character.Bailong) continue;
            using var layer = new Layer(actor.Id, original);
            foreach (var side in new[] { Wall.Left, Wall.Right })
            {
                var neutral = Cel.Neutral.AtTaskbar(side);
                int depth = layer.SeatDepth(body, neutral, 48);
                var center = Reactions.Eyes(actor.Id, body, neutral, depth, original);
                using var frame = new Bitmap(body.Width, body.Height + depth, PixelFormat.Format32bppPArgb);
                int[] Read(Cel source)
                {
                    layer.Render(source.AtTaskbar(side), frame, body.Height);
                    var pixels = new int[frame.Width * frame.Height];
                    var map = frame.LockBits(new Rectangle(Point.Empty, frame.Size), ImageLockMode.ReadOnly, frame.PixelFormat);
                    try { Marshal.Copy(map.Scan0, pixels, 0, pixels.Length); }
                    finally { frame.UnlockBits(map); }
                    return pixels;
                }

                string view = $"{actor.Id}/{original}/{side}";
                var rest = Read(Cel.Neutral);
                var blink = Read(new Cel(0, 2));
                var nap = Read(Cel.Expression(Gesture.Nap));
                var seen = new HashSet<int>();
                foreach (int direction in new[] { 0, 4, 8, 12, 15 })
                {
                    var look = Read(Cel.Look(direction));
                    bool left = false, right = false;
                    var hash = new HashCode();
                    for (int i = 0; i < look.Length; i++)
                    {
                        if (rest[i] == look[i]) continue;
                        int dx = i % body.Width - center.X, dy = i / body.Width - center.Y;
                        if (Math.Abs(dx) > (original ? 18 : 49) || Math.Abs(dy) > (original ? 12 : 26))
                            throw new InvalidOperationException($"{view} gaze moved artwork outside the eyes at {dx},{dy}.");
                        left |= dx < 0;
                        right |= dx > 0;
                        hash.Add(i);
                        hash.Add(look[i]);
                    }
                    if (!left || !right || !seen.Add(hash.ToHashCode()))
                        throw new InvalidOperationException($"{view} missing binocular gaze for direction {direction}.");
                }
                if (!blink.AsSpan().SequenceEqual(Read(new Cel(0, 2))) ||
                    !nap.AsSpan().SequenceEqual(Read(Cel.Expression(Gesture.Nap))) ||
                    !rest.AsSpan().SequenceEqual(Read(Cel.Neutral)))
                    throw new InvalidOperationException($"{view} gaze persisted into a blink, expression or rest.");
                ++views;
            }
        }
        Console.WriteLine($"Verified binocular gaze, fixed body and gesture priority for {views} side seats.");
    }
}
