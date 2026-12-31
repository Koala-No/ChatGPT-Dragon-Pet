using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using V = System.Numerics.Vector2;

namespace BailongPet;

// One atlas cell supplies the coat, head and hair. Draw the two short articulated
// legs behind the hem, the far hand behind the face and the near hand above it.
// The coordinate system is 600 units high, with the wall on the right.
internal sealed class CompanionClimb : IDisposable
{
    private const float Edge = 600;
    private readonly record struct Anchors(int Hand, int Foot, int ElbowX, int ElbowY,
        int HipX, int HipY, PointF[] Seam);
    private static Anchors Fit(Character character, bool left) => (character, left) switch
    {
        (Character.Lanxi, false) => new(344, 524, 543, 389, 464, 468,
            [new(616,307),new(582,316),new(557,320),new(543,330),new(540,350),new(541,358),
             new(580,383),new(583,416),new(565,451),new(567,481),new(546,481),new(534,507),
             new(514,529),new(507,551),new(484,566),new(478,601)]),
        (Character.Lanxi, true) => new(332, 514, 542, 366, 462, 458,
            [new(611,277),new(577,294),new(560,295),new(550,302),new(549,323),new(540,343),
             new(568,380),new(575,409),new(570,451),new(550,466),new(538,508),
             new(520,523),new(511,538),new(496,547),new(487,601)]),
        (Character.Liuguang, false) => new(319, 496, 516, 345, 449, 449,
            [new(607,261),new(561,276),new(538,284),new(524,296),new(517,310),new(539,339),new(544,377),new(540,402),new(528,412),
             new(502,402),new(480,401),new(466,409),new(462,422),new(478,433),new(471,438),
             new(461,455),new(471,465),new(480,470),new(477,483),new(465,496),new(469,511),
             new(463,528),new(477,544),new(488,554),new(469,572),new(500,601)]),
        (Character.Liuguang, true) => new(324, 490, 523, 341, 447, 446,
            [new(608,262),new(568,274),new(548,279),new(538,291),new(555,337),new(552,365),new(543,403),new(539,411),
             new(511,403),new(490,397),new(480,404),new(482,416),new(467,436),
             new(479,440),new(489,455),new(487,470),new(474,487),new(486,493),new(491,506),
             new(484,522),new(501,533),new(504,551),new(496,564),new(520,601)]),
        (Character.Douya, false) => new(334, 525, 513, 383, 443, 465,
            [new(611,284),new(571,300),new(549,328),new(526,351),new(541,377),new(539,400),
             new(527,411),new(512,422),new(489,440),new(470,450),new(453,452),
             new(451,468),new(439,498),new(425,513),new(419,526),new(410,544),
             new(409,563),new(418,579),new(403,588),new(385,601)]),
        (Character.Douya, true) => new(346, 523, 515, 399, 444, 471,
            [new(605,282),new(568,312),new(548,337),new(528,353),new(542,387),new(541,411),
             new(527,425),new(507,439),new(483,455),new(464,463),new(449,476),new(434,495),
             new(421,518),new(417,540),new(409,561),new(414,575),new(404,590),new(401,601)]),
        _ => throw new ArgumentOutOfRangeException(nameof(character))
    };

    private readonly Character character;
    private readonly bool left;
    private readonly Anchors anchors;
    private readonly Bitmap body;
    private readonly float scale;
    private readonly Pen ink = new(Color.FromArgb(42, 25, 64), 3.4f)
        { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round };
    private readonly Pen edge = new(Color.FromArgb(63, 36, 81), 2.3f)
        { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round };
    private readonly Pen ring = new(Color.White, 3.5f) { StartCap = LineCap.Round, EndCap = LineCap.Round };
    private readonly GraphicsPath curve = new();
    private readonly SolidBrush solid = new(Color.White);
    private readonly Bitmap[] shoes;
    private readonly Bitmap[] palms;
    internal readonly Size Size;
    internal readonly Wall Side;

