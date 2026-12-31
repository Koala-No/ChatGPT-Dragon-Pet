using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.CompilerServices;

namespace BailongPet;

// A port-side view in 576 × 624 design units. The cabin, hand on the wheel
// and deck all share the same transform, including when travelling right.
internal static class SkyBoat
{
    // Keep one raster at the current display size for each live rider texture.
    // Only the propeller needs to be drawn again on the next animation tick.
    private sealed record HullImage(Bitmap Image, bool Compact);
    private static readonly ConditionalWeakTable<Bitmap, HullImage> Hulls = new();

    internal static void Draw(Graphics g, Size size, Bitmap rider, bool left, int phase, bool compact = false,
        bool companion = false, float contact = .94f)
    {
        var state = g.Save();
        if (!left)
        {
            g.TranslateTransform(size.Width, 0);
            g.ScaleTransform(-1, 1);
        }
        g.CompositingMode = CompositingMode.SourceOver;
        g.PixelOffsetMode = PixelOffsetMode.Half;
        g.InterpolationMode = InterpolationMode.NearestNeighbor;
        var bounds = new Rectangle(Point.Empty, size);
        g.DrawImage(Body(size, rider, compact, companion, left, contact), bounds, bounds, GraphicsUnit.Pixel);
        SetSpace(g,size);
        if (compact)
        {
            // Keep the axle on the shorter transom as the blades turn.
            g.TranslateTransform(508, 445);
            g.ScaleTransform(.6f, .6f);
            g.TranslateTransform(-536, -480);
        }
        using var boat = new Painter(g);
        boat.Propeller(phase);
        g.Restore(state);
    }

    private static void SetSpace(Graphics g, Size size)
    {
        float s = size.Width / 576f;
        g.TranslateTransform(0, (size.Height - 624 * s) / 2);
        g.ScaleTransform(s, s);
        g.SmoothingMode = SmoothingMode.AntiAlias;
    }

    private static Bitmap Body(Size size, Bitmap rider, bool compact, bool companion, bool left, float contact)
    {
        if (Hulls.TryGetValue(rider, out var cached))
        {
            if (cached.Image.Size == size && cached.Compact == compact) return cached.Image;
            Hulls.Remove(rider);
            cached.Image.Dispose();
        }
        var body = new Bitmap(size.Width, size.Height, PixelFormat.Format32bppPArgb);
        using var g = Graphics.FromImage(body);
        SetSpace(g,size);
        g.PixelOffsetMode = PixelOffsetMode.Half;
        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
        using var boat = new Painter(g);
        boat.Cabin(rider, compact, companion, left, contact);
        if (compact) boat.Skiff();
        else boat.Hull();
        Hulls.Add(rider, new HullImage(body, compact));
        return body;
    }

    private sealed class Painter(Graphics g) : IDisposable
    {
        private const int Ink = 0x301c42, Violet = 0x6c498e, Pearl = 0xfffaff;
        private readonly SolidBrush brush = new(Color.White);
        private readonly Pen pen = new(Color.Black)
        {
            LineJoin = LineJoin.Round, StartCap = LineCap.Round, EndCap = LineCap.Round
        };
        private readonly GraphicsPath path = new();
        private PointF cursor;

        public void Dispose()
        {
            path.Dispose();
            brush.Dispose();
            pen.Dispose();
        }

        // Reuse a single contour and tools for the cel shading and the fine ink.
        private static Color Rgb(int color) => Color.FromArgb(color | unchecked((int)0xff000000));
        private void Move(float x, float y) => cursor = new(x, y);
        private void To(float x, float y)
        {
            path.AddLine(cursor.X, cursor.Y, x, y);
            cursor = new(x, y);
        }
        private void Curve(float a, float b, float c, float d, float x, float y)
        {
            path.AddBezier(cursor.X, cursor.Y, a, b, c, d, x, y);
            cursor = new(x, y);
        }
        private void Stroke(float width, int color = Ink)
        {
            pen.Color = Rgb(color);
            pen.Width = width;
            g.DrawPath(pen, path);
            path.Reset();
        }
        private void Fill(int color, float line = 0, int edge = Ink)
        {
            brush.Color = Rgb(color);
            path.CloseFigure();
            g.FillPath(brush, path);
            if (line > 0) Stroke(line, edge);
            else path.Reset();
        }
        private void Shade(int top, int bottom, float y, float end, float line)
        {
            using var glaze = new LinearGradientBrush(new PointF(0,y), new PointF(0,end), Rgb(top), Rgb(bottom));
            path.CloseFigure();
            g.FillPath(glaze, path);
            Stroke(line);
        }
        private void Oval(float x, float y, float rx, float ry, int color, float line = 0)
        {
            path.AddEllipse(x-rx,y-ry,2*rx,2*ry);
            Fill(color,line);
        }

