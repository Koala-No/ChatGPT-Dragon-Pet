using System.Drawing.Drawing2D;

namespace BailongPet;

// Both strips are independent of the pet's hit target. Only the active strip is painted.
internal sealed class Scenery : PassThroughSurface
{
    private readonly DibSurface buffer = new();
    private (bool Compact, int Step)? cloud;

    internal void Support(Form owner, Rectangle area, float growth, bool compact)
    {
        int step = (int)MathF.Round(growth * 24);
        if (step == 0) { ResetSurface(); return; }
        var strip = Cloud.Bounds(owner.Bounds, area, compact);
        if (cloud == (compact, step) && Size == strip.Size)
        {
            if (Location != strip.Location) Location = strip.Location;
            return;
        }
        PaintAt(owner, strip, g => Cloud.Draw(g, strip.Size, step / 24f, compact));
        cloud = (compact, step);
    }

    internal void ResetSurface()
    {
        cloud = null;
        if (Visible) Hide();
        buffer.Release();
    }

    public void PaintAt(Form owner, Rectangle strip, Action<Graphics> paint)
    {
        cloud = null;
        using (var g = Graphics.FromImage(buffer.Prepare(strip.Size)))
        {
            g.Clear(Color.Transparent);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            paint(g);
        }
        if (Size != strip.Size) Size = strip.Size;
        buffer.Present(Handle, strip.Location, strip.Size, Point.Empty);
        PresentedAt(strip.Location);
        LayerPosition.ShowOwned(this, owner);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing && !IsDisposed) buffer.Dispose();
        base.Dispose(disposing);
    }
}

internal static class Zipline
{
    private const float HandleY = 64, MaxBend = 19, Outline = 11;

    // One strip for all three crossings, including a release below the roof.
    // Bound the Bézier controls, round caps and antialiasing fringe as well.
    internal static Rectangle Bounds(Rectangle area, int petWidth, int maxDrop)
    {
        float scale = Layer.RideScale(petWidth);
        float reach = (HandleY + MaxBend) * scale + Outline * .5f * Math.Max(.34f, scale);
        return new(area.X, area.Y, area.Width, maxDrop + (int)MathF.Ceiling(reach) + 1);
    }

    internal static void Draw(Graphics g, Rectangle area, Rectangle pet, (float start, float end)? handle = null)
    {
        float scale = Layer.RideScale(pet.Width);
        float origin = pet.Left - area.Left;
        var (start, endX) = handle ?? (pet.Width * .5f - 85 * scale, pet.Width * .5f + 85 * scale);
        float y = pet.Top - area.Top + HandleY * scale;
        float end = 15 * scale;
        float weight = Math.Max(.34f, scale);
        using var cable = new GraphicsPath();
        Span(0, end, origin + start, y);
        cable.StartFigure();
        Span(origin + endX, y, area.Width, end);
        void Span(float a, float ay, float b, float by)
        {
            float sag = Math.Min(MaxBend * scale, (b - a) * .026f);
            cable.AddBezier(a, ay, a + (b-a)/3, (2*ay+by)/3+sag,
                b - (b-a)/3, (ay+2*by)/3+sag, b, by);
        }
        Pen Stroke(Color color, float thickness) => new(color, thickness * weight);
        using var edge = Stroke(Color.FromArgb(62,46,83), Outline);
        edge.StartCap = edge.EndCap = LineCap.Round;
        using var cord = Stroke(Color.FromArgb(199,179,224),7f);
        using var glint = Stroke(Color.FromArgb(255,249,255),4.3f);
        glint.DashPattern = [1.55f,1.05f];
        glint.DashCap = DashCap.Round;
        g.DrawPath(edge,cable);
        g.DrawPath(cord,cable);
        g.DrawPath(glint,cable);
    }
}

internal sealed class FlowerTrail(Random random) : IDisposable
{
    private sealed record Plant(float X, long Born, int Lifetime, int Type, float Height, float Lean)
    {
        public Bitmap? Bloom;
    }
    private readonly List<Plant> plants = [];
    private static readonly Color[] Petals = [Color.FromArgb(255,250,255), Color.FromArgb(225,196,255),
        Color.FromArgb(255,193,212), Color.FromArgb(166,220,255), Color.FromArgb(255,227,160)];
    private float scale;
    public Rectangle Bounds { get; private set; }
    public int Count => plants.Count;

