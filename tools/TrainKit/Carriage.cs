using System.Drawing.Drawing2D;
using static System.MathF;

internal sealed partial class Express
{
    // Authored window anchors and sill positions in the original 1536 × 1024 paintings.
    private static readonly (string scene,int focus,int sill)[] windows = [
        ("Winter",358,806),("Seaside",1181,862),("Maple",1000,775),("Observatory",1077,839)
    ];

    private void Bar(float x,float y,float w,float h,float r=1.5f,float brightness=1)
    {
        using var blend=Metal(x,y-.5f,0,h+1,brightness);
        Box(x,y,w,h,r,blend,Ink,1.4f);
    }

    private void Post(float x,float y,float w,float h,float r=1.5f,float brightness=1)
    {
        using var blend=Metal(x-.5f,y,w+1,0,brightness);
        Box(x,y,w,h,r,blend,Ink,1.4f);
    }

    private void Carriage()
    {
        var rng=new Random(944);
        Box(6,417,1052,58,9,C(0x141329),Ink,3);
        Box(127,432,758,53,12,C(0x212044),Ink,3);
        Box(265,449,481,49,14,C(0x282645),Ink,3);
        Bar(310,472,399,7,3,.43f);
        Truck(114);
        Truck(795);
        Box(309,481,404,17,5,Shadow,Ink,2);
        Reservoir();
        Box(20,46,974,399,9,C(0x552e40),Ink,5);
        using var panel=Ramp(1,52,0,403,(0,C(0x302034)),(.05f,C(0x834633)),(.2f,C(0x9f5235)),
            (.42f,C(0x77333b)),(.71f,C(0x4d263c)),(.82f,C(0x693440)),(1,C(0x3a253b)));
        Box(16,52,989,388,5,panel,Ink,4);
        for(int i=0;i<740;i++)
        {
            float x=23+974*rng.NextSingle(),y=62+276*rng.NextSingle();
            float len=18+rng.NextSingle()*80;
            Bend(x,y,x-2,y+len/3,x+3,y+len/2,x+.4f,y+len,
                i%2==0 ? C(0xffcf7d,22) : C(0x1f1529,35),.42f+rng.NextSingle());
        }
        using var lower=Ramp(0,344,0,113,
            (0,C(0x271a33)),(.096f,C(0x183b4c)),(.23f,C(0x2c6472)),(.78f,C(0x14304a)),(1,C(0x1d182d)));
        Box(14,346,995,108,4,lower,Ink,3);
        Bar(14,347,997,7);
        Bar(6,439,1010,11);
        Box(6,451,1014,14,2,C(0x392138),Ink,2);
        Beam(11,453,1010,453,C(0xcf7652),2);
        Beam(8,468,1017,468,C(0x964b41),2);
        for(int i=0;i<5;i++)
        {
            float x=26+i*242;
            Post(x-5,58,10,290,3,.95f);
            Bar(x-10,72,20,13,2);
            Bar(x-10,321,20,19,2);
            for(int j=0;j<3;j++)
                Rivet(x,90+j*108);
            Post(x-4,355,8,83,2,.85f);
        }
        for (int i=0;i<4;i++)
        {
            float x=147+242*i;
            WallPanel(x);
            Window(x,i);
        }

        Box(6,65,12,378,3,C(0x352139),Ink,2);
        Post(8,80,6,333,3);
        Bar(-8,422,30,8);
        Bar(-7,251,29,7);
        Lamp(-6,264,1.2f);

        // Clerestory windows and folded standing seam roof.
        using var roof=Ramp(0,7,0,60,(0,C(0x201f3c)),(.1f,C(0x356481)),(.32f,C(0x537993)),(.56f,C(0x26425a)),
            (.77f,C(0x202a45)),(1,C(0x1b182b)));
        Box(32,15,951,42,15,C(0x382134),Ink,3);
        for(int i=0;i<24;i++)
        {
            float x=59+i*37.55f;
            using var glass=Ramp(0,18,0,25,(0,C(0x784333)),(.47f,C(0xffc772)),(1,C(0xbc7342)));
            Box(x,20,27,20,5,glass,Ink,2.6f);
            Beam(x+12,21,x+12,38,C(0x713e2f),1.4f);
        }
        Bar(36,15,944,8,3,.84f);
        using var topFill=Ramp(0,-2,0,23,(0,C(0x94bccc)),(.25f,C(0x35566e)),(1,C(0x182439)));
        Box(30,0,956,15,7,topFill,Ink,3);
        Beam(39,1,970,1,C(0xfddc9c),1.5f);
        using var capPath=new GraphicsPath();
        capPath.AddBezier(-2,49,0,22,12,19,39,29);
        capPath.AddLine(39,29,976,29);
        capPath.AddBezier(976,29,1005,21,1022,24,1023,47);
        capPath.AddLine(1023,47,1022,58);
        capPath.AddLine(1022,58,-2,58);
        capPath.CloseFigure();
        Draw(capPath,roof,Ink,4);
        Beam(37,31,975,31,C(0x9eb6ae),2);
        for(int i=0;i<31;i++)
        {
            float x=39+31.5f*i;
            Beam(x,32,x-1,53,C(0x14243b,212),2.2f);
            Beam(x+2,32,x+1,53,C(0xc3ede0,73),1);
        }
        Bar(-8,52,1031,10,4);
        Box(-3,62,1022,6,2,C(0x3b2136),Ink,1.3f);
        for(int i=0;i<5;i++)
        {
            float x=26+242*i;
            Star(x,56,14,C(0x6e332e));
            Star(x,55,11,Gold);
            Oval(x,55,2.4f,2.4f,Cream);
        }
        Lamp(1002,242,1.08f);
    }

