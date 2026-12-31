using System.Drawing.Drawing2D;
using static System.MathF;

internal sealed partial class Express
{
    private static readonly Color Ink = C(0x191431), Shadow = C(0x0c0e28);
    private static readonly Color Brass = C(0xeda854), Gold = C(0xffdb86), Cream = C(0xffffd5);

    private static float Clamp01(float x) => Math.Clamp(x,0,1);
    private static Color C(int rgb,int alpha=255) => Color.FromArgb(alpha,rgb>>16 & 255,rgb>>8 & 255,rgb & 255);
    private static Color Fade(Color c,float a) => Color.FromArgb((int)Round(c.A*Clamp01(a)), c);
    private static Color Mix(Color a,Color b,float f)
    {
        f = Clamp01(f);
        int U(int x,int y) => (int)Round(x + (y-x)*f);
        return Color.FromArgb(U(a.A,b.A),U(a.R,b.R),U(a.G,b.G),U(a.B,b.B));
    }

    private static LinearGradientBrush Ramp(float x,float y,float dx,float dy,params (float at,Color ink)[] stops)
    {
        var brush = new LinearGradientBrush(new PointF(x,y),new PointF(x+dx,y+dy),stops[0].ink,stops[^1].ink);
        brush.InterpolationColors = new ColorBlend
        {
            Colors = stops.Select(s=>s.ink).ToArray(),
            Positions = stops.Select(s=>s.at).ToArray()
        };
        return brush;
    }

    private static LinearGradientBrush Metal(float x,float y,float dx,float dy,float brightness=1)
    {
        Color T(int c) => Mix(C(0x351820),C(c),brightness);
        return Ramp(x,y,dx,dy,
            (0,T(0x7d3e28)),(.09f,T(0xffdb85)),(.2f,T(0xfff5b8)),(.36f,T(0xe0a447)),
            (.54f,T(0xa86230)),(.79f,T(0xf4ad51)),(.92f,T(0xaf5429)),(1,T(0x5a2731)));
    }

    private static GraphicsPath RoundBox(float x,float y,float w,float h,float r)
    {
        var path = new GraphicsPath();
        float d = Min(2*r,Min(w,h));
        if (d<=0) path.AddRectangle(new RectangleF(x,y,w,h));
        else
        {
            path.AddArc(x,y,d,d,180,90);
            path.AddArc(x+w-d,y,d,d,270,90);
            path.AddArc(x+w-d,y+h-d,d,d,0,90);
            path.AddArc(x,y+h-d,d,d,90,90);
            path.CloseFigure();
        }
        return path;
    }

    private static Pen Stroke(Color color,float w) => new(color,w)
        {StartCap=LineCap.Round,EndCap=LineCap.Round,LineJoin=LineJoin.Round};

    private void Draw(GraphicsPath path,Brush fill,Color? line=null,float w=1f)
    {
        g.FillPath(fill,path);
        if (line is not Color c || w<=0) return;
        using var edge = Stroke(c,w);
        g.DrawPath(edge,path);
    }

    private void Draw(GraphicsPath path,Color fill,Color? line=null,float w=1f)
    {
        using var ink = new SolidBrush(fill);
        Draw(path,ink,line,w);
    }

    private void Box(float x,float y,float w,float h,float r,Brush fill,Color? edge=null,float thickness=1f)
    {
        using var path = RoundBox(x,y,w,h,r);
        Draw(path,fill,edge,thickness);
    }

    private void Box(float x,float y,float w,float h,float r,Color fill,Color? edge=null,float thickness=1f)
    {
        using var brush = new SolidBrush(fill);
        Box(x,y,w,h,r,brush,edge,thickness);
    }

    private void Oval(float x,float y,float rx,float ry,Brush fill,Color? edge=null,float thickness=1f)
    {
        g.FillEllipse(fill,x-rx,y-ry,rx*2,ry*2);
        if (edge is not Color c || thickness<=0) return;
        using var pen = Stroke(c,thickness);
        g.DrawEllipse(pen,x-rx,y-ry,rx*2,ry*2);
    }
    private void Oval(float x,float y,float rx,float ry,Color fill,Color? edge=null,float thickness=1f)
    {
        using var brush = new SolidBrush(fill);
        Oval(x,y,rx,ry,brush,edge,thickness);
    }

    private void Beam(float x,float y,float x2,float y2,Color color,float w=1)
    {
        using var pen = Stroke(color,w);
        g.DrawLine(pen,x,y,x2,y2);
    }

    private void Bend(float x,float y,float b,float c,float d,float e,float x2,float y2,Color color,float w=1)
    {
        using var pen = Stroke(color,w);
        g.DrawBezier(pen,x,y,b,c,d,e,x2,y2);
    }

    private void Poly(Color fill,Color? edge,float thickness,params PointF[] points)
    {
        using var path = new GraphicsPath();
        path.AddPolygon(points);
        Draw(path,fill,edge,thickness);
    }

    private void Glow(float x,float y,float rx,float ry,Color color)
    {
        if (rx<=0 || ry<=0 || color.A==0) return;
        using var path = new GraphicsPath();
        path.AddEllipse(x-rx,y-ry,2*rx,2*ry);
        using var orb = new PathGradientBrush(path)
        {
            CenterPoint = new(x,y),
            CenterColor = color,
            SurroundColors = [Fade(color,0)],
            Blend = new Blend
            {
                Positions=[0,.12f,.27f,.46f,.72f,.93f,1],
                Factors=[0,.01f,.06f,.21f,.67f,.97f,1]
            }
        };
        g.FillPath(orb,path);
    }

    private void Star(float x,float y,float r,Color c,float aspect=.72f)
    {
        Poly(c,null,0,new(x,y-r),new(x+.105f*r,y-.105f*r),new(x+aspect*r,y),
            new(x+.105f*r,y+.105f*r),new(x,y+r),new(x-.105f*r,y+.105f*r),
            new(x-aspect*r,y),new(x-.105f*r,y-.105f*r));
    }

    private void Spark(float x,float y,float r,Color core,Color light)
    {
        Glow(x,y,r*2,r*2,Fade(light,.55f));
        Glow(x,y,r*1.4f,r*.25f,Fade(light,.8f));
        Star(x,y,r,core);
        Oval(x,y,r*.14f,r*.14f,core);
    }

    private void Rivet(float x,float y,float r=2.5f)
    {
        Oval(x,y+1,r+.7f,r+.7f,Fade(Shadow,.8f));
        Oval(x,y,r,r,C(0xc87e3e),C(0x462330),.7f);
        Oval(x-r*.12f,y-r*.3f,r*.68f,r*.45f,Gold);
        Oval(x-r*.24f,y-r*.46f,r*.31f,r*.24f,Cream);
    }
}
