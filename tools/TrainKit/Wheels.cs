using System.Drawing.Drawing2D;
using static System.MathF;

internal sealed partial class Express
{
    // Riveted hubs, recessed spokes and rods are constructed in wheel space.
    private void Wheel()
    {
        var state=g.Save();
        g.TranslateTransform(68,68);
        Oval(0,0,62,62,Shadow,Ink,2.7f);
        using var tyre=Ramp(0,-61,0,122,(0,C(0x606889)),(.3f,C(0x44445c)),(.56f,C(0x8b6a69)),
            (.91f,C(0xc88a65)),(1,Gold));
        Oval(0,0,59,59,tyre,Ink,2.2f);
        using var enamel=Ramp(0,-54,0,108,(0,C(0x30192a)),(.47f,C(0x894135)),(1,C(0xda8147)));
        Oval(0,0,53.5f,53.5f,enamel,Ink,2.8f);
        Oval(0,0,45.5f,45.5f,C(0x191527),C(0xe28946),1.2f);
        var spoke=g.Save();
        // The counterweight is opposite the crank pin at angle zero.
        g.RotateTransform(123.5f);
        for (int i=0;i<12;i++)
        {
            Poly(C(0x984533),Ink,1,new(-4,-45),new(4,-45),new(3,-14),new(5,-8),new(-5,-8),new(-3,-14));
            Beam(-1,-42,-1,-9,C(0xd78544),1.7f);
            Oval(0,-49.5f,1.4f,1.4f,C(0xe9a963));
            if(i%3==0) Rivet(0,-49.5f,2.6f);
            g.RotateTransform(30);
        }
        using var counter=new GraphicsPath();
        counter.AddArc(-44,-44,88,88,14,85);
        counter.AddBezier(-6,43,17,26,21,24,43,11);
        counter.CloseFigure();
        Draw(counter,C(0x4d3443),Ink,2);
        g.Restore(spoke);
        using var gold=Metal(0,-20,0,40);
        Oval(0,0,21,21,gold,Ink,2);
        Oval(0,0,15,15,C(0x5c3232),Ink,1);
        Oval(0,0,11,11,C(0x241728),Brass,1.2f);
        Rivet(0,0,6.4f);
        using var glint=Stroke(C(0xffcd82),1.45f);
        g.DrawArc(glint,-56.5f,-56.5f,113,113,25,86);
        g.Restore(state);
    }

    private void Truck(float x)
    {
        var state=g.Save();
        g.TranslateTransform(x,0);
        Box(-29,463,173,42,6,C(0x191828),Shadow,2);
        Beam(-33,487,149,487,C(0x693d3c),8);
        g.Restore(state);
    }

    private void TruckCover(float x)
    {
        var state=g.Save();
        g.TranslateTransform(x,0);
        using var steel=Ramp(0,470,0,49,(0,C(0x585475)),(.21f,C(0x313750)),(1,C(0x251d36)));
        Box(-59,462,231,15,5,steel,Ink,2.2f);
        Box(-12,475,138,19,4,steel,Ink,2.7f);
        Beam(-51,467,164,467,C(0xad7251),1.4f);
        for(int i=0;i<7;i++)
            Rivet(-50+35*i,469,2.3f);
        for(int i=0;i<5;i++)
        {
            Box(24+i,483+5*i,66-2*i,5,2,C(0x513a42),Ink,1);
            Beam(24+i,484+5*i,90-i,484+5*i,C(0x977059),.95f);
        }
        Box(48,479,18,33,4,steel,Ink,2.4f);
        Rivet(57,498,3);
        for(int i=0;i<2;i++)
        {
            float u=i*114;
            Box(u-17,478,34,33,5,steel,Ink,2.4f);
            Box(u-14,496,28,16,5,C(0x413047),Ink,1.2f);
            Rivet(u-10,483); Rivet(u+10,483);
            Oval(u,507,11.5f,11.5f,C(0x2f2c43),Brass,1);
            Rivet(u,507,6);
        }
        g.Restore(state);
    }

    private void Rod(float x,float y,float x2,float y2,int color)
    {
        Beam(x,y+3,x2,y2+3,C(0x130d1e,166),16);
        Beam(x,y,x2,y2,Ink,15.2f);
        Beam(x,y,x2,y2,C(color),10.5f);
        Beam(x,y-4,x2,y2-4,C(0xf2dca5),1.9f);
        Beam(x,y+2,x2,y2+2,C(0x68433b),2.2f);
        foreach(var p in new PointF[]{new(x,y),new(x2,y2)})
        {
            Oval(p.X,p.Y,11,11,C(color),Ink,2.1f);
            Oval(p.X,p.Y,7,7,C(0x35273f),Ink,1.3f);
            Rivet(p.X,p.Y,4.2f);
        }
    }

    private void Covers()
    {
        TruckCover(114);
        TruckCover(795);
        Bar(6,439,1010,11);
        Box(6,451,1014,14,2,C(0x392138),Ink,2);
        Beam(11,453,1010,453,C(0xcf7652),2);
        Beam(8,468,1017,468,C(0x964b41),2);
        for(int i=0;i<2;i++)
        {
            var x=1086+153*i;
            using var arch=Stroke(Ink,14);
            using var topRim=Stroke(C(0x8c3d36),9);
            using var glint=Stroke(Brass,2);
            g.DrawArc(arch,x-73,412,146,146,204,132);
            g.DrawArc(topRim,x-73,412,146,146,204,132);
            g.DrawArc(glint,x-76,409,152,152,204,132);
        }
        using var cylinder=Ramp(0,443,0,57,(0,C(0x271d30)),(.2f,C(0xa5795c)),(.44f,C(0x444256)),(1,C(0x1c182c)));
        Box(1307,445,49,51,7,cylinder,Ink,3);
        Post(1343,443,9,55,2,.92f);
        Post(1310,443,9,55,2,.78f);
    }
}
