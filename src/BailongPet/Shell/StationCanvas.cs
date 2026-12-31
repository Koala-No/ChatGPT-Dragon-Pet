using System.Diagnostics;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

namespace BailongPet;

internal sealed class StationCanvas : Control
{
    private readonly StationPaper paper;
    private readonly StationScene renderer;
    private readonly System.Windows.Forms.Timer frames = new() { Interval = 50 };
    private readonly Stopwatch watch = new();
    private readonly Action<Character,Gesture> touch;
    private StationActor[] actors;
    private Bitmap? mat;
    private DateOnly date;
    private double seconds;
    private int seat=-1;
    private float start,position;
    private int pressX;
    private bool dragging;
    private SkyTouch? wish;
    internal event Action? Moved;
    internal event Action? ReadReply;
    private bool OverPostmark(Point point) => point.X>Width*.805 && point.Y>Postcard.Picture(Width).Bottom;

    internal StationCanvas(StationPaper paper, Action<Character,Gesture> touch)
    {
        this.paper = paper;
        paper.Tapped+=OnTap;
        if (paper.LastTap is PointF p) wish=new SkyTouch(p.X,p.Y,-.9);
        renderer=new StationScene(paper.Album);
        this.touch = touch;
        actors = paper.Portraits();
        AccessibleRole = AccessibleRole.Graphic;
        Name = "Postcard";
        TabStop = false;
        DoubleBuffered = true;
        SetStyle(ControlStyles.ResizeRedraw,true);
        frames.Tick += (_,_) =>
        {
            seconds = watch.Elapsed.TotalSeconds;
            if (date != DateOnly.FromDateTime(DateTime.Now)) RefreshPrint();
            else Invalidate(Postcard.Picture(Width));
        };
        RefreshPrint();
    }

    internal void Animate(bool play)
    {
        if (play && date!=DateOnly.FromDateTime(DateTime.Now)) RefreshPrint();
        if (play && paper.Effects && Visible)
        {
            watch.Start();
            frames.Start();
        }
        else
        {
            frames.Stop();
            watch.Stop();
            Invalidate();
        }
    }

    internal Postcard CaptureCard() => new(paper.Scene,paper.Portraits(),paper.Caption,
        paper.PrintDate,seconds,true,paper.Stamp,wish);

    private void OnTap(PointF? point)
    {
        wish=point is PointF p ? new SkyTouch(p.X,p.Y,seconds-(frames.Enabled ? 0 : .9)) : null;
        Invalidate(Postcard.Picture(Width));
    }

    internal void RefreshPrint()
    {
        if (seat>=0) CancelDrag();
        actors = paper.Portraits();
        date = DateOnly.FromDateTime(DateTime.Now);
        AccessibleName = $"{paper.Scene.Title()}，{string.Join("、",actors.Select(actor => CharacterProfile.All[(int)actor.Id].Name))}，{paper.Caption}";
        mat?.Dispose();
        mat=null;
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        if (Width < 16 || Height < 16) return;
        if (mat?.Size != ClientSize)
        {
            mat?.Dispose();
            mat = new Bitmap(Width,Height,PixelFormat.Format32bppPArgb);
            using var sign = Graphics.FromImage(mat);
            sign.Clear(BackColor);
            sign.SmoothingMode = SmoothingMode.AntiAlias;
            int radius = LogicalToDeviceUnits(21);
            using var paperBrush = new SolidBrush(Postcard.Paper);
            sign.FillRoundedRectangle(paperBrush,new Rectangle(0,0,Width-1,Height-1),new Size(radius,radius));
            using var edge = new Pen(Color.FromArgb(65,107,94,149));
            sign.DrawRoundedRectangle(edge,new Rectangle(0,0,Width-1,Height-1),new Size(radius,radius));
            CaptureCard().Sign(sign,Width);
        }
        if (!Postcard.Picture(Width).Contains(e.ClipRectangle)) g.DrawImageUnscaled(mat,0,0);
        Span<StationActor> scene = stackalloc StationActor[actors.Length];
        actors.CopyTo(scene);
        if (frames.Enabled) StationActor.Blink(scene,seconds);
        var frame = Postcard.Picture(Width);
        if (dragging)
        {
            int destination=StationPaper.NearestSeat(position,scene.Length);
            scene[seat]=scene[seat] with { Offset=position-StationActor.SeatX(seat,scene.Length) };
            for (int i=0;i<scene.Length;i++)
            {
                int toward=i>seat && i<=destination ? -1 : i<seat && i>=destination ? 1 : 0;
                if (toward!=0)
                    scene[i]=scene[i] with { Offset=StationActor.SeatX(i+toward,scene.Length)-StationActor.SeatX(i,scene.Length) };
            }
        }
        renderer.Draw(g,frame.Location,frame.Width,paper.Scene,scene,seconds,true,dragging ? seat : -1,wish);
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (e.Button!=MouseButtons.Left || renderer.Touch(e.Location) is not { } hit) return;
        seat=Array.FindIndex(actors,actor=>actor.Id==hit.id);
        if (seat<0) return;
        start=StationActor.SeatX(seat,actors.Length)+actors[seat].Offset;
        pressX=e.X;
        Capture=true;
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (seat>=0 && (dragging || Math.Abs(e.X-pressX)>LogicalToDeviceUnits(5)))
        {
            dragging=true;
            float x=start+(e.X-pressX)/(float)Math.Max(1,Postcard.Picture(Width).Width);
            position=actors.Length==1 ? StationPaper.PlaceOne(x) :
                Math.Clamp(x,StationActor.SeatX(0,actors.Length),StationActor.SeatX(actors.Length-1,actors.Length));
            Cursor=Cursors.SizeWE;
            Invalidate(Postcard.Picture(Width));
            return;
        }
        Cursor = Postcard.Picture(Width).Contains(e.Location) || OverPostmark(e.Location) ? Cursors.Hand : Cursors.Default;
    }

    protected override void OnMouseClick(MouseEventArgs e)
    {
        base.OnMouseClick(e);
        if (dragging) return;
        if (e.Button==MouseButtons.Left && OverPostmark(e.Location)) { ReadReply?.Invoke(); return; }
        var picture=Postcard.Picture(Width);
        if (!picture.Contains(e.Location)) return;
        if (e.Button==MouseButtons.Right) paper.TapSky(null);
        if (e.Button!=MouseButtons.Left) return;
        if (renderer.Touch(e.Location) is { } hit) touch(hit.id,hit.gesture);
        else paper.TapSky(new PointF((e.X-picture.Left)/(float)picture.Width,(e.Y-picture.Top)/(float)picture.Height));
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        if (e.Button!=MouseButtons.Left || seat<0) return;
        if (dragging)
        {
            paper.Move(actors[seat].Id,position);
            CancelDrag();
            Moved?.Invoke();
        }
        else CancelDrag();
    }

    protected override void OnMouseCaptureChanged(EventArgs e)
    {
        base.OnMouseCaptureChanged(e);
        if (!Capture && seat>=0) CancelDrag();
    }

    private void CancelDrag()
    {
        seat=-1;
        dragging=false;
        Cursor=Cursors.Default;
        if (Capture) Capture=false;
        Invalidate();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            paper.Tapped-=OnTap;
            frames.Dispose();
            renderer.Dispose();
            mat?.Dispose();
        }
        base.Dispose(disposing);
    }
}
