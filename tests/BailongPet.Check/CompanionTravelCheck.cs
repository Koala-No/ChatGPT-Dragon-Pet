using BailongPet;
using System.Drawing.Imaging;

internal static class CompanionTravelCheck
{
    private static readonly Size Size = new(192, 208);

    internal static void Run(string folder, bool original = false)
    {
        Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
        Application.EnableVisualStyles();
        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException);
        var profiles = CharacterProfile.All.Where(p => original || p.Id != Character.Bailong).ToArray();
        var issues = new List<string>();
        using var steps = new Bitmap(8 * Size.Width, profiles.Length * (Size.Height + 12));
        using var props = new Bitmap(7 * Size.Width, profiles.Length * (Size.Height + 36));
        using var walk = Graphics.FromImage(steps);
        using var stage = Graphics.FromImage(props);
        walk.Clear(Color.FromArgb(54, 53, 72));
        stage.Clear(Color.FromArgb(54, 53, 72));
        for (int i = 0; i < profiles.Length; i++)
        {
            var profile = profiles[i];
            using var layer = new Layer(profile.Id, original);
            CheckGround(layer, profile, walk, i * (Size.Height + 12), issues);
            CheckSupport(layer, profile, stage, i * (Size.Height + 36), issues);
        }
        steps.Save(Path.Combine(folder, "任务栏步行.png"), ImageFormat.Png);
        props.Save(Path.Combine(folder, "道具与落脚.png"), ImageFormat.Png);
        CheckWindows(folder, profiles, original, issues);
        if (issues.Count != 0) throw new InvalidOperationException(string.Join(Environment.NewLine, issues));
        Console.WriteLine("任务栏步行、气球接力、云朵承托、滑索、飞艇、骑鲸、乘星、打断与归位通过。");
    }

    private static int Bottom(Bitmap cell)
    {
        for (int y = cell.Height - 1; y >= 0; y--)
            for (int x = 0; x < cell.Width; x++)
                if (cell.GetPixel(x, y).A >= 100) return y + 1;
        throw new InvalidOperationException("姿势整帧透明。");
    }

    private static void CheckGround(Layer layer, CharacterProfile profile, Graphics g, int y, List<string> issues)
    {
        using var cell = new Bitmap(Size.Width, Size.Height, PixelFormat.Format32bppPArgb);
        g.FillRectangle(Brushes.MidnightBlue, 0, y + Size.Height, 8 * Size.Width, 12);
        int[] gaps = new int[8];
        for (int i = 0; i < gaps.Length; i++)
        {
            var pose = Cel.Walk(i < 4 ? Wall.Left : Wall.Right, i % 4);
            layer.Render(pose, cell);
            g.DrawImageUnscaled(cell, i * Size.Width, y);
            gaps[i] = Size.Height - Bottom(cell);
        }
        Console.WriteLine($"{profile.Name} 左右步行鞋底离地像素 {string.Join(' ', gaps)}");
        if (gaps.Max() > 2) issues.Add($"{profile.Name} 的步行姿势在任务栏上方悬空 {gaps.Max()} px。");
    }

    private static int Sample(Circuit route, Leg leg)
        => Enumerable.Range(0, route.Duration / 20).Select(i => i * 20).First(t => route.At(t).Leg == leg);

    private static void CheckSupport(Layer layer, CharacterProfile profile, Graphics g, int y, List<string> issues)
    {
        var area = new Rectangle(0, 0, 1120, 704);
        var monitor = new Perch(new Rectangle(0, 0, area.Width, area.Height + 40), area, 96);
        var home = new Rectangle(464, 270, Size.Width, Size.Height);
        using var pixels = new Bitmap(Size.Width, Size.Height, PixelFormat.Format32bppPArgb);
        using var screen = new Bitmap(monitor.Bounds.Width, monitor.Bounds.Height, PixelFormat.Format32bppPArgb);
        using var flowers = new FlowerTrail(new Random(9));
        void Show(TravelFrame frame, int column)
        {
            EdgeCheck.Render(layer, screen, area, Size, frame, flowers, 0, compact: true);
            var crop = new Rectangle(frame.Location.X, Math.Max(0, frame.Location.Y - 26), Size.Width, Size.Height + 36);
            g.DrawImage(screen, new Rectangle(column * Size.Width, y, crop.Width, crop.Height), crop, GraphicsUnit.Pixel);
        }
        foreach (var wall in new[] { Wall.Left, Wall.Right })
        {
            var path = new Circuit(monitor, home, wall, false, new Random(2), new Journey(Ascent.Balloon, Crossing.Boat, Landing.Safe));
            int column = wall == Wall.Left ? 0 : 2;
            var rise = path.At(Sample(path, Leg.Float) + 820, compact: true);
            var boat = path.At(Sample(path, Leg.Boat) + 780, compact: true);
            Show(rise, column);
            Show(boat, column + 1);
            var hand = rise.Knot!.Value;
            hand.Offset(layer.GripOffset(new Rectangle(rise.Location, Size), wall));
            layer.Render(rise.Pose, pixels);
            if (pixels.GetPixel(hand.X - rise.Location.X, hand.Y - rise.Location.Y).A < 100)
                issues.Add($"{profile.Name} 在{(wall == Wall.Left ? "左" : "右")}墙起飞时，气球绳落在手外。");
            if (wall == Wall.Right) continue;
            int start = Sample(path, Leg.Return);
            int[] samples = [start + 170, (start + 360 + path.Duration) / 2, path.Duration - 1];
            for (int i = 0; i < samples.Length; i++)
            {
                var frame = path.At(samples[i], compact: true);
                Show(frame, 4 + i);
                layer.Render(frame.Pose, pixels);
                var cloud = Cloud.Bounds(new Rectangle(frame.Location, Size), area, compact: true);
                if (frame.Location.Y + Bottom(pixels) <= cloud.Top ||
                    (frame.Location.Y < area.Bottom - Size.Height && frame.Cloud != 1))
                    issues.Add($"{profile.Name} 返回原位时，鞋底与云朵分离。");
            }
        }
        layer.Render(Cel.Neutral, pixels);
        int line = Bottom(pixels);
        var motion = new Motion();
        motion.React(Gesture.Pat, 0);
        foreach (int ms in new[] { 0, 150, 960, 1200 })
        {
            layer.Render(motion.Step(ms).pose, pixels);
            if (Math.Abs(Bottom(pixels) - line) > 2)
                issues.Add($"{profile.Name} 回到云上后，摸头或眨眼时脚底发生跳变。");
        }
    }

    private static void CheckWindows(string folder, CharacterProfile[] profiles, bool original, List<string> issues)
    {
        var area = Screen.PrimaryScreen!.WorkingArea;
        string file = Path.Combine(folder, "companion-travel.json");
        new Preferences
        {
            Character = profiles[0].Id, Feet = new Point(area.Left + area.Width / 2, area.Bottom - 140),
            Quiet = true, FullProps = false, AutoUpdate = false, Original = original
        }.Save(file);
        using var recall = new EventWaitHandle(false, EventResetMode.AutoReset);
        using var quit = new EventWaitHandle(false, EventResetMode.AutoReset);
        using var configure = new EventWaitHandle(false, EventResetMode.AutoReset);
        using var tour = new EventWaitHandle(false, EventResetMode.AutoReset);
        using var skins = new EventWaitHandle(false, EventResetMode.AutoReset);
        using var pet = new Companion(recall, quit, configure, tour, skins, file);
        pet.Show();
        Application.DoEvents();
        var home = pet.Bounds;
        Rectangle Prop() => pet.OwnedForms.OfType<Scenery>().Single(s => s.Visible).Bounds;
        var cloud = Prop();
        foreach (var profile in profiles)
        {
            pet.SetCharacter(profile.Id);
            pet.StartCircuit(journey: new Journey(Ascent.Balloon, Crossing.Zipline, Landing.Safe));
            var route = pet.ActiveCircuit;
            int reach = Sample(route, Leg.Reach);
            int take = Enumerable.Range(reach, route.Duration - reach).First(t => route.At(t).Pose.InAir);
            pet.AdvanceCircuit(take - 1, take - 1);
            var before = Prop();
            pet.AdvanceCircuit(take, take);
            var after = Prop();
            int jump = Math.Max(Math.Abs(after.Left - before.Left), Math.Abs(after.Top - before.Top));
            Console.WriteLine($"{profile.Name} 接气球的相邻两帧偏移 {jump} px");
            if (jump > 2) issues.Add($"{profile.Name} 接气球时跳变 {jump} px。");
            int ride = Sample(route, Leg.Ride) + 650;
            pet.AdvanceCircuit(ride, ride);
            var rope = Prop();
            if (rope.Left != area.Left || rope.Right != area.Right || rope.Top != area.Top)
                issues.Add($"{profile.Name} 在精简模式下滑索未覆盖整个工作区。");
            pet.React(Gesture.Pat);
            if (pet.Bounds != home || Prop() != cloud)
                issues.Add($"{profile.Name} 互动打断滑索后未恢复脚下的云。");
            pet.StartCircuit(automatic: true, journey: new Journey(Ascent.Balloon, Crossing.Boat, Landing.Safe));
            int boat = Sample(pet.ActiveCircuit, Leg.Boat) + 550;
            pet.AdvanceCircuit(boat, boat);
            if (pet.OwnedForms.OfType<Scenery>().Any(s => s.Visible))
                issues.Add($"{profile.Name} 上艇后仍保留旧道具。");
            pet.StopActivity();
            if (pet.Bounds != home || Prop() != cloud || Preferences.Load(file).Character != profile.Id)
                issues.Add($"{profile.Name} 停止绕屏后未恢复原位或角色选择。");
            if (Journey.MountFor(profile.Id) is not Crossing mount) continue;
            pet.StartCircuit(journey: new Journey(Ascent.Mount, mount, Landing.Safe));
            var mountedTour = pet.ActiveCircuit;
            int midway = Sample(mountedTour, Leg.Descend) / 2;
            pet.AdvanceCircuit(midway, midway);
            if (!mountedTour.At(midway).Pose.Mounted || pet.Bounds.Location != mountedTour.At(midway).Location ||
                pet.OwnedForms.OfType<Scenery>().Any(s => s.Visible))
                issues.Add($"{profile.Name} 骑乘位置或道具清理异常。");
            pet.StopActivity();
            if (pet.Bounds != home || Prop() != cloud)
                issues.Add($"{profile.Name} 停止骑乘后未恢复原位与云朵。");
        }
        pet.Close();
    }
}
