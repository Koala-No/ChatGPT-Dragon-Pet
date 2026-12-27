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
    private readonly Texture wave = new("seatedWave"), waveOut = new("seatedWaveOut");
    private Texture? resting;
    private readonly Hem hem = new();
    private Texture? active;
    private readonly DibSurface buffer = new();
    private Cel? current;
    public int Depth { get; private set; }
    private sealed record Sprite(string Sheet, int X, int Y, int W, int H, double Scale, double Center, double Bottom);


    public Layer()
    {
        using var layout = Asset("Clips.json");
        clips = JsonSerializer.Deserialize<Sprite[][]>(layout) ?? throw new InvalidDataException("动画索引为空。");
        if (!clips.Select(row => row.Length).SequenceEqual(new[] { 7,8,8,4,5,8,6,6,6,8,8 }))
            throw new InvalidDataException("动作帧数和播放时序不匹配。");
    }

    public void HideHem() => hem.Hide();

    public void Draw(PetSurface form, Cel cel, bool force = false, Point? destination = null)
    {
        var size = form.ClientSize;
        var origin = destination ?? form.Location;
        if (!force && cel == current && size.Width == buffer.Width)
        {
            if (origin != form.Location) form.Location = origin;
            return;
        }
        var bounds = new Rectangle(origin, size);
        int overhang = cel.OnEdge ? Overhang(size.Width, Screen.FromRectangle(bounds).Bounds.Bottom - bounds.Bottom, cel.Side) : 0;
        Depth = overhang;
        var canvas = new Size(size.Width, size.Height + overhang);
        Render(cel, buffer.Prepare(canvas), size.Height);
        if (overhang == 0 && hem.Visible) hem.Hide();
        buffer.Present(form.Handle, origin, size, Point.Empty);
        form.PresentedAt(origin);
        if (overhang > 0 && form.Visible)
        {
            var lower = new Rectangle(form.Left, form.Bottom, size.Width, overhang);
            hem.TopMost = form.TopMost;
            hem.Bounds = lower;
            buffer.Present(hem.Handle, lower.Location, lower.Size, new Point(0, size.Height));
            if (!hem.Visible) hem.Show(form);
        }
        current = cel;
    }

    private Texture Sheet(string name)
    {
        ref var texture = ref (name is "master" or "seated" or "cornerLeft" or "cornerRight" ? ref resting : ref active);
        if (texture?.Name != name)
        {
            texture?.Dispose();
            texture = new Texture(name);
        }
        return texture;
    }

    internal void Render(Cel cel, Bitmap target, int seatLine = 0)
    {
        var size = target.Size;
        using (var g = Graphics.FromImage(target))
        {
            g.CompositingMode = CompositingMode.SourceCopy;
            g.Clear(Color.Transparent);
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.PixelOffsetMode = PixelOffsetMode.Half;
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
                SkyBoat.Draw(g,size,Sheet("cornerRight").Bitmap,cel.Side == Wall.Left,cel.Column);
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
            var art = Sheet(sprite.Sheet);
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
        new("cornerRightTouch",627,585,1213,603,1230,596),
        new("cornerRightPlay",627,610,1237,600,1227,593),
        new("cornerRightRest",627,606,1233,608,1235,598),
        new("cornerRightFriends",627,586,1213,601,1228,587),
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
            float s = SeatScale(w, size.Height - seatLine);
            scale = s * 1348 / row.Height;
            bottom = seatLine + 103 * s;
        }
        else
        {
            scale = CornerScale(w) * 1245 / row.Height;
            bottom = seatLine + .005f * w;
            if (cel.Side == Wall.Left)
            {
                g.TranslateTransform(w,0);
                g.ScaleTransform(-1,1);
            }
            anchor = w - (cel.Column == (int)Gesture.Wings ? 12 : 2) * scale;
        }
        int half = group == 8 ? 627 : 701;
        var source = Rectangle.FromLTRB(first ? 0 : row.Split, top ? 0 : half,
            first ? row.Split : group == 8 ? 1254 : 1122, top ? half : 2*half);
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
            ClimbRig.Draw(g, core.AtScale(.49f * s), details.AtScale(.23f * s), frame.Cycle);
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
    internal static float SeatScale(int width,int depth) => Math.Min(NaturalSeatScale(width),depth / (float)(ShoeY - SeatY));
    internal static float CornerScale(int width) => width * (280f / (384 * 1240));
    internal static int Overhang(int width, int depth, Wall side = Wall.None) =>
        Math.Clamp((int)Math.Ceiling(side == Wall.None ? (ShoeY - SeatY) * NaturalSeatScale(width) : width * .008), 0, Math.Max(0, depth));

    private void DrawCorner(Graphics g, Cel cel, int width, int seatLine)
    {
        bool left = cel.Side == Wall.Left;
        float scale = CornerScale(width);
        g.TranslateTransform(left ? -4 * scale : width - 1248 * scale, seatLine - 1245 * scale);
        g.ScaleTransform(scale, scale);
        int pose = cel.Column;
        if (pose is >= 1 and <= 4)
        {
            var sheet = Sheet(left ? "cornerLeftActs" : "cornerRightActs");
            int x = ((pose - 1) % 2) * 627, y = ((pose - 1) / 2) * 627;
            var source = left ? new Rectangle(x + 36, y + 3, 571, 583) : new Rectangle(x + 10, y + 3, 588, 605);
            var target = left ? new Rectangle(3, 0, 1223, 1255) : new Rectangle(23, 0, 1229, 1256);
            sheet.Paint(g, target, source);
            return;
        }
        var body = Sheet(left ? "cornerLeft" : "cornerRight").Bitmap;
        var tile = new Rectangle(0, 0, body.Width, body.Height);
        g.DrawImage(body, tile, tile, GraphicsUnit.Pixel);
        if (pose >= 5)
        {
            double angle = (pose - 5) * (Math.PI / 8);
            int dx = (int)Math.Round(8 * Math.Sin(angle)), dy = -(int)Math.Round(5 * Math.Cos(angle));
            ShiftPupil(g, body, left ? 391 : 862, 515, dx, dy, 22);
            ShiftPupil(g, body, left ? 518 : 733, 490, dx / 2, dy, 14);
        }
    }

    private void DrawSeated(Graphics g, int pose, int width, int seatLine, int depth)
    {
        float scale = SeatScale(width,depth);
        if (pose is 3 or 4)
        {
            var gesture = (pose == 3 ? wave : waveOut).AtScale(scale);
            g.DrawImageUnscaled(gesture,(width-gesture.Width)/2,seatLine-(int)Math.Round(SeatY*scale));
            return;
        }
        g.TranslateTransform((width - ArtWidth * scale) * .5f, seatLine - SeatY * scale);
        g.ScaleTransform(scale, scale);
        var body = Sheet("seated").Bitmap;
        g.DrawImage(body, new Rectangle(0, 0, ArtWidth, ShoeY), 0, 0, ArtWidth, ShoeY, GraphicsUnit.Pixel);
        if (pose is 1 or 2)
        {
            var eyes = Sheet("blink");
            int x = pose == 1 ? 222 : 977;
            eyes.Paint(g,new Rectangle(275,510,523,145),new Rectangle(x,336,342,95));
        }
        if (pose >= 5)
        {
            double angle = (pose - 5) * (Math.PI / 8);
            int dx = (int)Math.Round(11 * Math.Sin(angle)), dy = -(int)Math.Round(6 * Math.Cos(angle));
            ShiftPupil(g, body, 428, 589, dx, dy, 28);
            ShiftPupil(g, body, 654, 573, dx, dy, 28);
        }
    }

    private static void ShiftPupil(Graphics g, Bitmap image, int x, int y, int dx, int dy, int radius)
    {
        using var iris = new GraphicsPath();
        iris.AddEllipse(x - radius, y - 18, radius * 2, 41);
        g.SetClip(iris);
        g.DrawImage(image, new Rectangle(x - 30, y - 20, 60, 45),
            x - 30 - dx, y - 20 - dy, 60, 45, GraphicsUnit.Pixel);
    }

    public void ReleaseSheet()
    {
        active?.Dispose();
        active = null;
    }

    public void ReleaseAnimation()
    {
        ReleaseSheet();
        wave.Evict();
        waveOut.Evict();
        resting?.Evict();
        climbing.Evict();
        flinch.Evict();
        details.Evict();
    }

    public void Dispose()
    {
        hem.Dispose();
        buffer.Dispose();
        ReleaseAnimation();
        resting?.Dispose();
    }

}

internal sealed class DibSurface : IDisposable
{
    private readonly nint dc;
    private nint handle, original;
    private Bitmap? pixels;
    internal int? Width => pixels?.Width;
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
        if (pixels != null && pixels.Size == size) return pixels;
        Release();
        var header = new BitmapInfo { size = 40, width = size.Width, height = -size.Height, planes = 1, bits = 32 };
        handle = CreateDIBSection(dc, ref header, 0, out nint bits, 0, 0);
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

    private void Release()
    {
        if (pixels == null) return;
        pixels.Dispose();
        SelectObject(dc, original);
        DeleteObject(handle);
        pixels = null;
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
