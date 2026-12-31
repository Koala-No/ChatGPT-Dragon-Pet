namespace BailongPet;

// Scanlines are measured after the connected-component packer has placed the
// padded poses. A fold of fabric can drape in front of the load-bearing plane.
internal static class OriginalLayout
{
    internal static int Contact(Character id, string sheet, int index)
    {
        return (id, sheet) switch
        {
            (Character.Bailong, "Seat") => 618,
            (Character.Lanxi, "Seat") => 613,
            (Character.Liuguang, "Seat") => index == 2 ? 535 : 533,
            (Character.Douya, "Seat") => 525,
            (Character.Bailong, "Perch") => index < 2 ? 500 : 493,
            (Character.Lanxi, "Perch") => index < 2 ? 520 : 551,
            (Character.Liuguang, "Perch") => index < 2 ? 450 : 448,
            (Character.Douya, "Perch") => index < 2 ? 498 : 473,
            (Character.Bailong, "Land") => 710,
            (Character.Lanxi, "Land") => 613,
            (Character.Liuguang, "Land") => 552,
            (Character.Douya, "Land") => 548,
            (Character.Bailong, "SitA") => 385,
            (Character.Bailong, "SitB") => 446,
            (Character.Lanxi, "SitA") => 391,
            (Character.Lanxi, "SitB") => 404,
            (Character.Liuguang, "SitA") => index < 4 ? 369 : 368,
            (Character.Liuguang, "SitB") => 380,
            (Character.Douya, "SitA") => 394,
            (Character.Douya, "SitB") => 392,
            (Character.Bailong, "LookSeat") => 388,
            (Character.Lanxi, "LookSeat") => 380,
            (Character.Liuguang, "LookSeat") => 377,
            (Character.Douya, "LookSeat") => 388,
            _ => throw new ArgumentOutOfRangeException(nameof(sheet), sheet, id.ToString())
        };
    }

    // Align the palm and the far sole as one rigid pose. These are small
    // corrections to the camera roll in the two independently drawn views.
    private static float Roll(Character id, Wall side) => id switch
    {
        Character.Bailong => side == Wall.Left ? 3.22f : -2.1f,
        Character.Lanxi => side == Wall.Left ? 1.96f : 1.48f,
        _ => 0
    };

    internal readonly record struct Placement(RectangleF Bounds, float Angle, float SeatY, float Scale)
    {
        private float MidX => Bounds.X + Bounds.Width / 2;

        internal void Apply(Graphics g)
        {
            if (Angle == 0) return;
            g.TranslateTransform(MidX, SeatY);
            g.RotateTransform(Angle);
            g.TranslateTransform(-MidX, -SeatY);
        }

        internal Point Screen(int x, int y)
        {
            var (sin, cos) = MathF.SinCos(Angle * (MathF.PI / 180));
            float dx = Bounds.X + x * Scale - MidX;
            float dy = Bounds.Y + y * Scale - SeatY;
            return Point.Round(new PointF(MidX + cos * dx - sin * dy, SeatY + sin * dx + cos * dy));
        }
    }

    internal static Placement Place(Character id, Wall side, string sheet, int index,
        int w, int h, Size body, int depth)
    {
        int contact = Contact(id, sheet, index);
        float angle = sheet == "Perch" ? Roll(id, side) : 0;
        float sole = h - contact - 3 + Math.Max(0, angle * (index < 2 ? -.006f : .006f) * w);
        float scale = Math.Min((float)body.Width / w, body.Height * .735f / h);
        // Douya bends the near knee to fit a shallow bar, keeping the
        // scale of her face and the position of her far foot constant.
        if (depth > 0 && sole > 0 && !(id == Character.Douya && sheet == "Perch"))
            scale = Math.Min(scale, Math.Max(body.Height * .45f / h, depth / sole));
        float width = w * scale;
        float x = side switch { Wall.Left => 0, Wall.Right => body.Width - width, _ => (body.Width - width) / 2 };
        float plane = depth > 0 ? body.Height : body.Height - MathF.Ceiling(sole * scale);
        return new(new RectangleF(x, plane - contact * scale, width, h * scale), angle, plane, scale);
    }

