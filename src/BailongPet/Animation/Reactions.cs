namespace BailongPet;

internal enum Gesture { Horn, Pat, Wink, Pout, Wings, Tail, Cuddle, Toss, Yawn, Nap, Stretch, Ear, Peek, HighFive, Laugh, Hush, Wave }
internal readonly record struct Beat(int Ms, Cel Pose);
internal sealed record Interaction(string Title, params Beat[] Beats);

internal static class Reactions
{
    private static Beat Hold(Gesture pose, int ms) => new(ms, Cel.Expression(pose));
    private static Beat Rest(int ms) => new(ms, Cel.Neutral);
    private static Beat Blink(int ms) => new(ms, new Cel(0,2));
    private static Beat BlinkHalf(int ms) => new(ms, new Cel(0,1));

    // A beat is a drawing held for a length of time, independent of monitor refresh.
    public static readonly Interaction[] All =
    [
        new("摸摸龙角", Hold(Gesture.Horn,510), Hold(Gesture.Pout,480), Blink(95), Rest(90)),
        new("摸摸头", BlinkHalf(75), Hold(Gesture.Pat,850), Blink(105), BlinkHalf(65)),
        new("眨眼比耶", Hold(Gesture.Wink,640), Hold(Gesture.Pat,355), BlinkHalf(75)),
        new("戳脸颊", Hold(Gesture.Pout,710), Blink(95), Hold(Gesture.Pat,370), BlinkHalf(80)),
        new("拍拍翅膀", Hold(Gesture.Wings,260), Rest(115), Hold(Gesture.Wings,260), Rest(130), Hold(Gesture.Wings,390)),
        new("卷起尾巴", Hold(Gesture.Tail,700), Blink(90), Hold(Gesture.Tail,390), Rest(90)),
        new("抱紧小云", Hold(Gesture.Cuddle,1040), Hold(Gesture.Pat,360), BlinkHalf(70)),
        new("抛接小云", Hold(Gesture.Toss,440), Hold(Gesture.Cuddle,510), Hold(Gesture.Toss,395), Hold(Gesture.Cuddle,520)),
        new("打哈欠", BlinkHalf(130), Hold(Gesture.Yawn,850), Hold(Gesture.Nap,540), BlinkHalf(155)),
        new("打个盹", Hold(Gesture.Yawn,800), Hold(Gesture.Nap,3200), Hold(Gesture.Stretch,820), Blink(140), BlinkHalf(105)),
        new("伸懒腰", Blink(165), Hold(Gesture.Stretch,820), Hold(Gesture.Pat,320), BlinkHalf(85)),
        new("拨拨头发", Hold(Gesture.Ear,760), Hold(Gesture.Pat,410), BlinkHalf(75)),
        new("躲猫猫", BlinkHalf(90), Hold(Gesture.Peek,660), Hold(Gesture.Wink,205), Hold(Gesture.Peek,410),
            Hold(Gesture.HighFive,360), Hold(Gesture.Laugh,540), BlinkHalf(85)),
        new("击个掌", new Beat(185,new Cel((int)Act.Wave,1)), Hold(Gesture.HighFive,910), Hold(Gesture.Wink,455), BlinkHalf(65)),
        new("逗她笑", Hold(Gesture.Pout,190), Hold(Gesture.Laugh,460), Blink(100), Hold(Gesture.Laugh,680), Hold(Gesture.Pat,315)),
        new("嘘一下", BlinkHalf(75), Hold(Gesture.Hush,1340), Hold(Gesture.Wink,410), Blink(90))
    ];

    internal static Gesture Respond(Gesture region, bool held, bool again) => region switch
    {
        Gesture.Horn when held => Gesture.Peek,
        Gesture.Pat when held => Gesture.Nap,
        Gesture.Wink when held => Gesture.Hush,
        Gesture.Pout when held => Gesture.Laugh,
        Gesture.Toss when held => Gesture.Cuddle,
        Gesture.Cuddle when held => Gesture.Toss,
        Gesture.Wings when held => Gesture.Stretch,
        Gesture.Tail when held => Gesture.Wings,
        Gesture.Wave when held || again => Gesture.HighFive,
        Gesture.Pat when again => Gesture.Cuddle,
        Gesture.Horn or Gesture.Pout or Gesture.Tail when again => Gesture.Laugh,
        Gesture.Wink or Gesture.Ear when again => Gesture.Peek,
        Gesture.Toss when again => Gesture.Cuddle,
        Gesture.Wings when again => Gesture.HighFive,
        _ => region
    };

