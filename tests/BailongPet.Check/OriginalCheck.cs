using BailongPet;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

internal static class OriginalCheck
{
    private static readonly Size Body = new(576,624);
    private const int Depth = 72;
    private const PixelFormat Format = PixelFormat.Format32bppPArgb;

    internal static void Gestures(string folder)
    {
        var body = new Size(384,416);
        var work = new Rectangle(-1920,0,1920,980);
        var messages = new List<string> { "Actor,Wall,Pose,Crown,PixelsChanged,ShoeChanges" };
        var issues = new List<string>();
        using var board = new Bitmap(6 * body.Width / 2, 4 * (body.Height + 48) / 2);
        using var g = Graphics.FromImage(board);
        g.Clear(Color.FromArgb(38,41,55));
        using var bar = new SolidBrush(Color.FromArgb(78,81,98));
        using var dib = new DibSurface();
        foreach (var profile in CharacterProfile.All)
        {
            using var layer = new Layer(profile.Id,true);
            int top = (int)profile.Id * (body.Height + 48) / 2;
            g.FillRectangle(bar,0,top + body.Height / 2,board.Width,24);
            foreach (Wall side in new[] { Wall.Left,Wall.None,Wall.Right })
            {
                int x = side == Wall.Left ? 0 : side == Wall.Right ? 4 : 2;
                var neutral = Cel.Neutral.AtTaskbar(side);
                int depth = layer.SeatDepth(body,neutral,48);
                var size = new Size(body.Width, body.Height + depth);
                var face = Reactions.Eyes(profile.Id,body,neutral,depth,true);
                if (Reactions.Hit(face,body,neutral,depth,profile.Id,true) != Gesture.Wink)
                    issues.Add($"{profile.Name}/{side} eye");
                var baseline = new int[size.Width * size.Height];
                var frame = new int[baseline.Length];
                var rest = dib.Prepare(size);
                layer.Render(neutral,rest,body.Height);
                Read(rest,baseline);
                var rect = new Rectangle(work.Left + x * (work.Width-body.Width)/4,work.Bottom-body.Height,body.Width,body.Height);
                var poses = new[] { new Cel(0,2), new Cel(3,2), Cel.Expression(Gesture.HighFive), Cel.Expression(Gesture.Nap) };
                if (side == Wall.None) poses = [..poses, Cel.Look(0), Cel.Look(4), Cel.Look(8), Cel.Look(12)];
                foreach (var cel in poses)
                {
                    var pose = cel.AtTaskbar(side);
                    var canvas = dib.Prepare(size);
                    layer.Render(pose,canvas,body.Height);
                    Read(canvas,frame);
                    int crown = dib.Crown ?? throw new InvalidOperationException("Empty sprite");
                    int expected = Array.FindIndex(frame,c => (uint)c >= 0x60000000u) / body.Width;
                    var badge = new Size(232,82);
                    var placed = UsageBadge.Place(work,rect,new Point(face.X,crown),badge,144);
                    int changed = 0, shoes = 0;
                    for (int i = 0; i < frame.Length; i++)
                        if (baseline[i] != frame[i])
                        {
                            ++changed;
                            // The far hand may lift during a wave. Sample the
                            // shoe half of the image, away from that hand.
                            if (i >= (body.Height - 12) * body.Width &&
                                (side == Wall.Left ? i % body.Width >= body.Width / 2 : i % body.Width < body.Width / 2))
                                ++shoes;
                        }
                    string row = $"{profile.Id},{side},{pose.Row}.{pose.Column},{crown},{changed},{shoes}";
                    messages.Add(row);
                    if (changed < 12 || (side != Wall.None && shoes != 0) || crown != expected ||
                        !work.Contains(new Rectangle(placed,badge)) || placed.Y + badge.Height >= rect.Top + crown)
                        issues.Add(row);
                    if (cel.Row == 15)
                    {
                        int slot = x + (cel.Column == (int)Gesture.Nap ? 1 : 0);
                        g.DrawImage(canvas,slot * body.Width / 2,top,body.Width / 2,canvas.Height / 2);
                    }
                }
            }
        }
        foreach (var (id, point, expected) in new (Character,Point,Gesture)[]
        {
            (Character.Bailong,new(253,134),Gesture.Toss),
            (Character.Lanxi,new(252,245),Gesture.Tail),
            (Character.Liuguang,new(170,76),Gesture.Wings),
            (Character.Liuguang,new(150,295),Gesture.Tail),
            (Character.Douya,new(140,151),Gesture.Cuddle),
            (Character.Douya,new(253,103),Gesture.Toss),
            (Character.Douya,new(208,63),Gesture.Horn)
        })
            if (Reactions.Hit(point,body,Cel.Neutral,0,id,true) != expected) issues.Add($"{id} {point} {expected}");
        board.Save(Path.Combine(folder,"original-gestures.png"),ImageFormat.Png);
        File.WriteAllLines(Path.Combine(folder,"original-gestures.csv"),messages);
        if (issues.Count != 0) throw new InvalidOperationException(string.Join(Environment.NewLine,issues));
        Console.WriteLine($"Checked {messages.Count - 1} composited poses, badge anchors and 19 touch landmarks.");
    }

