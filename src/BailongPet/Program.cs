using System.Text.Json;
using System.Text.Json.Serialization;

namespace BailongPet;

internal static class Program
{
#if STATION_PREVIEW
    internal static readonly bool Preview = true;
    private const string InstanceName = @"Local\BailongPet.StationPreview.v1.";
    private const string? Channel = "StationPreview";
    internal static string DataDirectory => Path.Combine(AppContext.BaseDirectory,"UserData");
#else
    internal static readonly bool Preview = false;
    private const string InstanceName = @"Local\BailongPet.v1.";
    private const string? Channel = null;
    internal static string DataDirectory => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"BailongPet");
#endif
    internal enum Launch { Show, Exit, Settings, Tour, Skins, Xiaoyun, Xiaoxing, Delayed, Station, Inbox }

    internal static Launch? ParseCommand(string[] args) => args switch
    {
        [] => Preview ? Launch.Station : Launch.Show,
        ["--station"] => Launch.Station,
        ["--inbox"] => Launch.Inbox,
        ["--exit"] => Launch.Exit,
        ["--settings"] => Launch.Settings,
        ["--tour"] => Launch.Tour,
        ["--skins"] => Launch.Skins,
        ["--sticker", "xiaoyun"] => Launch.Xiaoyun,
        ["--sticker", "xiaoxing"] => Launch.Xiaoxing,
        [Startup.DelayedArgument] => Launch.Delayed,
        _ => null
    };

    [STAThread]
    private static int Main(string[] args)
    {
        if (args.Length!=0 && Console.IsErrorRedirected)
            Console.SetError(new StreamWriter(Console.OpenStandardError(),new System.Text.UTF8Encoding(false)) { AutoFlush=true });
        if (args is ["--notify", ..]) return CloudPipe.Send(args,Channel);
        if (ParseCommand(args) is not Launch command)
        {
            Console.Error.WriteLine("参数无效。可用 --station、--inbox、--notify、--settings、--skins、--tour、--sticker xiaoyun、--sticker xiaoxing 或 --exit。");
            return 2;
        }

        const string name = InstanceName;
        static EventWaitHandle Signal(string suffix) => new(false, EventResetMode.AutoReset, name + suffix);
        using var exit = Signal("Quit");
        if (command == Launch.Exit) { exit.Set(); return 0; }
        // Keep each event alive from before the mutex race until the UI thread exits.
        using var recall = Signal("Show");
        using var settings = Signal("Settings");
        using var tour = Signal("Tour");
        using var skins = Signal("Skins");
        using var xiaoyun = Signal("Xiaoyun");
        using var xiaoxing = Signal("Xiaoxing");
        using var station = Signal("Station");
        using var inbox = Signal("Inbox");
        using var singleton = new Mutex(true, name + "Instance", out bool first);
        switch (command)
        {
            case Launch.Show when !first: recall.Set(); break;
            case Launch.Settings: settings.Set(); break;
            case Launch.Tour: tour.Set(); break;
            case Launch.Skins: skins.Set(); break;
            case Launch.Xiaoyun: xiaoyun.Set(); break;
            case Launch.Xiaoxing: xiaoxing.Set(); break;
            case Launch.Station: station.Set(); break;
            case Launch.Inbox: inbox.Set(); break;
        }
        if (!first) return 0;
        if (command == Launch.Delayed && !Startup.WaitForDesktop(exit, recall, settings, tour, skins, xiaoyun, xiaoxing, station, inbox))
            return 0;
        ApplicationConfiguration.Initialize();
        ShellPopup.UseSystemColors();
        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException);
        using var pet = new Companion(recall,exit,settings,tour,skins,
            Path.Combine(DataDirectory,"settings.json"),xiaoyun,xiaoxing,station,inbox);
        pet.Shown += (_,_) => pet.ListenForLetters(Channel);
        Application.Run(pet);
        return 0;
    }
}

