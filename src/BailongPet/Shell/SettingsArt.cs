using System.Drawing.Drawing2D;

namespace BailongPet;

internal enum SettingsMark
{
    Cloud, Sliders, Paw, Quota, Refresh, Info, Down, Next, Star,
    Size, Frames, Pin, FullScreen, Eye, Footsteps, Route, Descent, Balloon, Flower, Pause,
    Code, Wallet, Sparkle, Chat, History, Project, Author, Paint, Book
}

internal static class SettingsArt
{
    // The outer points stay within the slider's existing 14-unit hit radius.
    internal static void SizeStar(Graphics g,FluentPalette c,int x,int y,float scale,bool pressed)
    {
        var saved = g.Save();
        g.TranslateTransform(x,y);
        float unit = pressed ? scale*.88f : scale;
        g.ScaleTransform(unit,unit);
        ReadOnlySpan<PointF> points = [new(0,-11),new(3.6f,-4),new(11,-3),new(5.6f,2.5f),new(7,10),
            new(0,6.5f),new(-7,10),new(-5.6f,2.5f),new(-11,-3),new(-3.6f,-4)];
        using var halo = new Pen(c.Card,6) { LineJoin=LineJoin.Round };
        using var edge = new Pen(c.Accent,2.8f) { LineJoin=LineJoin.Round };
        using var fill = new SolidBrush(c.Accent);
        g.DrawPolygon(halo,points);
        g.FillPolygon(fill,points);
        g.DrawPolygon(edge,points);
        if (!SystemInformation.HighContrast)
        {
            using var eyes = new SolidBrush(c.OnAccent);
            g.FillEllipse(eyes,-4,-1.8f,2.1f,2.8f);
            g.FillEllipse(eyes,1.9f,-1.8f,2.1f,2.8f);
            using var smile = new Pen(c.OnAccent,1.15f) { StartCap=LineCap.Round,EndCap=LineCap.Round };
            g.DrawArc(smile,-1.5f,.1f,3,2.5f,25,130);
        }
        g.Restore(saved);
    }

    internal static void Toggle(Graphics g,FluentPalette c,int right,int y,float scale,bool active,bool enabled,bool hover)
    {
        var saved = g.Save();
        g.TranslateTransform(right,y);
        g.ScaleTransform(scale,scale);
        var track = new Rectangle(-44,-11,44,22);
        var corners = new Size(22,22);
        bool contrast = SystemInformation.HighContrast;
        float radius = hover && enabled ? 8.4f : 7.6f;
        if (active)
        {
            var color = enabled ? c.Accent : c.Rail;
            using var body = new SolidBrush(color);
            using var knob = new SolidBrush(enabled ? c.OnAccent : c.Card);
            g.FillRoundedRectangle(body,track,corners);
            g.FillEllipse(knob,-11-radius,-radius,2*radius,2*radius);
            if (enabled && !contrast)
            {
                Crescent(g,body,-11,0,4.8f);
                using var trail = new Pen(Color.FromArgb(165,c.OnAccent),1.2f) { StartCap=LineCap.Round,EndCap=LineCap.Round };
                g.DrawBezier(trail,-39,3,-34,5,-29,3,-25,-2);
                g.FillEllipse(knob,-38,-4,2,2);
                g.FillEllipse(knob,-27,4,2,2);
                Draw(g,SettingsMark.Star,c.OnAccent,-32,-7,10);
            }
        }
        else
        {
            using var edge = new Pen(c.Rail,contrast ? 2 : 1.35f);
            using var knob = new SolidBrush(c.Rail);
            g.DrawRoundedRectangle(edge,track,corners);
            g.FillEllipse(knob,-33-radius,-radius,2*radius,2*radius);
        }
        g.Restore(saved);
    }

    private static void Crescent(Graphics g,Brush fill,float x,float y,float r)
    {
        using var moon = new GraphicsPath();
        moon.AddArc(x-r,y-r,2*r,2*r,-82,-258);
        moon.AddBezier(x+r*.94f,y+r*.342f,x-r*.1f,y+r*.57f,x-r*.48f,y-r*.47f,x+r*.14f,y-r*.99f);
        moon.CloseFigure();
        g.FillPath(fill,moon);
    }

