using System.Text.Json;

namespace BailongPet;

internal static class Program
{
    [STAThread]
    private static void Main(string[] args)
    {
        const string name = @"Local\BailongPet.v1.";
        using var exit = new EventWaitHandle(false, EventResetMode.AutoReset, name + "Quit");
        if (args is ["--exit"]) { exit.Set(); return; }
        using var recall = new EventWaitHandle(false, EventResetMode.AutoReset, name + "Show");
        using var settings = new EventWaitHandle(false, EventResetMode.AutoReset, name + "Settings");
        using var tour = new EventWaitHandle(false, EventResetMode.AutoReset, name + "Tour");
        using var singleton = new Mutex(true, name + "Instance", out bool first);
        bool delayed = args is [Startup.DelayedArgument];
        if (args is ["--settings"]) settings.Set();
        else if (args is ["--tour"]) tour.Set();
        else if (!first && !delayed) recall.Set();
        if (!first) return;
        if (delayed && !Startup.WaitForDesktop(exit, recall, settings, tour)) return;
        ApplicationConfiguration.Initialize();
        ShellPopup.UseSystemColors();
        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException);
        string data = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "BailongPet");
        using var pet = new Companion(recall, exit, settings, tour, Path.Combine(data, "settings.json"));
        Application.Run(pet);
    }
}

internal sealed class Preferences
{
    public Point? Feet { get; set; }
    public bool Seated { get; set; }
    public int Percent { get; set; } = 100;
    internal static readonly int[] Rates = [15, 30, 60, 90, 120];
    public int Fps { get; set; } = 60;
    public bool Follow { get; set; } = true;
    public bool Wander { get; set; }
    public bool AutoTour { get; set; } = true;
    public bool Flowers { get; set; } = true;
    public bool ShowCodex { get; set; }
    public bool ShowDeepSeek { get; set; }
    public bool ShowBadge { get; set; } = true;
    public bool AutoUpdate { get; set; } = true;
    public bool FallOnDescent { get; set; } = true;
    public bool AlwaysOnTop { get; set; } = true;
    public bool Quiet { get; set; } = !SystemInformation.IsMenuAnimationEnabled;

    public static Preferences Load(string path)
    {
        if (!File.Exists(path)) return new Preferences();
        var prefs = JsonSerializer.Deserialize<Preferences>(File.ReadAllBytes(path))
                          ?? throw new InvalidDataException(path);
        if (prefs.Percent is < 60 or > 200) throw new InvalidDataException("尺寸必须在 60% 到 200% 之间。");
        if (!Rates.Contains(prefs.Fps)) throw new InvalidDataException("请选择 15、30、60、90 或 120 FPS。");
        return prefs;
    }

    public void Save(string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllBytes(path + ".tmp", JsonSerializer.SerializeToUtf8Bytes(this));
        File.Move(path + ".tmp", path, overwrite: true);
    }
}
