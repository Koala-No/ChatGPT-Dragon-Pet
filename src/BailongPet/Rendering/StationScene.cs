using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Text.Json.Serialization;

namespace BailongPet;

[JsonConverter(typeof(JsonStringEnumConverter<StationBackdrop>))]
internal enum StationBackdrop { Observatory, Seaside, Maple, Winter }

internal static class StationScenery
{
    internal static Icon LoadIcon()
    {
        using var stream=Layer.Asset("Station.ico");
        using var icon=new Icon(stream,32,32);
        return (Icon)icon.Clone();
    }

    internal static string Title(this StationBackdrop scene) => scene switch
    {
        StationBackdrop.Observatory => "星海邮局",
        StationBackdrop.Seaside => "海风车站",
        StationBackdrop.Maple => "枫糖书屋",
        StationBackdrop.Winter => "初雪温室",
        _ => throw new ArgumentOutOfRangeException(nameof(scene))
    };

    internal static string Surprise(this StationBackdrop scene) => scene switch
    {
        StationBackdrop.Observatory => "放烟花",
        StationBackdrop.Seaside => "吹泡泡",
        StationBackdrop.Maple => "扬起枫叶",
        StationBackdrop.Winter => "撒一把雪",
        _ => throw new ArgumentOutOfRangeException(nameof(scene))
    };

    // Front edge of each painted sill, measured in the 1536 × 1024 source.
    internal static int Sill(this StationBackdrop scene) => scene switch
    {
        StationBackdrop.Observatory => 839,
        StationBackdrop.Seaside => 862,
        StationBackdrop.Maple => 775,
        StationBackdrop.Winter => 806,
        _ => throw new ArgumentOutOfRangeException(nameof(scene))
    };

    internal static Bitmap Background(this StationBackdrop scene, int width)
    {
        using var source = Layer.Asset($"Scenery.{scene}.png");
        using var image = Image.FromStream(source);
        if (image.Size != new Size(1536,1024)) throw new InvalidDataException($"{scene} 的窗台位置需要重新标定。");
        return Scale(image,width);
    }

    internal static Bitmap Scale(Image image,int width)
    {
        var scaled = new Bitmap(width,(width*2+1)/3,PixelFormat.Format32bppPArgb);
        using var g = Graphics.FromImage(scaled);
        g.CompositingMode = CompositingMode.SourceCopy;
        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
        g.PixelOffsetMode = PixelOffsetMode.Half;
        using var wrap = new ImageAttributes();
        wrap.SetWrapMode(WrapMode.TileFlipXY);
        g.DrawImage(image,new Rectangle(Point.Empty,scaled.Size),0,0,image.Width,image.Height,GraphicsUnit.Pixel,wrap);
        return scaled;
    }
}

// Only small thumbnails and avatars survive a visit. The editor and frame use
// the same decoded backgrounds while the editor is open. Exports have their
// own renderer on another thread and never touch these GDI+ objects.
internal sealed class StationAlbum : IDisposable
{
    private readonly Bitmap?[] prints = new Bitmap?[Enum.GetValues<StationBackdrop>().Length];
    private readonly Bitmap?[] thumbs = new Bitmap?[Enum.GetValues<StationBackdrop>().Length];
    private readonly Bitmap?[,] heads = new Bitmap?[CharacterProfile.All.Length,2];
    private int width;

    internal void Open(int screenWidth)
    {
        width=Math.Clamp(screenWidth,576,1536);
        if (thumbs.All(item=>item!=null)) return;
        Parallel.For(0,thumbs.Length,new ParallelOptions { MaxDegreeOfParallelism=4 },i =>
        {
            var full=((StationBackdrop)i).Background(width);
            prints[i]=full;
            thumbs[i]=StationScenery.Scale(full,320);
        });
    }

    internal Bitmap Thumbnail(StationBackdrop place) => (Bitmap)thumbs[(int)place]!.Clone();

