namespace BailongPet;

// Original illustrations keep their own aspect ratios. All anchors are in the
// actor's local coordinates, before translating to a monitor or adding a hem.
internal sealed class OriginalArt(Character character) : IDisposable
{
    private readonly string prefix = character + "Original";
    private readonly string[] rows = Enumerable.Range(0, 11).Select(i => $"{character}OriginalRow{i:00}").ToArray();
    private readonly Dictionary<string, string> names = new(StringComparer.Ordinal);
    private Texture? idle, action;
    private OriginalClimb? climber;

    private Texture Sheet(string suffix, bool keep = false)
    {
        if (!names.TryGetValue(suffix, out string? name)) names.Add(suffix, name = prefix + suffix);
        return Select(name, keep);
    }

    private Texture Select(string name, bool keep)
    {
        ref var cached = ref (keep ? ref idle : ref action);
        if (cached?.Name == name) return cached;
        cached?.Dispose();
        return cached = new Texture(name);
    }

    internal int Overhang(Size size, int depth) => Math.Min(depth, (int)MathF.Ceiling(size.Height * .19f));

    private static void Tile(Graphics g, Texture sheet, int index, int columns, RectangleF bounds)
    {
        int width = sheet.Width / columns, height = sheet.Height / 2;
        sheet.Paint(g, bounds, new Rectangle(index % columns * width, index / columns * height, width, height));
    }

    private static RectangleF Fit(Texture sheet, int columns, Size size, float height, float bottom)
    {
        float aspect = (float)(sheet.Width / columns) / (sheet.Height / 2);
        float width = Math.Min(size.Width, height * aspect);
        float h = width / aspect;
        return new RectangleF((size.Width - width) / 2, bottom - h, width, h);
    }

    private RectangleF Float(Size size) => Fit(Sheet("Air"), 2, size, .85f * size.Height, .94f * size.Height);

    internal Point Grip(Rectangle pet, Wall side)
    {
        var area = Float(pet.Size);
        var hand = OriginalLayout.Grip(character, side);
        return Point.Round(new PointF(pet.X + area.Left + hand.X * area.Width, pet.Y + area.Top + hand.Y * area.Height));
    }

    private RectangleF Rail(Size size, int column)
    {
        var area = Fit(Sheet("Rail"), 2, size, .85f * size.Height, size.Height);
        area.Y = 64 * Layer.RideScale(size.Width) - OriginalLayout.Handle(character, column).Y * area.Height;
        return area;
    }

    internal (float start, float end) Handle(Size size, int column)
    {
        var area = Rail(size, column);
        var bar = OriginalLayout.Handle(character, column);
        return (area.X + bar.Left * area.Width, area.X + bar.Right * area.Width);
    }

    private int Step(int row, int step)
    {
        ReadOnlySpan<byte> columns = (character, row) switch
        {
            (Character.Bailong, 1) => [3,5,7,1],
            (Character.Liuguang, _) => [0,1,2,3],
            _ => [0,2,4,6]
        };
        return columns[step];
    }

    public void Draw(Graphics g, Cel frame, Size size, int line)
    {
        if (frame.Row <= 10 || frame.Strolling)
        {
            int row = frame.Strolling ? frame.Side == Wall.Left ? 2 : 1 : frame.Row;
            var sheet = Select(rows[row], row == 0);
            int col = frame.Strolling ? Step(row, frame.Column) : frame.Column;
            float shift = frame.Strolling ? MathF.Round(size.Height * (2f / 416)) : 0;
            Tile(g, sheet, col, 4, new RectangleF(0, shift, size.Width, size.Height));
        }
        else if (frame.Climbing)
        {
            if (climber == null || climber.Side != frame.Side || climber.Size != size)
            {
                ReleaseAction();
                using var sheet = new Texture(prefix + (frame.Side == Wall.Left ? "ClimbL" : "ClimbR"));
                climber = new OriginalClimb(character, frame.Side, sheet, size);
            }
            climber.Draw(g, frame.Cycle);
        }
        else if (frame.InAir)
        {
            int index = frame.Column >= 2 ? frame.Column : frame.Side == Wall.Left ? 1 : 0;
            Tile(g, Sheet("Air"), index, 2, Float(size));
        }
        else if (frame.Riding)
        {
            Tile(g, Sheet("Rail"), frame.Column, 2, Rail(size, frame.Column));
        }
        else if (frame.Mounted || frame.Boating)
        {
            bool left = frame.Side == Wall.Left;
            var sheet = Sheet("Perch", keep: true);
            int index = left ? 0 : 2;
            var rider = sheet.Quadrant(index, Math.Min(1f, 1.65f * size.Height / sheet.Height));
            float contact = OriginalLayout.Contact(character, "Perch", index) * 2f / sheet.Height;
            if (frame.Mounted) CompanionArt.DrawMount(g, size, character, rider, frame, contact);
            else SkyBoat.Draw(g, size, rider, left, frame.Column, frame.Compact, companion: true, contact: contact);
        }
        else if (frame.OnEdge) DrawSeat(g, frame, size, line == 0 ? size.Height : line);
        else if (frame.Reacting)
        {
            var sheet = Sheet(frame.Column < 8 ? "StandA" : "StandB");
            Tile(g, sheet, frame.Column % 8, 4, Fit(sheet, 4, size, .86f * size.Height, .973f * size.Height));
        }
        else throw new ArgumentOutOfRangeException(nameof(frame));
    }

