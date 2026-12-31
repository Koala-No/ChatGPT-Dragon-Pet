using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using static System.MathF;

internal sealed partial class Express
{
    private const int Width=1440,Height=640,Retina=2;
    private const float ArtworkX=24,ArtworkY=32;
    private readonly string scenery;
    private readonly Graphics g;

    private Express(Graphics graphics,string sceneryRoot)
    {
        g=graphics;
        scenery=sceneryRoot;
        g.Clear(Color.Transparent);
        g.SmoothingMode=SmoothingMode.AntiAlias;
        g.PixelOffsetMode=PixelOffsetMode.Half;
        g.CompositingQuality=CompositingQuality.HighQuality;
        g.InterpolationMode=InterpolationMode.HighQualityBicubic;
        g.ScaleTransform(Retina,Retina);
    }

    private void Lights()
    {
        // The headlamp glass is part of the body. Its outer halo can pulse.
        Glow(1378,256,35,67,C(0xffad56,170));
        Glow(1378,256,30,41,C(0xffd658,142));
        Glow(1378,256,36,9,C(0xffd87a,158));
        Spark(1378,256,15,Color.White,Cream);
        foreach(var (x,y,r) in new (float,float,float)[]{(-6,264,15),(1002,242,45)})
        {
            Glow(x,y,r,r*1.3f,C(0xffb455,161));
            Glow(x,y,r*.54f,r*.78f,C(0xffea93,159));
            Spark(x,y,6.4f,Cream,Gold);
        }
        foreach(var (x,y,r) in new (float,float,float)[]{
            (98,54,9),(996,441,5),(1302,188,6),(627,54,8),
            (46,343,6),(630,445,8),(1149,49,10)})
            Spark(x,y,r,Cream,Gold);
    }

    [STAThread]
    private static void Main(string[] args)
    {
        if(args.Length!=2)throw new ArgumentException("Expected <assets/scenery> <output directory>.");
        var scenery=Path.GetFullPath(args[0]);
        if(!Directory.Exists(scenery))throw new DirectoryNotFoundException(scenery);
        var output=Directory.CreateDirectory(Path.GetFullPath(args[1])).FullName;
        Bitmap Make(string name,int width,int height,bool aligned,Action<Express> paint)
        {
            var bitmap=new Bitmap(width*Retina,height*Retina,PixelFormat.Format32bppPArgb);
            using(var graphics=Graphics.FromImage(bitmap))
            {
                var render=new Express(graphics,scenery);
                if(aligned)graphics.TranslateTransform(ArtworkX,ArtworkY);
                paint(render);
            }
            bitmap.Save(Path.Combine(output,name+".png"),ImageFormat.Png);
            Console.WriteLine($"{name}.png  {bitmap.Width} × {bitmap.Height}");
            return bitmap;
        }

        using var body=Make("Body",Width,Height,true,canvas=>{canvas.Carriage();canvas.Engine();});
        using var wheel=Make("Wheel",136,136,false,canvas=>canvas.Wheel());
        using var rod=Make("Rod",185,32,false,canvas=>canvas.Rod(16,16,169,16,0xbc7f45));
        using var piston=Make("Piston",126,32,false,canvas=>canvas.Rod(16,16,110,16,0x938675));
        using var trim=Make("Trim",Width,Height,true,canvas=>canvas.Covers());
        using var lights=Make("Light",Width,Height,true,canvas=>canvas.Lights());
        using var reference=Make("Reference",Width,Height,false,canvas=>
            canvas.Compose(body,wheel,rod,piston,trim,lights,0));
    }

    // Positive displacement advances the locomotive to the right. Pixel
    // dimensions of the PNGs always map to half as many logical units.
    private void Compose(Bitmap body,Bitmap wheel,Bitmap rod,Bitmap piston,Bitmap trim,Bitmap lights,float distance)
    {
        void Place(Bitmap image,float x,float y,float pivotX=0,float pivotY=0,float radians=0,float scale=1)
        {
            var saved=g.Save();
            g.TranslateTransform(x,y);
            g.RotateTransform(radians*(180/PI));
            g.ScaleTransform(scale,scale);
            var rect=new RectangleF(-pivotX,-pivotY,image.Width/(float)Retina,image.Height/(float)Retina);
            g.DrawImage(image,rect,new RectangleF(0,0,image.Width,image.Height),GraphicsUnit.Pixel);
            g.Restore(saved);
        }

        Place(body,0,0);
        float theta=137*PI/180+distance/73;
        foreach(var (x,phase) in new (int,float)[]{(138,0),(252,.36f),(819,.1f),(933,.47f)})
            Place(wheel,x,539,68,68,distance/51+phase,51f/60);
        Place(wheel,1110,517,68,68,theta,73f/60);
        Place(wheel,1263,517,68,68,theta,73f/60);
        Place(wheel,1346,559,68,68,distance/31+.7f,31f/60);

        float dx=22*Cos(theta),dy=22*Sin(theta);
        float y=517+dy;
        Place(rod,1110+dx,y,16,16);
        Place(piston,1263+dx,y,16,16,Asin((504-y)/94));
        Place(trim,0,0);
        Place(lights,0,0);
    }
}
