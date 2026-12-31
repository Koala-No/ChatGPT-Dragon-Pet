using System.ComponentModel;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Text.Json;

namespace BailongPet;

// The native layer is transparent to clicks everywhere the sprite has zero alpha.
internal sealed class Layer : IDisposable
{
    internal static Stream Asset(string name) =>
        typeof(Layer).Assembly.GetManifestResourceStream(name) ?? throw new FileNotFoundException(name);
    private readonly Sprite[][] clips;
    private readonly Texture climbing = new("climbCore"), flinch = new("climbFlinch"), details = new("climbDetails");
    private ClimbRig? rig;
    private readonly Texture blink = new("blink");
    // A turn often crosses a sheet boundary and immediately comes back.
    // Keep those tiles only for the duration of a standing gaze.
    private readonly Texture?[] gaze = new Texture?[4];
    private bool tracking;
    private Texture? resting;
    private readonly Hem hem = new();
    private Texture? active;
    private readonly DibSurface buffer = new();
    private Cel? current;
    private CompanionArt? companion;
    private OriginalArt? illustration;
    public int Depth { get; private set; }
    internal int? Crown => buffer.Crown;
    private sealed record Sprite(string Sheet, int X, int Y, int W, int H, double Scale, double Center, double Bottom);


    public Layer(Character character = Character.Bailong, bool original = false)
    {
        using var layout = Asset("Clips.json");
        clips = JsonSerializer.Deserialize<Sprite[][]>(layout) ?? throw new InvalidDataException("动画索引为空。");
        if (!clips.Select(row => row.Length).SequenceEqual(new[] { 7,8,8,4,5,8,6,6,6,8,8 }))
            throw new InvalidDataException("动作帧数和播放时序不匹配。");
        ChooseArt(character, original);
    }

    private void ChooseArt(Character character, bool original)
    {
        illustration = original ? new OriginalArt(character) : null;
        companion = !original && character != Character.Bailong ? new CompanionArt(character) : null;
    }

    public void SetCharacter(Character character, bool original = false)
    {
        ReleaseAnimation();
        resting = null;
        ChooseArt(character, original);
    }

    internal static string PortraitPath(Character character, bool original = false) => Portrait.Export(character, original);

    public void HideHem() => hem.Hide();

    internal (float start, float end)? Handle(Size size, int column) =>
        illustration?.Handle(size, column) ?? companion?.Handle(size, column);

    internal Point GripOffset(Rectangle pet, Wall side)
    {
        if (illustration != null) return illustration.Grip(pet, side) - (Size)AirGrip(pet, side);
        if (companion == null) return Point.Empty;
        return companion.Grip(pet, side) - (Size)AirGrip(pet,side);
    }

    public void Draw(PetSurface form, Cel cel, bool force = false, Point? destination = null)
    {
        var size = form.ClientSize;
        var origin = destination ?? form.Location;
        var bounds = new Rectangle(origin, size);
        int depth = cel.OnEdge ? Screen.FromRectangle(bounds).Bounds.Bottom - bounds.Bottom : 0;
        int overhang = SeatDepth(size, cel, depth);
        if (!force && size.Width == buffer.Width && Depth == overhang && cel == current)
        {
            if (origin != form.Location) form.Location = origin;
            return;
        }
        Depth = overhang;
        var canvas = new Size(size.Width, size.Height + overhang);
        Render(cel, buffer.Prepare(canvas), size.Height);
        if (overhang == 0 && hem.Visible) hem.Hide();
        buffer.Present(form.Handle, origin, size, Point.Empty);
        form.PresentedAt(origin);
        if (overhang > 0 && form.Visible)
        {
            var lower = new Rectangle(form.Left, form.Bottom, size.Width, overhang);
            hem.Bounds = lower;
            buffer.Present(hem.Handle, lower.Location, lower.Size, new Point(0, size.Height));
            LayerPosition.ShowOwned(hem, form);
        }
        current = cel;
    }

    internal int SeatDepth(Size size, Cel frame, int depth) =>
        !frame.OnEdge || depth <= 0 ? 0 :
        illustration?.Overhang(size, depth) ?? companion?.Overhang(size, depth) ?? Overhang(size.Width, depth, frame.Side);

    private Texture Sheet(string name)
    {
        if (name == "blink") return blink;
        return name is "master" or "seated" or "perchLeft" or "perchRight" or "cornerRight"
            ? Acquire(ref resting, name) : Acquire(ref active, name);
    }