    private void DrawSeat(Graphics g, Cel frame, Size size, int line)
    {
        int col = frame.Column;
        var (name, index, columns) = frame switch
        {
            { Reacting: true, Column: >= 16 } => ("Land", col - 16, 2),
            { Side: not Wall.None } => ("Perch", (frame.Side == Wall.Left ? 2 : 0) + (!frame.Reacting && col == 2 ? 1 : 0), 2),
            { Reacting: true } => (col < 8 ? "SitA" : "SitB", col % 8, 4),
            { Column: 3 or 4 } => ("Seat", col - 1, 2),
            { Column: >= 5 } => ("LookSeat", (col - 4) / 2 % 8, 4),
            _ => ("Seat", col == 2 ? 1 : 0, 2)
        };
        var sheet = Sheet(name, name is "Seat" or "Perch");
        int w = sheet.Width / columns, h = sheet.Height / 2;
        int depth = size.Height - line;
        var place = OriginalLayout.Place(character, frame.Side, name, index, w, h, new Size(size.Width, line), depth);
        var state = g.Save();
        place.Apply(g);
        if (name == "Perch" && (frame.Reacting || col is 2 or 3 or 4 || character == Character.Douya))
            DrawPerch(g, frame, sheet, place.Bounds, depth);
        else Tile(g, sheet, index, columns, place.Bounds);
        if (name == "Perch") PerchGaze.Draw(g, frame, character, true, sheet, place.Bounds);
        g.Restore(state);
    }

    private void DrawPerch(Graphics g, Cel frame, Texture body, RectangleF bounds, int depth)
    {
        Texture movement = frame.Reacting ? Sheet(frame.Column < 8 ? "SitA" : "SitB") :
            frame.Column is 3 or 4 ? Sheet("Seat") : body;
        switch (character)
        {
            case Character.Bailong: BailongOriginalPerch.Draw(g, frame, body, movement, bounds); break;
            case Character.Lanxi: LanxiOriginalPerch.Draw(g, frame, body, movement, bounds); break;
            case Character.Liuguang: LiuguangOriginalPerch.Draw(g, frame, body, movement, bounds); break;
            case Character.Douya: DouyaOriginalPerch.Draw(g, frame, body, movement, bounds, depth); break;
            default: throw new ArgumentOutOfRangeException(nameof(character));
        }
    }

    internal static Gesture Hit(Character id, Point p, Size size, Cel pose, int depth)
    {
        Point eye = OriginalLayout.Eyes(id, size, pose, depth);
        float dx = (p.X - eye.X) / (float)size.Width;
        float dy = (p.Y - eye.Y) / (float)size.Height;
        if (pose.InAir && dy < -.08f) return Gesture.HighFive;
        if (id == Character.Liuguang && Math.Abs(dx) > .05f && dy is > -.1f and < -.035f)
            return dx > 0 && dy > -.065f ? Gesture.Horn : Gesture.Wings;
        if (id == Character.Lanxi && Math.Abs(dx) is > .076f and < .14f && Math.Abs(dy) < .04f)
            return Gesture.Wings;
        if (id == Character.Douya && dx is > .04f and < .097f && dy is > -.088f and < -.022f)
            return Gesture.Horn;
        if (dy < -.055f && Math.Abs(dx) > .04f) return Gesture.Horn;
        if (dy < -.02f) return Gesture.Pat;
        if (Math.Abs(dx) < .068f && dy < .027f) return Gesture.Wink;
        if (dy < .055f && Math.Abs(dx) < .065f) return Gesture.Pout;
        if (dy < .05f && Math.Abs(dx) < .128f) return Gesture.Ear;
        if (p.Y > size.Height * .87f) return Gesture.Stretch;
        if (id == Character.Douya)
        {
            if (dx < -.065f && dy is > .045f and < .28f) return Gesture.Cuddle;
            if (dx is > .084f and < .153f && dy is > -.025f and < .185f) return Gesture.Tail;
        }
        if (id == Character.Liuguang && dx < -.08f && dy > .22f) return Gesture.Tail;
        if (dy < .20f && dx > .13f) return Gesture.Toss;
        if (dy < .23f && Math.Abs(dx) > .08f) return Gesture.Wave;
        if (dy > .33f && Math.Abs(dx) > .115f) return Gesture.Tail;
        if (Math.Abs(dx) > .12f) return Gesture.Wings;
        return dy < .215f ? Gesture.Cuddle : Gesture.Yawn;
    }

    public void ReleaseAction()
    {
        climber?.Dispose();
        climber = null;
        action?.Dispose();
        action = null;
    }

    public void Dispose()
    {
        ReleaseAction();
        idle?.Dispose();
        idle = null;
    }
}
