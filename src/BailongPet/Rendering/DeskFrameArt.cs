using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;

namespace BailongPet;

// Everything in this layer is rendered locally from the station scene. There
// is deliberately no capture of the desktop or of a user's selected window.
internal sealed class DeskFrameArt(StationAlbum? album=null) : IDisposable
{
    private readonly StationScene scene = new(album);
    private Bitmap? paper;
    private GraphicsPath? mask;
    private Rectangle photo;

    internal static Size SizeFor(int width) => new(width,(width*2 + 1)/3 + Margin(width)*2/3);
    private static int Margin(int width) => Math.Max(3,(int)Math.Round(width*.038));

    internal (Character id,Gesture gesture)? Touch(Point point) => scene.Touch(point);
    internal PointF? Sky(Point point) => photo.Contains(point)
        ? new PointF((point.X-photo.X)/(float)photo.Width,(point.Y-photo.Y)/(float)photo.Height) : null;

    private void Edges(Size size)
    {
        paper?.Dispose();
        mask?.Dispose();
        paper = new Bitmap(size.Width,size.Height,PixelFormat.Format32bppPArgb);
        using var g = Graphics.FromImage(paper);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        int width = size.Width;
        int inset = Margin(width);
        var border = new Rectangle(0,0,width-1,size.Height-1);
        var outer = Rectangle.Inflate(border,-inset/2,-inset/2);
        int r = Math.Max(5,width/15);
        var curve = new Size(r,r);
        for (int i=inset/2;i>=1;i--)
        {
            using var shade = new SolidBrush(Color.FromArgb(6,24,14,50));
            var shadow = Rectangle.Inflate(outer,i,i);
            shadow.Height -= i/2;
            shadow.Y += i/2;
            g.FillRoundedRectangle(shade,shadow,curve);
        }
        using var white = new SolidBrush(Postcard.Paper);
        g.FillRoundedRectangle(white,outer,curve);
        photo = new Rectangle(inset,inset,width-2*inset,((width-2*inset)*2+1)/3);
        mask = new GraphicsPath();
        mask.AddRoundedRectangle(photo,new Size(r-inset/2,r-inset/2));
    }

    internal void Draw(Bitmap layer, StationBackdrop place, ReadOnlySpan<StationActor> actors,
        double seconds, bool effects, string? clock, double? progress, bool paused,SkyTouch? wish=null)
    {
        if (paper?.Size != layer.Size) Edges(layer.Size);
        using var g = Graphics.FromImage(layer);
        g.CompositingMode = CompositingMode.SourceCopy;
        g.DrawImageUnscaled(paper!,0,0);
        g.CompositingMode = CompositingMode.SourceOver;
        var state = g.Save();
        g.SetClip(mask!);
        scene.Draw(g,photo.Location,photo.Width,place,actors,seconds,effects,wish:wish);
        g.Restore(state);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        using var edge = new Pen(Postcard.Paper,Math.Max(1,layer.Width*.004f));
        g.DrawPath(edge,mask!);
        if (clock != null) Clock(g,clock,progress,paused,place==StationBackdrop.Observatory);
    }

    // Render text into the premultiplied layer with GDI+, never ClearType.
    private void Clock(Graphics g, string clock, double? progress, bool paused, bool right)
    {
        float unit = photo.Width/300f;
        int left = progress.HasValue ? 24 : 3;
        int length = clock.Length > 5 ? 65 : 57;
        float x = right ? photo.Right-(left+length+14)*unit : photo.Left+10*unit;
        g.TranslateTransform(x,photo.Top+10*unit);
        g.ScaleTransform(unit,unit);
        g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
        using var night = new SolidBrush(Color.FromArgb(163,29,24,57));
        using var type = new Font("Segoe UI",16,FontStyle.Bold,GraphicsUnit.Pixel);
        using var center = new StringFormat { Alignment=StringAlignment.Center, LineAlignment=StringAlignment.Center };
        g.FillRoundedRectangle(night,new Rectangle(0,0,left+length+4,29),new Size(16,16));
        g.DrawString(clock,type,Brushes.White,new Rectangle(left,-1,length,29),center);
        if (progress is not double fraction) return;
        using var track = new Pen(Color.FromArgb(133,255,255,255),2);
        if (paused)
        {
            track.Color = Color.FromArgb(255,215,155);
            g.DrawLine(track,11,10,11,19);
            g.DrawLine(track,17,10,17,19);
            return;
        }
        g.DrawEllipse(track,8,8,13,13);
        track.Color = Color.FromArgb(149,252,231);
        track.StartCap = track.EndCap = LineCap.Round;
        ClockHand.Draw(g,track,new RectangleF(8,8,13,13),-90,(float)(360*fraction));
    }

    public void Dispose()
    {
        mask?.Dispose();
        paper?.Dispose();
        scene.Dispose();
    }
}