internal sealed class Preferences
{
    public StationBackdrop Scene { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public StationPage Home { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool MuteMail { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool HideMail { get; set; }
    public bool HideInFullScreen { get; set; } = true;
    [JsonPropertyName("Naiwa")]
    public StickerPrefs Xiaoyun { get; set; } = new();
    [JsonPropertyName("Nailoong")]
    public StickerPrefs Xiaoxing { get; set; } = new();
    public Character Character { get; set; } = Character.Bailong;
    public bool Original { get; set; }
    public SkinTargets FollowSkin { get; set; }
    public SkinSource SkinSource { get; set; }
    internal CharacterProfile Profile => CharacterProfile.All[(int)Character];
    internal SkinProfile DesktopSkin => Profile.SkinFor(Original);
    internal SkinProfile Skin => DesktopSkin;
    public Point? Feet { get; set; }
    public bool Seated { get; set; }
    public int Percent { get; set; } = 100;
    internal static readonly int[] Rates = [15, 30, 60, 90, 120];
    public int Fps { get; set; } = 60;
    public bool Follow { get; set; } = true;
    public bool Wander { get; set; }
    public bool AutoTour { get; set; } = true;
    public bool Flowers { get; set; } = true;
    public bool FullProps { get; set; }
    public bool ShowCodex { get; set; }
    public bool ShowDeepSeek { get; set; }
    public bool ShowAntigravity { get; set; }
    public bool ShowBadge { get; set; } = true;
    public bool AutoUpdate { get; set; } = true;
    public bool FallOnDescent { get; set; } = true;
    public bool AlwaysOnTop { get; set; } = true;
    public bool Quiet { get; set; } = !SystemInformation.IsMenuAnimationEnabled;

    // Stable reply IDs only. Browsing, names, messages and paths stay out of the collection.
    [JsonInclude, JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    [JsonConverter(typeof(ReplyMaskConverter))]
    public ushort ReplyMask { get; private set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool TicketKept { get; set; }

    internal bool HasReply(int index) => (ReplyMask & ReplyBit(index)) != 0;

    internal bool SetReply(int index, bool favorite)
    {
        int bit = ReplyBit(index);
        int next = favorite ? ReplyMask | bit : ReplyMask & ~bit;
        if (next == ReplyMask) return false;
        ReplyMask = (ushort)next;
        return true;
    }

    private static int ReplyBit(int index) => index is >= 0 and < 16
        ? 1 << index : throw new ArgumentOutOfRangeException(nameof(index));

    // Ignore only a damaged optional collection. Other preferences keep their usual validation.
    private sealed class ReplyMaskConverter : JsonConverter<ushort>
    {
        public override ushort Read(ref Utf8JsonReader reader, Type type, JsonSerializerOptions options)
        {
            if (reader.TokenType == JsonTokenType.Number && reader.TryGetUInt16(out var mask)) return mask;
            reader.Skip();
            return 0;
        }

        public override void Write(Utf8JsonWriter writer, ushort mask, JsonSerializerOptions options) =>
            writer.WriteNumberValue(mask);
    }

    public static Preferences Load(string path)
    {
        if (!File.Exists(path)) return new Preferences();
        var prefs = JsonSerializer.Deserialize<Preferences>(File.ReadAllBytes(path))
                          ?? throw new InvalidDataException(path);
        if (!Enum.IsDefined(prefs.Character)) throw new InvalidDataException("未知的桌宠角色。");
        if (!Enum.IsDefined(prefs.Scene)) throw new InvalidDataException("未知的小站场景。");
        if (!Enum.IsDefined(prefs.Home)) throw new InvalidDataException("未知的小站首页。");
        if (!Enum.IsDefined(prefs.SkinSource)) throw new InvalidDataException("未知的应用皮肤。");
        if (prefs.SkinSource == SkinSource.Legacy) prefs.SkinSource = SkinSource.FollowCharacter;
        if ((prefs.FollowSkin & ~SkinTargets.All) != 0) throw new InvalidDataException("未知的皮肤联动目标。");
        if (prefs.Percent is < 60 or > 200) throw new InvalidDataException("尺寸必须在 60% 到 200% 之间。");
        if (!Rates.Contains(prefs.Fps)) throw new InvalidDataException("请选择 15、30、60、90 或 120 FPS。");
        StickerPrefs.Validate(prefs.Xiaoyun, StickerId.Xiaoyun);
        StickerPrefs.Validate(prefs.Xiaoxing, StickerId.Xiaoxing);
        return prefs;
    }

    private bool warnedReadOnly;

    public void Save(string path)
    {
        try { WriteSettings(path); }
        catch (Exception ex) when (Program.Preview && ex is IOException or UnauthorizedAccessException)
        {
            if (warnedReadOnly) return;
            warnedReadOnly=true;
            MessageBox.Show("小站无法写入旁边的 UserData 文件夹，本次更改暂存在内存中。请把试用包解压到可写位置再启动。"+
                Environment.NewLine+ex.Message,"设置未保存",MessageBoxButtons.OK,MessageBoxIcon.Information);
        }
    }

    private void WriteSettings(string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllBytes(path + ".tmp", JsonSerializer.SerializeToUtf8Bytes(this));
        File.Move(path + ".tmp", path, overwrite: true);
    }
}