        internal void Cabin(Bitmap rider, bool compact, bool companion, bool left, float contact)
        {
            Move(compact ? 121 : 78,403); Curve(170,367,351,380,432,354);
            Curve(467,334,494,347,488,397); To(473,460); To(compact ? 154 : 103,compact ? 438 : 465);
            Fill(0x655278,4);

            if (companion)
            {
                float scale = Math.Min(396f / rider.Width, 428f / rider.Height);
                float w = rider.Width * scale, h = rider.Height * scale;
                var state = g.Save();
                if (!left)
                {
                    // Cancel the hull mirror so the rider keeps her hair clip and eye colors.
                    g.TranslateTransform(576, 0);
                    g.ScaleTransform(-1, 1);
                }
                g.DrawImage(rider, new RectangleF(288 - w / 2, 438 - (.06f + contact) * h, w, h),
                    new RectangleF(0, 0, rider.Width, rider.Height), GraphicsUnit.Pixel);
                g.Restore(state);
            }
            else Dragon(rider, compact);

            if (compact)
            {
                // Scale the windshield around the steering grip, not the rider.
                var wheel = g.Save();
                g.TranslateTransform(174, 401);
                g.ScaleTransform(.66f, .66f);
                g.TranslateTransform(-174, -401);
                Windshield();
                g.Restore(wheel);
            }
            else Windshield();
        }

        private void Dragon(Bitmap rider, bool compact)
        {
            // Let the outer locks stream past the straight edge of the corner pose.
            Move(453,142); Curve(487,149,482,200,504,214);
            Curve(522,226,537,220,547,248); Curve(538,239,528,240,523,240);
            Curve(549,263,530,301,510,290); Curve(527,288,526,269,512,263);
            Curve(530,294,510,327,475,334); To(426,290);
            Shade(0xf3e1ff,0xb894d1,140,336,2.6f);
            // Leave the entire head, cloud and sleeve visible above the coaming.
            var seat = g.Save();
            // The seated skirt extends below the shortened bow.
            if (compact) g.ExcludeClip(new Rectangle(0,404,136,40));
            g.DrawImage(rider, new RectangleF(-40,23,518,415),
                new RectangleF(0,0,rider.Width,rider.Height * (415f / 518)), GraphicsUnit.Pixel);
            g.Restore(seat);
            Move(472,156); Curve(482,183,481,201,493,216);
            Curve(500,224,506,233,509,244); To(465,244);
            Curve(456,227,477,210,468,180); Curve(466,170,467,160,472,156);
            Fill(0xd9b9ea);
            Move(469,159); Curve(466,186,485,205,469,230); Stroke(1.2f,Violet);
            Move(465,166); Curve(480,188,477,220,511,230);
            Curve(539,238,539,260,533,271); Curve(534,252,514,251,501,245);
            Curve(480,234,475,230,470,207);
            Fill(0xf4e6ff);
            Move(478,194); Curve(482,239,537,217,534,265); Stroke(1.5f,Violet);
            Move(477,215); Curve(486,242,522,236,531,254); Stroke(3,Pearl);
            Move(464,258); Curve(476,281,465,301,450,313);
            Curve(487,334,504,303,497,276);
            Curve(500,308,536,287,509,261);
            Curve(493,246,476,249,462,220); Curve(468,236,465,243,464,258);
            Fill(0xeedaff);
            Move(465,227); Curve(475,250,504,244,514,269); Stroke(1.8f,Violet);
            Move(480,247); Curve(516,271,490,305,474,306);
            Curve(492,290,485,257,480,247); Fill(Pearl);
            Move(470,251); Curve(489,269,478,296,463,307); Stroke(1.6f,Violet);
            Move(493,264); Curve(509,297,483,309,474,313); Stroke(1.6f,Violet);
            Move(508,251); Curve(526,262,531,274,522,286); Stroke(2,Pearl);
            Move(451,228); Curve(476,236,493,255,475,269);
            Curve(479,251,464,252,449,242); Fill(0xf5e8ff);
            Move(457,231); Curve(475,237,492,257,475,269);
            Curve(479,252,465,251,449,242); Stroke(1.5f,Ink);
            Move(445,231); Curve(459,236,473,242,478,253); Stroke(2.8f,Pearl);
            Move(429,421); Curve(460,391,462,349,467,327);
            Curve(472,308,493,310,497,331); Curve(501,374,496,410,478,442);
            Fill(0x9370b2,4);
            Move(477,325); Curve(491,320,490,357,481,378); Stroke(5,0xebd9fc);
        }

