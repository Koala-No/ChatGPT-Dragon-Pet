using System.ComponentModel;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

namespace BailongPet;

// A still illustration for the spare space beside a settings title.
internal sealed class SettingSky : Control
{
    private Character hero;
    private int chapter;
    private Bitmap? picture;
    private (Size,Character,int,Color,Color,bool) painted;

    internal SettingSky()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
            ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw,true);
        SetStyle(ControlStyles.Selectable,false);
        TabStop=false;
        AccessibleRole=AccessibleRole.None;
        Size=new Size(200,48);
    }

    [DefaultValue(Character.Bailong)]
    internal Character Hero
    {
        get => hero;
        set
        {
            if (!Enum.IsDefined(value)) throw new ArgumentOutOfRangeException(nameof(value));
            if (hero==value) return;
            hero=value;
            Invalidate();
        }
    }

    [DefaultValue(0)]
    internal int Chapter
    {
        get => chapter;
        set
        {
            if (value is <0 or >4) throw new ArgumentOutOfRangeException(nameof(value));
            if (chapter==value) return;
            chapter=value;
            Invalidate();
        }
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        if (Width<64 || Height<16) return;
        bool contrast=SystemInformation.HighContrast;
        var key=(ClientSize,hero,chapter,ForeColor,BackColor,contrast);
        if (picture==null || painted!=key)
        {
            picture?.Dispose();
            picture=new Bitmap(ClientSize.Width,ClientSize.Height,PixelFormat.Format32bppPArgb);
            using var g=Graphics.FromImage(picture);
            PaintSky(g,contrast);
            painted=key;
        }
        e.Graphics.DrawImage(picture,ClientRectangle,0,0,picture.Width,picture.Height,GraphicsUnit.Pixel);
    }

    private void PaintSky(Graphics g,bool contrast)
    {
        float scale=Math.Min(ClientSize.Width/200f,ClientSize.Height/48f);
        float left=(ClientSize.Width-200*scale)*.5f, top=(ClientSize.Height-48*scale)*.5f;
        g.SmoothingMode=SmoothingMode.AntiAlias;
        g.PixelOffsetMode=PixelOffsetMode.Half;
        g.TranslateTransform(left,top);
        g.ScaleTransform(scale,scale);
        if (contrast)
        {
            using var pen=new Pen(SystemColors.WindowText,1.5f);
            g.DrawBezier(pen,54,28,85,40,108,10,140,21);
            Spark(g,46,25,4,SystemColors.WindowText);
            Spark(g,148,24,5,SystemColors.WindowText);
            return;
        }

        bool dark=BackColor.GetBrightness()<.5f;
        Color tone=hero switch
        {
            Character.Bailong => dark ? Color.FromArgb(150,206,255) : Color.FromArgb(92,141,224),
            Character.Lanxi => dark ? Color.FromArgb(93,230,222) : Color.FromArgb(30,163,175),
            Character.Liuguang => dark ? Color.FromArgb(255,184,123) : Color.FromArgb(222,131,67),
            _ => dark ? Color.FromArgb(255,157,202) : Color.FromArgb(220,105,162)
        };
        var (pose,x,y)=chapter switch
        {
            0 => (CloudPose.Peek,124f,25.5f),
            1 => (CloudPose.Cheer,132f,25f),
            2 => (CloudPose.Stamp,137f,26.5f),
            3 => (CloudPose.Reply,145f,24f),
            _ => (CloudPose.Sleep,150f,24f)
        };
        var accent=ForeColor;
        using var stream=new GraphicsPath();
        stream.AddBezier(5,30,32,7,45,41,76,34);
        stream.AddBezier(76,34,98,30,102,17,x,24);
        using var brush=new LinearGradientBrush(new PointF(3,0),new PointF(x,0),accent,tone)
        {
            InterpolationColors=new ColorBlend
            {
                Positions=[0,.3f,.68f,1],
                Colors=[Color.FromArgb(0,accent),Color.FromArgb(140,accent),
                    Color.FromArgb(210,tone),Color.FromArgb(180,accent)]
            }
        };
        using var trace=new Pen(brush,1.2f);
        g.DrawPath(trace,stream);
        using var echo=new Pen(Color.FromArgb(130,accent),1.15f)
            { DashPattern=[1.8f,3.6f],DashCap=DashCap.Round };
        g.DrawBezier(echo,22,34,59,12,72,47,x-10,29);
        using var air=new Pen(Color.FromArgb(145,tone),1.35f) { StartCap=LineCap.Round,EndCap=LineCap.Round };
        g.DrawLine(air,x-33,26,x-23,25);
        g.DrawLine(air,x-31,30,x-26,29.5f);
        if (pose!=CloudPose.Sleep) Moon(g,34,15,dark);
        else CloudPoseArt.Twinkle(g,34,15,5);
        Spark(g,17,19,2.3f,accent);
        Signature(g,tone);
        Spark(g,87,10+chapter%3*2,2.25f,Color.FromArgb(185,accent));
        Spark(g,171,31,2.7f,tone);
        Spark(g,188,23,2,Color.FromArgb(140,accent));
        CloudPoseArt.Twinkle(g,73,28,3.6f);
        CloudPoseArt.Twinkle(g,172+chapter*1.5f,14,4.2f);
        using var dots=new SolidBrush(Color.FromArgb(142,accent));
        foreach (var (a,b) in new[] { (24,10),(42,34),(50,12),(94,37),(164,21),(183,32) })
            g.FillEllipse(dots,a-1,b-1,2,2);

        // Keep the cloud at device resolution. CloudPoseArt renders its own
        // highlights, the sealed envelope and each chapter's gesture.
        g.ResetTransform();
        int size=(int)MathF.Round((pose==CloudPose.Stamp ? 51 : 54)*scale);
        using var cloud=CloudPoseArt.Render(pose,size,0);
        var bounds=new Rectangle((int)MathF.Round(left+x*scale-size/2f),(int)MathF.Round(top+y*scale-size/2f),size,size);
        g.DrawImage(cloud,bounds,0,0,size,size,GraphicsUnit.Pixel);
    }

    private void Signature(Graphics g,Color color)
    {
        using var ink=new SolidBrush(color);
        if (hero==Character.Bailong) Spark(g,57,17,4,color);
        else if (hero==Character.Lanxi)
        {
            using var wave=new Pen(color,1.3f) { StartCap=LineCap.Round,EndCap=LineCap.Round };
            g.DrawBezier(wave,52,17,56,12,58,21,62,16);
            g.DrawBezier(wave,53,20,56,16,58,24,61,19);
        }
        else if (hero==Character.Liuguang)
        {
            g.FillEllipse(ink,54,16.5f,6,4.5f);
            g.FillEllipse(ink,52,14,2.45f,2.8f);
            g.FillEllipse(ink,55.8f,12,2.5f,3);
            g.FillEllipse(ink,59.5f,14,2.45f,2.8f);
        }
        else
        {
            using var leaf=new GraphicsPath();
            leaf.AddBezier(57,20,51,20,53,16,51,15);
            leaf.AddBezier(51,15,56,14,57,17,57,20);
            leaf.AddBezier(57,20,56,14,60,12,63,13);
            leaf.AddBezier(63,13,61,15,63,19,57,20);
            g.FillPath(ink,leaf);
        }
    }

    private static void Spark(Graphics g,float x,float y,float size,Color color)
    {
        var save=g.Save();
        g.TranslateTransform(x,y);
        g.ScaleTransform(.83f*size,size);
        using var star=new GraphicsPath();
        star.AddBezier(0,-1,.2f,-.2f,.2f,-.2f,1,0);
        star.AddBezier(1,0,.2f,.2f,.2f,.2f,0,1);
        star.AddBezier(0,1,-.2f,.2f,-.2f,.2f,-1,0);
        star.AddBezier(-1,0,-.2f,-.2f,-.2f,-.2f,0,-1);
        using var fill=new SolidBrush(color);
        g.FillPath(fill,star);
        g.Restore(save);
    }

    private static void Moon(Graphics g,float x,float y,bool dark)
    {
        var save=g.Save();
        g.TranslateTransform(x,y);
        using var path=new GraphicsPath();
        path.AddBezier(1,-7,-9,-6,-9,6,-.8f,7);
        path.AddBezier(-.8f,7,2.6f,7.5f,5.9f,5.6f,6.8f,2.7f);
        path.AddBezier(6.8f,2.7f,-1.1f,4,-3,-3.2f,1,-7);
        using var light=new LinearGradientBrush(new PointF(0,-8),new PointF(0,8),
            Color.FromArgb(255,243,157),Color.FromArgb(255,177,81));
        using var border=new Pen(dark ? Color.FromArgb(255,229,161) : Color.FromArgb(190,126,75),.8f)
            { LineJoin=LineJoin.Round };
        g.FillPath(light,path);
        g.DrawPath(border,path);
        g.FillEllipse(Brushes.White,-4.6f,-2.8f,1.7f,1.7f);
        g.Restore(save);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) picture?.Dispose();
        base.Dispose(disposing);
    }
}