    internal Bitmap Head(Character id,bool original)
    {
        ref var portrait=ref heads[(int)id,original ? 1 : 0];
        if (portrait==null)
        {
            var profile=CharacterProfile.All[(int)id].SkinFor(original);
            using var image=Layer.Asset(profile.IconFile);
            using var icon=new Icon(image,256,256);
            portrait=icon.ToBitmap();
        }
        return (Bitmap)portrait.Clone();
    }

    internal Bitmap Picture(StationBackdrop place,int pixels)
    {
        if (width==0 || pixels>1536) return place.Background(pixels);
        int i=(int)place;
        if (prints[i]==null || prints[i]!.Width<pixels)
        {
            var next=place.Background(Math.Max(pixels,width));
            prints[i]?.Dispose();
            prints[i]=next;
        }
        var art=prints[i]!;
        return art.Width==pixels ? (Bitmap)art.Clone() : StationScenery.Scale(art,pixels);
    }

    internal void Close()
    {
        width=0;
        foreach (var print in prints) print?.Dispose();
        Array.Clear(prints);
    }

    public void Dispose()
    {
        Close();
        foreach (var item in thumbs) item?.Dispose();
        Array.Clear(thumbs);
        foreach (var head in heads) head?.Dispose();
        Array.Clear(heads);
    }
}

internal readonly record struct StationActor(Character Id, bool Original, Cel Expression,float Offset=0)
{
    internal static float SeatX(int index,int count)
    {
        float step=count switch
        {
            1 => 0, 2 => .305f, 3 => .260f, 4 => .215f,
            _ => throw new ArgumentOutOfRangeException(nameof(count))
        };
        return .5f+(index-(count-1)*.5f)*step;
    }

    // Wave is a standing animation. A high five fits the same touch on a seat.
    internal static Gesture Seated(Gesture pose) => pose == Gesture.Wave ? Gesture.HighFive : pose;

    internal static void Blink(Span<StationActor> actors, double seconds)
    {
        for (int i=0;i<actors.Length;i++)
        {
            if (actors[i].Expression != Cel.Neutral) continue;
            double blink = (seconds+1.25*i) % (5.37+.31*i);
            if (blink is >= 3.1 and < 3.34)
                actors[i] = actors[i] with { Expression=new Cel(0,blink is > 3.16 and < 3.27 ? 2 : 1) };
        }
    }
}

// The postcard and live window share the same seat coordinates. A change in
// light or falling snow must not cause any character atlas to be decoded again.
internal sealed class StationScene(StationAlbum? album=null) : IDisposable
{
    internal sealed class Seat : IDisposable
    {
        private Layer? layer;
        private StationActor? last;
        private Bitmap? sprite;
        internal Rectangle Bounds { get; private set; }
        private int line;

        internal void Paint(Graphics g, StationActor actor, Rectangle bounds, int seat)
        {
            // Moving a seat changes placement, never the underlying sprite.
            actor = actor with { Offset=0 };
            bool resize = sprite?.Size != bounds.Size;
            if (resize)
            {
                sprite?.Dispose();
                sprite = new Bitmap(bounds.Width,bounds.Height,PixelFormat.Format32bppPArgb);
            }
            if (layer == null) layer = new Layer(actor.Id,actor.Original);
            else if (last?.Id != actor.Id || last?.Original != actor.Original)
                layer.SetCharacter(actor.Id,actor.Original);
            if (resize || line != seat || last != actor)
            {
                line = seat;
                layer.Render(actor.Expression.AtTaskbar(),sprite!,line);
                last = actor;
            }
            Bounds = bounds;
            g.DrawImageUnscaled(sprite!,bounds.Location);
        }