    // Group edges into 128 px intervals so a moving foot rarely resizes the DIB.
    internal Rectangle VisibleBounds
    {
        get
        {
            float left = plants[0].X, right = left;
            foreach (var plant in plants)
            {
                left = Math.Min(left, plant.X);
                right = Math.Max(right, plant.X);
            }
            int start = Math.Max(0, (int)MathF.Floor((left - 28 * scale) / 128) * 128);
            int end = Math.Min(Bounds.Width, (int)MathF.Ceiling((right + 28 * scale) / 128) * 128);
            return new Rectangle(Bounds.Left + start, Bounds.Top, end - start, Bounds.Height);
        }
    }

    public void Clear()
    {
        foreach (var p in plants) p.Bloom?.Dispose();
        plants.Clear();
    }
    public void Dispose() => Clear();
    public void Expire(long now)
    {
        for (int i = plants.Count-1; i >= 0; i--)
            if (now - plants[i].Born >= plants[i].Lifetime) Remove(i);
    }
    private void Remove(int index)
    {
        plants[index].Bloom?.Dispose();
        plants.RemoveAt(index);
    }

    private void SetStrip(Rectangle area, Rectangle pet)
    {
        float s = Math.Clamp(pet.Width / 306f, .64f, 2.75f);
        int height = (int)Math.Ceiling(56 * s);
        var strip = new Rectangle(area.Left, area.Bottom - height, area.Width, height);
        if (strip != Bounds) Clear();
        Bounds = strip;
        scale = s;
    }

    public void Step(Rectangle area, Rectangle pet, bool goingLeft, long now)
    {
        SetStrip(area,pet);
        float x = pet.Left + pet.Width * (goingLeft ? .57f : .43f) - area.Left;
        if (plants.Count != 0 && Math.Abs(plants[^1].X - x) < 29 * scale) return;
        plants.Add(new Plant(x, now, random.Next(8200, 11800), random.Next(7),
            random.Next(21, 40), random.Next(-9, 10)));
    }

    public void Settle(Rectangle area, Rectangle pet, Wall wall, long now)
    {
        SetStrip(area,pet);
        float center = pet.Left - area.Left + pet.Width * (wall switch
        {
            Wall.Left => .36f, Wall.Right => .64f, _ => .5f
        });
        float hem = pet.Width * (wall == Wall.None ? .30f : .34f);
        float reach = hem + 99 * scale;
        for (int i=plants.Count-1; i>=0; i--)
            if (Math.Abs(plants[i].X-center) < reach+18*scale) Remove(i);
        for (int side = -1; side <= 1; side += 2)
        {
            float available = (side < 0 ? center : area.Width - center) - 18 * scale;
            float outer = Math.Min(reach, available);
            float inner = Math.Min(hem - 8 * scale, outer * .55f);
            int count = Math.Clamp(1 + (int)Math.Round((outer-inner) / (22 * scale)), 3, 6);
            int shade = random.Next(Petals.Length);
            for (int i = 0; i < count; i++)
            {
                float distance = float.Lerp(inner, outer, i / (count - 1f));
                float x = center + distance * side;
                int type = i % 3 == 1 ? Petals.Length : (shade + i) % Petals.Length;
                int height = (i % 2 == 0 ? 30 : 23) + random.Next(10);
                plants.Add(new Plant(x, now + i * 115, 21_000, type, height, side * random.Next(2,8)));
            }
        }
    }

    private static float Smooth(float t)
    {
        t = Math.Clamp(t, 0, 1);
        return t * t * (3 - 2 * t);
    }

