using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using BailongPet;

internal static class StickerArt
{
    private static readonly int[] Sizes = [16,20,24,32,40,48,64,128,256];
    private static readonly Color Ink = Color.FromArgb(70,42,94);
    private static readonly Color Sugar = Color.FromArgb(255,252,222);

#if STATION_ART
    public static void Main(string[] args)
    {
        var output = Path.GetFullPath(args.Length == 0 ? "." : args.Single());
        Directory.CreateDirectory(Path.Combine(output,"Cloud"));
        using var standing = Cloud(1086,1448,CloudPose.Cheer);
        using var folded = Cloud(512,512,CloudPose.Sleep);
        using var star = Star(1254);
        standing.Save(Path.Combine(output,"Cloud","Standing.png"), ImageFormat.Png);
        folded.Save(Path.Combine(output,"Cloud","Folded.png"), ImageFormat.Png);
        star.Save(Path.Combine(output,"Star.png"), ImageFormat.Png);
        WriteIcon(Path.Combine(output,"Star.ico"),Star);
        WriteIcon(Path.Combine(output,"Cloud.ico"), n=>Cloud(n,n,CloudPose.Cheer));
    }
#endif

    private static Bitmap Render(int width, int height, Action<Graphics> draw)
    {
        int scale = width < 64 ? 8 : width < 256 ? 4 : 2;
        using var source = new Bitmap(width*scale,height*scale,PixelFormat.Format32bppPArgb);
        using (var g=Graphics.FromImage(source))
        {
            g.Clear(Color.Transparent);
            g.SmoothingMode=SmoothingMode.AntiAlias;
            g.PixelOffsetMode=PixelOffsetMode.Half;
            g.ScaleTransform(scale,scale);
            draw(g);
        }
        var image = new Bitmap(width,height,PixelFormat.Format32bppArgb);
        using var canvas=Graphics.FromImage(image);
        canvas.Clear(Color.Transparent);
        canvas.CompositingMode=CompositingMode.SourceCopy;
        canvas.InterpolationMode=InterpolationMode.HighQualityBicubic;
        canvas.PixelOffsetMode=PixelOffsetMode.Half;
        canvas.DrawImage(source,new Rectangle(0,0,width,height),0,0,source.Width,source.Height,GraphicsUnit.Pixel);
        return image;
    }

    private static Bitmap Cloud(int w,int h,CloudPose action) => Render(w,h,g=>
    {
        bool awake = action == CloudPose.Cheer;
        float side = w*(awake ? 1.12f : 1.1f);
        var bounds = new RectangleF(w/2f-side*(awake ? .5f : .532f),
            h/2f-side*(awake ? .424f : .48f),side,side);
        CloudPoseArt.Paint(g,bounds,action,CloudPoseArt.Key(action),Math.Max(w,48));
    });

    private static Pen Line(Color color,float width) => new(color,width)
    {
        LineJoin=LineJoin.Round,StartCap=LineCap.Round,EndCap=LineCap.Round
    };

    private static void Oval(Graphics g, Color color,float x,float y,float w,float h)
    {
        using var brush=new SolidBrush(color);
        g.FillEllipse(brush,x,y,w,h);
    }

    private static GraphicsPath Body()
    {
        var shape=new GraphicsPath();
        shape.AddBezier(50,5,57,5,62,22,66,30);
        shape.AddBezier(66,30,74,32,92,29,95,38);
        shape.AddBezier(95,38,98,46,83,56,77,62);
        shape.AddBezier(77,62,78,71,85,86,78,91);
        shape.AddBezier(78,91,71,96,58,85,50,82);
        shape.AddBezier(50,82,42,85,29,96,22,91);
        shape.AddBezier(22,91,15,86,22,71,23,62);
        shape.AddBezier(23,62,17,56,2,46,5,38);
        shape.AddBezier(5,38,8,29,26,32,34,30);
        shape.AddBezier(34,30,38,22,43,5,50,5);
        shape.CloseFigure();
        return shape;
    }

    private static Bitmap Star(int width) => Render(width,width,g=>
    {
        bool tiny=width<40;
        g.ScaleTransform(width/100f,width/100f);
        using var body=Body();
        using var glow=Line(Sugar,tiny?7:6.5f);
        using var edge=Line(Ink,tiny?4.5f:2.45f);
        using var gold=new LinearGradientBrush(new PointF(50,4),new PointF(50,94),Color.White,Color.Orange);
        gold.InterpolationColors=new ColorBlend(4)
        {
            Positions=[0,.33f,.7f,1],
            Colors=[Color.FromArgb(255,252,185),Color.FromArgb(255,229,109),
                Color.FromArgb(255,197,81),Color.FromArgb(255,129,88)]
        };
        g.DrawPath(glow,body);
        g.FillPath(gold,body);
        if(!tiny)
        {
            var trim=g.Save();
            g.SetClip(body);
            g.TranslateTransform(0,-6);
            using var shade=Line(Color.FromArgb(100,255,133,68),10);
            g.TranslateTransform(0,7);
            g.DrawPath(shade,body);
            g.Restore(trim);
            using var gloss=Line(Color.FromArgb(248,255,255,220),2.8f);
            g.DrawBezier(gloss,39,29,42,22,45,14,49,11);
            g.DrawBezier(gloss,11,40,13,37,17,37,23,36.6f);
            g.DrawBezier(gloss,25,83,24,79,25,73,26,70);
            Oval(g,Color.White,25.8f,34.9f,2.8f,2.6f);
            Oval(g,Color.White,40.2f,33.2f,2.9f,2.9f);
        }
        g.DrawPath(edge,body);
        Face(g,tiny);
        if(!tiny) Moon(g);
    });