    internal CompanionClimb(Character id, Wall wall, Texture sheet, Size size)
    {
        character = id;
        Side = wall;
        left = wall == Wall.Left;
        Size = size;
        anchors = Fit(id, left);
        scale = ClimbCycle.Scale(size.Height);
        // Cache the stationary ink at device resolution. No path clipping or
        // atlas decoding is needed for the other samples in the stride.
        int d = (int)Math.Ceiling(scale * 600);
        body = new Bitmap(d, d, PixelFormat.Format32bppPArgb);
        using (var g = Graphics.FromImage(body))
        {
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.PixelOffsetMode = PixelOffsetMode.Half;
            if (left)
            {
                g.TranslateTransform(d,0);
                g.ScaleTransform(-1,1);
            }
            g.ScaleTransform(scale, scale);
            using var contour = new GraphicsPath();
            contour.AddLines(anchors.Seam);
            contour.AddLine(anchors.Seam[^1],new PointF(0,600));
            contour.AddLine(0,600,0,0);
            contour.AddLine(0,0,600,0);
            contour.CloseFigure();
            g.SetClip(contour);
            int w = sheet.Width / 2, h = sheet.Height / 2;
            float width = 600f * w / h;
            var state = g.Save();
            if (left)
            {
                g.TranslateTransform(1200 - width, 0);
                g.ScaleTransform(-1, 1);
            }
            sheet.Paint(g,new RectangleF(600 - width,0,width,600),new Rectangle(0,0,w,h),scale);
            g.Restore(state);
            InkHem(g);
        }
        shoes = [Part(Shoe, false), Part(Shoe, true)];
        palms = [Part(Hand, false), Part(Hand, true)];
    }

    private void InkHem(Graphics g)
    {
        // Finish the visible edge at the overlap of the hem and the moving thigh.
        g.SmoothingMode=SmoothingMode.AntiAlias;
        g.ResetClip();
        var (start, count) = (character,left) switch
        {
            (Character.Lanxi, _) => (7, 5),
            (Character.Liuguang, false) => (10, 14),
            (Character.Liuguang, true) => (9, 12),
            (Character.Douya, false) => (5, 10),
            (Character.Douya, true) => (5, 9),
            _ => throw new ArgumentOutOfRangeException(nameof(character))
        };
        g.DrawCurve(edge,anchors.Seam,start,count-1,.30f);
    }

    public void Dispose()
    {
        foreach (var shoe in shoes) shoe.Dispose();
        foreach (var palm in palms) palm.Dispose();
        body.Dispose();
        tube.Dispose();
        ink.Dispose();
        edge.Dispose();
        ring.Dispose();
        curve.Dispose();
        solid.Dispose();
    }

    private const int Px = 2;
    private Bitmap Part(Action<Graphics, bool> draw, bool near)
    {
        var image = new Bitmap(112 * Px, 104 * Px, PixelFormat.Format32bppPArgb);
        using var g = Graphics.FromImage(image);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.PixelOffsetMode = PixelOffsetMode.Half;
        g.ScaleTransform(Px,Px);
        g.TranslateTransform(100,48);
        draw(g,near);
        return image;
    }

    private static void Place(Graphics g, Bitmap art, V toe, float roll)
    {
        var state = g.Save();
        g.TranslateTransform(toe.X, toe.Y);
        g.RotateTransform(roll);
        g.DrawImage(art, new RectangleF(-100,-48,112,104));
        g.Restore(state);
    }

    private static V Rotate(V v, float angle) =>
        V.Transform(v, System.Numerics.Matrix3x2.CreateRotation(angle * MathF.PI / 180));

    internal static V Support(Character character, Wall side, ClimbCycle cycle, bool near, bool foot)
    {
        var a = Fit(character, side == Wall.Left);
        return Pin(a,cycle.Contact(near,foot),near,foot);
    }

    private static V Pin(Anchors a, Hold h, bool near, bool foot)
    {
        float baseline = foot ? a.Foot : a.Hand;
        float inset = foot ? 49 : 31;
        return new V(Edge - 1 - inset * h.Release, baseline + h.Y + (near ? 5 : -5));
    }

    internal void Draw(Graphics g, ClimbCycle cycle)
    {
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.CompositingMode = CompositingMode.SourceOver;
        g.PixelOffsetMode = PixelOffsetMode.Half;
        if (left)
        {
            g.TranslateTransform(Size.Width, 0);
            g.ScaleTransform(-1, 1);
        }
        g.TranslateTransform(Size.Width - Edge * scale, .075f * Size.Height);
        g.ScaleTransform(scale,scale);
        float sway = 3.5f * MathF.Cos(cycle.Phase * MathF.PI) * (cycle.MovingNear ? 1 : -1)
            - 2 * MathF.Sin(cycle.Phase * MathF.PI) - 6 * cycle.Panic;
        Leg(g,cycle.Contact(false,true),sway,false);
        Leg(g,cycle.Contact(true,true),sway,true);
        var farHand = cycle.Contact(false,false);
        var nearHand = cycle.Contact(true,false);
        Arm(g,farHand,sway,false);
        Place(g,palms[0],Pin(anchors,farHand,false,false),farHand.Roll);
        Arm(g,nearHand,sway,true);
        var axes = g.Save();
        g.ResetTransform();
        int dx = (int)MathF.Round(sway * scale);
        int x = left ? -dx : Size.Width - body.Width + dx;
        g.DrawImageUnscaled(body,x,(int)MathF.Round(.075f * Size.Height));
        g.Restore(axes);
        Place(g,palms[1],Pin(anchors,nearHand,true,false),nearHand.Roll);
    }

