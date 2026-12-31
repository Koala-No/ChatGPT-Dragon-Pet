using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using BailongPet;

// Use the Windows renderer as the source of truth for the native ports.
// Seated legs extend below the work area. Other poses use only the main surface.
internal static class PortableArt
{
    private const int Width = 384, Floor = 416, Height = 512;
    private const PixelFormat Format = PixelFormat.Format32bppPArgb;
    private static readonly Rectangle Pet = new(0, 0, Width, Floor);
    private static readonly Wall[] Walls = [Wall.Left, Wall.Right];
    private readonly record struct Clip(string Name, int Count, Func<int, Cel> Frame);

    internal static void Run(string folder)
    {
        var all = Clips().ToArray();
        var names = CharacterProfile.All.ToDictionary(p => p.Id.ToString().ToLowerInvariant(), p => p.Id);
        var characters = Select("BAILONG_ART_CHARACTERS", names.Keys);
        var poses = Select("BAILONG_ART_POSES", all.Select(c => c.Name).Append("effects"));
        var clips = all.Where(c => poses.Contains(c.Name)).ToArray();
        string art = Path.Combine(folder, "art");
        if (poses.Contains("effects")) Effects(Path.Combine(art, "effects"));
        if (clips.Length == 0) return;

        var styles = Select("BAILONG_ART_STYLES", ["chibi","original"]);
        using var sprite = new Bitmap(Width, Floor, Format);
        using var canvas = new Bitmap(Width, Height, Format);
        foreach (string style in styles)
        foreach (string name in characters)
        {
            bool original = style == "original";
            string dir = Path.Combine(original ? Path.Combine(art, style) : art, name);
            Directory.CreateDirectory(dir);
            using var layer = new Layer(names[name], original);
            int count = 0;
            foreach (var clip in clips)
            {
                if (clip.Name.StartsWith("mount_", StringComparison.Ordinal) && Journey.MountFor(names[name]) == null)
                    continue;
                count += clip.Count;
                for (int i = 0; i < clip.Count; i++)
                {
                    var cel = clip.Frame(i);
                    if (cel.OnEdge) layer.Render(cel, canvas, Floor);
                    else
                    {
                        layer.Render(cel, sprite);
                        using var g = Graphics.FromImage(canvas);
                        g.CompositingMode = CompositingMode.SourceCopy;
                        g.Clear(Color.Transparent);
                        g.DrawImageUnscaled(sprite, 0, 0);
                    }
                    canvas.Save(Path.Combine(dir, $"{clip.Name}-{i:00}.png"), ImageFormat.Png);
                }
            }
            Console.WriteLine($"{style} {name} {count} frames {Width}x{Height}");
        }
    }

    private static HashSet<string> Select(string key, IEnumerable<string> choices)
    {
        var available = choices.ToHashSet(StringComparer.Ordinal);
        if (Environment.GetEnvironmentVariable(key) is not string raw) return available;
        var selected = raw.Split(',', StringSplitOptions.TrimEntries).ToHashSet(StringComparer.Ordinal);
        if (!selected.IsSubsetOf(available))
            throw new ArgumentException($"{key} 含未知选项 {string.Join(',', selected.Except(available))}");
        return selected;
    }

    private static IEnumerable<Clip> Clips()
    {
        yield return new("idle", 6, i => new Cel((int)Act.Idle, i));
        yield return new("react", 16, i => Cel.Expression((Gesture)i));
        yield return new("react_seat", 16, i => Cel.Expression((Gesture)i).AtTaskbar());
        yield return new("seat", 3, i => new Cel((int)Act.Idle, i).AtTaskbar());
        foreach (var side in Walls)
        {
            string suffix = side == Wall.Left ? "_l" : "_r";
            yield return new("seat" + suffix, 3, i => new Cel((int)Act.Idle, i).AtTaskbar(side));
            yield return new("react" + suffix, 16, i => Cel.Expression((Gesture)i).AtTaskbar(side));
            yield return new("walk" + suffix, 4, i => Cel.Walk(side, i));
            // Two complete steps in 39 px at the export size. The next loop owns the end point.
            yield return new("up" + suffix, 16, i => Cel.Climb(side, ClimbCycle.Sample(39, 0, Floor, i / 16d).cycle));
            yield return new("down" + suffix, 16, i => Cel.Climb(side, ClimbCycle.Sample(0, 39, Floor, i / 16d).cycle));
            yield return new("slip" + suffix, 1, _ => Cel.Climb(side, ClimbCycle.Sample(39, 0, Floor, 1).cycle with { Panic = 1 }));
            yield return new("ride" + suffix, 2, i => Cel.Ride(side, i == 1));
            yield return new("float" + suffix, 1, _ => Cel.Air(side, 0));
            yield return new("boat" + suffix, 4, i => Cel.Boat(side, i * 3));
            yield return new("boat_small" + suffix, 4, i => Cel.Boat(side, i * 3, compact: true));
            yield return new("mount" + suffix, 12, i => Cel.Mount(side, i));
            yield return new("fall" + suffix, 2, i => Cel.Air(side, 2 + i));
            yield return new("land" + suffix, 4, i => Cel.Landing(side, i));
        }
    }

    private static void Effects(string dir)
    {
        Directory.CreateDirectory(dir);
        var area = new Rectangle(-96, 0, 576, Height);
        var cloud = Cloud.Bounds(Pet, area, compact: false);
        Save("cloud", cloud.Size, g => Cloud.Draw(g, cloud.Size, 1, compact: false));
        foreach (var wall in Walls)
        {
            bool left = wall == Wall.Left;
            var balloon = Balloon.Bounds(Point.Empty, Width, left, 0);
            Save(left ? "balloon_l" : "balloon_r", balloon.Size, g => Balloon.Draw(g, Width, left, 0));
        }

        using var flowers = new FlowerTrail(new Random(26));
        flowers.Settle(area, Pet, Wall.None, 0);
        Save("flowers", flowers.Bounds.Size, g => flowers.Draw(g, 1500));

        void Save(string filename, Size size, Action<Graphics> draw)
        {
            using var image = new Bitmap(size.Width, size.Height, Format);
            using (var g = Graphics.FromImage(image)) draw(g);
            image.Save(Path.Combine(dir, filename + ".png"), ImageFormat.Png);
            Console.WriteLine($"{filename} {size.Width}x{size.Height}");
        }
    }
}
