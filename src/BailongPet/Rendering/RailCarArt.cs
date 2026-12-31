using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using static System.MathF;

namespace BailongPet;

// The locomotive has a 1440×640 mechanical drawing, offset (26,100) in the
// 1500×760 surface. Top clearance is reserved for the steam and the timeplate.
// A single distance drives the track, all seven wheel angles and both rods.
internal sealed class RailCarArt : IDisposable
{
    private const float Speed=155;
    private static readonly (Character Id,StationBackdrop Place,int X,int Height)[] Windows =
    [
        (Character.Douya,StationBackdrop.Winter,171,303),
        (Character.Lanxi,StationBackdrop.Seaside,413,296),
        (Character.Liuguang,StationBackdrop.Maple,652,293),
        (Character.Bailong,StationBackdrop.Observatory,891,319)
    ];
    private readonly StationScene.Seat[] seats=[new(),new(),new(),new()];
    private readonly Bitmap wheel=Read("Wheel",136,136);
    private readonly Bitmap rod=Read("Rod",185,32);
    private readonly Bitmap piston=Read("Piston",126,32);
    private Bitmap? body,trim;
    private float scale;
    private int cachedWidth;
    private readonly Font numerals=new("Segoe UI",54,FontStyle.Bold,GraphicsUnit.Pixel);

    internal static Size SizeFor(int width) => new(width,(width*760+750)/1500);

    internal static void Board(Span<StationActor> cast,bool full)
    {
        if (cast.Length!=Windows.Length) throw new ArgumentException("列车需要四位乘客。",nameof(cast));
        for (int i=0;i<cast.Length;i++) cast[i]=new(Windows[i].Id,full,Cel.Neutral);
    }

    private static Bitmap Read(string name,int w,int h,float density=1)
    {
        using var resource=Layer.Asset("Rail."+name+".png");
        using var image=Image.FromStream(resource);
        if (image.Width!=w*2 || image.Height!=h*2)
            throw new InvalidDataException($"星轨号图层尺寸有误：{name}");
        int width=Math.Max(1,(int)Round(w*density)),height=Math.Max(1,(int)Round(h*density));
        var target=new Bitmap(width,height,PixelFormat.Format32bppPArgb);
        using var g=Graphics.FromImage(target);
        g.CompositingMode=CompositingMode.SourceCopy;
        g.InterpolationMode=InterpolationMode.HighQualityBicubic;
        g.PixelOffsetMode=PixelOffsetMode.Half;
        g.DrawImage(image,new Rectangle(Point.Empty,target.Size),0,0,image.Width,image.Height,GraphicsUnit.Pixel);
        return target;
    }

    // Keep two screen-sized sheets, never a copy of every wheel phase.
    private void Fit(int width)
    {
        if (width==cachedWidth) return;
        scale=width/1500f;
        body?.Dispose();
        trim?.Dispose();
        body=Read("Body",1440,640,scale);
        trim=Read("Trim",1440,640,scale);
        using var lights=Read("Light",1440,640,scale);
        using var g=Graphics.FromImage(trim);
        g.DrawImageUnscaled(lights,0,0);
        cachedWidth=width;
    }