    private Texture Looking(Cel pose, string name, int height)
    {
        if (!tracking)
        {
            ReleaseAction();
            tracking = true;
        }
        int slot = (pose.Row - 9) * 2 + pose.Column / 4;
        // The four sheets together stay within the size of one full-resolution
        // sheet. At large display sizes retain only the current quadrant.
        if (height > 320) slot = 0;
        return Acquire(ref gaze[slot], name);
    }

    private static Texture Acquire(ref Texture? texture, string name)
    {
        if (texture?.Name != name)
        {
            texture?.Dispose();
            texture = new Texture(name);
        }
        return texture;
    }

    private void FinishGaze()
    {
        foreach (var texture in gaze) texture?.Dispose();
        Array.Clear(gaze);
        tracking = false;
    }

    internal void Render(Cel cel, Bitmap target, int seatLine = 0)
    {
        var size = target.Size;
        bool looking = cel.Row is 9 or 10;
        if (tracking && !looking) FinishGaze();
        using (var g = Graphics.FromImage(target))
        {
            g.CompositingMode = CompositingMode.SourceCopy;
            g.Clear(Color.Transparent);
            g.InterpolationMode = InterpolationMode.Bilinear;
            g.PixelOffsetMode = PixelOffsetMode.Half;
            if (cel.Grounding > 0)
                g.TranslateTransform(0, MathF.Round(size.Height * .033f * cel.Grounding));
            if (illustration != null)
            {
                illustration.Draw(g, cel, size, seatLine);
                return;
            }
            if (companion != null)
            {
                companion.Draw(g, cel, size, seatLine);
                return;
            }
            if (cel.Reacting)
            {
                DrawExpression(g, cel, size, seatLine);
                return;
            }
            if (cel.OnEdge)
            {
                if (cel.Side != Wall.None) DrawCorner(g, cel, size.Width, seatLine);
                else DrawSeated(g, cel.Column, size.Width, seatLine, size.Height - seatLine);
                return;
            }
            if (cel.Boating)
            {
                SkyBoat.Draw(g,size,Sheet("cornerRight").AtScale(Math.Min(1f, size.Width / 1152f)),
                    cel.Side == Wall.Left,cel.Column,cel.Compact);
                return;
            }
            if (cel.InAir)
            {
                DrawAir(g,cel,size);
                return;
            }
            if (cel.Climbing || cel.Riding || cel.Strolling)
            {
                DrawTravel(g, cel, size);
                return;
            }
            var sprite = clips[cel.Row][cel.Column];
            var art = looking ? Looking(cel, sprite.Sheet, size.Height) : Sheet(sprite.Sheet);
            // Go from the original art straight to monitor pixels, anchored at the soles.
            double ratio = size.Height / 416.0;
            int width = (int)Math.Round(sprite.W * sprite.Scale * ratio);
            int height = (int)Math.Round(sprite.H * sprite.Scale * ratio);
            int x = (int)Math.Round(sprite.Center * ratio - width / 2d);
            int y = (int)Math.Round(sprite.Bottom * ratio) - height;
            art.Paint(g, new Rectangle(x,y,width,height),new Rectangle(sprite.X,sprite.Y,sprite.W,sprite.H));
        }
    }

    // Atlas anchors use the soles for standing, the seat for the taskbar and
    // the outside edge of the hair for the two mirrored corner poses.
    private readonly record struct Atlas(string Name, int Split, int A, int B, int Base, int Base2, int Height);
    private static readonly Atlas[] Expressions =
    [
        new("masterTouch",561,291,825,664,1364,654),
        new("masterPlay",580,298,830,668,1380,663),
        new("masterRest",561,291,824,640,1343,632),
        new("masterFriends",561,286,847,635,1335,625),
        new("seatedTouch",561,284,845,663,1364,650),
        new("seatedPlay",561,282,846,652,1366,645),
        new("seatedRest",561,281,842,646,1346,632),
        new("seatedFriends",561,277,838,659,1359,649),
        new("perchTouch",576,570,1146,545,1157,565),
        new("perchPlay",602,578,1178,563,1185,553),
        new("perchRest",578,570,1149,556,1173,562),
        new("perchFriends",578,571,1151,559,1176,566),
        new("cornerRightFall",627,598,1225,603,1230,596)
    ];

