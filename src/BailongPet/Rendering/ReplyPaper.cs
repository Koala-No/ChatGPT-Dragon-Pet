using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;

namespace BailongPet;

// This image is also the reverse of a fold-over postcard. Its paper and
// margins share the 1600 × 1240 grid of the photo, even on a high-DPI display.
internal static class ReplyPaper
{
    private static readonly Color Ink=Color.FromArgb(55,42,70);
    private static readonly Color[] Inks=
    [
        Color.FromArgb(94,64,144),Color.FromArgb(32,104,149),
        Color.FromArgb(156,66,32),Color.FromArgb(31,103,104)
    ];

    internal static Bitmap Draw(StationReply letter,DateOnly date,StationAlbum? album=null)
    {
        var page=new Bitmap(Postcard.Width,Postcard.Height,PixelFormat.Format32bppPArgb);
        using var g=Graphics.FromImage(page);
        g.SmoothingMode=SmoothingMode.AntiAlias;
        g.TextRenderingHint=TextRenderingHint.AntiAliasGridFit;
        g.CompositingQuality=CompositingQuality.HighQuality;
        g.InterpolationMode=InterpolationMode.HighQualityBicubic;
        var tone=Inks[(int)letter.Place];
        using var paper=new SolidBrush(Postcard.Paper);
        using var color=new SolidBrush(tone);
        using var ink=new SolidBrush(Ink);
        using var thread=new Pen(Color.FromArgb(59,tone),2);
        g.Clear(Postcard.Paper);

        // A strip from the corresponding landscape, with a cut paper edge.
        using var sky=album?.Picture(letter.Place,1536) ?? letter.Place.Background(1536);
        g.DrawImage(sky,new Rectangle(32,32,1536,313),new Rectangle(0,128,1536,313),GraphicsUnit.Pixel);
        using (var wave=new GraphicsPath())
        {
            wave.AddBezier(30,306,400,225,579,378,992,310);
            wave.AddBezier(992,310,1175,282,1358,305,1570,271);
            g.DrawPath(thread,wave);
            wave.AddLine(1570,271,1570,350);
            wave.AddLine(1570,350,30,350);
            wave.CloseFigure();
            g.FillPath(paper,wave);
        }

        using var system=new Font("Microsoft YaHei UI",34,FontStyle.Regular,GraphicsUnit.Pixel);
        using var heading=new Font("KaiTi",78,FontStyle.Bold,GraphicsUnit.Pixel);
        using var body=new Font("KaiTi",60,FontStyle.Regular,GraphicsUnit.Pixel);
        using var sign=new Font("KaiTi",61,FontStyle.Regular,GraphicsUnit.Pixel);
        using var subtitle=new Font("Microsoft YaHei UI",30,FontStyle.Regular,GraphicsUnit.Pixel);
        using var latin=new Font("Georgia",33,FontStyle.Italic,GraphicsUnit.Pixel);
        using var format=new StringFormat(StringFormat.GenericTypographic) { FormatFlags=StringFormatFlags.NoWrap };
        using var small=new SolidBrush(Color.FromArgb(104,90,120));
        g.DrawString(letter.Title,heading,ink,105,368,format);
        var label=letter.Place.Title();
        string number=$"Nº {letter.Id+1:00}";
        float x=122+g.MeasureString(letter.Title,heading,PointF.Empty,format).Width;
        using (var line=new Pen(tone,3)) g.DrawLine(line,x+14,423,x+86,423);
        g.DrawString(number,latin,color,x+108,397,format);
        using var own=album==null ? new StationAlbum() : null;
        using var head=(album ?? own!).Head(letter.Author,false);
        DrawStamp(g,head,tone,system,label);

        var lines=Wrap(letter.Text);
        if (lines.Length>4) throw new InvalidDataException("回信超过纸面容量。");
        float y=527;
        for (int i=0;i<4;i++)
        {
            g.DrawLine(thread,110,y+78,1490,y+78);
            if (i<lines.Length)
                g.DrawString(lines[i],body,ink,111,y,format);
            y+=109;
        }
        g.DrawString($"写自{label}",system,color,109,1058,format);
        g.DrawString($"云上小站    /    {date:yyyy.MM.dd}",subtitle,small,109,1124,format);
        using var cloud=CloudPoseArt.Render(CloudPose.Reply,176,0);
        g.DrawImageUnscaled(cloud,1030,1008);
        g.DrawString(letter.Name,sign,color,1258,1059,format);
        using var stampInk=new Pen(tone,3);
        using var stampPath=new GraphicsPath();
        stampPath.AddRoundedRectangle(new Rectangle(1411,1060,72,72),new Size(11,11));
        g.DrawPath(stampInk,stampPath);
        g.DrawLine(stampInk,1426,1086,1467,1086);
        g.DrawLine(stampInk,1434,1075,1459,1075);
        g.DrawLines(stampInk,[new PointF(1442,1086),new(1429,1107),new(1465,1104)]);
        g.DrawLine(stampInk,1457,1096,1469,1113);
        Star(g,color,1398,1036,14);
        Star(g,color,1495,1155,10);
        return page;
    }

