using System.Diagnostics;
using System.Drawing.Drawing2D;

namespace BailongPet;

// Keep at most the two sides of the open letter. The landscape and character
// raster stay still. Only the plane and the physical turn of the paper move.
internal sealed class ReplyCanvas : Control
{
    private readonly StationAlbum album;
    private readonly System.Windows.Forms.Timer frames=new() { Interval=33 };
    private readonly Stopwatch watch=new();
    private Bitmap? back,photo;
    private StationReply? letter;
    private Postcard? front;
    private bool active;
    private bool flipping;
    private bool flying;
    private const double TurnSeconds=.36;
    internal bool FaceUp { get; private set; }
    internal event Action? Turned;

    internal ReplyCanvas(StationAlbum album)
    {
        this.album=album;
        Name="Letter";
        DoubleBuffered=true;
        Cursor=Cursors.Hand;
        TabStop=true;
        AccessibleRole=AccessibleRole.PushButton;
        SetStyle(ControlStyles.Selectable|ControlStyles.ResizeRedraw,true);
        frames.Tick+=(_,_) =>
        {
            double elapsed=watch.Elapsed.TotalSeconds;
            double length=(flipping ? TurnSeconds : 0) + (flying ? ReplyFlight.Life : 0);
            if (elapsed>=length) EndMotion();
            Invalidate();
        };
    }

    internal void Bind(StationReply reply,Postcard cover)
    {
        EndMotion();
        ReleaseImages();
        letter=reply;
        front=cover;
        FaceUp=false;
        UpdateLabel();
        if (Visible) StartMotion(false);
        Invalidate();
    }

    private void UpdateLabel()
    {
        if (letter==null || front==null) return;
        AccessibleName=FaceUp ? $"正面，{front.Message}。点击读回信" :
            $"{letter.Name}从{letter.Place.Title()}寄来的信，{letter.Title}。点击翻看正面";
        AccessibleDescription=FaceUp ? front.Message : letter.Text;
    }

    internal void Animate(bool play)
    {
        active=play;
        if (!play) EndMotion();
    }

    private void StartMotion(bool turn)
    {
        if (!active || !Visible) return;
        flipping=turn;
        flying=!FaceUp;
        watch.Restart();
        frames.Start();
    }

    internal void Fly()
    {
        if (FaceUp) { Turn(); return; }
        if (active) StartMotion(false);
        else { flying=true; Invalidate(); }
    }

    private void EndMotion()
    {
        frames.Stop();
        watch.Reset();
        flying=flipping=false;
        Invalidate();
    }

    internal void Turn()
    {
        if (letter==null || front==null) return;
        EndMotion();
        FaceUp=!FaceUp;
        UpdateLabel();
        StartMotion(true);
        Turned?.Invoke();
        Invalidate();
    }

    protected override void OnClick(EventArgs e)
    {
        base.OnClick(e);
        Turn();
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.KeyData is Keys.Space or Keys.Enter)
        {
            Turn();
            e.Handled=e.SuppressKeyPress=true;
        }
        base.OnKeyDown(e);
    }

    protected override void OnVisibleChanged(EventArgs e)
    {
        base.OnVisibleChanged(e);
        if (!Visible)
        {
            EndMotion();
            ReleaseImages();
        }
    }

    protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
    protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }

    protected override void OnPaint(PaintEventArgs e)
    {
        if (Width<10 || Height<10 || letter==null || front==null) return;
        Graphics g=e.Graphics;
        double elapsed=watch.Elapsed.TotalSeconds;
        double t=flipping ? Math.Min(1,elapsed/TurnSeconds) : 1;
        double angle=t*t*(3-2*t)*Math.PI;
        bool showPhoto=t<.5 ? !FaceUp : FaceUp;
        var image=showPhoto ? photo ??= front.Render() : back ??= ReplyPaper.Draw(letter,front.Date,album);
        float w=Math.Max(1,(float)(Width*Math.Abs(Math.Cos(angle))));
        float x=(Width-w)*.5f;
        var box=new RectangleF(x,0,w,Height);
        var state=g.Save();
        g.SmoothingMode=SmoothingMode.AntiAlias;
        g.InterpolationMode=InterpolationMode.HighQualityBicubic;
        g.PixelOffsetMode=PixelOffsetMode.Half;
        using var clip=new GraphicsPath();
        int radius=Math.Min(LogicalToDeviceUnits(20),(int)w);
        clip.AddRoundedRectangle(box,new SizeF(radius,radius));
        g.SetClip(clip,CombineMode.Intersect);
        g.DrawImage(image,box);
        if (t<1)
        {
            using var dim=new SolidBrush(Color.FromArgb((int)(94*Math.Sin(angle)),27,22,55));
            g.FillRectangle(dim,box);
        }
        if (!showPhoto && t>=1 && flying)
        {
            double flight=frames.Enabled ? elapsed-(flipping ? TurnSeconds : 0) : 2.23;
            var sky=new Rectangle(Width/32,Height/35,Width*7/10,Height/4);
            ReplyFlight.Draw(g,sky,new PointF(.48f,.70f),flight);
        }
        g.Restore(state);
        if (Focused && ShowFocusCues)
        {
            using var focus=new Pen(Color.FromArgb(115,85,169),LogicalToDeviceUnits(2)) { DashStyle=DashStyle.Dot };
            g.DrawRoundedRectangle(focus,Rectangle.Inflate(ClientRectangle,-4,-4),new Size(16,16));
        }
    }

    private void ReleaseImages()
    {
        photo?.Dispose();
        back?.Dispose();
        photo=back=null;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            frames.Dispose();
            ReleaseImages();
        }
        base.Dispose(disposing);
    }
}
