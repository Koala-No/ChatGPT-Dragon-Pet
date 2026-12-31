using BailongPet;
using System.Drawing.Imaging;
using System.Text.Json;

internal static class SkinSyncCheck
{
    private static SkinProfile Skin(Character character, bool original = false) =>
        CharacterProfile.All[(int)character].SkinFor(original);

    internal static async Task Relay(string folder)
    {
        var local = Path.Combine(folder, "Local");
        var plugins = Path.Combine(folder, "Plugins");
        var relay = new SkinRelay(local, plugins);
        string sync = Path.Combine(local, "BailongPet", "theme-sync.json");
        var both = SkinTargets.DeepSeek | SkinTargets.Antigravity;
        var first = relay.Send(Skin(Character.Lanxi), both, SkinTargets.None);
        var second = relay.Send(Skin(Character.Douya), both, both);
        foreach (var result in await Task.WhenAll(first,second))
            if (!result.Success) throw new InvalidOperationException(result.Message);
        void CheckLink(string key)
        {
            using var link = JsonDocument.Parse(File.ReadAllBytes(sync));
            if (!link.RootElement.GetProperty("enabled").GetBoolean() ||
                link.RootElement.GetProperty("skin").GetString() != key)
                throw new InvalidOperationException($"DeepSeek Harness 联动文件未切换到 {key}");
            foreach (var mode in new[]{"dark","light"})
            {
                string path = Path.Combine(plugins, "koala-companions", "themes", $"follow-{mode}.json");
                using var json = JsonDocument.Parse(File.ReadAllBytes(path));
                var home = json.RootElement.GetProperty("wallpapers").GetProperty("home");
                if (home.GetProperty("src").GetString() != $"assets/{key}-home.svg")
                    throw new InvalidOperationException($"跟随桌宠 {mode} 预设未切换到 {key}");
            }
        }
        CheckLink("douya");
        var original = await relay.Send(Skin(Character.Liuguang, true), both, both);
        if (!original.Success) throw new InvalidOperationException(original.Message);
        CheckLink("liuguang-original");
        var resultOff = await relay.Send(Skin(Character.Douya),SkinTargets.None,both);
        using var off = JsonDocument.Parse(File.ReadAllBytes(sync));
        if (!resultOff.Success || off.RootElement.GetProperty("enabled").GetBoolean())
            throw new InvalidOperationException("关闭皮肤同步后仍在跟随");
        var missing = await relay.Send(Skin(Character.Douya),SkinTargets.Doubao,SkinTargets.None);
        if (missing.Success || !missing.Message.Contains("豆包"))
            throw new InvalidOperationException("缺少主题文件时应提示安装");
        Console.WriteLine("Skin relay: ordering, follow light/dark, on/off and missing package guidance OK.");
    }

    internal static void Run(string folder)
    {
        Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
        Application.EnableVisualStyles();
        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException);

        string settings = Path.Combine(folder,"skin-settings.json");
        File.WriteAllText(settings,"""{"Character":"Bailong","FollowSkin":"Codex, DeepSeek"}""");
        var prefs = Preferences.Load(settings);
        var sent = new List<(SkinProfile, SkinTargets)>();
        var first = new TaskCompletionSource<string>();
        using var window = new SkinSyncWindow(prefs,
            (profile,targets) =>
            {
                sent.Add((profile,targets));
                return sent.Count == 1 ? first.Task : Task.FromResult(targets == SkinTargets.None ? "已关闭同步" : "已同步");
            }) { ShowInTaskbar=false, Opacity=0 };
        window.Show();
        Application.DoEvents();

        var buttons = window.Controls.OfType<RadioButton>().ToArray();
        var proportions = window.Controls["Proportions"]!;
        var original = (RadioButton)proportions.Controls["Original"]!;
        var chibi = (RadioButton)proportions.Controls["Chibi"]!;
        var apps = window.Controls.OfType<CheckBox>().ToArray();
        var apply = (Button)window.Controls["ApplySync"]!;
        var status = window.Controls["SyncStatus"]!;
        var hint = window.Controls["DoubaoHint"]!;
        if (buttons.Length != CharacterProfile.All.Length || buttons.Single(b => b.Checked).Name != "Bailong" ||
            apps.Length != 4 || !apps.Single(a => a.Name == "Codex").Checked ||
            apps.Count(a => a.Checked) != 2 || window.AcceptButton != apply || hint.Visible ||
            !chibi.Checked || original.Checked || !window.DisplayRectangle.Contains(proportions.Bounds))
            throw new InvalidOperationException("同步面板的初始角色、应用或键盘操作有误。");
        foreach (var control in buttons.Cast<Control>().Concat(apps).Append(apply))
            if (!window.DisplayRectangle.Contains(control.Bounds) || !control.CanSelect)
                throw new InvalidOperationException($"同步选项超出可用区域或不能选择：{control.Name}");

        buttons.Single(b => b.Name == "Lanxi").PerformClick();
        apps.Single(a => a.Name == "Antigravity").Checked = true;
        apps.Single(a => a.Name == "Doubao").Checked = true;
        if (!hint.Visible || hint.Bottom > status.Top ||
            TextRenderer.MeasureText(hint.Text,hint.Font).Width > hint.Width)
            throw new InvalidOperationException("豆包首次启动提示显示不完整。");
        if (sent.Count != 0 || !buttons.Single(b => b.Checked).TabStop)
            throw new InvalidOperationException("应用前已发送同步请求，或键盘焦点无法进入角色组。");

