using System.Drawing.Drawing2D;
using static System.MathF;

internal sealed partial class Express
{
    private void Engine()
    {
        Pilot();
        Boiler();
        Chimney();
        Bell();
        Cabin();
        Beam(1012,405,1365,405,Shadow,20);
        Beam(1014,404,1365,404,C(0x584043),14);
        Beam(1014,399,1365,399,Brass,1.8f);
        for(int i=0;i<18;i++) Rivet(1021+20*i,405,2.3f);
        Box(1033,410,301,82,7,Shadow);
        Headlamp();
    }

    private void Pilot()
    {
        Poly(C(0x321f38),Ink,3,new(1277,427),new(1353,401),new(1391,535),new(1330,519));
        for(int i=0;i<6;i++)
        {
            float x=1300+i*9;
            Beam(x,432,x+36+i*1.2f,530,Ink,10);
            Beam(x,432,x+36+i*1.2f,530,C(0x9b3b32),6.7f);
            Beam(x+1,433,x+36+i*1.2f,530,C(0xf2a15c),1.2f);
        }
        Box(1336,529,63,10,4,C(0xa54238),Ink,2.5f);
        Beam(1339,531,1395,531,Brass,1.3f);
        Box(1328,413,40,30,4,C(0x842d35),Ink,2.8f);
        Box(1368,416,15,23,5,C(0x503043),Shadow,2.4f);
        Box(1378,410,7,36,3,C(0x5d5367),Ink,2.5f);
        Rivet(1356,428,3);
    }

    private void Boiler()
    {
        using var shell=Ramp(0,186,0,216,(0,C(0x291e31)),(.045f,C(0x4e6674)),
            (.125f,C(0x294760)),(.23f,C(0x38617a)),(.32f,C(0x26435b)),
            (.57f,C(0x171f39)),(.78f,C(0x252542)),(.93f,C(0x393048)),(1,C(0x1d1632)));
        Box(1102,188,233,214,14,shell,Ink,3.5f);
        using var brass=Metal(0,184,0,219);
        for(int i=0;i<3;i++)
        {
            float x=1154+74*i;
            Box(x,186,15,215,3,brass,Ink,2);
            Beam(x+2,200,x+2,392,C(0xffefc4,169),1.1f);
            for(int j=0;j<6;j++) Rivet(x+7.4f,203+j*34,2.4f);
        }
        Box(1309,187,23,211,2,C(0x313048),Ink,3);
        Oval(1328,293,25,106,brass,Ink,3);
        Oval(1335,293,22,97,C(0x222542),Ink,2);
        Oval(1340,293,17,81,shell,C(0xc28b51),2);
        for(int i=0;i<16;i++)
        {
            float a=i*PI/8;
            Rivet(1336+20*Cos(a),293+88*Sin(a),2.5f);
        }
        for(int i=0;i<2;i++)
        {
            float y=224+132*i;
            for(int u=0;u<3;u++)
            {
                Post(1171+62*u,y-7,7,14);
                Rivet(1175+62*u,y,2.7f);
            }
            Bar(1097,y-3,211,7,3);
        }
        // Brass inspection medallion inset into the barrel.
        Oval(1224,289,52,52,brass,Ink,2.8f);
        Oval(1224,289,47,47,C(0x592c34),Ink,1.3f);
        Oval(1224,289,40,40,C(0x19243e),Brass,1.9f);
        for(int i=0;i<8;i++)
        {
            float a=i*PI/4;
            Rivet(1224+44*Cos(a),289+44*Sin(a),2.2f);
        }
        // The star-sealed envelope is the engine's maker's mark.
        var saved=g.Save();
        g.TranslateTransform(1224,289);
        g.RotateTransform(-9);
        using var paper=Ramp(0,-17,0,34,(0,C(0xffdb86)),(.49f,C(0xffb052)),(1,C(0xdb803a)));
        Box(-25,-17,50,34,4,paper,C(0x78402f),2);
        Bend(-24,15,-4,-3,4,-3,24,15,C(0x864027),2.5f);
        Poly(C(0xffedb1),C(0x864027),1.4f,new(-24,-15),new(-2,5),new(2,5),new(24,-15));
        for(int s=0;s<2;s++)
        {
            var pts=new PointF[10];
            for(int i=0;i<10;i++)
            {
                float angle=i*PI/5-PI*.5f,r=(i%2==0 ? 12 : 6)*(s==0 ? 1.03f : .76f);
                pts[i]=new(r*Cos(angle),1+r*Sin(angle));
            }
            Poly(s==0 ? C(0x832a21) : C(0xeb6133),null,0,pts);
        }
        Oval(-2,-2,1.7f,1.7f,C(0xffd783));
        g.Restore(saved);
    }