    internal static Point Eyes(Character id, Size size, Cel pose, int depth)
    {
        if (!pose.OnEdge)
        {
            var face = Face(id, pose);
            return Point.Round(new PointF(face.X * size.Width, face.Y * size.Height));
        }
        bool left = pose.Side == Wall.Left;
        bool front = pose.Side == Wall.None;
        // Eye centres in the natural pose. A blink or a glance keeps the
        // same focus target through changes in the visible taskbar depth.
        var (w, h, focus) = (id, front) switch
        {
            (Character.Bailong, true) => (482,718,new Point(241,120)),
            (Character.Lanxi, true) => (508,710,new Point(249,108)),
            (Character.Liuguang, true) => (632,590,new Point(315,142)),
            (Character.Douya, true) => (554,626,new Point(266,119)),
            (Character.Bailong, false) => (586,606,PerchGaze.Focus(id, pose.Side)),
            (Character.Lanxi, false) => (592,592,PerchGaze.Focus(id, pose.Side)),
            (Character.Liuguang, false) => (558,528,PerchGaze.Focus(id, pose.Side)),
            (Character.Douya, false) => (558,628,PerchGaze.Focus(id, pose.Side)),
            _ => throw new ArgumentOutOfRangeException(nameof(id))
        };
        return Place(id, pose.Side, front ? "Seat" : "Perch", left ? 2 : 0,
            w, h, size, depth).Screen(focus.X, focus.Y);
    }

    private static PointF Face(Character id, Cel pose)
    {
        bool left = pose.Side == Wall.Left;
        if (pose.Mounted || pose.Boating) return new(left ? .45f : .55f, .22f);
        if (pose.Climbing) return id switch
        {
            Character.Bailong => left ? new(.114f,.179f) : new(.909f,.177f),
            Character.Lanxi => left ? new(.148f,.198f) : new(.870f,.244f),
            Character.Liuguang => left ? new(.156f,.209f) : new(.883f,.206f),
            Character.Douya => left ? new(.153f,.158f) : new(.852f,.166f),
            _ => throw new ArgumentOutOfRangeException(nameof(id))
        };
        if (pose.Riding || pose.InAir) return new PointF(.5f,.31f);
        var (x,y) = id switch
        {
            Character.Bailong => (193,105),
            Character.Lanxi => (184,99),
            Character.Liuguang => (199,101),
            Character.Douya => (183,83),
            _ => throw new ArgumentOutOfRangeException(nameof(id))
        };
        return new PointF(x / 384f, (y + 14 * pose.Grounding) / 416);
    }

    internal static PointF Grip(Character id, Wall side) => id switch
    {
        Character.Bailong => side == Wall.Left ? new(.704f,.068f) : new(.265f,.042f),
        Character.Lanxi => side == Wall.Left ? new(.677f,.034f) : new(.324f,.034f),
        Character.Liuguang => side == Wall.Left ? new(.802f,.035f) : new(.205f,.038f),
        Character.Douya => side == Wall.Left ? new(.812f,.074f) : new(.305f,.047f),
        _ => throw new ArgumentOutOfRangeException(nameof(id))
    };

    internal static (float Left, float Right, float Y) Handle(Character id, int column)
    {
        ReadOnlySpan<(float,float,float)> handles = id switch
        {
            Character.Bailong => [(.448f,.830f,.024f),(.446f,.824f,.024f),(.143f,.552f,.024f),(.143f,.560f,.025f)],
            Character.Lanxi => [(.454f,.836f,.035f),(.489f,.871f,.034f),(.133f,.512f,.035f),(.105f,.486f,.035f)],
            Character.Liuguang => [(.471f,.845f,.032f),(.471f,.845f,.031f),(.138f,.513f,.031f),(.136f,.511f,.031f)],
            Character.Douya => [(.422f,.826f,.035f),(.436f,.842f,.035f),(.119f,.562f,.037f),(.128f,.564f,.036f)],
            _ => throw new ArgumentOutOfRangeException(nameof(id))
        };
        return handles[column];
    }
}
