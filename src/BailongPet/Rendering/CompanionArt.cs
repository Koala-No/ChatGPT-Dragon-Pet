namespace BailongPet;

// Every sheet has two rows. Four-pose sheets have one pose per decoder tile,
// eight-pose sheets use two adjacent poses per tile.
internal sealed class CompanionArt(Character character) : IDisposable
{
    private Texture? rest, action;
    private SeatShoes? shoes;
    private CompanionClimb? climber;
    private readonly string[] rows = Enumerable.Range(0, 11).Select(i => $"{character}Row{i:00}").ToArray();
    private readonly Dictionary<string,string> sheets = new(StringComparer.Ordinal);

    private Texture Load(string name, bool idle = false)
    {
        ref var slot = ref (idle ? ref rest : ref action);
        if (slot?.Name == name) return slot;
        slot?.Dispose();
        return slot = new Texture(name);
    }

    private Texture Pose(string suffix, bool idle = false)
    {
        if (!sheets.TryGetValue(suffix, out var name))
            sheets.Add(suffix, name = character + suffix);
        return Load(name, idle);
    }

    private static void Cell(Graphics g, Texture art, int column, int columns, RectangleF dest)
    {
        int w = art.Width / columns, h = art.Height / 2;
        art.Paint(g, dest, new Rectangle(column % columns * w, column / columns * h, w, h));
    }

    // Normalized hit regions share the same ground, seat and edge anchors as the artwork.
    internal static RectangleF Bounds(Cel frame, Size size, int depth, Character character)
    {
        if (frame.OnEdge) return SeatFrame.For(character, frame).Bounds(size, frame.Side, depth);
        float w = size.Width, h = size.Height;
        float bottom = frame.Strolling ? h : h * .967f;
        float width = frame.Climbing ? .73f * w : w * .68f;
        float x = frame.Climbing ? frame.Side == Wall.Left ? 0 : w - width : (w - width) / 2;
        return new RectangleF(x, bottom - .85f * h, width, .85f * h);
    }

    internal int Overhang(Size size, int depth)
    {
        // Reserve the deepest pose once. Blinking and waving then reuse the
        // same native surface and cannot switch the leg posture mid-gesture.
        float drop = character switch
        {
            Character.Lanxi => .115f,
            Character.Liuguang => .15f,
            Character.Douya => .205f,
            _ => throw new ArgumentOutOfRangeException(nameof(character))
        };
        return Math.Min(depth, (int)MathF.Ceiling(size.Height * drop));
    }

    // Use the four weight-bearing poses from each eight-pose run. Insets are
    // measured from the actual sole in the 416-unit source cell.
    private static readonly (int cell, int inset)[][] GroundSteps =
    [
        [(0,20),(1,14),(4,24),(6,18), (0,24),(2,15),(4,18),(6,17)],
        [(1,20),(3,16),(5,18),(7,15), (1,14),(3,17),(5,15),(7,15)],
        [(0,24),(2,16),(4,18),(6,16), (0,18),(2,17),(4,16),(6,19)]
    ];

    private static RectangleF Fit(Texture sheet, int columns, float maxW, float desiredH,
        float bottom, Wall wall = Wall.None)
    {
        float aspect = (float)(sheet.Width / columns) / (sheet.Height / 2);
        float w = Math.Min(maxW, desiredH * aspect), h = w / aspect;
        float x = wall switch { Wall.Left => 0, Wall.Right => maxW - w, _ => (maxW - w) / 2 };
        return new RectangleF(x, bottom - h, w, h);
    }

    private RectangleF Rail(Size size)
    {
        var bounds = Fit(Pose("Rail"), 2, size.Width, size.Height * .846f, size.Height);
        float y = character == Character.Liuguang ? .055f : .035f;
        bounds.Y = 64 * Layer.RideScale(size.Width) - y * bounds.Height;
        return bounds;
    }

    // The two caps of each real handle determine the cable endpoints in screen space.
    internal (float start, float end) Handle(Size size, int column)
    {
        var rect = Rail(size);
        bool left = column >= 2;
        (float a, float b) = character switch
        {
            Character.Lanxi => left ? (.21f, .467f) : (.54f, .81f),
            Character.Liuguang => left ? (.183f, .536f) : (.47f, .812f),
            Character.Douya => left ? (.225f, .67f) : (.30f, .744f),
            _ => throw new ArgumentOutOfRangeException(nameof(character))
        };
        return (rect.X + rect.Width * a, rect.X + rect.Width * b);
    }

    private RectangleF Float(Size size) =>
        Fit(Pose("Air"), 2, size.Width, size.Height * .855f, size.Height * .945f);

    internal Point Grip(Rectangle pet, Wall side)
    {
        var rect = Float(pet.Size);
        bool left = side == Wall.Left;
        (float x, float y) = character switch
        {
            Character.Lanxi => left ? (.68f, .423f) : (.27f, .402f),
            Character.Liuguang => left ? (.80f, .378f) : (.25f, .353f),
            Character.Douya => left ? (.694f, .227f) : (.218f, .304f),
            _ => throw new ArgumentOutOfRangeException(nameof(character))
        };
        return Point.Round(new PointF(pet.X + rect.X + rect.Width*x, pet.Y + rect.Y + rect.Height*y));
    }