    private void DrawExpression(Graphics g, Cel cel, Size size, int seatLine)
    {
        int w = size.Width;
        int group = !cel.OnEdge ? 0 : cel.Side == Wall.None ? 4 : 8;
        var row = Expressions[group + cel.Column / 4];
        var art = Sheet(row.Name);
        bool first = cel.Column % 2 == 0, top = cel.Column % 4 < 2;
        float pivot = first ? row.A : row.B;
        int baseline = top ? row.Base : row.Base2;
        float scale, bottom, anchor = w * .5f;
        if (!cel.OnEdge)
        {
            scale = size.Height * (353f / 416) / row.Height;
            bottom = size.Height * (402.47f / 416);
        }
        else if (cel.Side == Wall.None)
        {
            var (s,lift) = Seat(w, size.Height - seatLine);
            scale = s * 1348 / row.Height;
            bottom = seatLine - lift + 103 * s;
        }
        else
        {
            scale = w * (280f / 384) / row.Height;
            bottom = cel.Column >= 16 ? seatLine + .005f * w : seatLine;
            if (cel.Side == Wall.Left)
            {
                g.TranslateTransform(w,0);
                g.ScaleTransform(-1,1);
            }
            anchor = w - (cel.Column == (int)Gesture.Wings ? 20 : 2) * scale;
        }
        int half = art.Height / 2;
        var source = Rectangle.FromLTRB(first ? 0 : row.Split, top ? 0 : half,
            first ? row.Split : art.Width, top ? half : 2*half);
        var dest = new RectangleF(anchor + (source.X - pivot) * scale, bottom + (source.Y - baseline) * scale,
            source.Width * scale, source.Height * scale);
        art.Paint(g, dest, source);
    }

    private static float AirScale(Size size) => size.Height * (.855f / 655);

    internal static Point AirGrip(Rectangle pet, Wall wall)
    {
        float scale = AirScale(pet.Size);
        return new(pet.Left + pet.Width/2 + (int)Math.Round((wall == Wall.Left ? 154 : -154) * scale),
            pet.Top + (int)Math.Round(pet.Height * .09f + 150 * scale));
    }

    private void DrawAir(Graphics g, Cel frame, Size size)
    {
        if (frame.Side == Wall.Left)
        {
            g.TranslateTransform(size.Width, 0);
            g.ScaleTransform(-1, 1);
        }
        int col = frame.Column;
        var tile = new Rectangle(col % 2 * 561, col / 2 * 701, 561, 701);
        int center = col switch { 0 => 276, 1 => 264, 2 => 278, _ => 271 };
        float s = AirScale(size);
        var position = new RectangleF(size.Width * .5f - center * s, size.Height * .09f, tile.Width * s, tile.Height * s);
        Sheet("airborne").Paint(g, position, tile);
    }

    private static readonly int[] StrideX = [318, 267, 324, 272];
    private static readonly int[] GroundY = [602, 602, 603, 607];
    internal static float RideScale(int width) => width * (.91f / 627);
    internal static float WalkScale(int height) => height * (.84f / 600);

    private void DrawTravel(Graphics g, Cel frame, Size size)
    {
        int column = frame.Column;
        int x = column % 2 * 627, y = column / 2 * 627;
        if (frame.Side == Wall.Left)
        {
            g.TranslateTransform(size.Width, 0);
            g.ScaleTransform(-1, 1);
        }

        // Register by the part of the body in contact with the wall, cord or floor.
        if (frame.Climbing)
        {
            float s = ClimbCycle.Scale(size.Height);
            g.TranslateTransform(size.Width, size.Height * .075f);
            g.ScaleTransform(s, s);
            var core = frame.Cycle.Panic > .25f ? flinch : climbing;
            rig ??= new ClimbRig();
            rig.Draw(g, core.AtScale(.49f * s), details.AtScale(.23f * s), frame.Cycle);
        }
        else if (frame.Riding)
        {
            float s = RideScale(size.Width);
            Sheet("ropeSlide").Paint(g, new RectangleF(size.Width * .5f - 322 * s, 0, 627 * s, 622 * s),
                new Rectangle(x, y, 627, 622));
        }
        else
        {
            float s = WalkScale(size.Height);
            int top = column == 3 ? -3 : 0;
            int h = GroundY[column] - top + 2;
            Sheet("trailWalk").Paint(g, new RectangleF(size.Width * .5f - StrideX[column] * s,
                size.Height - (h - 2) * s, 627 * s, h * s), new Rectangle(x, y + top, 627, h));
        }
    }

