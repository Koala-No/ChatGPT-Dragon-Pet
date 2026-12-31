using System.ComponentModel;
using System.Diagnostics;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace BailongPet;

[Flags, JsonConverter(typeof(JsonStringEnumConverter<SkinTargets>))]
internal enum SkinTargets
{
    None = 0, Codex = 1, DeepSeek = 2, Antigravity = 4, Doubao = 8,
    All = Codex | DeepSeek | Antigravity | Doubao
}

internal sealed partial class Companion
{
    private SkinSyncWindow? skinWindow;
    private readonly SkinRelay relay = new();
    private Task<SkinResult>? pendingSkin;

    internal void ShowSkinSync()
    {
        if (skinWindow == null)
        {
            skinWindow = new SkinSyncWindow(prefs, ApplySkin, ChangeDesktop);
            skinWindow.FormClosed += (_, _) => skinWindow = null;
        }
        ShowEditor(skinWindow);
    }

    private async Task<string> ApplySkin(SkinProfile profile, SkinTargets enabled)
    {
        if (Program.Preview) return "试用版只预览外观。";
        var previous = prefs.FollowSkin;
        prefs.FollowSkin = enabled;
        SelectSkin(profile);
        pendingSkin = relay.Send(profile, enabled, previous);
        return (await pendingSkin).Message;
    }

    private async void SyncSkin()
    {
        skinWindow?.UpdateSelection(prefs);
        if (Program.Preview || prefs.FollowSkin == SkinTargets.None) return;
        var change = pendingSkin = relay.Send(prefs.Skin, prefs.FollowSkin, prefs.FollowSkin);
        var result = await change;
        if (!IsDisposed && change == pendingSkin && !result.Success)
            Notify("皮肤同步", result.Message, ToolTipIcon.Warning, ShowSkinSync);
    }
}

internal readonly record struct SkinResult(bool Success, string Message);

// Files and helpers run only in response to an explicit choice. Concurrent
// targets are independent, but a later selection must finish last.
internal sealed class SkinRelay
{
    private readonly string local;
    private readonly string plugins;
    private readonly SemaphoreSlim queue = new(1, 1);

    public SkinRelay() : this(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".gemini", "config", "plugins")) { }
    internal SkinRelay(string local, string plugins) => (this.local, this.plugins) = (local, plugins);

    internal async Task<SkinResult> Send(SkinProfile profile, SkinTargets enabled, SkinTargets previous)
    {
        await queue.WaitAsync().ConfigureAwait(false);
        try
        {
            var jobs = new List<Task<string>>(4);
            if ((enabled & SkinTargets.Codex) != 0)
                jobs.Add(Apply("Codex", () => Command(Path.Combine(local, "BailongCodex", "BailongCodex.exe"),
                    ["--theme", profile.Key, "--attach", "--flclash"], profile.Key)));
            if (((enabled | previous) & SkinTargets.DeepSeek) != 0)
                jobs.Add(Apply("DeepSeek Harness", () => SetHarness(profile.Key, enabled.HasFlag(SkinTargets.DeepSeek))));
            if ((enabled & SkinTargets.Antigravity) != 0)
                jobs.Add(Apply("Antigravity", () => ApplyAntigravity(profile.Key)));
            if ((enabled & SkinTargets.Doubao) != 0)
                jobs.Add(Apply("豆包", () => Command(Path.Combine(local, "BailongDoubao", "DoubaoTheme.exe"),
                    ["--sync", profile.Key])));
            var errors = (await Task.WhenAll(jobs).ConfigureAwait(false)).Where(x => x.Length > 0).ToArray();
            if (errors.Length != 0) return new(false, string.Join("　", errors));
            return new(true, enabled == SkinTargets.None ? "已关闭皮肤同步" : $"已同步「{profile.Name}」皮肤");
        }
        finally { queue.Release(); }
    }

    private Task SetHarness(string skin, bool enabled)
    {
        string file = Path.Combine(local, "BailongPet", "theme-sync.json");
        return WriteAll(file, JsonSerializer.SerializeToUtf8Bytes(new { enabled, skin }));
    }

    private static async Task WriteAll(string path, byte[] bytes)
    {
        var temp = path + ".tmp";
        await File.WriteAllBytesAsync(temp, bytes).ConfigureAwait(false);
        File.Move(temp, path, overwrite: true);
    }

    private Task ApplyAntigravity(string skin)
    {
        string script = Path.Combine(local,"BailongPet","Themes","Antigravity","Companions.ps1");
        if (!File.Exists(script)) throw new FileNotFoundException(script);
        return Command(Path.Combine(Environment.SystemDirectory, "WindowsPowerShell", "v1.0", "powershell.exe"),
            ["-NoProfile","-NonInteractive","-File",script,"-Action","Apply","-Theme",skin,"-PluginsRoot",plugins]);
    }

    private static Task<string> Apply(string name, Func<Task> update) => Task.Run(async () =>
    {
        try { await update().ConfigureAwait(false); }
        catch (FileNotFoundException) { return name + "：请安装配套皮肤"; }
        catch (DirectoryNotFoundException) { return name + "：请安装配套皮肤"; }
        catch (IOException ex) { return name + "：" + ex.Message; }
        catch (UnauthorizedAccessException) { return name + "：请检查主题目录写入权限"; }
        catch (Win32Exception ex) { return name + "：" + ex.Message; }
        catch (TimeoutException) { return name + "：切换超时，请重试"; }
        return string.Empty;
    });

    private static async Task Command(string file, string[] arguments, string? codexTheme = null)
    {
        if (!File.Exists(file)) throw new FileNotFoundException(file);
        var info = new ProcessStartInfo(file) { UseShellExecute = false, CreateNoWindow = true };
        foreach (var value in arguments) info.ArgumentList.Add(value);
        using var process = Process.Start(info) ?? throw new IOException("无法启动主题工具");
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(15));
        try
        {
            if (codexTheme != null)
            {
                // When attaching to an open window for the first time the launcher becomes
                // the resident theme host. Its atomic preference write acknowledges the request.
                string path = Path.Combine(Path.GetDirectoryName(file)!, "theme.txt");
                while (!process.WaitForExit(180))
                {
                    deadline.Token.ThrowIfCancellationRequested();
                    if (File.Exists(path) && (await File.ReadAllTextAsync(path, deadline.Token).ConfigureAwait(false)).Trim() == codexTheme)
                        return;
                }
            }
            else await process.WaitForExitAsync(deadline.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (deadline.IsCancellationRequested)
        {
            throw new TimeoutException();
        }
        if (process.ExitCode != 0) throw new IOException($"切换失败（{process.ExitCode}）");
    }
}
