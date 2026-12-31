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

    internal static string Title(Gesture gesture, Character character) => (character, gesture) switch
    {
        (Character.Lanxi, Gesture.Horn) => "理理头饰",
        (Character.Lanxi, Gesture.Wings) => "扇扇鳍耳",
        (Character.Lanxi, Gesture.Tail) => "卷起鲸尾",
        (Character.Liuguang, Gesture.Horn) => "碰碰星饰",
        (Character.Liuguang, Gesture.Wings) => "揉揉猫耳",
        (Character.Liuguang, Gesture.Tail) => "卷起猫尾",
        (Character.Douya, Gesture.Horn) => "理理发圈",
        (Character.Douya, Gesture.Wings) => "摆摆衣袖",
        (Character.Douya, Gesture.Tail) => "甩甩马尾",
        (Character.Douya, Gesture.Cuddle) => "抱紧豆包",
        (Character.Douya, Gesture.Toss) => "托起星星",
        (Character.Lanxi or Character.Liuguang, Gesture.Cuddle) => "双手比心",
        (Character.Lanxi or Character.Liuguang, Gesture.Toss) => "送个飞吻",
        _ => All[(int)gesture].Title
    };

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

    internal static Point Eyes(Character character, Size size, Cel pose, int depth, bool original = false)
    {
        if (original) return OriginalLayout.Eyes(character, size, pose, depth);
        if (pose.Mounted)
        {
            bool left = pose.Side == Wall.Left;
            var point = character == Character.Lanxi
                ? new PointF(left ? .393f : .619f, .29f)
                : new PointF(left ? .455f : .568f, .303f);
            return Point.Round(new PointF(point.X * size.Width, point.Y * size.Height));
        }
        if (character != Character.Bailong)
        {
            var bounds = CompanionArt.Bounds(pose,size,depth,character);
            var face = Face(character,pose);
            return Point.Round(new PointF(bounds.Left + face.X * bounds.Width,bounds.Top + face.Y * bounds.Height));
        }
        if (pose.OnEdge && pose.Side == Wall.None)
        {
            var (s, lift) = Layer.Seat(size.Width,depth);
            return new(size.Width / 2,size.Height - lift - (int)Math.Round(680 * s));
        }
        if (pose.OnEdge)
        {
            bool left = pose.Side == Wall.Left;
            var (x, y, scale) = Layer.Corner(size.Width, size.Height, left);
            return Point.Round(new PointF(x + scale * (left ? 449 : 793), y + scale * (left ? 425 : 463)));
        }
        int center = pose.Side switch { Wall.Left => 26, Wall.Right => 74, _ => 50 };
        return new(size.Width * center / 100,size.Height * (pose.OnEdge ? 60 : 43) / 100);
    }

    private static PointF Face(Character character, Cel pose)
    {
        if (pose.OnEdge && pose.Side != Wall.None)
        {
            bool left = pose.Side == Wall.Left;
            if (character == Character.Lanxi) return new(left ? .62f : .43f,.43f);
            if (character == Character.Douya) return new(left ? .42f : .49f,left ? .38f : .36f);
            return new(left ? .56f : .46f,.44f);
        }
        return character switch
        {
            Character.Lanxi => pose.OnEdge ? new(.48f,.40f) : new(.50f,.38f),
            Character.Liuguang => pose.OnEdge ? new(.52f,.39f) : new(.51f,.38f),
            Character.Douya => new(.46f,.29f),
            _ => throw new ArgumentOutOfRangeException(nameof(character))
        };
    }

    private static Gesture CompanionHit(Point p, Size size, Cel pose, int depth, Character character)
    {
        var bounds = CompanionArt.Bounds(pose,size,depth,character);
        float x = (p.X - bounds.Left) / bounds.Width;
        float y = (p.Y - bounds.Top) / bounds.Height;
        var face = Face(character,pose);
        bool traveling = pose.Strolling || pose.Climbing || pose.Row is (int)Act.Left or (int)Act.Right;
        if (traveling)
        {
            if (pose.Side == Wall.Left || pose.Row == (int)Act.Left) x = 1 - x;
            if (x < .32f && y > .52f) return Gesture.Tail;
            if (x > .90f && y > .29f && y < .68f) return Gesture.HighFive;
            face.X = pose.Climbing ? .75f : .66f;
        }
        float dx = x - face.X, dy = y - face.Y;
        if (pose.OnEdge && y > .82f) return Gesture.Stretch;
        if (pose.InAir && y < .48f && Math.Abs(dx) > .235f) return Gesture.HighFive;
        if (character == Character.Lanxi)
        {
            if (dy < -.21f || dx is > .18f and < .32f && dy is > -.18f and < -.05f) return Gesture.Horn;
            if (Math.Abs(dx) > .22f && dy is > -.08f and < .12f) return Gesture.Wings;
            float tailSide = pose.OnEdge && pose.Side == Wall.Left ? -dx : dx;
            if (tailSide > .30f && dy > .13f) return Gesture.Tail;
        }
        else if (character == Character.Liuguang)
        {
            if (Math.Abs(dx-.20f) + Math.Abs(dy+.135f) < .105f) return Gesture.Horn;
            if (dy < -.15f && Math.Abs(dx) > .13f) return Gesture.Wings;
            float tailSide = pose.OnEdge && pose.Side == Wall.Left ? dx : -dx;
            if (tailSide > .25f && dy is > .045f and < .30f) return Gesture.Tail;
        }
        else
        {
            if (dx > .125f && dy < -.12f) return Gesture.Horn;
            if (!pose.OnEdge && Math.Abs(dx-.31f) + Math.Abs(dy-.105f) < .128f) return Gesture.Toss;
            if (dx > .21f && dy < .23f) return Gesture.Tail;
            if (dx < -.08f && dy is > .085f and < .28f) return Gesture.Cuddle;
            if (Math.Abs(dx) > .14f && dy is > .18f and < .36f) return Gesture.Wings;
        }
        if (pose.OnEdge && y is > .65f and < .76f && Math.Abs(dx) < .13f) return Gesture.Wave;
        if (dy < -.055f) return Gesture.Pat;
        if (Math.Abs(dx) > .32f || dy < .26f && Math.Abs(dx) > .18f) return Gesture.Ear;
        if (dy > .025f && dy < .105f && Math.Abs(dx) < .048f) return Gesture.Toss;
        if (dy < .033f) return Gesture.Wink;
        if (dy < .11f) return Gesture.Pout;
        if (y > .86f) return Gesture.Stretch;
        if (Math.Abs(dx) > .15f) return Gesture.Wave;
        return dy < .26f ? Gesture.Cuddle : Gesture.Yawn;
    }

    // Reverse the same seat and wall transforms used by Layer before testing landmarks.
    public static Gesture Hit(Point p, Size size, Cel pose, int depth, Character character = Character.Bailong,
        bool original = false)
    {
        if (pose.Mounted)
        {
            var focus = Eyes(character, size, pose, depth, original);
            if (p.Y > size.Height * .59f) return character == Character.Lanxi ? Gesture.Tail : Gesture.Toss;
            if (p.Y < focus.Y - size.Height * .095f) return Gesture.Pat;
            if (Math.Abs(p.X - focus.X) > size.Width * .18f) return Gesture.Wave;
            return p.Y < focus.Y + size.Height * .035f ? Gesture.Wink : Gesture.Pout;
        }
        if (original) return OriginalArt.Hit(character, p, size, pose, depth);
        if (character != Character.Bailong) return CompanionHit(p, size, pose, depth, character);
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
            if (x < 64 && y is > 172 and < 350) return Gesture.Wave;
            x += ClimbRig.BodyLeft(pose.Cycle) + 450;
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
            bool left = pose.Side == Wall.Left;
            var local = Layer.Corner(size.Width, size.Height, left).Local(p);
            x = left ? local.X - 449 : 793 - local.X;
            y = local.Y - (left ? 425 : 463);
            if (x > 185 && y is > -40 and < 175) return Gesture.Toss;
            if (y < -185 && (x < -145 || x is > 35 and < 165)) return Gesture.Horn;
            if (x < -136 && y is > -150 and < 105) return Gesture.Ear;
            if (y < -66) return Gesture.Pat;
            if (x > 130 && y < 295) return Gesture.Wave;
            if (y < 30) return Gesture.Wink;
            if (y < 112) return Gesture.Pout;
            if (x < -100 && y < 410) return Gesture.Wings;
            if (x < -55 && y >= 410) return Gesture.Tail;
            if (y < 283) return Gesture.Cuddle;
            return x > 235 ? Gesture.Stretch : Gesture.Yawn;
        }
        if (pose.OnEdge)
        {
            var (s,lift) = Layer.Seat(size.Width,depth);
            x = 532.5f + (p.X - size.Width * .5f) / s;
            y = 1261 + (p.Y - size.Height + lift) / s;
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