        void Snapshot(string file)
        {
            using var snapshot = new Bitmap(window.Width,window.Height);
            window.DrawToBitmap(snapshot,new Rectangle(Point.Empty,snapshot.Size));
            var corner = window.PointToScreen(Point.Empty)-new Size(window.Location);
            using var client = snapshot.Clone(new Rectangle(corner,window.ClientSize),PixelFormat.Format32bppArgb);
            client.Save(Path.Combine(folder,file),ImageFormat.Png);
        }
        Snapshot("sync.png");

        apply.PerformClick();
        buttons.Single(b => b.Name == "Douya").PerformClick();
        var description = window.Controls["SyncDescription"]!;
        if (!description.Text.Contains("一起换肤") || TextRenderer.MeasureText(description.Text,description.Font).Width > description.Width)
            throw new InvalidOperationException("选择同步角色时缺少可见说明。");
        Snapshot("douya.png");
        apply.PerformClick();
        window.UpdateSelection(new Preferences { Character = Character.Liuguang });
        foreach (var app in apps) app.Checked = false;
        apply.PerformClick();
        first.SetResult("先前的请求");
        Application.DoEvents();
        if (hint.Visible || sent.Count != 3 || sent[0] != (Skin(Character.Lanxi),SkinTargets.All)
            || sent[1] != (Skin(Character.Douya),SkinTargets.All) ||
            sent[2] != (Skin(Character.Liuguang),SkinTargets.None) || status.Text != "已关闭同步")
            throw new InvalidOperationException("应用同步时角色、勾选项或结果提示没有跟随最近一次操作。");
        original.PerformClick();
        if (!original.Checked || chibi.Checked || buttons.Single(b => b.Checked).Name != "Liuguang" ||
            !buttons.Single(b => b.Checked).AccessibleName!.Contains("原画比例") || apps.Any(a => a.Checked) ||
            !status.Text.Contains("琉光·原画") || sent.Count != 3 || prefs.Original)
            throw new InvalidOperationException("预览原画时更改了已存设置、角色或联动选择。");
        foreach (var option in new[] { chibi, original })
            if (!proportions.ClientRectangle.Contains(option.Bounds) || !option.CanSelect ||
                TextRenderer.MeasureText(option.Text,option.Font).Width > option.Width)
                throw new InvalidOperationException($"比例按钮缺少显示或操作空间：{option.Text}");
        apps.Single(a => a.Name == "DeepSeek").Checked = true;
        Snapshot("original.png");
        apply.PerformClick();
        if (sent.Count != 4 || sent[^1] != (Skin(Character.Liuguang,true),SkinTargets.DeepSeek))
            throw new InvalidOperationException("同步时未使用选中的原画主题。");
        window.UpdateSelection(new Preferences { Character = Character.Douya });
        if (!chibi.Checked || original.Checked || buttons.Single(b => b.Checked).Name != "Douya" ||
            !buttons.Single(b => b.Checked).AccessibleName!.Contains("Q 版"))
            throw new InvalidOperationException("外部角色切换后未同步预览比例。");
        Console.WriteLine($"同步皮肤 · {window.DeviceDpi} DPI · {window.ClientSize} · 两种比例预览、应用与关闭成功");
        window.Close();
        CheckActivePet(settings);
    }

    private static void CheckActivePet(string settings)
    {
        new Preferences { Character = Character.Lanxi, Original = true, AutoUpdate = false, Quiet = true }.Save(settings);
        using var recall = new EventWaitHandle(false, EventResetMode.AutoReset);
        using var quit = new EventWaitHandle(false, EventResetMode.AutoReset);
        using var configure = new EventWaitHandle(false, EventResetMode.AutoReset);
        using var tour = new EventWaitHandle(false, EventResetMode.AutoReset);
        using var skins = new EventWaitHandle(false, EventResetMode.AutoReset);
        using var pet = new Companion(recall,quit,configure,tour,skins,settings);
        pet.Show();
        pet.StartCircuit(journey:default(Journey));
        var active = pet.ActiveCircuit;
        pet.ShowSkinSync();
        var panel = Application.OpenForms.OfType<SkinSyncWindow>().Single();
        if (panel.Controls.OfType<CheckBox>().Any(b => b.Checked))
            throw new InvalidOperationException("隔离测试的应用同步应默认关闭。");
        ((RadioButton)panel.Controls["Lanxi"]!).PerformClick();
        ((Button)panel.Controls["ApplySync"]!).PerformClick();
        var saved = Preferences.Load(settings);
        if (saved.Skin != Skin(Character.Lanxi,true) || saved.Character != Character.Lanxi || !saved.Original ||
            active != pet.ActiveCircuit || !((RadioButton)panel.Controls["Proportions"]!.Controls["Original"]!).Checked)
            throw new InvalidOperationException("应用当前角色应保留原画比例和进行中的动作。");
        pet.SetCharacter(Character.Lanxi);
        if (Preferences.Load(settings).Skin != Skin(Character.Lanxi,true) ||
            !((RadioButton)panel.Controls["Lanxi"]!).Checked || active != pet.ActiveCircuit)
            throw new InvalidOperationException("重选当前角色时应延续当前动作。");
        pet.SetCharacter(Character.Douya);
        if (Preferences.Load(settings).Skin.Key != "douya-original")
            throw new InvalidOperationException("切换桌宠时未沿用原画比例。");
        ((RadioButton)panel.Controls["Proportions"]!.Controls["Chibi"]!).PerformClick();
        ((Button)panel.Controls["ApplySync"]!).PerformClick();
        if (Preferences.Load(settings).Skin != Skin(Character.Douya))
            throw new InvalidOperationException("同角色切回 Q 版后未保存新比例。");
        panel.Close();
        pet.Close();
    }
}