    private static void Read(Bitmap bitmap,int[] data)
    {
        var map = bitmap.LockBits(new Rectangle(Point.Empty,bitmap.Size),ImageLockMode.ReadOnly,Format);
        try { Marshal.Copy(map.Scan0,data,0,data.Length); }
        finally { bitmap.UnlockBits(map); }
    }

    internal static void Anchors(string folder)
    {
        var pet = new Rectangle(0,0,384,416);
        using var canvas = new Bitmap(384,512, Format);
        using var cell = new Bitmap(384,416, Format);
        var report = new List<string> { "Actor,Side,Port,Index,X,Y" };
        foreach (var profile in CharacterProfile.All)
        {
            using var layer = new Layer(profile.Id, true);
            void Record(Wall wall, string mark, int index, Point p, Bitmap image)
            {
                var row = $"{profile.Id},{wall},{mark},{index},{p.X},{p.Y}";
                report.Add(row);
                if (image.GetPixel(p.X,p.Y).A < 100)
                    throw new InvalidOperationException("Off-art anchor " + row);
            }
            foreach (Wall wall in new[] { Wall.Left, Wall.None, Wall.Right })
            {
                var seated = Cel.Neutral.AtTaskbar(wall);
                layer.Render(seated,canvas,pet.Height);
                Record(wall, "seat", 0, Reactions.Eyes(profile.Id,pet.Size,seated,96,true), canvas);
                if (wall == Wall.None)
                {
                    layer.Render(Cel.Neutral, cell);
                    Record(wall, "standing", 0, Reactions.Eyes(profile.Id,pet.Size,Cel.Neutral,0,true), cell);
                    continue;
                }
                var grip = Layer.AirGrip(pet,wall);
                grip.Offset(layer.GripOffset(pet,wall));
                layer.Render(Cel.Air(wall,0),cell);
                Record(wall, "balloon", 0, grip, cell);
                foreach (bool blink in new[] { false, true })
                {
                    var pose = Cel.Ride(wall,blink);
                    layer.Render(pose,cell);
                    var (a,b) = layer.Handle(pet.Size,pose.Column)!.Value;
                    int h = (int)MathF.Round(64 * Layer.RideScale(pet.Width));
                    Record(wall, "rail-left", pose.Column, new((int)MathF.Round(a), h), cell);
                    Record(wall, "rail-right", pose.Column, new((int)MathF.Round(b), h), cell);
                    Record(wall, "rail", pose.Column, new((int)MathF.Round((a+b)/2),h), cell);
                }
            }
        }
        File.WriteAllLines(Path.Combine(folder,"anchors.csv"),report);
        Console.WriteLine($"Confirmed {report.Count - 1} on-art physical and input anchors.");
    }