    public void Draw(Graphics g, long now)
    {
        foreach (var p in plants)
        {
            long age = now - p.Born;
            if (age <= 0) continue;
            float opacity = Smooth((p.Lifetime - age) / 1200f);
            float grow = Smooth(age / 490f) * opacity;
            if (grow < .01f) continue;
            float sway = MathF.Sin((now % 90000) * .0025f + p.X * .13f);
            var state = g.Save();
            g.TranslateTransform(p.X, Bounds.Height);
            if (age >= 660 && opacity == 1)
            {
                // Fully grown plants only bend in the wind. Keep their petals and
                // leaves in a small premultiplied tile until the fade begins.
                var tile = p.Bloom ??= Mature(p);
                g.RotateTransform(sway * 3.7f);
                g.DrawImage(tile,new Rectangle(-tile.Width / 2,-tile.Height,tile.Width,tile.Height),
                    0,0,tile.Width,tile.Height,GraphicsUnit.Pixel);
            }
            else
            {
                g.ScaleTransform(scale, scale);
                PaintPlant(g,p,age,sway,grow,opacity);
            }
            g.Restore(state);
        }
    }

    private Bitmap Mature(Plant p)
    {
        int half = (int)Math.Ceiling(22*scale);
        var image = new Bitmap(half*2,Bounds.Height,System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
        using var painter = Graphics.FromImage(image);
        painter.SmoothingMode = SmoothingMode.AntiAlias;
        painter.PixelOffsetMode = PixelOffsetMode.HighQuality;
        painter.TranslateTransform(half,Bounds.Height);
        painter.ScaleTransform(scale,scale);
        PaintPlant(painter,p,700,0,1,1);
        return image;
    }

    private static void PaintPlant(Graphics g, Plant p, long age, float sway, float grow, float opacity)
    {
        int alpha = (int)(opacity * 255);
        float x = (p.Lean + sway * 2.5f) * grow, y = -p.Height * grow;
        using var shadow = new Pen(Color.FromArgb(alpha, 43, 88, 72), 2.65f) { LineJoin = LineJoin.Round };
        using var stem = new Pen(Color.FromArgb(alpha, 162, 215, 133), 1.15f);
        using var deep = new SolidBrush(Color.FromArgb(alpha, 81, 159, 117));
        using var fresh = new SolidBrush(Color.FromArgb(alpha, 162, 216, 132));
        using var rim = new Pen(Color.FromArgb(alpha, 50, 104, 86), .85f);
        for (int i = -3; i <= 3; i++)
        {
            float h = -(9 + ((p.Type * 7 + i * 3 + 10) % 12)) * grow;
            Leaf(g, i * 2.6f, 1, i * 5.4f + sway, h, 2.6f * grow, (i & 1) == 0 ? fresh : deep, rim);
        }
        if (p.Type < Petals.Length)
        {
            g.DrawBezier(shadow, 0, 0, -x * .22f, y * .28f, x, y * .71f, x, y);
            g.DrawBezier(stem, 0, 0, -x * .22f, y * .28f, x, y * .71f, x, y);
            Leaf(g, x * .3f, y * .38f, x * .3f - 8 * grow, y * .64f, 3.2f * grow, deep, rim);
            Leaf(g, x * .45f, y * .46f, x * .5f + 9 * grow, y * .72f, 3.8f * grow, fresh, rim);
            float open = Smooth((age - 230) / 430f) * opacity;
            if (open > .04f)
            {
                g.TranslateTransform(x, y);
                g.ScaleTransform(open, open);
                g.RotateTransform(p.Lean * 5 + sway * 9);
                using var petals = new SolidBrush(Color.FromArgb(alpha, Petals[p.Type]));
                using var outline = new Pen(Color.FromArgb(alpha, 107, 73, 113), .95f);
                using var pollen = new SolidBrush(Color.FromArgb(alpha, 255, 184, 67));
                for (int i = 0; i < 5; i++)
                {
                    g.RotateTransform(72);
                    g.FillEllipse(petals, -3.65f, -9, 7.3f, 9.2f);
                    g.DrawEllipse(outline, -3.65f, -9, 7.3f, 9.2f);
                }
                g.FillEllipse(pollen, -3, -3, 6, 6);
                g.DrawEllipse(outline, -3, -3, 6, 6);
            }
        }
    }

    private static void Leaf(Graphics g, float x, float y, float a, float b, float width, Brush fill, Pen pen)
    {
        float mx = (x+a)*.5f, my = (y+b)*.5f;
        using var path = new GraphicsPath();
        path.AddBezier(x, y, mx-width, my, a-width, my, a, b);
        path.AddBezier(a, b, a+width, my, mx+width, my, x, y);
        g.FillPath(fill, path);
        g.DrawPath(pen, path);
    }
}