    // Coordinates in the original seated cel. The tail and skirt lie on scanline 1261.
    private const int SeatY = 1261, ShoeY = 1370, ArtWidth = 1065;
    private static float NaturalSeatScale(int width) => width * (240f / (384 * ArtWidth));
    // Settle the fabric a few source pixels over the lip. Only a disappearing
    // taskbar (zero depth) should lift the whole sprite to expose the shoes.
    internal static (float Scale, int Lift) Seat(int width, int depth)
    {
        float scale = NaturalSeatScale(width);
        int lift = depth > 0 ? -(int)MathF.Ceiling(7 * scale) :
            (int)MathF.Ceiling((ShoeY - SeatY) * scale);
        return (scale, lift);
    }
    // Handed drawings have independent shoe planes. Mirror the hit geometry
    // about the wall, but keep the hand, eyes and accessories in the artwork.
    internal readonly record struct CornerPose(float X, float Y, float Scale)
    {
        internal PointF Local(Point point) => new((point.X - X) / Scale, (point.Y - Y) / Scale);
    }
    internal static CornerPose Corner(int width, int line, bool left)
    {
        float scale = width * (280f / 384) / (left ? 996 : 1074);
        return new(MathF.Round(left ? -54 * scale : width - 1229 * scale),
            line - MathF.Round((left ? 989 : 1027) * scale), scale);
    }
    internal static int Overhang(int width, int depth, Wall side = Wall.None) =>
        Math.Clamp((int)Math.Ceiling(side == Wall.None ? (ShoeY - SeatY + 7) * NaturalSeatScale(width) :
            width * .106f), 0, Math.Max(0, depth));

    private void DrawCorner(Graphics g, Cel cel, int width, int seatLine)
    {
        bool left = cel.Side == Wall.Left;
        var (origin, top, scale) = Corner(width, seatLine, left);
        int pose = cel.Column;
        if (pose is >= 1 and <= 4)
        {
            var sheet = Sheet(left ? "perchLeftActs" : "perchRightActs");
            int x = ((pose - 1) % 2) * 627, y = ((pose - 1) / 2) * 627;
            float d = MathF.Round(1254 * scale);
            sheet.Paint(g, new RectangleF(origin, top, d, d), new Rectangle(x, y, 627, 627));
            return;
        }
        var body = Sheet(left ? "perchLeft" : "perchRight").AtScale(scale);
        g.DrawImageUnscaled(body, (int)origin, (int)top);
        if (pose >= 5)
        {
            g.TranslateTransform(origin, top);
            g.ScaleTransform(scale, scale);
            double angle = (pose - 5) * (Math.PI / 8);
            int dx = (int)Math.Round(8 * Math.Sin(angle)), dy = -(int)Math.Round(5 * Math.Cos(angle));
            ShiftPupil(g, body, scale, left ? 394 : 854, left ? 436 : 474, dx, dy, 22);
            ShiftPupil(g, body, scale, left ? 504 : 731, left ? 415 : 452, dx / 2, dy, 14);
        }
    }

    private void DrawSeated(Graphics g, int pose, int width, int seatLine, int depth)
    {
        var (scale, lift) = Seat(width,depth);
        seatLine -= lift;
        var body = Sheet(pose switch { 3 => "seatedWave", 4 => "seatedWaveOut", _ => "seated" }).AtScale(scale);
        int left = (width-body.Width)/2, top = seatLine - (int)MathF.Round(SeatY*scale);
        g.DrawImageUnscaled(body, left, top);
        if (pose is 0 or 3 or 4) return;
        g.TranslateTransform(left, top);
        g.ScaleTransform(scale, scale);
        if (pose is 1 or 2)
        {
            var eyes = Sheet("blink");
            int x = pose == 1 ? 222 : 977;
            eyes.Paint(g,new Rectangle(275,510,523,145),new Rectangle(x,336,342,95),scale);
        }
        if (pose >= 5)
        {
            double angle = (pose - 5) * (Math.PI / 8);
            int dx = (int)Math.Round(11 * Math.Sin(angle)), dy = -(int)Math.Round(6 * Math.Cos(angle));
            ShiftPupil(g, body, scale, 428, 589, dx, dy, 28);
            ShiftPupil(g, body, scale, 654, 573, dx, dy, 28);
        }
    }