    private void Leg(Graphics g, Hold hold, float sway, bool near)
    {
        V toe = Pin(anchors,hold,near,true);
        float roll = .65f * hold.Roll;
        V ankle = toe + Rotate(new V(-55,1),roll);
        V hip = new(anchors.HipX + sway,anchors.HipY);
        // The thigh rotates behind the skirt. The shin folds forward over
        // the shoe while the foot is free, and straightens as weight arrives.
        float femur = character == Character.Douya ? 86 : 80;
        V knee = ClimbRig.Joint(hip,ankle,femur,73,-1);
        var state = g.Save();
        bool maid = character == Character.Lanxi, cat = character == Character.Liuguang;
        Color light = near ? Color.FromArgb(255,251,255) : Color.FromArgb(198,186,216);
        var skin = maid ? light : near ? Color.FromArgb(255,222,216) : Color.FromArgb(239,185,183);
        Segment(g,hip,knee,62,skin);
        Segment(g,knee,ankle,53,skin);
        // Join both segments with a continuous, shaded knee rather than two end caps.
        tube.Width=51; tube.Color=skin;
        g.DrawLine(tube,hip.X,hip.Y,knee.X,knee.Y);
        ring.Width = 7;
        ring.Color = Color.FromArgb(56,138,77,121);
        g.DrawBezier(ring,hip.X-2,hip.Y+24,hip.X+20,hip.Y+24,
            knee.X-33,knee.Y+14,knee.X-19,knee.Y+14);
        if (maid || cat)
        {
            Segment(g,V.Lerp(knee,ankle,.61f),ankle,51,light);
            Stage(g, knee, ankle);
            ring.Width = 4;
            ring.Color = near ? Color.FromArgb(193,176,215) : Color.FromArgb(147,132,168);
            g.DrawBezier(ring, -23,30, -6,40, 10,35, 23,28);
            g.DrawBezier(ring, -24,46, 1,57, 7,52, 18,49);
        }
        else
        {
            bool lilac = near != left;
            var sock = lilac ? Color.FromArgb(143,94,226) : light;
            Segment(g,V.Lerp(knee,ankle,.64f),ankle,48,sock);
            Stage(g,knee,ankle);
            ring.Color = lilac ? Color.FromArgb(229,217,255) : Color.FromArgb(32,195,212);
            ring.Width = 8;
            g.DrawBezier(ring,-22,29,-4,34,11,33,22,28);
            if (lilac)
                for(int i=-2;i<=2;i++) g.DrawLine(ring,i*9, i%2==0?38:47,i*9+1,i%2==0?40:49);
        }
        g.Restore(state);
        solid.Color = Color.FromArgb(138,255,255,255);
        g.FillEllipse(solid,knee.X+6,knee.Y-18,11,6);
        Place(g,shoes[near ? 1 : 0],toe,roll);
    }

    private static void Stage(Graphics g, V start, V end)
    {
        var delta = end-start;
        g.TranslateTransform(start.X,start.Y);
        g.RotateTransform(MathF.Atan2(-delta.X,delta.Y)*180/MathF.PI);
    }

    private readonly Pen tube = new(Color.White) { StartCap = LineCap.Round,EndCap = LineCap.Round };
    private void Segment(Graphics g, V a, V b, float width, Color color)
    {
        tube.Width = width + 5;
        tube.Color = ink.Color;
        g.DrawLine(tube,a.X,a.Y,b.X,b.Y);
        tube.Width = width;
        tube.Color = color;
        g.DrawLine(tube,a.X,a.Y,b.X,b.Y);
    }

    private void Arm(Graphics g, Hold hold, float sway, bool near)
    {
        V palm = Pin(anchors,hold,near,false);
        V wrist = palm + Rotate(new V(-37,16),hold.Roll);
        V elbow = new(anchors.ElbowX+sway+(near ? -2 : 5),anchors.ElbowY+(near ? 6 : -10));
        // A flexed sleeve runs into a small cuff. Its lower fold follows the
        // wrist, leaving the elbow tucked into the torso throughout the reach.
        Color coat = character == Character.Lanxi
            ? near ? Color.FromArgb(40,44,91) : Color.FromArgb(31,29,67)
            : near ? Color.FromArgb(249,245,255) : Color.FromArgb(196,183,219);
        Segment(g,elbow,wrist,near ? 41 : 36,coat);
        var state = g.Save();
        Stage(g,wrist,elbow);
        ring.Width = 6;
        ring.Color = character == Character.Lanxi ? Color.FromArgb(212,163,113) : Color.FromArgb(178,165,214);
        g.DrawBezier(ring,-20,21,-5,25,8,25,20,21);
        ring.Width = 3;
        g.DrawBezier(ring,-20,29,-9,34,6,34,20,29);
        g.Restore(state);
    }

