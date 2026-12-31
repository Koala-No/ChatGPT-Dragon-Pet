using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;

namespace BailongPet;

internal sealed record Postcard(StationBackdrop Scene, StationActor[] Actors, string Message, DateOnly Date,
    double Light, bool Effects, FocusStamp? Memory=null,SkyTouch? Wish=null)
{
    internal const int Width = 1600, Height = 1240;
    internal static readonly Color Paper = Color.FromArgb(255,252,244);
    private static readonly Color Ink = Color.FromArgb(50,41,74);

    internal static Rectangle Picture(int width)
    {
        int pad = (int)Math.Round(width*.02);
        int inner = width-2*pad;
        return new Rectangle(pad,pad,inner,(inner*2+1)/3);
    }

    internal Bitmap Render(bool clean = false)
    {
        using var scene = new StationScene();
        var result = new Bitmap(clean ? 1536 : Width,clean ? 1024 : Height,PixelFormat.Format32bppPArgb);
        using var g = Graphics.FromImage(result);
        g.Clear(Paper);
        var frame = clean ? new Rectangle(Point.Empty,result.Size) : Picture(Width);
        scene.Draw(g,frame.Location,frame.Width,Scene,Actors,Light,Effects,wish:Wish);
        if (!clean) Sign(g,Width);
        return result;
    }

    // Scale all lettering and the cancellation mark in the same coordinate
    // system on the display and on the 1600-pixel print.
    internal void Sign(Graphics g, int width)
    {
        var state = g.Save();
        g.ScaleTransform(width/(float)Width,width/(float)Width);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
        using var format = new StringFormat(StringFormat.GenericTypographic)
        {
            FormatFlags = StringFormatFlags.NoWrap,
            Trimming = StringTrimming.EllipsisCharacter,
            LineAlignment = StringAlignment.Center
        };
        using var ink = new SolidBrush(Ink);
        using var date = new Font("Microsoft YaHei UI",31,FontStyle.Regular,GraphicsUnit.Pixel);
        using var muted = new SolidBrush(Color.FromArgb(104,94,124));
        string names = string.Join("、",Actors.Select(a => CharacterProfile.All[(int)a.Id].Name));
        string duration=Memory==null ? "" : $"    ·    专注 {Memory.Minutes} 分钟";
        string sender = $"{Scene.Title()}    /    {names}    ·    {Date:yyyy.MM.dd}{duration}";
        float size = 54;
        using (var sample = new Font("KaiTi",size,GraphicsUnit.Pixel))
        {
            float wanted = g.MeasureString(Message,sample,PointF.Empty,format).Width;
            if (wanted > 1140) size = Math.Max(33,size * 1140 / wanted);
        }
        using var message = new Font("KaiTi",size,GraphicsUnit.Pixel);
        g.DrawString(Message,message,ink,new RectangleF(52,1070,1160,82),format);
        g.DrawString(sender,date,muted,new RectangleF(55,1154,1180,52),format);
        Stamp(g,Scene,Memory);
        g.Restore(state);
    }

    private static void Stamp(Graphics g, StationBackdrop scene, FocusStamp? memory)
    {
        var color = scene switch
        {
            StationBackdrop.Observatory => Color.FromArgb(99,76,161),
            StationBackdrop.Seaside => Color.FromArgb(35,117,163),
            StationBackdrop.Maple => Color.FromArgb(162,80,41),
            _ => Color.FromArgb(40,114,114)
        };
        using var pen = new Pen(color,4) { StartCap=LineCap.Round, EndCap=LineCap.Round, LineJoin=LineJoin.Round };
        using var fill = new SolidBrush(color);
        g.TranslateTransform(1453,1147);
        g.RotateTransform(-11);
        for (int i=-1;i<=1;i++)
        {
            int y = i*17-14;
            g.DrawBezier(pen,-212,y,-170,y-28,-138,y+23,-87,y);
        }
        g.DrawEllipse(pen,-74,-74,148,148);
        pen.Width=2;
        g.DrawEllipse(pen,-65,-65,130,130);
        pen.Width=4;
        g.DrawLine(pen,-50,15,50,15);
        using var tag = new Font("Microsoft YaHei UI",23,FontStyle.Bold,GraphicsUnit.Pixel);
        using var center = new StringFormat { Alignment=StringAlignment.Center };
        string label = memory==null ? "云上" : $"{memory.Minutes} 分";
        g.DrawString(label,tag,fill,new PointF(0,16),center);
        if (memory!=null)
        {
            // One perforation for each five minutes, around the rim. Short
            // sessions get a single star, a full two hours fills the ring.
            for (int i=0;i<(memory.Minutes+4)/5;i++)
            {
                float a=i*MathF.PI/12;
                float x=MathF.Sin(a)*84, y=-MathF.Cos(a)*84;
                if (i==0) g.FillPolygon(fill,[new PointF(x,y-9),new(x+3,y-3),new(x+9,y),new(x+3,y+3),
                    new(x,y+9),new(x-3,y+3),new(x-9,y),new(x-3,y-3)]);
                else g.FillEllipse(fill,x-3,y-3,6,6);
            }
        }
        g.TranslateTransform(0,-20);
        if (scene == StationBackdrop.Observatory)
        {
            g.FillEllipse(fill,-20,-20,38,38);
            using var eraser = new SolidBrush(Paper);
            g.FillEllipse(eraser,-9,-26,33,32);
            g.FillPolygon(fill,[new PointF(20,-13),new(23,-5),new(30,-2),new(23,1),
                new(20,9),new(17,1),new(10,-2),new(17,-5)]);
        }
        else if (scene == StationBackdrop.Seaside)
        {
            g.DrawArc(pen,-14,-15,28,28,180,180);
            for (int i=0;i<2;i++) g.DrawBezier(pen,-30,6+i*10,-7,-6+i*10,8,17+i*10,30,6+i*10);
        }
        else if (scene == StationBackdrop.Maple)
        {
            g.FillPolygon(fill,[new PointF(0,-25),new(8,-9),new(19,-15),new(14,0),new(28,-2),
                new(14,12),new(-14,12),new(-28,-2),new(-14,0),new(-19,-15),new(-8,-9)]);
            g.DrawLine(pen,0,8,0,23);
        }
        else
        {
            for (int i=0;i<6;i++)
            {
                g.DrawLine(pen,0,0,0,-24);
                g.DrawLines(pen,[new PointF(-8,-19),new(0,-11),new(8,-19)]);
                g.RotateTransform(60);
            }
        }
    }

    internal void Save(string path, bool clean, bool overwrite=true)
    {
        AtomicPng.Write(path,overwrite,file =>
        {
            var text=clean ? null : PostcardFormat.Describe(this);
            using var image=Render(clean);
            if (text is null) image.Save(file,ImageFormat.Png);
            else PostcardFormat.WriteStill(file,image,text);
        });
    }
}