    private void Chimney()
    {
        const float x = 1282;
        using var casing=Ramp(x-36,0,72,0,(0,C(0x29314e)),(.13f,C(0x526178)),(.37f,C(0x232b47)),
            (.68f,C(0x171d38)),(.88f,C(0x353048)),(1,C(0x22152b)));
        using var basePath=new GraphicsPath();
        basePath.AddBezier(x-43,184,x-40,176,x-26,180,x-27,143);
        basePath.AddLine(x-27,143,x-27,102);
        basePath.AddLine(x-27,102,x-47,74);
        basePath.AddLine(x-47,74,x+47,74);
        basePath.AddLine(x+47,74,x+27,102);
        basePath.AddLine(x+27,102,x+27,143);
        basePath.AddBezier(x+27,143,x+26,180,x+40,176,x+43,184);
        basePath.CloseFigure();
        Draw(basePath,casing,Ink,3.3f);
        using var cap=Ramp(x-59,0,118,0,(0,C(0x251d34)),(.3f,C(0x6a7185)),(.56f,C(0x222641)),
            (.8f,C(0x141a37)),(1,C(0x252138)));
        Box(x-46,42,92,39,8,cap,Ink,3.4f);
        Bar(x-47,180,94,11,4);
        Bar(x-30,153,60,7,2);
        Bar(x-31,109,62,7,2);
        Bar(x-51,73,102,11,4);
        Bar(x-52,39,104,9,4);
        Oval(x,37,49,9,Ink,C(0xe39d62),2);
        Oval(x,38,44,6,C(0x060b1d));
        for(int i=0;i<8;i++)
        {
            Beam(x-36+i*10,50,x-36+i*10,71,Ink,5.2f);
            Beam(x-34+i*10,50,x-34+i*10,71,C(0x715047),1.2f);
        }
        for(int i=0;i<4;i++) Rivet(x-16+11*i,169);
        Beam(x-18,119,x-18,149,C(0x757d8b),1.9f);
    }

    private void Bell()
    {
        const float x=1193;
        using var brass=Metal(x-36,0,72,0);
        using var shape=new GraphicsPath();
        shape.AddBezier(x-29,168,x-10,156,x-30,127,x,122);
        shape.AddBezier(x,122,x+30,127,x+10,156,x+29,168);
        shape.CloseFigure();
        Oval(x,170,8,8,C(0x935334),Ink,2);
        Draw(shape,brass,Ink,2.4f);
        Bar(x-30,163,60,7,3);
        Post(x-38,112,8,77,3,.73f);
        Post(x+30,112,8,77,3,.73f);
        Bar(x-37,109,74,9);
        Post(x-4,102,8,21);
        Rivet(x,111,6.5f);
        Beam(x-15,154,x-13,139,Cream,2);
        Beam(x+5,154,x+9,158,C(0x924225),1.35f);
        Bar(x-39,181,78,9);
    }