    internal static void Seats(string folder)
    {
        using var board = new Bitmap(Body.Width * 3 / 2, (Body.Height + Depth) * 2);
        using var g = Graphics.FromImage(board);
        using var edge = new Pen(Color.FromArgb(111, 199, 211));
        using var bar = new SolidBrush(Color.FromArgb(78, 81, 98));
        g.Clear(Color.FromArgb(38, 41, 55));
        var facts = new List<string> { "Actor,Wall,Frame,Hip,Back,Front,Margin" };
        var errors = new List<string>();
        foreach (var profile in CharacterProfile.All)
        {
            using var layer = new Layer(profile.Id, true);
            int top = (int)profile.Id * (Body.Height + Depth) / 2;
            int line = top + Body.Height / 2;
            g.FillRectangle(bar, 0, line, board.Width, Depth / 2);
            g.DrawLine(edge, 0, line, board.Width, line);
            foreach (Wall wall in new[] { Wall.Left, Wall.None, Wall.Right })
            {
                int x = (wall == Wall.Left ? 0 : wall == Wall.Right ? 2 : 1) * Body.Width / 2;
                foreach (var pose in new[] { Cel.Neutral, new Cel(0,2) })
                {
                    var seated = pose.AtTaskbar(wall);
                    int overhang = layer.SeatDepth(Body, seated, Depth);
                    using var sprite = new Bitmap(Body.Width, Body.Height + overhang, Format);
                    layer.Render(seated, sprite, Body.Height);
                    if (pose == Cel.Neutral)
                        g.DrawImage(sprite, x, top, Body.Width / 2, sprite.Height / 2f);
                    var (hip, back, front, margin) = Measure(sprite, profile.Id, wall);
                    string row = $"{profile.Id},{wall},{seated.Column},{hip},{back},{front},{margin}";
                    facts.Add(row);
                    if (hip < 14 || back is < -7 or > 3 || front < 14 || margin < 1)
                        errors.Add(row);
                }
            }
        }
        board.Save(Path.Combine(folder,"original-seats.png"),ImageFormat.Png);
        File.WriteAllLines(Path.Combine(folder, "original-seats.csv"), facts);
        if (errors.Count > 0) throw new InvalidOperationException(string.Join(Environment.NewLine, errors.Prepend(facts[0])));
        Console.WriteLine($"Checked {facts.Count - 1} original seated postures.");
    }

    // Measure towards the outer toe from the wall. Fabric and the tail
    // extending over the ledge stay outside the planted shoe sample.
    internal static (int hip, int back, int front, int margin) Measure(Bitmap image, Character id, Wall wall)
    {
        int X(int col) => wall == Wall.Right ? image.Width - 1 - col : col;
        var bottom = new int[image.Width];
        for (int col = 0; col < image.Width; col++)
        {
            int y = image.Height;
            while (y > 0 && image.GetPixel(X(col), y - 1).A < 128) --y;
            bottom[col] = y;
        }
        int start = Array.FindIndex(bottom, y => y > 0);
        int width = Array.FindLastIndex(bottom, y => y > 0) - start + 1;
        if (width < image.Width / 3) throw new InvalidOperationException($"Missing {id}/{wall}.");
        int At(int percent) => start + width * percent / 100;
        int hip = 0;
        for (int col = At(wall == Wall.None ? 18 : 24); col < At(wall == Wall.None ? 82 : 44); col++)
        {
            int y = Body.Height;
            while (y > Body.Height - 6 && image.GetPixel(X(col), y - 1).A >= 128) --y;
            if (y <= Body.Height - 4) ++hip;
        }
        int Lowest(int a, int b)
        {
            int[] band = bottom[At(a)..At(b)];
            Array.Sort(band);
            return band[^4] - Body.Height;
        }
        int back = wall == Wall.None ? 0 : Lowest(92,99);
        // Douya's near shin swings directly under the rear shoe when space
        // is tight. Locate the dark violet sole above the pale fabric.
        if (id == Character.Douya && wall != Wall.None)
        {
            var edge = new List<int>();
            for (int col = At(84); col < At(90); ++col)
            for (int y = Body.Height + 9; y >= Body.Height - 13; --y)
            {
                var c = image.GetPixel(X(col),y);
                if (c.A < 128 || c.R > 130 || c.G > 100 || c.B < Math.Max(c.R,c.G) + 36) continue;
                edge.Add(y + 1 - Body.Height);
                break;
            }
            if (edge.Count < 8) throw new InvalidOperationException("Rear shoe missing.");
            edge.Sort();
            back = edge[edge.Count / 2];
        }
        (int lo,int hi) = wall == Wall.None ? (36,64) : id switch
        {
            Character.Bailong => (71,84),
            Character.Lanxi => (75,89),
            Character.Liuguang => (60,77),
            Character.Douya => (73,91),
            _ => throw new ArgumentOutOfRangeException(nameof(id))
        };
        return (hip, back, Lowest(lo,hi), image.Height - bottom.Max());
    }
}
