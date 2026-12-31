namespace BailongPet;

// Y is measured relative to the body. Release moves a free limb away from the wall,
// Roll rotates it around the contact point. The planted toe stays in world space.
internal readonly record struct Hold(float Y, float Release, float Roll = 0);

internal readonly record struct ClimbCycle(float Pitch, float Lift, float Phase, bool MovingNear, float Panic = 0)
{
    public static float Scale(int height) => height * (.83f / 600);
    // Both boots are less than one shoe height apart at the transfer.
    // Motion and planted contacts use the same stride even on a short last section.
    private const float Stride = 34;
    public const int UpMs = 252, DownMs = 238;
    public static int Steps(int rise, int height) =>
        Math.Max(1, (int)Math.Ceiling(Math.Abs(rise) / (Stride * Scale(height))));

    public static (int top, ClimbCycle cycle) Sample(int from, int to, int height, double progress)
    {
        int steps = Steps(from - to, height);
        int index = Math.Min(steps - 1, (int)(progress * steps));
        float phase = (float)(progress * steps - index);
        float distance = (float)(from - to) / steps;
        // Hang back while the leading limb searches, then transfer the weight.
        float push = .28f * phase + .72f * Ease(phase, distance > 0 ? .22f : .32f, .98f);
        int top = from - (int)Math.Round(distance * (index + push));
        float scale = Scale(height);
        float lift = (from - top - index * distance) / scale;
        return (top, new ClimbCycle(distance / scale, lift, phase, (index & 1) == 0));
    }

    private static float Ease(float t, float from, float to)
    {
        t = Math.Clamp((t - from) / (to - from), 0, 1);
        return t * t * (3 - 2 * t);
    }

    public Hold Contact(bool near, bool foot)
    {
        bool moving = foot ? near == MovingNear : near != MovingNear;
        var hold = moving ? Swing(foot) : new Hold(Lift - Pitch * .5f, 0);
        if (Panic == 0) return hold;

        var stretch = foot ? near ? new Hold(18, .84f, 35) : new Hold(-28, .35f, 11)
                           : near ? new Hold(-14, .18f, -15) : new Hold(-44, .54f, -12);
        float blend = Ease(Panic, 0, 1);
        return new Hold(float.Lerp(hold.Y, stretch.Y, blend), float.Lerp(hold.Release, stretch.Release, blend),
            float.Lerp(hold.Roll, stretch.Roll, blend));
    }

    private Hold Swing(bool foot)
    {
        bool up = Pitch > 0;
        // Opposite hand and foot move together. The hand leads on ascent and
        // the toe reaches down first on descent. Both grips overlap at transfer.
        var (start, end) = up ? foot ? (.10f, .83f) : (.01f, .64f)
                              : foot ? (.02f, .72f) : (.17f, .91f);
        float t = Math.Clamp((Phase - start) / (end - start), 0, 1);
        float y = Lift + Pitch * (.5f - 2 * Ease(t, 0, 1));
        float turn = up ? .48f : .52f;
        float release = Ease(t, 0, turn) * (1 - Ease(t, turn, 1));
        if (!foot) return new Hold(y, release, release * (up ? -15 : 18));

        // Peel the heel, fold the ankle as the foot passes the standing leg,
        // then extend the toes and settle onto the new hold.
        float roll = up
            ? -13 * Ease(t, 0, .18f) + 47 * Ease(t, .12f, .49f) - 40 * Ease(t, .52f, .87f) + 6 * Ease(t, .87f, 1)
            : 50 * Ease(t, 0, .43f) - 57 * Ease(t, .54f, .94f) + 7 * Ease(t, .94f, 1);
        return new Hold(y, release, roll);
    }
}