    private static GraphicsPath Arch(float x,float y,float w,float h)
    {
        var path=new GraphicsPath();
        float r=w*.5f;
        path.AddBezier(x-r,y+51,x-r,y-17,x+r,y-17,x+r,y+51);
        path.AddLine(x+r,y+51,x+r,y+h-6);
        path.AddArc(x+r-12,y+h-12,12,12,0,90);
        path.AddLine(x+r-6,y+h,x-r+6,y+h);
        path.AddArc(x-r,y+h-12,12,12,90,90);
        path.CloseFigure();
        return path;
    }

    private void Window(float x,int i)
    {
        float glassWidth=203,glassHeight=251;
        using var outer=Arch(x,70,225,279);
        Draw(outer,C(0x462438),Ink,2.8f);
        using var inset=Arch(x,74,219,273);
        using var rim=Ramp(0,72,0,275,(0,Gold),(.21f,Brass),(.32f,C(0x8f4935)),(.8f,Gold),(1,Brass));
        Draw(inset,rim,C(0x7e4732),1);
        using var bezel=Arch(x,79,209,263);
        Draw(bezel,C(0x542636),Ink,2);
        using var portal=Arch(x,83,glassWidth,glassHeight);
        var state=g.Save();
        g.SetClip(portal,CombineMode.Intersect);
        var (scene,anchor,sill)=windows[i];
        using var backdrop=Image.FromFile(Path.Combine(scenery,scene+".png"));
        if(backdrop.Size!=new Size(1536,1024))throw new InvalidDataException("Expected a 1536 × 1024 painting: "+scene);
        float shift = i==3 ? 31 : 0;
        float scale=(glassHeight+6+shift)/(sill-41);
        float center=Max(31,Min(1536-(glassWidth+8)/scale,anchor-(glassWidth+8)/scale/2));
        // Crop at the sill. The train's ledge replaces the front wood panel.
        var artRect=new RectangleF(x-glassWidth/2-4-center*scale,80-shift,1536*scale,1024*scale);
        g.DrawImage(backdrop,artRect,new RectangleF(0,0,1536,1024),GraphicsUnit.Pixel);
        using var shadows=Ramp(x-103,83,206,0,
            (0,C(0x2d1631,142)),(.09f,C(0x462844,20)),(.23f,C(0x40254b,0)),(.78f,C(0x44203f,0)),(.94f,C(0x2d1220,65)),(1,C(0x1c1425,153)));
        g.FillPath(shadows,portal);
        using var shade=Ramp(0,81,0,256,(0,C(0x1f192e,140)),(.12f,C(0x1a152c,25)),(.54f,C(0x311b2a,0)),(1,C(0x281035,72)));
        g.FillPath(shade,portal);
        g.Restore(state);
        using var outline=Stroke(Ink,2);
        g.DrawPath(outline,portal);
        Box(x-116,337,232,14,3,C(0x351b32),Ink,2);
        Box(x-114,331,228,14,4,C(0xa35437),Ink,2);
        Beam(x-111,333,x+111,333,C(0xffbf6b),2);
        Bar(x-114,341,228,6,2);
        Star(x,76,8,Gold);
        Rivet(x-104,338,2.4f); Rivet(x+104,338,2.4f);
    }

