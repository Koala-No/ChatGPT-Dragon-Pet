namespace BailongPet;

internal sealed class IdleRepertoire(Random random)
{
    private static readonly Gesture[] Gentle =
        [Gesture.Cuddle, Gesture.Ear, Gesture.Yawn, Gesture.Stretch, Gesture.Tail, Gesture.Pat];
    private static readonly Gesture[] Playful =
        [Gesture.Wink, Gesture.Toss, Gesture.Laugh, Gesture.Wings, Gesture.Peek];
    private static readonly Act[] Standing = [Act.Inspect, Act.Wait, Act.Think];
    private Gesture? previous;
    private bool activeLastTime;
    internal long NextAt { get; private set; }

    internal void Rest(long now) => NextAt = now + random.Next(12_000, 24_000);

    internal Cel Start(Motion motion, long now, bool seated, int left)
    {
        // Full-body clips keep their standing silhouette. Seated reactions use
        // the current taskbar or corner atlas through Companion.Pose.
        if (!seated && previous.HasValue && random.Next(4) == 0)
        {
            var clip = Standing[random.Next(Standing.Length)];
            previous = null;
            activeLastTime = false;
            Rest(now);
            motion.Play(clip, now, left);
            return new Cel((int)clip, 0);
        }

        int mood = activeLastTime ? 0 : random.Next(12);
        Gesture next;
        if (mood == 11 && previous != Gesture.Yawn)
            next = Gesture.Nap;
        else if (mood is 9 or 10)
            next = Playful[random.Next(Playful.Length)];
        else
        {
            // Draw from the remaining slots in one pass, grouping naps with yawns.
            int skip = previous is Gesture last ? Array.IndexOf(Gentle, last == Gesture.Nap ? Gesture.Yawn : last) : -1;
            int index = random.Next(Gentle.Length - (skip >= 0 ? 1 : 0));
            next = Gentle[skip >= 0 && index >= skip ? index + 1 : index];
        }
        previous = next;
        activeLastTime = next == Gesture.Nap || Array.IndexOf(Playful, next) >= 0;
        NextAt = now + (next == Gesture.Nap ? random.Next(32_000, 48_000) :
            activeLastTime ? random.Next(21_000, 34_000) : random.Next(12_000, 26_000));
        return motion.React(next, now);
    }
}