    // Reverse the same seat and wall transforms used by Layer before testing landmarks.
    public static Gesture Hit(Point p, Size size, Cel pose, int depth)
    {
        float x, y;
        if (pose.Boating)
        {
            float s = size.Width / 576f;
            x = (pose.Side == Wall.Left ? p.X : size.Width - p.X) / s;
            y = p.Y / s;
            if (x < 210 && y is > 220 and < 323) return Gesture.Toss;
            if (y < 155) return Gesture.Horn;
            if (y < 250) return x > 361 ? Gesture.Ear : Gesture.Wink;
            if (y < 305) return Gesture.Pout;
            return x > 415 ? Gesture.Wings : Gesture.Wave;
        }
        if (pose.InAir)
        {
            x = (float)p.X / size.Width;
            if (pose.Side == Wall.Left) x = 1-x;
            y = (float)p.Y / size.Height;
            if (y < .3f) return Gesture.Horn;
            if (x < .28f) return Gesture.HighFive;
            if (x > .68f && y < .66f) return Gesture.Toss;
            return y < .55f ? Gesture.Pat : Gesture.Wings;
        }
        if (pose.Climbing)
        {
            float scale = ClimbCycle.Scale(size.Height);
            x = (pose.Side == Wall.Left ? p.X : size.Width-p.X) / scale;
            y = (p.Y-size.Height*.075f) / scale;
            if (x < 90 && y < 350) return Gesture.Wave;
            x -= 28;
            if (x > 311 && y is > 107 and < 178) return Gesture.Toss;
            if (y < 105) return x > 220 ? Gesture.Horn : Gesture.Pat;
            if (x is > 150 and < 255 && y < 253) return Gesture.Ear;
            if (y < 206) return x > 250 ? Gesture.Pat : Gesture.Wink;
            if (y < 261) return Gesture.Pout;
            if (x > 224 && y < 413) return Gesture.Wings;
            if (x > 250) return Gesture.Tail;
            return y < 360 ? Gesture.Wave : Gesture.Stretch;
        }
        if (pose.Strolling)
        {
            float scale = Layer.WalkScale(size.Height);
            x = (p.X - size.Width*.5f) * (pose.Side==Wall.Left ? -1 : 1) / scale;
            y = (size.Height - p.Y) / scale;
            if (x > 114 && y is >= 290 and < 368) return Gesture.Toss;
            if (y > 489) return x < -36 ? Gesture.Horn : Gesture.Pat;
            if (y > 366) return x < 0 ? Gesture.Ear : Gesture.Wink;
            if (x < -94) return y < 172 ? Gesture.Tail : Gesture.Wings;
            if (y > 305) return Gesture.Pout;
            return y < 124 ? Gesture.Stretch : Gesture.Wave;
        }
        if (pose.Riding)
        {
            float scale = Layer.RideScale(size.Width);
            x = 322 + (p.X - size.Width*.5f) / scale;
            y = p.Y / scale;
            if (x > 455 && y is > 150 and < 248) return Gesture.Toss;
            if (y < 99) return Math.Abs(x-322) > 88 ? Gesture.Horn : Gesture.Wave;
            if (y < 175) return x>345 ? Gesture.Ear : Gesture.Pat;
            if (y < 250) return Gesture.Wink;
            if (x < 158 || x > 444) return y < 399 ? Gesture.Wings : Gesture.Tail;
            return y < 330 ? Gesture.Pout : Gesture.Stretch;
        }
        if (pose.Row is (int)Act.Left or (int)Act.Right)
        {
            x = (float)p.X / size.Width;
            y = (float)p.Y / size.Height;
            bool left = pose.Row == (int)Act.Left;
            if (Math.Abs(x-(left ? .44f : .82f)) < .10f && y is > .51f and < .64f)
                return Gesture.Toss;
            if (left) x = 1-x;
            if (y < .33f) return x < .48f ? Gesture.Horn : Gesture.Pat;
            if (y < .55f) return x > .53f ? Gesture.Wink : Gesture.Ear;
            if (x < .33f) return y > .68f ? Gesture.Tail : Gesture.Wings;
            return y > .78f ? Gesture.Stretch : Gesture.Wave;
        }
        if (pose.OnEdge && pose.Side != Wall.None)
        {
            float s = Layer.CornerScale(size.Width);
            x = 1248 - (pose.Side == Wall.Left ? p.X : size.Width - p.X) / s;
            y = 1245 + (p.Y - size.Height) / s;
            if (x < 625 && y < 654) return Gesture.Toss;
            if (y < 325 && (x > 1050 || x is > 675 and < 863)) return Gesture.Horn;
            if (x > 970 && y is > 300 and < 660) return Gesture.Ear;
            if (y < 420) return Gesture.Pat;
            if (x < 610 && y < 835) return Gesture.Wave;
            if (y < 537) return Gesture.Wink;
            if (y < 648) return Gesture.Pout;
            if (x > 850 && y < 1005) return Gesture.Wings;
            if (x > 740 && y >= 1005) return Gesture.Tail;
            if (y < 853) return Gesture.Cuddle;
            return x < 330 ? Gesture.Stretch : Gesture.Yawn;
        }
        if (pose.OnEdge)
        {
            float s = Layer.SeatScale(size.Width,depth);
            x = 532.5f + (p.X - size.Width * .5f) / s;
            y = 1261 + (p.Y - size.Height) / s;
        }
        else
        {
            float s = size.Height * (352.94f / (1508 * 416));
            x = 519.5f + (p.X - size.Width * .5f) / s;
            y = 1524 + (p.Y - size.Height * (402.468f / 416)) / s;
        }
        if (y < 352 && (x < 337 || x > 689)) return Gesture.Horn;
        if ((x > 694 && y is >= 325 and < 665) || (x < 291 && y is >= 490 and < 650)) return Gesture.Ear;
        if (y < 499) return Gesture.Pat;
        if (x > 683 && y is >= 665 and < 815) return Gesture.Toss;
        if (y < 612) return Gesture.Wink;
        if (y < 722) return Gesture.Pout;
        if (y > 1060 && x > 782) return Gesture.Tail;
        if (y > 832 && (x < 301 || x > 765)) return Gesture.Wings;
        if (y < 954) return x is > 440 and < 620 ? Gesture.Cuddle : Gesture.Wave;
        if (y > (pose.OnEdge ? 1235 : 1345)) return Gesture.Stretch;
        return Gesture.Yawn;
    }
}