    // Icon outlines share a 24-unit grid and round ends at every DPI.
    internal static void Draw(Graphics g,SettingsMark mark,Color ink,int x,int y,int size)
    {
        var saved = g.Save();
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TranslateTransform(x,y);
        g.ScaleTransform(size/24f,size/24f);
        using var pen = new Pen(ink,1.8f) { StartCap=LineCap.Round,EndCap=LineCap.Round,LineJoin=LineJoin.Round };
        using var fill = new SolidBrush(ink);
        void Lines(params ReadOnlySpan<PointF> points) => g.DrawLines(pen,points);
        void Dot(float a,float b,float radius) => g.FillEllipse(fill,a-radius,b-radius,radius*2,radius*2);
        void Ring(float a,float b,float radius) => g.DrawEllipse(pen,a-radius,b-radius,radius*2,radius*2);
        void Sparkle(float a,float b,float r)
        {
            using var path = new GraphicsPath();
            path.AddBezier(a-r,b,a-.3f*r,b,a,b-.3f*r,a,b-r);
            path.AddBezier(a,b-r,a,b-.3f*r,a+.3f*r,b,a+r,b);
            path.AddBezier(a+r,b,a+.3f*r,b,a,b+.3f*r,a,b+r);
            path.AddBezier(a,b+r,a,b+.3f*r,a-.3f*r,b,a-r,b);
            g.FillPath(fill,path);
        }
        switch (mark)
        {
            case SettingsMark.Cloud:
                g.DrawBezier(pen,6,19,1,19,0,12,5,11);
                g.DrawBezier(pen,5,11,5,4,13,2,16,9);
                g.DrawBezier(pen,16,9,23,7,25,18,18,19);
                g.DrawLine(pen,6,19,18,19);
                Dot(9,13,1);
                Dot(15,13,1);
                Sparkle(19.5f,4,3.6f);
                break;
            case SettingsMark.Sliders:
                g.DrawLine(pen,3,7,12,7);
                g.DrawLine(pen,17,7,21,7);
                g.DrawLine(pen,3,17,7,17);
                g.DrawLine(pen,12,17,21,17);
                Ring(14.5f,7,2.6f);
                Ring(9.5f,17,2.6f);
                break;
            case SettingsMark.Paw:
                Dot(4,10,2);
                Dot(9,5.5f,2.2f);
                Dot(15,5.5f,2.2f);
                Dot(20,10,2);
                g.DrawBezier(pen,12,10,8,10,0,23,9,20);
                g.DrawBezier(pen,9,20,11,19,13,19,15,20);
                g.DrawBezier(pen,15,20,24,23,16,10,12,10);
                break;
            case SettingsMark.Quota:
                g.DrawArc(pen,3,3,18,18,0,270);
                Lines(new(12,3),new(12,12),new(21,12));
                g.DrawArc(pen,8,2,14,14,-90,90);
                Lines(new(15,2),new(15,9),new(22,9));
                break;
            case SettingsMark.Refresh:
                g.DrawArc(pen,3,3,18,18,200,135);
                g.DrawArc(pen,3,3,18,18,20,135);
                Lines(new(16,8),new(21,8),new(21,3));
                Lines(new(8,16),new(3,16),new(3,21));
                break;
            case SettingsMark.Info:
                Ring(12,12,9);
                Dot(12,8,1.25f);
                g.DrawLine(pen,12,12,12,16);
                break;
            case SettingsMark.Down:
                Lines(new(6,9),new(12,15),new(18,9));
                break;
            case SettingsMark.Next:
                Lines(new(9,6),new(15,12),new(9,18));
                break;
            case SettingsMark.Star:
                Sparkle(12,12,10);
                break;
            case SettingsMark.Size:
                Lines(new(4,14),new(4,20),new(10,20));
                Lines(new(14,4),new(20,4),new(20,10));
                g.DrawLine(pen,4,20,20,4);
                Sparkle(6.5f,6.5f,4.5f);
                Dot(17.5f,17.5f,1.6f);
                break;
            case SettingsMark.Frames:
                g.DrawRoundedRectangle(pen,new Rectangle(3,6,18,15),new Size(8,8));
                g.DrawLine(pen,7,2.5f,17,2.5f);
                g.FillPolygon(fill,[new Point(10,10),new Point(16,13),new Point(10,17)]);
                break;
            case SettingsMark.Pin:
                Lines(new(13,3),new(21,11),new(16,12),new(12,16),new(12,20),new(4,12),
                    new(8,12),new(12,8),new(13,3));
                g.DrawLine(pen,3,21,8,16);
                break;
            case SettingsMark.FullScreen:
                Lines(new(3,9),new(3,4),new(8,4));
                Lines(new(16,4),new(21,4),new(21,9));
                Lines(new(3,15),new(3,20),new(8,20));
                Lines(new(16,20),new(21,20),new(21,15));
                Crescent(g,fill,11.5f,12,5);
                Sparkle(15.5f,9,2.7f);
                break;
            case SettingsMark.Eye:
                g.DrawBezier(pen,2,12,7,3,17,3,22,12);
                g.DrawBezier(pen,2,12,7,21,17,21,22,12);
                Sparkle(12,12,4.6f);
                break;
            case SettingsMark.Footsteps:
                Dot(6,9,2.2f);
                Dot(12,5,2.3f);
                Dot(18,8,2.2f);
                g.DrawBezier(pen,12,10,8,10,0,23,9,20);
                g.DrawBezier(pen,9,20,11,19,13,19,15,20);
                g.DrawBezier(pen,15,20,24,23,16,10,12,10);
                break;
            case SettingsMark.Route:
                Ring(5,17,2.5f);
                g.DrawLine(pen,7.5f,17,16,17);
                g.DrawArc(pen,11,7,10,10,-90,180);
                Lines(new(16,7),new(5,7),new(9,3));
                g.DrawLine(pen,5,7,9,11);
                break;
            case SettingsMark.Descent:
                Lines(new(12,3),new(12,16),new(7,11));
                g.DrawLine(pen,12,16,17,11);
                g.DrawBezier(pen,5,19,9,22,15,22,19,19);
                Sparkle(18,5,3.5f);
                break;
            case SettingsMark.Balloon:
                g.DrawBezier(pen,12,2,3,2,3,12,10,16);
                g.DrawBezier(pen,12,2,21,2,21,12,14,16);
                g.DrawLine(pen,10,16,14,16);
                g.FillRoundedRectangle(fill,new Rectangle(9,18,6,4),new Size(2,2));
                Sparkle(12,8.5f,4.4f);
                break;
            case SettingsMark.Flower:
                for (int i=0;i<5;i++)
                {
                    var (s,c) = MathF.SinCos(i*MathF.Tau/5);
                    Ring(12+s*6,12-c*6,3.5f);
                }
                Dot(12,12,1.5f);
                break;
            case SettingsMark.Pause:
                Ring(12,12,9);
                g.DrawLine(pen,10,9,10,15);
                g.DrawLine(pen,14,9,14,15);
                break;
            case SettingsMark.Code:
                Lines(new(7,7),new(2,12),new(7,17));
                Lines(new(17,7),new(22,12),new(17,17));
                g.DrawLine(pen,14,4,10,20);
                break;
            case SettingsMark.Wallet:
                g.DrawRoundedRectangle(pen,new Rectangle(2,5,20,14),new Size(6,6));
                g.DrawLine(pen,2,10,22,10);
                g.DrawLine(pen,6,15,10,15);
                break;
            case SettingsMark.Sparkle:
                Sparkle(10,13,10);
                Sparkle(19,5,5);
                break;
            case SettingsMark.Chat:
                g.DrawArc(pen,3,3,18,16,150,257);
                Lines(new(4.2f,15),new(3,21),new(9,19));
                g.DrawArc(pen,3,3,18,16,45,65);
                Dot(8,11,1);
                Dot(12,11,1);
                Dot(16,11,1);
                break;
            case SettingsMark.History:
                g.DrawArc(pen,3,3,18,18,202,324);
                Lines(new(3,4),new(3,9),new(8,9));
                Lines(new(12,7),new(12,12),new(16,14));
                break;
            case SettingsMark.Project:
                Ring(6,5,2.5f);
                Ring(6,19,2.5f);
                Ring(18,5,2.5f);
                g.DrawLine(pen,6,7.5f,6,16.5f);
                g.DrawBezier(pen,6,15,8,11,18,15,18,7.5f);
                break;
            case SettingsMark.Author:
                Ring(12,7,4);
                g.DrawArc(pen,4,14,16,14,180,180);
                break;
            case SettingsMark.Paint:
                g.DrawArc(pen,2,3,20,18,78,282);
                g.DrawBezier(pen,14,21,5,11,22,20,22,12);
                Dot(7,12,1.25f);
                Dot(10,8,1.25f);
                Dot(15,8,1.25f);
                break;
            case SettingsMark.Book:
                Lines(new(12,6),new(3,4),new(3,18),new(12,20),new(21,18),new(21,4),new(12,6),new(12,20));
                break;
            default: throw new ArgumentOutOfRangeException(nameof(mark));
        }
        g.Restore(saved);
    }
}
