using System.Diagnostics;

namespace BailongPet;

internal sealed partial class SettingsWindow
{
    private sealed record UpdateControls(Label Status, Label LastCheck, Button Check, Button View, Button Download);
    private readonly UpdateControls updates;
    private static string VersionText => "v" + typeof(SettingsWindow).Assembly.GetName().Version!.ToString(3);

    internal void RefreshUpdates()
    {
        updates.Status.Text = releases.Status;
        updates.Status.ForeColor = releases.ReleasePage == null ? colors.Text : colors.Accent;
        updates.LastCheck.Text = releases.LastChecked is { } time
            ? $"上次检查   {time.ToLocalTime():yyyy/M/d HH:mm}" : "检查 GitHub 上的最新正式版";
        updates.Check.Visible = !releases.Downloading;
        updates.Check.Text = updates.Check.AccessibleName = releases.Checking ? "检查中…" : "检查更新";
        updates.View.Visible = releases.ReleasePage != null;
        updates.Download.Visible = releases.CanDownload;
        updates.Download.Text = updates.Download.AccessibleName = releases.Downloading ? "取消下载" : "下载更新";
        updates.Download.Left = releases.Downloading ? updates.Check.Left : updates.View.Right + LogicalToDeviceUnits(10);
    }

    private async void DownloadRelease()
    {
        if (releases.Downloading)
        {
            releases.CancelDownload();
            return;
        }
        string? location = await releases.DownloadAsync(CancellationToken.None);
        if (location != null)
            Process.Start(new ProcessStartInfo(location) { UseShellExecute = true });
    }

    private UpdateControls BuildUpdates(Panel page,Action apply)
    {
        Heading(page,"当前版本   " + VersionText,72);
        var card = Surface(page,FirstRow,156);
        var status = LabelAt(card,"",16,29,headingFont,colors.Text,CardWidth-40,18);
        var time = LabelAt(card,"",47,25,smallFont,colors.Muted,CardWidth-40,18);
        var check = AddAction(card,new Rectangle(18,96,116,39),"检查更新",releases.CheckNow);
        var view = AddAction(card,new Rectangle(144,96,116,39),"查看新版",()=>
            Process.Start(new ProcessStartInfo(releases.ReleasePage!.AbsoluteUri) { UseShellExecute = true }));
        var download = AddAction(card,new Rectangle(270,96,116,39),"下载更新",DownloadRelease);
        Heading(page,"更新偏好",286);
        AddToggle(page,new("自动检查更新",()=>preferences.AutoUpdate,()=>preferences.AutoUpdate=!preferences.AutoUpdate),
            option => { option.Change(); apply(); },"\uE895","启动 30 秒后检查，此后每 12 小时检查一次",318);
        AddLink(page,386,"\uE81C","版本记录","在 GitHub 查看每个版本的变化",()=>
            Process.Start(new ProcessStartInfo($"https://github.com/{ReleaseMonitor.Repository}/releases") { UseShellExecute = true }));
        LabelAt(page,"收到新版提醒后，点「下载更新」即可自动校验并解压。",471,24,smallFont,colors.Muted);
        LabelAt(page,"双击下载目录中的「安装.cmd」升级，位置和偏好会一并保留。",496,24,smallFont,colors.Muted);
        return new(status,time,check,view,download);
    }
}