    private void Cabin()
    {
        using var wall=Ramp(0,38,0,361,(0,C(0x402039)),(.18f,C(0x9a4732)),(.45f,C(0x562532)),
            (.62f,C(0x84322c)),(.85f,C(0x703040)),(1,C(0x2e2039)));
        Box(1023,56,130,341,4,wall,Ink,3);
        Box(1016,231,146,160,8,C(0x782d32),Ink,2.2f);
        Box(1030,245,118,140,9,C(0x632536),Brass,1.3f);
        Box(1036,251,106,127,6,C(0x441e31),C(0xd18048),1.5f);
        for(int i=0;i<7;i++)
        {
            Box(1049,267+i*15,81,7,3,C(0x211628),Ink,1.6f);
            Beam(1052,266+i*15,1126,266+i*15,C(0xcb7744),1.5f);
        }
        Post(1019,52,9,341,3);
        Post(1147,52,10,341,3);
        Bar(1013,224,149,12,4);
        Bar(1016,387,145,8);
        foreach (int dx in new[]{1025,1152}) for(int j=0;j<5;j++) Rivet(dx,81+j*73,2.7f);
        using var glass=Ramp(0,72,0,151,(0,C(0xa45331)),(.22f,C(0xffbd57)),(.67f,C(0xffed8a)),(1,C(0xde8039)));
        Box(1037,74,102,147,40,glass,Ink,4);
        Box(1040,77,96,140,37,Color.Transparent,Gold,2.2f);
        Box(1046,82,84,130,34,Color.Transparent,C(0x8b4e36),1.6f);
        Beam(1042,123,1135,123,Ink,5.2f);
        Beam(1042,122,1135,122,Gold,1.5f);
        Beam(1088,79,1088,123,C(0x4d3033),4);
        Poly(C(0xfffbde,119),null,0,new(1078,82),new(1086,82),new(1059,120),new(1049,120));
        Poly(C(0xfffab1,98),null,0,new(1116,129),new(1124,129),new(1087,194),new(1074,194));
        using var roof=Ramp(0,22,0,42,(0,C(0x718697)),(.14f,C(0x335874)),(.8f,C(0x20263d)),(1,C(0x100e28)));
        Box(1004,26,168,33,13,roof,Ink,3.3f);
        Bar(1005,50,172,9,3);
        Bar(1014,24,148,6,3,.79f);
        for(int i=0;i<9;i++) Rivet(1020+i*17,40,2.2f);
        var mask=g.Save();
        using var glassMask=RoundBox(1037,74,102,147,40);
        g.SetClip(glassMask,CombineMode.Intersect);
        Glow(1089,151,100,132,C(0xffad4f,75));
        g.Restore(mask);
        Conductor(1089,191);
        Box(1032,216,113,10,4,C(0x8b452c),Ink,2.2f);
        Beam(1037,217,1141,217,Gold,1.8f);
    }

    private void Conductor(float x,float y)
    {
        // A little mail cloud peeking through the engine driver's window.
        var state=g.Save();
        g.TranslateTransform(x,y);
        g.RotateTransform(-6);
        using var shape=new GraphicsPath();
        shape.AddBezier(-27,17,-56,16,-54,-21,-28,-18);
        shape.AddBezier(-28,-18,-25,-37,3,-36,10,-23);
        shape.AddBezier(10,-23,24,-30,39,-19,37,-9);
        shape.AddBezier(37,-9,55,0,45,22,27,18);
        shape.AddBezier(27,18,17,33,4,26,0,24);
        shape.AddBezier(0,24,-8,30,-23,28,-27,17);
        using var light=Ramp(0,-31,0,60,(0,C(0xffffeb)),(.56f,C(0xc3e6ff)),(.86f,C(0x96b6ef)),(1,C(0x947ad2)));
        Draw(shape,light,C(0x422854),3);
        Bend(-40,-5,-37,-14,-27,-13,-24,-11,Cream,3);
        for(int i=-1;i<=1;i+=2)
        {
            int u=i*14+5;
            Oval(u,-3,4.2f,6.6f,C(0x283257));
            Oval(u+1,-5,1.9f,1.9f,Cream);
            Oval(u+7*i,6,5.7f,3.4f,C(0xf484ac,187));
        }
        Bend(-1,3,1,11,8,11,11,3,C(0x39244e),2.8f);
        g.TranslateTransform(-8,-28);
        g.RotateTransform(-8);
        using var cap=Ramp(0,-23,0,26,(0,C(0x53699c)),(.4f,C(0x2b395d)),(1,C(0x161631)));
        using var hat=new GraphicsPath();
        hat.AddBezier(-22,-4,-47,-31,26,-30,29,-20);
        hat.AddBezier(29,-20,38,-14,22,-12,21,-5);
        hat.CloseFigure();
        Draw(hat,cap,Ink,2.4f);
        Bar(-21,-7,44,7,1.5f);
        Bend(-19,1,-10,8,21,6,28,1,Ink,5);
        Beam(-14,3,18,4,C(0x5a5772),1.2f);
        Star(2,-9,9,Gold,.94f);
        Oval(2,-9,2.2f,2.2f,Cream);
        g.Restore(state);
    }

    private void Headlamp()
    {
        const float x=1362,y=256;
        using var lamp=Ramp(0,y-39,0,78,(0,C(0x373146)),(.28f,C(0x746359)),(.73f,C(0x24213a)),(1,C(0x703934)));
        Box(x-28,y-37,40,74,8,lamp,Ink,3.2f);
        Post(x-22,y-38,8,75,2,.94f);
        using var ring=Metal(1,y-45,0,91);
        Oval(x+9,y,20,44,ring,Ink,2.4f);
        Oval(x+13,y,15,36,C(0xfda343),Ink,2);
        Oval(x+16,y,13,32,C(0xffef98));
        Oval(x+17,y,10,27,Cream);
    }
}