        private void Windshield()
        {
            // Bow windshield, its polished rim and two reflected sky bands.
            Move(44,400); Curve(60,363,90,327,126,312);
            Curve(133,309,141,313,143,320); Curve(146,352,154,389,175,414);
            To(105,417); Shade(0xd8ffff,0x6198ce,303,426,4);
            Move(70,396); Curve(86,364,110,342,135,326);
            To(137,344); Curve(116,359,106,373,94,396); Fill(0xf2ffff);
            Move(108,395); Curve(118,379,128,366,141,356);
            To(142,362); Curve(129,375,123,388,118,397); Fill(0xc6f8ff);
            Move(134,316); Curve(136,344,142,381,163,407); Stroke(10,Ink);
            Move(134,316); Curve(136,344,142,381,163,407); Stroke(5,Pearl);
            Move(145,404); To(171,391); Stroke(9);
            Move(157,374); Curve(172,386,180,399,184,417); Stroke(14);
            Move(157,374); Curve(172,386,180,399,184,417); Stroke(7,0xd6b8ed);
        }

        internal void Skiff()
        {
            // A shallow shell wraps the bottom of the seated pose and leaves the sleeves visible.
            Move(77,379); Curve(133,381,167,403,221,416);
            Curve(297,435,397,418,446,392); Curve(481,374,504,384,499,415);
            Curve(487,483,448,510,381,510); To(233,510);
            Curve(155,510,92,454,71,388); Curve(69,383,71,379,77,379);
            Shade(0xfffbff,0xc8ade4,376,514,4.5f);

            Move(119,463); Curve(206,491,367,505,479,466);
            Curve(463,495,430,510,381,510); To(233,510);
            Curve(183,510,145,489,119,463);
            Shade(0xa075d0,0x543783,458,512,3);
            Move(149,478); Curve(207,502,333,505,401,490); Stroke(3,0xdca6ef);

            Move(78,396); Curve(145,403,202,446,292,443);
            Curve(400,440,439,403,499,404); To(497,420);
            Curve(442,418,394,460,285,460); Curve(197,461,146,419,85,414);
            Fill(0x8558b0,2.7f);
            Move(94,405); Curve(152,416,217,458,308,450); Stroke(3.6f,0xf5c7ee);
            Move(92,386); Curve(170,398,218,441,313,428); Stroke(3.2f,Pearl);
            Move(130,444); Curve(154,453,191,466,215,469); Stroke(4,Pearl);
            for (int i = 0; i < 2; i++)
            {
                float x = 382 + i*43, y = 460 - i*11;
                Oval(x,y,16,15,0xffedc3,3);
                Oval(x,y,11,10,0x5e89bc,2);
                Oval(x+1,y+3,8,5,0x8ce1f1);
                Oval(x-3,y-3,3,3,Pearl);
            }
        }