        internal (Character id, Gesture gesture)? Touch(Point point)
        {
            if (last is not StationActor actor || !Bounds.Contains(point)) return null;
            Point local = point - (Size)Bounds.Location;
            if (sprite!.GetPixel(local.X,local.Y).A < 32) return null;
            return (actor.Id,Reactions.Hit(local,new Size(Bounds.Width,line),actor.Expression.AtTaskbar(),
                Bounds.Height-line,actor.Id,actor.Original));
        }

        public void Dispose()
        {
            layer?.Dispose();
            sprite?.Dispose();
        }
    }

    private readonly List<Seat> seats = [];
    private Bitmap? background;
    private StationBackdrop backdrop;

    internal static Bitmap Preview(StationBackdrop scene, Character character, bool original, int width)
    {
        using var renderer = new StationScene();
        var bitmap = new Bitmap(width,(width*2+1)/3,PixelFormat.Format32bppPArgb);
        using var graphics = Graphics.FromImage(bitmap);
        renderer.Draw(graphics,Point.Empty,width,scene,[new(character,original,Cel.Neutral)],0,false);
        return bitmap;
    }

    internal void Draw(Graphics g, Point origin, int width, StationBackdrop scene,
        ReadOnlySpan<StationActor> actors, double seconds, bool effects, int raised=-1,SkyTouch? wish=null)
    {
        if (actors.Length is < 1 or > 4) throw new ArgumentOutOfRangeException(nameof(actors));
        if (background?.Width != width || scene != backdrop)
        {
            background?.Dispose();
            background = album?.Picture(scene,width) ?? scene.Background(width);
            backdrop = scene;
        }
        var frame = new Rectangle(origin,background.Size);
        var state = g.Save();
        g.SetClip(frame,CombineMode.Intersect);
        g.DrawImageUnscaled(background,origin);
        if (effects) Atmosphere.Draw(g,frame,scene,seconds,false);
        wish?.Draw(g,frame,scene,seconds);

        while (seats.Count < actors.Length) seats.Add(new Seat());
        while (seats.Count > actors.Length)
        {
            seats[^1].Dispose();
            seats.RemoveAt(seats.Count-1);
        }

        int height = frame.Height;
        int sill = origin.Y + (int)Math.Round(scene.Sill()*height/1024d);
        // At four seats the transparent margins overlap; the actual silhouettes
        // still have enough space for ears, tails and gestures.
        float scale = actors.Length switch { 1 => .855f, 2 => .73f, 3 => .617f, _ => .512f };
        for (int slot = 0; slot < actors.Length; slot++)
        {
            int i=raised<0 || slot<raised ? slot : slot==actors.Length-1 ? raised : slot+1;
            var actor = actors[i];
            int center = origin.X + (int)Math.Round(width*(StationActor.SeatX(i,actors.Length)+actor.Offset));
            int line = (int)Math.Round(height*scale*(actor.Original ? 1.035f : 1f));
            int w = (int)Math.Round(line*192/208d);
            int depth = Math.Min(frame.Bottom-sill,(int)Math.Ceiling(line*.245));
            var box = new Rectangle(center-w/2,sill-line,w,line+depth);
            var shadow = new RectangleF(center-w*.29f,sill-height*.029f,w*.58f,height*.05f);
            using var path = new GraphicsPath();
            path.AddEllipse(shadow);
            using var shade = new PathGradientBrush(path)
            {
                CenterColor = Color.FromArgb(174,35,16,41),
                SurroundColors = [Color.FromArgb(0,35,16,41)]
            };
            g.FillEllipse(shade,shadow);
            seats[i].Paint(g,actor,box,line);
        }
        if (effects) Atmosphere.Draw(g,frame,scene,seconds,true);
        g.Restore(state);
    }

    internal (Character id, Gesture gesture)? Touch(Point point)
    {
        for (int i=seats.Count-1; i>=0; i--)
            if (seats[i].Touch(point) is { } match) return match;
        return null;
    }

    public void Dispose()
    {
        background?.Dispose();
        foreach (var seat in seats) seat.Dispose();
        seats.Clear();
    }
}