    internal void Draw(Bitmap surface,ReadOnlySpan<StationActor> passengers,double seconds,bool animate,
        string? clock,float route,bool paused,double sinceBell=double.PositiveInfinity)
    {
        if (passengers.Length!=4) throw new ArgumentException("列车需要四位乘客。",nameof(passengers));
        Fit(surface.Width);
        using var g=Graphics.FromImage(surface);
        g.Clear(Color.Transparent);
        g.SmoothingMode=SmoothingMode.AntiAlias;
        g.InterpolationMode=InterpolationMode.Bilinear;
        g.PixelOffsetMode=PixelOffsetMode.Half;
        g.ScaleTransform(scale,scale);
        g.TranslateTransform(50,132);
        RailAtmosphere.Draw(g,seconds,animate,route,paused);
        if (clock!=null) Timeplate(g,clock,route>=0,paused);
        float distance=(float)(Speed*seconds);
        var before=g.Save();
        g.TranslateTransform(-24,-32);
        g.DrawImage(body!,new Rectangle(0,0,1440,640));
        void Place(Bitmap piece,float x,float y,float pivot,float angle,float ratio=1)
        {
            var state=g.Save();
            g.TranslateTransform(x,y);
            g.RotateTransform(angle*180/PI);
            g.ScaleTransform(ratio,ratio);
            g.DrawImage(piece,new RectangleF(-pivot,-pivot,piece.Width,piece.Height));
            g.Restore(state);
        }
        float theta=137*PI/180+distance/73;
        Place(wheel,138,539,68,distance/51,51f/60);
        Place(wheel,252,539,68,distance/51+.36f,51f/60);
        Place(wheel,819,539,68,distance/51+.10f,51f/60);
        Place(wheel,933,539,68,distance/51+.47f,51f/60);
        Place(wheel,1110,517,68,theta,73f/60);
        Place(wheel,1263,517,68,theta,73f/60);
        Place(wheel,1346,559,68,distance/31+.7f,31f/60);
        float dx=22*Cos(theta),y=517+22*Sin(theta);
        Place(rod,1110+dx,y,16,0);
        // Constrain the crosshead to its horizontal cylinder at y=504.
        Place(piston,1263+dx,y,16,Asin((504-y)/94));
        g.DrawImage(trim!,new Rectangle(0,0,1440,640));

        float sway=2.9f*Sin(theta)*Cos(theta*.7f);
        using var shadow=new SolidBrush(Color.FromArgb(139,24,11,37));
        for (int i=0;i<4;i++)
        {
            var actor=passengers[i];
            var slot=Windows[i];
            int line=slot.Height;
            int w=(int)Round(line*192/208f);
            int depth=(int)Ceiling(line*.245f);
            int sill=377+(int)Round(i%2==0 ? sway : -sway);
            g.FillEllipse(shadow,slot.X-90,368,180,23);
            seats[i].Paint(g,actor,new Rectangle(slot.X-w/2,sill-line,w,line+depth),line);
        }
        g.Restore(before);
        if (sinceBell is >=0 and <1.8) RailAtmosphere.Chime(g,sinceBell);
    }

    private void Timeplate(Graphics g,string clock,bool focus,bool paused)
    {
        const int x=73,y=-104;
        int width=clock.Length>5 ? 288 : 255;
        var bounds=new Rectangle(x,y,width,87);
        var ink=Color.FromArgb(255,239,185);
        using var fill=new SolidBrush(Color.FromArgb(248,33,28,58));
        using var border=new Pen(Color.FromArgb(249,193,113),4);
        using var letters=new SolidBrush(ink);
        using var icon=new SolidBrush(paused ? Color.FromArgb(255,168,111) :
            focus ? Color.FromArgb(157,243,211) : ink);
        using var center=new StringFormat { Alignment=StringAlignment.Center, LineAlignment=StringAlignment.Center };
        using var posts=new Pen(Color.FromArgb(137,82,52),11);
        foreach (int u in new[]{x+40,x+width-40})
        {
            g.DrawLine(posts,u,-23,u,45);
            g.DrawLine(border,u-2,-23,u-2,45);
        }
        g.FillRoundedRectangle(fill,bounds,new Size(44,44));
        g.DrawRoundedRectangle(border,bounds,new Size(44,44));
        g.TextRenderingHint=TextRenderingHint.AntiAliasGridFit;
        g.DrawString(clock,numerals,letters,new Rectangle(x+51,y-3,width-60,87),center);
        int cx=x+38,cy=y+44;
        if (paused)
        {
            g.FillRectangle(icon,cx-11,cy-15,7,30);
            g.FillRectangle(icon,cx+4,cy-15,7,30);
        }
        else g.FillPolygon(icon,[new Point(cx,cy-20),new(cx+6,cy-5),new(cx+18,cy),new(cx+6,cy+5),
            new(cx,cy+20),new(cx-6,cy+5),new(cx-18,cy),new(cx-6,cy-5)]);
    }

    private Point Car(Point p)=>new((int)Round(p.X/scale)-26,(int)Round(p.Y/scale)-100);
    internal bool Cabin(Point p)=>scale>0 && Car(p) is { X: >=1000 and <=1440,Y: >=20 and <=480 };

    internal StationReply? LetterAt(Point point)
    {
        if (scale<=0) return null;
        var p=Car(point);
        if (p.Y is <76 or >437) return null;
        foreach (var w in Windows)
            if (Abs(p.X-w.X)<117) return StationReply.For(w.Place,w.Id);
        return null;
    }

    internal (Character id,Gesture gesture)? Touch(Point point)
    {
        if (scale<=0) return null;
        var p=Car(point);
        for (int i=3;i>=0;i--)
            if (seats[i].Touch(p) is { } contact) return contact;
        return LetterAt(point) is { } letter ? (letter.Author,Gesture.HighFive) : null;
    }

    public void Dispose()
    {
        foreach (var seat in seats) seat.Dispose();
        numerals.Dispose();
        body?.Dispose();
        trim?.Dispose();
        wheel.Dispose();
        rod.Dispose();
        piston.Dispose();
    }
}