        internal void Hull()
        {
            // The rising bow and low transom give the boat a planing silhouette.
            Move(15,373); Curve(96,374,137,396,202,417);
            Curve(284,441,387,426,445,398); Curve(479,380,507,381,510,411);
            Curve(511,458,497,517,458,551); Curve(432,573,399,578,350,578);
            To(211,578); Curve(108,575,42,479,9,385);
            Curve(7,379,9,373,15,373); Shade(0xfffbff,0xc8ade4,368,584,5);

            Move(62,485); Curve(145,542,326,552,495,486);
            Curve(470,556,432,578,350,578); To(211,578);
            Curve(145,577,94,536,62,485); Shade(0xa075d0,0x543783,480,582,4);
            Move(101,524); Curve(191,561,356,561,476,522);
            Curve(421,550,238,587,128,543); Fill(0xdca6ef);
            Move(111,527); Curve(176,553,303,555,373,542); Stroke(3,Pearl);

            // A two-tone chine sweeps up into the motor cover.
            Move(21,397); Curve(118,405,176,458,297,458);
            Curve(384,458,439,416,505,416); To(504,440);
            Curve(425,445,362,482,280,478); Curve(164,475,107,426,28,418);
            Fill(0x8558b0,2.6f);
            Move(35,406); Curve(119,417,181,465,292,466);
            Curve(361,466,431,430,489,426); Stroke(4,0xf5c7ee);
            Move(19,383); Curve(89,385,142,410,201,427);
            Curve(294,451,394,431,445,407); Stroke(4,0xffffff);
            Move(47,381); To(49,365); Curve(53,354,95,365,112,371);
            Curve(118,373,118,380,118,392); Stroke(8);
            Move(47,380); To(49,365); Curve(53,354,95,365,112,371);
            Curve(118,373,118,380,118,392); Stroke(3.5f,Pearl);

            Move(68,446); Curve(107,456,137,474,178,485);
            Curve(132,481,104,469,81,459); Fill(Pearl);
            Move(100,483); Curve(143,503,209,515,243,516); Stroke(3,0x9e7bbc);
            for (int i = 0; i < 2; i++)
            {
                float x = 308 + i*50, y = 503 - i*7;
                Oval(x,y,19,18,0xffedc3,3);
                Oval(x,y,13,12,0x5e89bc,2.5f);
                Oval(x+2,y+4,9,6,0x8ce1f1);
                Oval(x-4,y-4,4,3,Pearl);
            }

            Move(401,469); Curve(415,454,461,434,484,435);
            Curve(504,436,504,485,475,497); Curve(451,507,415,515,398,509);
            Curve(385,505,391,480,401,469); Shade(0xfdfbff,0x9c79bd,429,518,3.6f);
            for (int i = 0; i < 3; i++)
            {
                int x = 418 + 19*i, y = 484 - 6*i;
                Move(x,y+10); To(x+11,y-10); Stroke(8,0x543563);
                Move(x+6,y+12); To(x+17,y-8); Stroke(2,Pearl);
            }
        }

        internal void Propeller(int phase)
        {
            Move(493,465); To(534,465); To(534,494); To(490,494);
            Fill(0x9c83b7,3.5f);
            Move(502,472); To(532,472); Stroke(4,Pearl);

            // Three identical blades. Twelve phases cover a third of a turn.
            for (int i = 0; i < 3; i++)
            {
                float angle = (phase + 12*i) * (MathF.Tau / 36);
                var (sin,cos) = MathF.SinCos(angle);
                float dx = 22*cos, dy = 74*sin, x = 536 + dx, y = 480 + dy;
                float length = MathF.Sqrt(dx*dx + dy*dy);
                float u = dx / length, v = dy / length;
                Move(536,480);
                Curve(536 + .65f*dx - 17*v,480 + .65f*dy + 17*u,x-13*v,y+13*u,x+6*u,y+6*v);
                Curve(x+16*v,y-16*u,536+.7f*dx+12*v,480+.7f*dy-12*u,536,480);
                Fill(0xe6c8ff,3.6f);
                Move(536,480); To(x-2*v,y+2*u); Stroke(3,Pearl);
            }
            Oval(535,480,15,18,0xffbf7c,3.8f);
            Oval(531,475,7,6,0xffefbc);
            Oval(529,473,3,3,0xffffff);
        }
    }
}