    private void Hand(Graphics g, bool near)
    {
        curve.Reset();
        curve.AddBezier(0,0,0,13,-13,24,-23,25);
        curve.AddBezier(-23,25,-36,26,-46,18,-46,6);
        curve.AddBezier(-46,6,-44,-10,-34,-21,-20,-22);
        curve.AddBezier(-20,-22,-10,-23,0,-17,0,0);
        using var fill = new LinearGradientBrush(new Point(0,-22),new Point(0,26),
            near ? Color.FromArgb(255,250,240) : Color.FromArgb(248,202,194),
            near ? Color.FromArgb(251,197,194) : Color.FromArgb(197,124,156));
        g.FillPath(fill,curve);
        g.DrawPath(ink,curve);
        using var crease = new Pen(Color.FromArgb(199,121,131),1.8f);
        g.DrawBezier(crease,-3,-7,-10,-11,-14,-10,-19,-9);
        g.DrawBezier(crease,-2,1,-7,-2,-11,-2,-15,-1);
        g.DrawBezier(crease,-4,9,-9,6,-12,7,-15,8);
        g.FillEllipse(Brushes.White,-31,-16,8,3);
    }

    private void Shoe(Graphics g, bool near)
    {
        bool seed = character == Character.Douya, cat = character == Character.Liuguang;
        Color hi = near ? Color.FromArgb(255,253,255) : Color.FromArgb(199,184,225);
        Color lo = near ? Color.FromArgb(172,158,208) : Color.FromArgb(118,98,167);
        Color accent = seed ? Color.FromArgb(62,203,225) : Color.FromArgb(155,135,237);
        curve.Reset();
        curve.AddBezier(-82,20,-84,5,-81,-9,-74,-13);
        curve.AddBezier(-74,-13,-66,-17,-43,-7,-37,-13);
        curve.AddBezier(-37,-13,-21,-34,0,-23,0,0);
        curve.AddBezier(0,0,0,19,-24,35,-47,39);
        curve.AddBezier(-47,39,-68,43,-81,35,-82,20);
        using var fill = new LinearGradientBrush(new Point(-10,-23),new Point(-6,42),
            seed ? hi : Color.FromArgb(77,77,150),seed ? lo : Color.FromArgb(31,26,67));
        g.FillPath(fill,curve);
        if (cat || seed)
        {
            using var trim = new LinearGradientBrush(new Point(-84,0),new Point(1,0),
                Color.FromArgb(111,57,196),accent);
            trim.InterpolationColors = new ColorBlend
            {
                Colors=[Color.FromArgb(104,64,183),accent,hi,Color.FromArgb(199,132,236),Color.FromArgb(83,78,196)],
                Positions=[0,.37f,.54f,.79f,1]
            };
            var state = g.Save();
            g.SetClip(curve);
            using var sole = new Pen(trim,cat ? 22 : 15);
            g.DrawBezier(sole,-92,17,-59,51,-4,15,-3,-8);
            g.DrawBezier(edge,-81,12,-58,34,-11,5,-13,-20);
            if (seed)
            {
                using var band = new Pen(Color.FromArgb(50,68,170),10);
                g.DrawBezier(band,-82,4,-63,10,-43,0,-34,-12);
                solid.Color=accent;
                g.FillRectangle(solid,-59,-3,13,11);
                g.DrawRectangle(edge,-59,-3,13,11);
            }
            g.Restore(state);
        }
        else
        {
            solid.Color = hi;
            g.FillEllipse(solid,-72,-13,33,20);
            g.DrawEllipse(edge,-72,-13,33,20);
            g.DrawBezier(edge,-81,26,-56,47,-7,17,-3,-8);
        }
        g.DrawPath(ink,curve);
        if (!seed)
        {
            float x = -44, y = 1;
            solid.Color = cat ? Color.FromArgb(170,206,255) : Color.FromArgb(244,202,148);
            Span<PointF> ornament =
            [
                new(x,y-13),new(x+4,y-4),new(x+14,y-2),new(x+4,y+3),
                new(x,y+12),new(x-4,y+4),new(x-13,y+1),new(x-4,y-4)
            ];
            g.FillPolygon(solid,ornament);
            g.DrawPolygon(edge,ornament);
        }
        g.FillEllipse(Brushes.White,-28,-16,11,5);
        g.FillEllipse(Brushes.White,-15,-12,4,3);
    }
}