    private void WallPanel(float x)
    {
        var outlines=g.Save();
        g.TranslateTransform(x,397);
        using var plaque=new GraphicsPath();
        plaque.AddLine(-94,-34,94,-34);
        plaque.AddBezier(94,-34,94,-25,100,-20,108,-20);
        plaque.AddLine(108,-20,108,20);
        plaque.AddBezier(108,20,100,20,94,25,94,34);
        plaque.AddLine(94,34,-94,34);
        plaque.AddBezier(-94,34,-94,25,-100,20,-108,20);
        plaque.AddLine(-108,20,-108,-20);
        plaque.AddBezier(-108,-20,-100,-20,-94,-25,-94,-34);
        plaque.CloseFigure();
        using var color=Ramp(0,-35,0,71,(0,C(0x183651)),(.6f,C(0x20505e)),(1,C(0x11253e)));
        Draw(plaque,color,C(0xdba454),1.65f);
        for(int sign=-1;sign<=1;sign+=2)
        {
            int e=sign;
            Rivet(e*103,-29,2);
            Rivet(e*103,29,2);
            Bend(e*29,8,e*53,-1,e*59,2,e*89,1,C(0xb8874b),1.8f);
            Bend(e*36,13,e*51,7,e*65,5,e*75,7,C(0xd6994b),1.1f);
            Star(86*e,1,5.4f,Gold);
        }
        g.Restore(outlines);
    }

    private void Lamp(float x,float y,float k)
    {
        var state=g.Save();
        g.TranslateTransform(x,y);
        g.ScaleTransform(k,k);
        Box(-9,-15,18,37,5,C(0x512733),Ink,1.7f);
        using var glass=Ramp(0,-10,0,26,(0,C(0xff8b28)),(.28f,C(0xfff797)),(.52f,Cream),(.82f,Gold),(1,C(0xff6a21)));
        Box(-6,-10,12,26,4,glass,Ink,1);
        Bar(-11,-15,22,6,3);
        Bar(-11,16,22,6,3);
        Beam(-1,-8,-1,15,C(0x623638,185),1.5f);
        g.Restore(state);
    }

    private void Reservoir()
    {
        using var steel=Ramp(0,465,0,50,(0,C(0x171930)),(.36f,C(0x49425a)),(.54f,C(0x2a2842)),(1,C(0x0f0f25)));
        Box(337,469,338,48,18,steel,Shadow,3);
        Beam(355,483,653,483,C(0xb58b79,149),1.2f);
        Beam(356,515,658,515,C(0xffb26c,193),1.3f);
        foreach(int u in new[]{375,625})
        {
            Box(u,464,16,55,3,C(0x71443b),Shadow,2.7f);
            Beam(u+3,470,u+3,516,C(0xd8996c),1.25f);
            Rivet(u+9,490,3.4f);
        }
        using var pipe=Stroke(C(0x312035),8);
        using var band=Stroke(C(0x91644e),4);
        using var copper=Stroke(C(0xc5895c),1.2f);
        using var hose=new GraphicsPath();
        hose.AddBezier(289,473,302,497,303,502,328,502);
        hose.AddLine(328,502,667,502);
        hose.AddBezier(667,502,690,502,705,491,711,472);
        g.DrawPath(pipe,hose);
        g.DrawPath(band,hose);
        g.TranslateTransform(0,-1.6f);
        g.DrawPath(copper,hose);
        g.TranslateTransform(0,1.6f);
    }
}
