using BailongPet;

internal static class IdleCheck
{
    public static void Run()
    {
        var schedule = new ActivitySchedule(new Random(7));
        var prefs = new Preferences { Wander = true, AutoTour = true, Quiet = false };
        schedule.Reset(0);
        if (schedule.Next(200_000,prefs) != Automatic.Tour)
            throw new InvalidOperationException("Overdue travel was lost.");
        schedule.Interact(200_000);
        if (schedule.Next(200_001,prefs) != Automatic.None)
            throw new InvalidOperationException("Pending travel preempted a hand-picked action.");
        prefs.Quiet = true;
        if (schedule.Next(600_000,prefs) != Automatic.None)
            throw new InvalidOperationException("A quiet pet started a new automatic action.");
        prefs.Quiet = false;
        schedule.Reset(600_000);
        if (schedule.Next(600_001,prefs) != Automatic.None)
            throw new InvalidOperationException("Showing a hidden window replayed old timers.");
        prefs.AutoTour = false;
        if (schedule.Next(690_000,prefs) != Automatic.Walk)
            throw new InvalidOperationException("Walking did not resume.");
        if (schedule.Next(690_001,prefs) != Automatic.None)
            throw new InvalidOperationException("A walk immediately chained another overdue activity.");
        var idle = new IdleRepertoire(new Random(31));
        var motion = new Motion();
        long now = 0;
        idle.Rest(now);
        var seen = new HashSet<Cel>();
        Cel? previous = null;
        bool previousPlayful = false;
        int naps = 0;
        for (int i = 0; i < 240; i++)
        {
            now = idle.NextAt;
            bool seated = i % 2 == 0;
            var side = i % 4 == 0 ? Wall.Left : Wall.None;
            var first = idle.Start(motion, now, seated, 350);
            var sample = motion.Step(now + 250).pose;
            if (motion.Walking || (seated && (!first.AtTaskbar(side).OnEdge || !sample.AtTaskbar(side).OnEdge)))
                throw new InvalidOperationException("待机动作改变了坐姿或位置。");
            if (sample == previous) throw new InvalidOperationException($"连续重复动作 {sample}");
            bool playful = sample.Reacting && (Gesture)sample.Column is
                Gesture.Wink or Gesture.Toss or Gesture.Peek or Gesture.Wings or Gesture.Laugh;
            if (playful && previousPlayful) throw new InvalidOperationException("连续播放了两个活泼动作。");
            seen.Add(sample);
            previous = sample;
            previousPlayful = playful;
            var later = motion.Step(now + 1800).pose;
            bool nap = later == Cel.Expression(Gesture.Nap);
            if (nap) naps++;
            if (idle.NextAt - now < (nap ? 32_000 : playful ? 21_000 : 12_000))
                throw new InvalidOperationException("待机动作间隔过短。");
            if (motion.Busy) motion.Step(now + 5500);
            if (motion.Busy) throw new InvalidOperationException("待机动作未收尾。");
        }
        if (naps == 0 || !seen.Contains(new Cel((int)Act.Inspect, 1)) ||
            !new[] { Gesture.Cuddle, Gesture.Ear, Gesture.Yawn, Gesture.Stretch, Gesture.Wink }
                .All(gesture => seen.Contains(Cel.Expression(gesture))))
            throw new InvalidOperationException("待机动作种类缺失。");
        Console.WriteLine($"Standing and seated idle sequence: {seen.Count} distinct poses, {naps} naps, no consecutive repeats.");
    }
}