    private static void ShiftPupil(Graphics g, Bitmap image, float scale, int x, int y, int dx, int dy, int radius)
    {
        using var iris = new GraphicsPath();
        iris.AddEllipse(x - radius, y - 18, radius * 2, 41);
        g.SetClip(iris);
        g.DrawImage(image, new RectangleF(x - 30, y - 20, 60, 45),
            new RectangleF((x - 30 - dx)*scale, (y - 20 - dy)*scale, 60*scale, 45*scale), GraphicsUnit.Pixel);
    }

    public void ReleaseAction()
    {
        illustration?.ReleaseAction();
        companion?.ReleaseAction();
        ReleaseMotionTiles();
    }

    private void ReleaseMotionTiles()
    {
        rig?.Dispose();
        rig = null;
        active?.Dispose();
        active = null;
        climbing.Evict();
        flinch.Evict();
        details.Evict();
    }

    public void ReleaseAnimation()
    {
        illustration?.Dispose();
        companion?.Dispose();
        ReleaseMotionTiles();
        FinishGaze();
        current = null;
        buffer.Release();
        blink.Evict();
        resting?.Evict();
    }

    public void Dispose()
    {
        hem.Dispose();
        ReleaseAnimation();
        buffer.Dispose();
    }

}

internal sealed class DibSurface : IDisposable
{
    private readonly nint dc;
    private nint handle, original, bits;
    private Bitmap? pixels;
    private int? crown;
    internal int? Width => pixels?.Width;

    // The DIB is a tightly packed, top-down PArgb buffer. Scan it only if a
    // quota badge needs placement, once for each new drawing.
    internal unsafe int? Crown
    {
        get
        {
            if (pixels == null || crown.HasValue) return crown;
            int width = pixels.Width;
            var data = new ReadOnlySpan<uint>((void*)bits, checked(width * pixels.Height));
            int first = data.IndexOfAnyInRange(0x60000000u, uint.MaxValue);
            if (first >= 0) crown = first / width;
            return crown;
        }
    }
    internal nint MenuBitmap()
    {
        // USER32 selects each menu icon into its own DC while drawing the popup.
        SelectObject(dc,original);
        return handle;
    }

    public DibSurface()
    {
        dc = CreateCompatibleDC(0);
        if (dc == 0) throw new Win32Exception();
    }

    internal Bitmap Prepare(Size size)
    {
        crown = null;
        if (pixels != null && pixels.Size == size) return pixels;
        Release();
        var header = new BitmapInfo { size = 40, width = size.Width, height = -size.Height, planes = 1, bits = 32 };
        handle = CreateDIBSection(dc, ref header, 0, out bits, 0, 0);
        if (handle == 0) throw new Win32Exception();
        original = SelectObject(dc, handle);
        pixels = new Bitmap(size.Width, size.Height, 4 * size.Width, PixelFormat.Format32bppPArgb, bits);
        return pixels;
    }

    internal void Present(nint window, Point origin, Size size, Point source)
    {
        var blend = new Blend { opacity = 255, alpha = 1 };
        if (!UpdateLayeredWindow(window, 0, ref origin, ref size, dc, ref source, 0, ref blend, 2))
            throw new Win32Exception();
    }

    internal void Release()
    {
        if (pixels == null) return;
        pixels.Dispose();
        SelectObject(dc, original);
        DeleteObject(handle);
        pixels = null;
        bits = 0;
        crown = null;
    }

    public void Dispose()
    {
        Release();
        DeleteDC(dc);
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct BitmapInfo
    {
        public int size, width, height;
        public short planes, bits;
        public int compression, length, ppmX, ppmY, colors, important;
    }
    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    private struct Blend { public byte mode, flags, opacity, alpha; }

    [DllImport("gdi32.dll", SetLastError = true)] private static extern nint CreateCompatibleDC(nint hdc);
    [DllImport("gdi32.dll", SetLastError = true)] private static extern nint CreateDIBSection(nint dc, ref BitmapInfo info, int usage, out nint bits, nint map, int offset);
    [DllImport("gdi32.dll")] private static extern nint SelectObject(nint dc, nint obj);
    [DllImport("gdi32.dll")] private static extern bool DeleteDC(nint dc);
    [DllImport("gdi32.dll")] private static extern bool DeleteObject(nint obj);
    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool UpdateLayeredWindow(nint hwnd, nint target, ref Point location,
        ref Size size, nint src, ref Point offset, int color, ref Blend blend, int flags);
}