    private static void Face(Graphics g,bool tiny)
    {
        foreach(int side in new[]{-1,1})
        {
            float x=50+13*side;
            float radius=tiny?4.5f:3.7f;
            Oval(g,Color.FromArgb(255,126,130),x+8*side-6.5f,55,13,5.5f);
            using var iris=new LinearGradientBrush(new PointF(0,46),new PointF(0,58),
                Ink,Color.FromArgb(77,139,218));
            g.FillEllipse(iris,x-radius,44,2*radius,11.7f);
            if(!tiny)
            {
                Oval(g,Color.White,x-2.4f,45.4f,3.35f,3.35f);
                Oval(g,Color.FromArgb(224,237,255),x+.3f,51.7f,1.9f,1.9f);
                using var pink=Line(Color.FromArgb(255,192,163),1.1f);
                g.DrawLine(pink,x+side*8-2,57,x+side*8-3,59);
                g.DrawLine(pink,x+side*8+1,57,x+side*8,59);
            }
        }
        using var mouth=new GraphicsPath();
        mouth.AddBezier(42.4f,56,42.7f,54.8f,47,56.5f,50,56.4f);
        mouth.AddBezier(50,56.4f,53,56.5f,57.3f,54.8f,57.6f,56);
        mouth.AddBezier(57.6f,56,58,60,54.4f,65.2f,50,65.2f);
        mouth.AddBezier(50,65.2f,45.6f,65.2f,42,60,42.4f,56);
        mouth.CloseFigure();
        using var smile=new SolidBrush(Ink);
        g.FillPath(smile,mouth);
        if(!tiny)
        {
            var state=g.Save();
            g.SetClip(mouth);
            Oval(g,Color.FromArgb(255,143,165),43.6f,59.8f,12.8f,9);
            g.Restore(state);
            using var lip=Line(Ink,1.4f);
            g.DrawPath(lip,mouth);
        }
    }

    private static void Moon(Graphics g)
    {
        using var moon=new GraphicsPath();
        moon.AddBezier(79,15,64,14.8f,62,33.5f,73.5f,38);
        moon.AddBezier(73.5f,38,80.1f,40.8f,89.8f,36.5f,90.1f,28.5f);
        moon.AddBezier(90.1f,28.5f,90.2f,27.1f,89,26.9f,88,27.2f);
        moon.AddBezier(88,27.2f,80.3f,29,76.6f,22.9f,80,17);
        moon.AddBezier(80,17,80.4f,16.2f,80,15.4f,79,15);
        moon.CloseFigure();
        using var halo=Line(Sugar,5.3f);
        using var border=Line(Ink,2.1f);
        using var sky=new LinearGradientBrush(new PointF(77,15),new PointF(77,39),
            Color.FromArgb(181,252,249),Color.FromArgb(105,156,244));
        g.DrawPath(halo,moon);
        g.FillPath(sky,moon);
        g.DrawPath(border,moon);
        Oval(g,Color.White,69.8f,21.8f,3.6f,4.4f);
        Oval(g,Color.White,70.5f,27.8f,1.9f,1.9f);
        using var spark=new GraphicsPath();
        spark.AddBezier(87,9,88,14,89,15,93,16);
        spark.AddBezier(93,16,89,17,88,18,87,23);
        spark.AddBezier(87,23,86,18,85,17,81,16);
        spark.AddBezier(81,16,85,15,86,14,87,9);
        using var light=Line(Sugar,4.6f);
        using var rim=Line(Ink,1.5f);
        g.DrawPath(light,spark);
        g.FillPath(Brushes.Gold,spark);
        g.DrawPath(rim,spark);
    }

    private static void WriteIcon(string path,Func<int,Bitmap> draw)
    {
        using var output=new BinaryWriter(File.Create(path));
        output.Write((ushort)0);
        output.Write((ushort)1);
        output.Write((ushort)Sizes.Length);
        var frames=new List<byte[]>();
        int offset=6+16*Sizes.Length;
        foreach(int px in Sizes)
        {
            using var icon=draw(px);
            using var png=new MemoryStream();
            icon.Save(png,ImageFormat.Png);
            var bytes=png.ToArray();
            output.Write((byte)(px%256));
            output.Write((byte)(px%256));
            output.Write((ushort)0);
            output.Write((ushort)1);
            output.Write((ushort)32);
            output.Write(bytes.Length);
            output.Write(offset);
            offset+=bytes.Length;
            frames.Add(bytes);
        }
        foreach(var frame in frames) output.Write(frame);
    }
}
