using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

namespace BailongPet;

internal enum CloudPose { Sleep, Peek, Cheer, Worry, Stamp, Reply }

/// <summary>
/// Drawn from curves in a 72-unit square. No files, handles retained between
/// calls, global clock or random state. The caller owns the returned bitmap.
/// </summary>
internal static class CloudPoseArt
{
    internal const double LoopSeconds = 3;
    internal const double ActionSeconds = 1.6;

    /// <summary>Looping pose. Time zero is its representative still for motion-free UI.</summary>
    internal static Bitmap Render(CloudPose pose, int size, double seconds)
    {
        if (!double.IsFinite(seconds)) throw new ArgumentOutOfRangeException(nameof(seconds));
        double cycle = seconds / LoopSeconds + Key(pose);
        return Frame(pose, size, (float)(cycle - Math.Floor(cycle)));
    }

    /// <summary>One shot. Before the start and after ActionSeconds the cloud rests.</summary>
    internal static Bitmap RenderOnce(CloudPose pose, int size, double seconds)
    {
        if (!double.IsFinite(seconds)) throw new ArgumentOutOfRangeException(nameof(seconds));
        return Frame(pose, size, (float)Math.Clamp(seconds / ActionSeconds, 0, 1));
    }

    private static Bitmap Frame(CloudPose pose, int size, float phase)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(size);
        if ((uint)pose > (uint)CloudPose.Reply) throw new ArgumentOutOfRangeException(nameof(pose));
        int samples = size <= 48 ? 4 : size <= 120 ? 2 : 1;
        if (samples == 1) return Rasterize(pose, size, phase, 1);
        using var source = Rasterize(pose, size, phase, samples);
        var image = new Bitmap(size, size, PixelFormat.Format32bppPArgb);
        using var g = Graphics.FromImage(image);
        g.CompositingMode = CompositingMode.SourceCopy;
        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
        g.PixelOffsetMode = PixelOffsetMode.Half;
        g.DrawImage(source, new Rectangle(0, 0, size, size),
            new Rectangle(0, 0, source.Width, source.Height), GraphicsUnit.Pixel);
        return image;
    }

    private static Bitmap Rasterize(CloudPose pose, int size, float phase, int samples)
    {
        int side = size * samples;
        var image = new Bitmap(side, side, PixelFormat.Format32bppPArgb);
        using var g = Graphics.FromImage(image);
        g.Clear(Color.Transparent);
        Paint(g, new RectangleF(0, 0, side, side), pose, phase, size);
        return image;
    }

    // The desktop badge shares the expression, with a stationary hit area
    // and no external particles. The host paints its count afterwards.
    internal static void PaintBadge(Graphics g, Size size, CloudPose pose, float phase)
    {
        var state = At(pose, phase);
        var saved = g.Save();
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.ScaleTransform(size.Width / 54f, size.Height / 44f);
        DrawCarrier(g, state, true, 0, size.Width);
        g.Restore(saved);
    }

    private readonly record struct Pose
    {
        internal float Shift { get; init; }
        internal float Lift { get; init; }
        internal float Roll { get; init; }
        internal float Stretch { get; init; }
        internal float MailLift { get; init; }
        internal float MailRoll { get; init; }
        internal float Seal { get; init; }
        internal float LookX { get; init; }
        internal float LookY { get; init; }
        internal float Closed { get; init; }
        internal float Wink { get; init; }
        internal float Smile { get; init; }
        internal float Wonder { get; init; }
        internal float Concern { get; init; }
        internal float Blush { get; init; }
        internal float Paws { get; init; }
        internal float Focus { get; init; }
    }

    internal static float Ease(float t, float start, float end)
    {
        float s = Math.Clamp((t - start) / (end - start), 0, 1);
        return s * s * (3 - 2 * s);
    }

    internal static float Hold(float t, float start, float up, float down, float end) =>
        Ease(t, start, up) * (1 - Ease(t, down, end));

    internal static float Pulse(float t, float start, float peak, float end) =>
        Hold(t, start, peak, peak, end);

    // The key frame is also the held illustration for reduced-motion layouts.
    internal static float Key(CloudPose action) => action switch
    {
        CloudPose.Sleep => .58f,
        CloudPose.Peek => .51f,
        CloudPose.Cheer => .48f,
        CloudPose.Worry => .53f,
        CloudPose.Stamp => .56f,
        CloudPose.Reply => .56f,
        _ => throw new ArgumentOutOfRangeException(nameof(action))
    };

    private static Pose At(CloudPose action, float t)
    {
        if (!float.IsFinite(t) || t is < 0 or > 1) throw new ArgumentOutOfRangeException(nameof(t));
        return action switch
        {
            CloudPose.Sleep => Sleep(t),
            CloudPose.Peek => Peek(t),
            CloudPose.Cheer => Cheer(t),
            CloudPose.Worry => Worry(t),
            CloudPose.Stamp => Stamp(t),
            CloudPose.Reply => Reply(t),
            _ => throw new ArgumentOutOfRangeException(nameof(action))
        };
    }

    private static Pose Sleep(float t)
    {
        float nod = Hold(t, .15f, .39f, .69f, .9f);
        float breath = Pulse(t, .32f, .57f, .75f);
        float wake = Pulse(t, .73f, .865f, .99f);
        float eyelids = MathF.Max(.67f * Pulse(t, .02f, .115f, .22f), Hold(t, .155f, .32f, .74f, .84f));
        return new()
        {
            Shift = -1.3f * nod,
            Lift = -3.8f * nod + 1.44f * breath + 1.3f * wake,
            Stretch = -.091f * nod + .065f * breath + .035f * wake,
            Roll = 6.25f * nod - 1.8f * wake,
            MailLift = -.9f * Hold(t, .2f, .42f, .72f, .86f),
            MailRoll = 5.3f * Hold(t, .22f, .46f, .71f, .95f),
            LookY = .75f * nod - .45f * wake,
            Closed = eyelids,
            Wonder = .76f * breath + .28f * wake,
            Blush = .34f * nod,
            Focus = nod
        };
    }

    private static Pose Peek(float t)
    {
        float draw = Pulse(t, .02f, .17f, .34f);
        float peek = Hold(t, .16f, .37f, .64f, .93f);
        float lead = Hold(t, .085f, .28f, .59f, .82f);
        float settle = Pulse(t, .64f, .8f, .97f);
        float gaze = Pulse(t, .38f, .48f, .64f);
        return new()
        {
            Shift = -1.55f * draw + 4.7f * peek,
            Lift = -2.2f * draw + 3.4f * peek - 1.3f * settle,
            Stretch = -.088f * draw + .095f * Pulse(t, .17f, .33f, .47f),
            Roll = -3 * draw + 10.4f * peek - 4.4f * settle,
            MailLift = 1.73f * Pulse(t, .25f, .4f, .64f),
            MailRoll = -9.1f * Hold(t, .2f, .42f, .6f, .86f),
            Seal = .36f * gaze,
            LookX = 2.43f * lead,
            LookY = -1.05f * gaze,
            Closed = MathF.Max(Pulse(t, .064f, .112f, .168f), Pulse(t, .731f, .782f, .85f)),
            Wonder = .89f * peek,
            Focus = peek
        };
    }

    private static Pose Cheer(float t)
    {
        // Look up before the letter lands. Its second hop trails the cushion.
        float wait = Pulse(t, .01f, .14f, .26f);
        float squash = Pulse(t, .17f, .285f, .39f);
        float hop = Pulse(t, .277f, .48f, .686f);
        float land = Pulse(t, .59f, .693f, .81f);
        float echo = Pulse(t, .7f, .815f, .975f);
        float joy = Hold(t, .274f, .4f, .6f, .845f);
        return new()
        {
            Lift = wait - 2.8f * squash + 5.6f * hop - 1.66f * land + .72f * echo,
            Stretch = -.149f * squash + .085f * Pulse(t, .29f, .38f, .535f) - .075f * land,
            Roll = -2f * wait - 4.2f * hop + 1.5f * echo,
            MailLift = 6.45f * Pulse(t, .015f, .138f, .293f) - 1.8f * squash + 1.7f * Pulse(t, .38f, .55f, .7f),
            MailRoll = 6.6f * wait - 2.4f * hop + 2.6f * land,
            Seal = Pulse(t, .247f, .446f, .695f),
            LookY = -1.4f * wait,
            Closed = Hold(t, .209f, .298f, .61f, .73f),
            Smile = joy,
            Wonder = .84f * wait,
            Blush = .95f * joy,
            Paws = Hold(t, .205f, .334f, .619f, .799f),
            Focus = joy
        };
    }

    private static Pose Worry(float t)
    {
        float notice = Pulse(t, 0, .18f, .355f);
        float worry = Hold(t, .145f, .332f, .64f, .91f);
        float nod = Pulse(t, .48f, .598f, .76f);
        float comfort = Pulse(t, .667f, .796f, .95f);
        return new()
        {
            Shift = -2.2f * worry + .88f * comfort,
            Lift = 1.95f * notice - 1.5f * worry - 1.28f * nod + 1.36f * comfort,
            Roll = 2 * notice - 7.9f * worry + 2.1f * comfort,
            Stretch = .072f * notice - .066f * nod + .055f * comfort,
            MailLift = 1.3f * Pulse(t, .09f, .25f, .442f),
            MailRoll = 8.55f * Hold(t, .202f, .48f, .69f, .95f),
            LookX = -1.35f * worry,
            LookY = .56f * worry,
            Wonder = .85f * notice,
            Closed = Pulse(t, .63f, .685f, .756f),
            Concern = worry,
            Blush = .52f * worry,
            Paws = .78f * worry,
            Focus = worry
        };
    }

    private static Pose Stamp(float t)
    {
        float anticipation = Pulse(t, .02f, .211f, .36f);
        float press = Pulse(t, .295f, .392f, .511f);
        float release = Pulse(t, .39f, .548f, .735f);
        float rest = Pulse(t, .679f, .78f, .964f);
        float shine = Hold(t, .39f, .504f, .674f, .911f);
        return new()
        {
            Shift = -2.1f * anticipation - .93f * release,
            Lift = 1.32f * anticipation - 3.55f * press + 2.67f * release - .72f * rest,
            Roll = -4.1f * anticipation + 3.82f * press - 2 * release,
            Stretch = -.139f * press + .083f * release - .025f * rest,
            MailLift = -2 * press + 1.13f * release,
            MailRoll = 5.9f * Hold(t, .083f, .27f, .489f, .83f),
            Seal = .8f * shine,
            LookX = 1.43f * anticipation,
            LookY = -1.04f * anticipation,
            Closed = Pulse(t, .316f, .39f, .49f),
            Wink = shine,
            Smile = .55f * shine,
            Blush = .63f * shine,
            Focus = shine
        };
    }

    private static Pose Reply(float t)
    {
        float inhale = Pulse(t, .015f, .224f, .38f);
        float launch = Pulse(t, .17f, .382f, .568f);
        float recoil = Pulse(t, .376f, .512f, .707f);
        float glide = Hold(t, .303f, .498f, .748f, .964f);
        return new()
        {
            Shift = -1.8f * inhale + 1.9f * launch - 2.82f * recoil,
            Lift = -2 * inhale + 3.3f * launch - 1.52f * recoil + .72f * glide,
            Roll = -5.5f * inhale + 6.8f * launch - 3.77f * recoil,
            Stretch = -.075f * inhale + .086f * launch - .057f * recoil,
            MailRoll = -5.6f * inhale + 8 * launch,
            MailLift = 1.87f * launch - .7f * recoil,
            Seal = Pulse(t, .09f, .279f, .461f),
            LookX = 2.1f * glide,
            LookY = -1.16f * glide,
            Closed = Pulse(t, .11f, .2f, .272f),
            Wink = Pulse(t, .636f, .723f, .831f),
            Smile = .65f * glide,
            Wonder = .4f * inhale,
            Blush = .88f * glide,
            Focus = glide
        };
    }

    private static readonly Color Ink = Color.FromArgb(64, 47, 107);

    private static readonly Color Lavender = Color.FromArgb(155, 207, 191, 255);

    private static readonly Color Rose = Color.FromArgb(239, 111, 151);

    private static readonly Color Honey = Color.FromArgb(255, 204, 89);

    private static readonly Color Bronze = Color.FromArgb(138, 77, 61);

    private static Pen Stroke(Color color, float width) => new(color, width)
    {
        LineJoin = LineJoin.Round,
        StartCap = LineCap.Round,
        EndCap = LineCap.Round
    };

    internal static void Paint(Graphics g, RectangleF bounds, CloudPose action, float phase, int logicalSize = 0)
    {
        var pose = At(action, phase);
        var page = g.Save();
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.PixelOffsetMode = PixelOffsetMode.Half;
        float side = Math.Min(bounds.Width, bounds.Height);
        g.TranslateTransform(bounds.Left + (bounds.Width - side) / 2, bounds.Top + (bounds.Height - side) / 2);
        g.ScaleTransform(side / 72f, side / 72f);
        var actor = g.Save();
        g.TranslateTransform(36 + pose.Shift, 47 - pose.Lift);
        g.RotateTransform(pose.Roll);
        g.TranslateTransform(-26, -30);
        DrawCarrier(g, pose, false, action == CloudPose.Stamp ? pose.Focus : 0, logicalSize == 0 ? (int)side : logicalSize);
        g.Restore(actor);
        DrawAccents(g, action, phase, pose);
        g.Restore(page);
    }

    private static void DrawCarrier(Graphics g, Pose pose, bool badge, float postage, int logicalSize)
    {
        using var ink = Stroke(badge ? Color.FromArgb(74, 56, 116) : Ink, badge ? 1.4f : Math.Max(1.48f, 69f / logicalSize));
        using var halo = Stroke(badge ? Color.FromArgb(112, 178, 163, 243) : Lavender, badge ? 3.8f : Math.Max(3.9f, ink.Width + 1.7f));
        using var body = Silhouette();
        if (!badge)
        {
            var layers = g.Save();
            Deform(g, pose.Stretch);
            g.DrawPath(halo, body);
            g.Restore(layers);
        }
        Letter(g, ink, halo, pose, badge, postage);
        var cushion = g.Save();
        if (badge) g.DrawPath(halo, body);
        else Deform(g, pose.Stretch);
        Cushion(g, body, ink);
        Face(g, pose, ink, badge);
        if (pose.Paws > 0 && !badge) Paws(g, pose.Paws);
        g.Restore(cushion);
    }

    // The cloud compresses around its centre. The envelope responds on its own beat.
    private static void Deform(Graphics g, float stretch)
    {
        if (stretch == 0) return;
        g.TranslateTransform(26, 30);
        g.ScaleTransform(1 - .66f * stretch, 1 + stretch);
        g.TranslateTransform(-26, -30);
    }

    private static void Letter(Graphics g, Pen ink, Pen halo, Pose pose, bool badge, float postage)
    {
        var sheet = g.Save();
        if (badge)
        {
            g.TranslateTransform(23.8f, 14);
            g.RotateTransform(-7);
        }
        else
        {
            g.TranslateTransform(26.2f, 12.5f - pose.MailLift);
            g.ScaleTransform(1.11f, 1.2f);
            g.RotateTransform(-7 + pose.MailRoll);
        }
        using var letter = new GraphicsPath();
        letter.AddRoundedRectangle(new RectangleF(-15, -9.6f, 30, 19.2f), new SizeF(3, 3));
        g.DrawPath(halo, letter);
        using var paper = new LinearGradientBrush(new PointF(0, -10), new PointF(0, 10),
            Color.FromArgb(222, 216, 255), Color.FromArgb(152, 118, 241));
        g.FillPath(paper, letter);
        using var crease = Stroke(Color.FromArgb(109, 78, 166), 1.1f);
        g.DrawLine(crease, -14.2f, 8.95f, -3, -.5f);
        g.DrawLine(crease, 14.2f, 8.95f, 3, -.5f);
        using var flap = new GraphicsPath();
        flap.AddBezier(-14.6f, -7.9f, -14.3f, -7, -3, 2, 0, 2.3f);
        flap.AddBezier(0, 2.3f, 3, 2, 14.3f, -7, 14.6f, -7.9f);
        using var silk = new SolidBrush(Color.FromArgb(245, 238, 255));
        var inside = g.Save();
        g.SetClip(letter, CombineMode.Intersect);
        using var folded = (GraphicsPath)flap.Clone();
        folded.AddLine(15, -8, 15, -11);
        folded.AddLine(15, -11, -15, -11);
        folded.AddLine(-15, -11, -15, -8);
        g.FillPath(silk, folded);
        g.Restore(inside);
        g.DrawPath(crease, flap);
        g.DrawPath(ink, letter);
        g.FillEllipse(Brushes.White, -10, -7.7f, 5, 1.7f);
        g.FillEllipse(Brushes.White, -4.4f, -7.7f, 1.3f, 1.7f);
        if (postage > 0) PostalMark(g, postage);
        float size = (badge ? 1 : 1.12f) * (1 + .16f * pose.Seal);
        g.TranslateTransform(0, badge ? 0 : -.7f);
        g.ScaleTransform(size, size);
        g.RotateTransform(-9 * pose.Seal);
        Star(g);
        g.Restore(sheet);
    }

    private static void Star(Graphics g)
    {
        PointF[] star =
        [
            new(0, -4.2f), new(1.65f, -.9f), new(5.2f, -.4f), new(2.6f, 2.2f), new(3.2f, 5.7f),
            new(0, 4), new(-3.2f, 5.7f), new(-2.6f, 2.2f), new(-5.2f, -.4f), new(-1.65f, -.9f)
        ];
        using var gold = new LinearGradientBrush(new PointF(0, -4.5f), new PointF(0, 6),
            Color.FromArgb(255, 243, 135), Color.FromArgb(255, 151, 45));
        using var rim = Stroke(Bronze, 1.1f);
        g.FillPolygon(gold, star);
        g.DrawPolygon(rim, star);
        g.FillEllipse(Brushes.White, -1.62f, -.13f, 1.42f, 1.28f);
    }

    private static GraphicsPath Silhouette()
    {
        var body = new GraphicsPath();
        body.AddBezier(12, 36, 1, 37, 0, 22, 11, 23);
        body.AddBezier(11, 23, 12, 19, 19, 19, 20, 23.5f);
        body.AddBezier(20, 23.5f, 23, 21.3f, 28, 21.6f, 32, 23.5f);
        body.AddBezier(32, 23.5f, 32, 18, 41, 17, 42, 23);
        body.AddBezier(42, 23, 53, 21.5f, 51, 37, 41, 36);
        body.AddBezier(41, 36, 38, 41, 32, 41, 29, 39);
        body.AddBezier(29, 39, 25, 43, 15, 42, 12, 36);
        body.CloseFigure();
        return body;
    }

    private static void Cushion(Graphics g, GraphicsPath body, Pen ink)
    {
        using var white = new LinearGradientBrush(new PointF(0, 18), new PointF(0, 42),
            Color.FromArgb(242, 248, 255), Color.FromArgb(173, 155, 236));
        g.FillPath(white, body);
        using var puff = new GraphicsPath();
        puff.AddBezier(5, 31, 3, 28, 6, 22, 11, 24);
        puff.AddBezier(11, 24, 11, 19, 19, 19, 20, 24);
        puff.AddBezier(20, 24, 23, 21.3f, 28, 21.6f, 32, 24);
        puff.AddBezier(32, 24, 32, 18, 41, 17, 42, 24);
        puff.AddBezier(42, 24, 50, 21, 51, 34, 42, 34);
        puff.AddBezier(42, 34, 39, 38, 32, 38, 30, 36);
        puff.AddBezier(30, 36, 26, 41, 15, 40, 13, 34);
        puff.AddBezier(13, 34, 10, 35, 7, 34, 5, 31);
        using var light = new LinearGradientBrush(new PointF(0, 18), new PointF(0, 40),
            Color.FromArgb(252, 253, 255), Color.FromArgb(183, 221, 255));
        g.FillPath(light, puff);
        using var curl = Stroke(ink.Color, 1.15f);
        g.DrawPath(ink, body);
        g.DrawBezier(curl, 10, 23.1f, 11.5f, 23, 13, 24, 13.5f, 25);
        g.DrawBezier(curl, 43, 23.1f, 41, 23, 40, 23.7f, 39.5f, 24.5f);
        g.FillEllipse(Brushes.White, 6, 25.2f, 4.1f, 2.7f);
        g.FillEllipse(Brushes.White, 11, 25.2f, 1.5f, 1.5f);
        g.FillEllipse(Brushes.White, 36, 21.3f, 3.5f, 1.9f);
    }

    private static void Face(Graphics g, Pose pose, Pen ink, bool badge)
    {
        var face = g.Save();
        g.TranslateTransform((badge ? 25 : 26) + pose.LookX * .6f, 29.05f + pose.LookY * .41f);
        if (badge) g.RotateTransform(pose.Roll * .62f);
        using var pink = new SolidBrush(Color.FromArgb(244, 162 - (int)(34 * pose.Blush), 191));
        using var brow = Stroke(ink.Color, 1.02f);
        for (int i = -1; i <= 1; i += 2)
        {
            float x = (badge ? 6 : 6.5f) * i;
            float blush = 2.7f + .44f * pose.Blush;
            float cheek = x + 4 * i;
            g.FillEllipse(pink, cheek - blush, 2 - .21f * pose.Blush, 2 * blush, 2.5f + .46f * pose.Blush);
            float closed = i < 0 ? pose.Closed : Math.Max(pose.Closed, pose.Wink);
            float cx = x + pose.LookX * .4f;
            float cy = pose.LookY * .59f + .37f * pose.Concern;
            Eye(g, cx, cy, pose, closed, ink.Color, badge);
            if (pose.Concern > .02f)
            {
                brow.Color = Color.FromArgb((int)(255 * pose.Concern), ink.Color);
                g.DrawBezier(brow, cx - 1.48f * i, -4.17f, cx - .8f * i, -3.37f,
                    cx + .53f * i, -3.17f, cx + 1.41f * i, -3.27f);
            }
        }
        Mouth(g, pose, ink.Color);
        g.Restore(face);
    }

    private static void Eye(Graphics g, float x, float y, Pose pose, float closed, Color ink, bool badge)
    {
        float radius = (badge ? 1.91f : 2) + .23f * pose.Wonder;
        float h = (2.95f + .37f * pose.Wonder - .41f * pose.Concern) * (1 - closed);
        float lid = Ease(closed, .55f, .88f);
        if (h > .03f)
        {
            var pupil = g.Save();
            g.TranslateTransform(x, y);
            g.ScaleTransform(radius / 2, h / 2.95f);
            using var eye = new LinearGradientBrush(new PointF(0, -3), new PointF(0, 3.25f),
                Color.FromArgb(43, 34, 95), Color.FromArgb(66, 158, 236));
            g.FillEllipse(eye, -2, -2.95f, 4, 5.9f);
            g.FillEllipse(Brushes.White, -.9f, -1.85f, 1.4f, 1.6f);
            g.FillEllipse(Brushes.White, .1f, 1.05f, .75f, .75f);
            g.Restore(pupil);
        }
        if (lid > 0)
        {
            float happy = Ease(MathF.Max(pose.Smile, pose.Wink), 0, .38f);
            float bow = .88f - 2.14f * happy;
            using var line = Stroke(Color.FromArgb((int)(lid * 255), ink), 1.28f);
            g.DrawBezier(line, x - 1.96f, y - .61f * bow,
                x - 1.1f, y + 1.24f * bow, x + 1.1f, y + 1.24f * bow,
                x + 1.96f, y - .61f * bow);
        }
    }

    private static void Mouth(Graphics g, Pose pose, Color color)
    {
        float open = Math.Max(pose.Smile, pose.Wonder);
        float w = 2.2f + .77f * pose.Smile - .88f * pose.Wonder - .33f * pose.Concern;
        float y = 2.15f + .77f * pose.Wonder + 1.25f * pose.Concern;
        float curve = 2.2f - 4.15f * pose.Concern;
        using var edge = Stroke(color, 1.48f - .54f * open);
        if (open <= .015f)
        {
            g.DrawBezier(edge, -w, y, -.72f * w, y + curve, .72f * w, y + curve, w, y);
            return;
        }
        float above = y + curve - 2.19f * pose.Smile - 4.4f * pose.Wonder;
        float below = y + curve + 2.32f * pose.Smile + .39f * pose.Wonder;
        using var mouth = new GraphicsPath();
        mouth.AddBezier(-w, y, -.72f * w, above, .72f * w, above, w, y);
        mouth.AddBezier(w, y, .72f * w, below, -.72f * w, below, -w, y);
        mouth.CloseFigure();
        using var inside = new SolidBrush(color);
        g.FillPath(inside, mouth);
        if (pose.Smile > .15f)
        {
            var tongue = g.Save();
            g.SetClip(mouth, CombineMode.Intersect);
            using var fill = new SolidBrush(Color.FromArgb(255, 149, 168));
            g.FillEllipse(fill, -2.42f, y + 1.23f + .42f * pose.Smile, 5.2f, 3.1f);
            g.Restore(tongue);
        }
        g.DrawPath(edge, mouth);
    }

    private static void Paws(Graphics g, float lift)
    {
        if (lift < .03f) return;
        using var paw = new GraphicsPath();
        paw.AddBezier(-3.5f, .6f, -4.05f, -1.95f, -2.35f, -3.21f, -1.09f, -2.76f);
        paw.AddBezier(-1.09f, -2.76f, .23f, -4.09f, 2.53f, -3.15f, 2.3f, -1.52f);
        paw.AddBezier(2.3f, -1.52f, 4.2f, -1.36f, 4.02f, 1.37f, 2.72f, 1.91f);
        paw.AddBezier(2.72f, 1.91f, 1.64f, 3.94f, -3.91f, 3.21f, -3.5f, .6f);
        paw.CloseFigure();
        using var fur = new LinearGradientBrush(new PointF(0, -4), new PointF(0, 4),
            Color.White, Color.FromArgb(164, 200, 249));
        using var stroke = Stroke(Ink, 1.05f);
        for (int i = -1; i <= 1; i += 2)
        {
            var hand = g.Save();
            g.TranslateTransform(26 + i * (13.51f - 2.26f * lift), 36.4f - 2.28f * lift);
            g.RotateTransform(i * (32 - 56 * lift));
            g.ScaleTransform(-i * lift, lift);
            g.FillPath(fur, paw);
            g.DrawPath(stroke, paw);
            g.FillEllipse(Brushes.White, -2.17f, -1.6f, 1.69f, 1.01f);
            g.Restore(hand);
        }
    }

    // Accents belong to illustrations only. The desktop outline never acquires extra hit areas.
    private static void DrawAccents(Graphics g, CloudPose action, float t, Pose pose)
    {
        switch (action)
        {
            case CloudPose.Sleep:
                Moon(g, t);
                break;
            case CloudPose.Peek:
                Question(g, t, pose.Focus);
                break;
            case CloudPose.Cheer:
                Twinkle(g, 10.4f, 20.5f, 4 * Pulse(t, .23f, .42f, .706f));
                Twinkle(g, 59.3f, 16.5f, 5.1f * Pulse(t, .275f, .518f, .78f));
                Twinkle(g, 64, 26.3f, 2.8f * Pulse(t, .385f, .589f, .83f));
                Twinkle(g, 16.1f, 10.8f, 2.02f * Pulse(t, .27f, .544f, .702f));
                break;
            case CloudPose.Worry:
                Drop(g, t);
                break;
            case CloudPose.Stamp:
                Stamper(g, t, pose);
                break;
            case CloudPose.Reply:
                Flight(g, t);
                break;
        }
    }

    internal static void Twinkle(Graphics g, float x, float y, float radius)
    {
        if (radius < .08f) return;
        var star = g.Save();
        g.TranslateTransform(x, y);
        g.ScaleTransform(radius, radius);
        using var shape = new GraphicsPath();
        shape.AddBezier(0, -1, .14f, -.28f, .26f, -.17f, .79f, 0);
        shape.AddBezier(.79f, 0, .26f, .17f, .14f, .28f, 0, 1);
        shape.AddBezier(0, 1, -.14f, .28f, -.26f, .17f, -.79f, 0);
        shape.AddBezier(-.79f, 0, -.26f, -.17f, -.14f, -.28f, 0, -1);
        using var fill = new SolidBrush(Color.FromArgb(255, 215, 94));
        using var edge = Stroke(Bronze, .203f);
        using var border = Stroke(Color.FromArgb(255, 251, 216), .48f);
        g.DrawPath(border, shape);
        g.FillPath(fill, shape);
        g.DrawPath(edge, shape);
        g.Restore(star);
    }

    private static void Moon(Graphics g, float t)
    {
        float z = Hold(t, .225f, .424f, .692f, .83f);
        if (z < .01f) return;
        float rise = Ease(t, .23f, .825f);
        var moon = g.Save();
        g.TranslateTransform(58.16f + 3.4f * rise, 20.8f - 10.8f * rise);
        g.ScaleTransform(z, z);
        g.RotateTransform(-21 + 34 * rise);
        using var body = new GraphicsPath();
        body.AddBezier(1, -5.67f, -7.56f, -5.4f, -7.45f, 5.47f, -.1f, 5.62f);
        body.AddBezier(-.1f, 5.62f, 3.45f, 5.75f, 5.42f, 3.34f, 5.46f, 1.2f);
        body.AddBezier(5.46f, 1.2f, -.21f, 2.33f, -2.22f, -2.53f, 1, -5.67f);
        using var fill = new LinearGradientBrush(new PointF(0, -6), new PointF(0, 6),
            Color.FromArgb(255, 247, 144), Color.FromArgb(255, 162, 70));
        using var rim = Stroke(Bronze, 1.02f);
        using var halo = Stroke(Color.FromArgb(255, 247, 211), 2.13f);
        g.DrawPath(halo, body);
        g.FillPath(fill, body);
        g.DrawPath(rim, body);
        g.FillEllipse(Brushes.White, -3.88f, -2.43f, 1.42f, 1.4f);
        g.Restore(moon);
        Twinkle(g, 64.87f, 14.5f - 6 * rise, 2.33f * Pulse(t, .31f, .577f, .76f));
        Twinkle(g, 52.1f, 12.02f - 4 * rise, 1.57f * Pulse(t, .415f, .636f, .816f));
    }

    private static void Question(Graphics g, float t, float amount)
    {
        if (amount < .035f) return;
        var state = g.Save();
        float spring = Pulse(t, .3f, .4f, .54f);
        g.TranslateTransform(60.72f, 16.75f - 2.36f * amount - .9f * spring);
        g.RotateTransform(4.5f + 10 * spring);
        g.ScaleTransform(.955f * amount, .955f * amount);
        using var curve = new GraphicsPath();
        curve.AddBezier(-3.84f, -3.2f, -3.72f, -7.61f, 4.05f, -7.77f, 4.05f, -3.53f);
        curve.AddBezier(4.05f, -3.53f, 4.05f, -.2f, .34f, -.44f, .05f, 2.2f);
        using var halo = Stroke(Color.FromArgb(255, 248, 222), 5.5f);
        using var edge = Stroke(Bronze, 4.1f);
        using var gold = Stroke(Honey, 2.28f);
        foreach (var pen in new[] { halo, edge, gold })
        {
            g.DrawPath(pen, curve);
            float r = pen.Width / 2;
            using var dot = new SolidBrush(pen.Color);
            g.FillEllipse(dot, -r, 7 - r, 2 * r, 2 * r);
        }
        g.Restore(state);
    }

    private static void Drop(Graphics g, float t)
    {
        float z = Hold(t, .226f, .353f, .603f, .731f);
        if (z < .02f) return;
        float slide = Ease(t, .304f, .731f);
        var state = g.Save();
        g.TranslateTransform(54.94f + 2.77f * slide, 27 + 9.3f * slide);
        g.RotateTransform(-14 + 21 * slide);
        g.ScaleTransform(z, z);
        using var bead = new GraphicsPath();
        bead.AddBezier(0, -5.38f, .72f, -3.33f, 3.46f, -.2f, 3.46f, 1.33f);
        bead.AddBezier(3.46f, 1.33f, 3.46f, 5.74f, -3.45f, 5.74f, -3.45f, 1.33f);
        bead.AddBezier(-3.45f, 1.33f, -3.45f, -.2f, -.72f, -3.33f, 0, -5.38f);
        using var fill = new LinearGradientBrush(new PointF(0, -6), new PointF(0, 5),
            Color.FromArgb(224, 254, 255), Color.FromArgb(88, 166, 246));
        using var pen = Stroke(Color.FromArgb(56, 75, 148), 1.1f);
        using var halo = Stroke(Color.White, 2.23f);
        g.DrawPath(halo, bead);
        g.FillPath(fill, bead);
        g.DrawPath(pen, bead);
        g.FillEllipse(Brushes.White, -2f, -.22f, 1.36f, 1.95f);
        g.Restore(state);
    }

    private static void PostalMark(Graphics g, float ink)
    {
        var state = g.Save();
        g.TranslateTransform(10.34f, -4.36f);
        g.ScaleTransform(.9f, .9f);
        g.RotateTransform(9);
        int alpha = (int)(ink * 255);
        using var paper = new SolidBrush(Color.FromArgb(alpha, 255, 235, 213));
        using var print = Stroke(Color.FromArgb(alpha, 190, 56, 79), .61f);
        g.FillEllipse(paper, -3.6f, -3.6f, 7.2f, 7.2f);
        g.DrawEllipse(print, -3.6f, -3.6f, 7.2f, 7.2f);
        PointF[] hills = [new(-2.49f, 1.23f), new(-.46f, -1.41f), new(.67f, .02f), new(1.31f, -.85f), new(2.46f, 1.23f)];
        g.DrawLines(print, hills);
        g.DrawLine(print, -1.76f, 1.52f, 1.76f, 1.52f);
        using var sun = new SolidBrush(print.Color);
        g.FillEllipse(sun, .49f, -2.52f, 1.08f, 1.08f);
        g.Restore(state);
    }

    private static void Stamper(Graphics g, float t, Pose pose)
    {
        float size = Hold(t, .058f, .233f, .559f, .761f);
        if (size < .015f) return;
        float contact = Hold(t, .224f, .36f, .397f, .547f);
        var state = g.Save();
        // Share the envelope's local coordinate system, including its rebound.
        g.TranslateTransform(36 + pose.Shift, 47 - pose.Lift);
        g.RotateTransform(pose.Roll);
        g.TranslateTransform(.2f, -17.5f - pose.MailLift);
        g.ScaleTransform(1.11f, 1.2f);
        g.RotateTransform(-7 + pose.MailRoll);
        g.TranslateTransform(10.34f + 6.97f * (1 - contact), -4.36f - 3.64f * (1 - contact));
        g.RotateTransform(8 + 15 * (1 - contact));
        g.ScaleTransform(size * .814f, size * .814f);
        using var knob = new GraphicsPath();
        knob.AddBezier(-1.77f, -3.39f, -.15f, -6.7f, -4, -7.03f, -3.28f, -9.61f);
        knob.AddBezier(-3.28f, -9.61f, -2.6f, -12.53f, 2.46f, -12.54f, 3.28f, -9.61f);
        knob.AddBezier(3.28f, -9.61f, 4, -7.03f, .2f, -6.7f, 1.77f, -3.39f);
        knob.CloseFigure();
        using var grip = new LinearGradientBrush(new PointF(-4, -9), new PointF(4, -6),
            Color.FromArgb(255, 155, 131), Color.FromArgb(196, 58, 96))
        { WrapMode = WrapMode.TileFlipXY };
        using var brass = new LinearGradientBrush(new PointF(0, -4), new PointF(0, .2f),
            Color.FromArgb(255, 231, 130), Color.FromArgb(241, 143, 58));
        using var rim = Stroke(Color.FromArgb(115, 49, 76), .98f);
        using var glow = Stroke(Color.FromArgb(255, 230, 220), 1.93f);
        using var baseplate = new GraphicsPath();
        baseplate.AddRoundedRectangle(new RectangleF(-5.28f, -3.84f, 10.56f, 3.87f), new SizeF(1.42f, 1.42f));
        g.DrawPath(glow, knob);
        g.DrawPath(glow, baseplate);
        g.FillPath(grip, knob);
        g.DrawPath(rim, knob);
        g.FillPath(brass, baseplate);
        g.DrawPath(rim, baseplate);
        g.DrawLine(rim, -5, -.92f, 5, -.92f);
        g.FillEllipse(Brushes.White, -1.95f, -10.13f, 1.7f, 1.45f);
        g.Restore(state);
        Twinkle(g, 58.6f, 32.62f, 3.2f * Pulse(t, .395f, .547f, .74f));
    }

    private static void Flight(Graphics g, float t)
    {
        float z = Hold(t, .196f, .35f, .613f, .77f);
        if (z < .02f) return;
        float flight = Ease(t, .195f, .809f);
        PointF Spot(float s) => new(42.71f + 21.06f * s, 27.75f - 17.7f * s + 3.32f * MathF.Sin(s * MathF.PI));
        PointF pos = Spot(flight);
        if (flight > .19f)
        {
            using var shadow = Stroke(Color.FromArgb((int)(231 * z), Ink), 1.4f);
            using var dash = Stroke(Color.FromArgb((int)(251 * z), Color.White), .72f);
            for (float tail = .298f; tail <= .852f && tail < flight; tail += .159f)
            {
                var a = Spot(flight - tail);
                var b = Spot(Math.Max(0, flight - tail - .073f));
                g.DrawLine(shadow, a, b);
                g.DrawLine(dash, a, b);
            }
        }
        var state = g.Save();
        g.TranslateTransform(pos.X, pos.Y);
        g.RotateTransform(-22 + 17 * flight);
        g.ScaleTransform(z, z);
        Plane(g);
        g.Restore(state);
        Twinkle(g, 35.5f, 23.27f, 2.21f * Pulse(t, .31f, .53f, .747f));
    }

    internal static void Plane(Graphics g)
    {
        PointF tip = new(8.52f, -5.65f), left = new(-8.5f, -.05f), fold = new(-3.66f, 1.6f);
        PointF tail = new(-2.5f, 6.05f), nose = new(4.17f, 4.44f), centre = new(-.98f, 1.5f);
        PointF[] outline = [tip, left, fold, tail, new(.52f, 2.43f), nose];
        using var border = Stroke(Color.FromArgb(255, 255, 255), 2.43f);
        using var rim = Stroke(Ink, 1.12f);
        using var cut = Stroke(Color.FromArgb(104, 78, 170), .71f);
        using var foldA = new SolidBrush(Color.FromArgb(201, 214, 255));
        using var foldB = new SolidBrush(Color.FromArgb(147, 130, 235));
        g.DrawPolygon(border, outline);
        g.FillPolygon(Brushes.White, outline);
        g.FillPolygon(foldA, new PointF[] { tip, fold, tail });
        g.FillPolygon(foldB, new PointF[] { tail, centre, new(.52f, 2.43f) });
        g.DrawLine(cut, fold, tip);
        g.DrawLine(cut, tail, centre);
        g.DrawLine(cut, centre, tip);
        g.DrawLine(cut, centre, new PointF(.52f, 2.43f));
        g.DrawPolygon(rim, outline);
        using var heart = new GraphicsPath();
        heart.AddBezier(0, 0, -1.52f, -1.18f, -2.18f, .92f, 0, 2.03f);
        heart.AddBezier(0, 2.03f, 2.18f, .92f, 1.52f, -1.18f, 0, 0);
        g.TranslateTransform(3.4f, -.6f);
        g.RotateTransform(24);
        using var fill = new SolidBrush(Rose);
        g.FillPath(fill, heart);
    }
}