    // Fixed-width Chinese text. Balance the four lines and keep end punctuation
    // with the prior glyph. All content comes from the short authored letters.
    internal static string[] Wrap(string text)
    {
        const string closing="。！？…，、：；」』）”";
        const string opening="「『（“";
        var lines=new List<string>();
        while (text.Length>0)
        {
            int rows=(text.Length+20)/21;
            int end=(text.Length+rows-1)/rows;
            for (int k=end;k>=Math.Max(1,end-3);k--)
            {
                if (k==text.Length || (closing.Contains(text[k-1]) && !closing.Contains(text[k])))
                {
                    end=k;
                    break;
                }
            }
            while (end<text.Length && (closing.Contains(text[end]) || opening.Contains(text[end-1]))) end++;
            lines.Add(text[..end]);
            text=text[end..];
        }
        return [..lines];
    }

    private static void Star(Graphics g,Brush brush,float x,float y,float radius)
    {
        float a=radius*.22f;
        g.FillPolygon(brush,[new PointF(x,y-radius),new(x+a,y-a),new(x+radius,y),new(x+a,y+a),
            new(x,y+radius),new(x-a,y+a),new(x-radius,y),new(x-a,y-a)]);
    }

    private static void DrawStamp(Graphics g,Bitmap portrait,Color color,Font font,string label)
    {
        var state=g.Save();
        g.TranslateTransform(1357,264);
        g.RotateTransform(8);
        using var white=new SolidBrush(Postcard.Paper);
        using var ink=new SolidBrush(color);
        using var tint=new SolidBrush(Color.FromArgb(52,color));
        using var shadow=new SolidBrush(Color.FromArgb(44,40,26,57));
        using var pen=new Pen(color,3);
        g.FillRectangle(shadow,-124,-152,268,336);
        g.FillRectangle(white,-134,-166,268,334);
        for(int i=-120;i<=120;i+=24)
            foreach(int y in new[]{-165,167})g.FillEllipse(white,i-9,y-9,18,18);
        for(int i=-156;i<=156;i+=24)
            foreach(int x in new[]{-134,134})g.FillEllipse(white,x-9,i-9,18,18);
        g.FillRectangle(tint,-119,-150,238,299);
        g.DrawRectangle(pen,-119,-150,238,299);
        using var clip=new GraphicsPath();
        clip.AddEllipse(-104,-136,208,208);
        g.FillPath(white,clip);
        var p=g.Save();
        g.SetClip(clip,CombineMode.Intersect);
        g.DrawImage(portrait,new Rectangle(-104,-136,208,208));
        g.Restore(p);
        g.DrawEllipse(pen,-104,-136,208,208);
        using var center=new StringFormat { Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Center };
        g.DrawString(label,font,ink,new Rectangle(-114,72,228,69),center);
        g.Restore(state);
        pen.Width=4;
        pen.DashStyle=DashStyle.Solid;
        for (int i=0;i<3;i++)
        {
            var y=391+i*19;
            g.DrawBezier(pen,1006,y,1067,y-48,1173,y+27,1243,y-29);
        }
    }

    internal static Bitmap Fold(StationReply reply,Postcard front)
    {
        using var back=Draw(reply,front.Date);
        back.RotateFlip(RotateFlipType.Rotate180FlipNone);
        using var photo=front.Render();
        var sheet=new Bitmap(Postcard.Width,2*Postcard.Height,PixelFormat.Format32bppPArgb);
        // GDI+ can convert nominal image DPI even for DrawImageUnscaled.
        // Compose in pixel space, then attach the print resolution.
        using (var g=Graphics.FromImage(sheet))
        {
            var bounds=new Rectangle(0,0,Postcard.Width,Postcard.Height);
            g.DrawImage(back,bounds,bounds,GraphicsUnit.Pixel);
            g.DrawImage(photo,new Rectangle(0,Postcard.Height,Postcard.Width,Postcard.Height),bounds,GraphicsUnit.Pixel);
            using var fold=new Pen(Color.FromArgb(164,153,165),2) { DashPattern=[6,7] };
            g.DrawLine(fold,0,Postcard.Height,Postcard.Width,Postcard.Height);
        }
        sheet.SetResolution(300,300);
        return sheet;
    }
}