    internal void Draw(Graphics g, Cel frame, Size size, int seatLine)
    {
        int w = size.Width, h = size.Height;
        if (frame.Row <= 10 || frame.Strolling)
        {
            int row = frame.Strolling ? (frame.Side == Wall.Left ? 2 : 1) : frame.Row;
            var (index, inset) = frame.Strolling
                ? GroundSteps[(int)character - 1][(frame.Side == Wall.Left ? 0 : 4) + frame.Column]
                : (frame.Column, 0);
            float dy = MathF.Round(inset * h / 416f);
            Cell(g, Load(rows[row], row == 0), index, 4, new RectangleF(0, dy, w, h));
            return;
        }
        if (frame.Climbing)
        {
            if (climber == null || climber.Side != frame.Side || climber.Size != size)
            {
                ReleaseAction();
                using var art = new Texture(character + (frame.Side == Wall.Left ? "ClimbL" : "ClimbR"));
                climber = new CompanionClimb(character, frame.Side, art, size);
            }
            climber.Draw(g, frame.Cycle);
            return;
        }
        if (frame.Riding)
        {
            Cell(g, Pose("Rail"), frame.Column, 2, Rail(size));
            return;
        }
        if (frame.InAir)
        {
            int index = frame.Column >= 2 ? frame.Column : frame.Side == Wall.Left ? 1 : 0;
            Cell(g, Pose("Air"), index, 2, Float(size));
            return;
        }
        if (frame.Boating || frame.Mounted)
        {
            bool left = frame.Side == Wall.Left;
            var corner = Pose("Corner", true);
            var rider = corner.Quadrant(left ? 0 : 2, Math.Min(1f, 1.65f * h / corner.Height));
            if (frame.Mounted) DrawMount(g, size, character, rider, frame);
            else SkyBoat.Draw(g, size, rider, left, frame.Column, frame.Compact, companion:true);
            return;
        }
        if (frame.OnEdge)
        {
            DrawSeat(g, frame, w, seatLine > 0 ? seatLine : h, h);
            return;
        }
        if (!frame.Reacting || frame.Column >= 16) throw new ArgumentOutOfRangeException(nameof(frame));
        var reaction = Pose(frame.Column < 8 ? "StandA" : "StandB");
        Cell(g, reaction, frame.Column % 8, 4, Fit(reaction, 4, w, .867f * h, .976f * h));
    }

    internal static void DrawMount(Graphics g, Size size, Character id, Bitmap rider, Cel frame, float? contact = null)
    {
        bool left = frame.Side == Wall.Left;
        switch (id)
        {
            case Character.Lanxi: WhaleMount.Draw(g, size, rider, left, frame.Column, contact); break;
            case Character.Liuguang: PrismMount.Draw(g, size, rider, left, frame.Column, contact ?? .94f); break;
            default: throw new ArgumentOutOfRangeException(nameof(id), id, "该角色没有专属坐骑。");
        }
    }

    private void DrawSeat(Graphics g, Cel frame, int w, int line, int h)
    {
        var seat = SeatFrame.For(character, frame);
        var sheet = Pose(seat.Sheet, seat.Sheet is "Seat" or "Perch");
        var bounds = seat.Bounds(new Size(w, line), frame.Side, h - line);
        if (seat.Sheet == "Perch" && (frame.Reacting || frame.Column is 3 or 4))
        {
            var movement = Pose(frame.Reacting ? frame.Column < 8 ? "SitA" : "SitB" : "Seat");
            switch (character)
            {
                case Character.Lanxi: LanxiPerch.Draw(g, frame, sheet, movement, seat, bounds); break;
                case Character.Liuguang: LiuguangPerch.Draw(g, frame, sheet, movement, seat, bounds); break;
                case Character.Douya: DouyaPerch.Draw(g, frame, sheet, movement, seat, bounds); break;
                default: throw new ArgumentOutOfRangeException(nameof(character));
            }
            return;
        }
        if (seat.FeetForward(line, h - line))
        {
            int height = (int)MathF.Round(bounds.Height);
            if (shoes?.BodyHeight != height)
            {
                shoes?.Dispose();
                shoes = new SeatShoes(character, height);
            }
            shoes.Draw(g, sheet, seat, bounds, line);
            return;
        }
        Cell(g, sheet, seat.Index, seat.Columns, bounds);
        if (seat.Sheet == "Perch") PerchGaze.Draw(g, frame, character, false, sheet, bounds);
    }

    internal void ReleaseAction()
    {
        climber?.Dispose();
        climber = null;
        action?.Dispose();
        action = null;
    }

    public void Dispose()
    {
        ReleaseAction();
        shoes?.Dispose();
        shoes = null;
        rest?.Dispose();
        rest = null;
    }
}
