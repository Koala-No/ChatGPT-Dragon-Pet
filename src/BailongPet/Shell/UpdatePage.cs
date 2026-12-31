using System.Diagnostics;

namespace BailongPet;

internal sealed partial class SettingsWindow
{
    private sealed record UpdateControls(Label Status, Label LastCheck, Button Check, Button View, Button Download);
    private readonly UpdateControls? updates;
    private static string VersionText => "v" + typeof(SettingsWindow).Assembly.GetName().Version!.ToString(3);

    internal void RefreshUpdates()
    {
        if (updates==null) return;
        if (Program.Preview)
        {
            updates.Status.Text = "在线更新未启用";
            updates.LastCheck.Text = "试用版不会联网检查或下载更新。";
            updates.Check.Enabled = updates.View.Enabled = updates.Download.Enabled = false;
            updates.View.Visible = updates.Download.Visible = false;
            return;
        }
        updates.Status.Text = releases.Status;
        updates.Status.ForeColor = releases.ReleasePage == null ? colors.Text : colors.Accent;
        updates.LastCheck.Text = releases.LastChecked is { } time
            ? $"上次检查   {time.ToLocalTime():yyyy/M/d HH:mm}" : "检查 GitHub 上的最新正式版";
        updates.Check.Visible = !releases.Downloading;
        updates.Check.Enabled = !releases.Checking;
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
        Heading(page,(Program.Preview ? "独立试用版   " : "当前版本   ") + VersionText,66);
        var card = Surface(page,FirstRow,156);
        var status = LabelAt(card,"",16,29,headingFont,colors.Text,CardWidth-40,18);
        var time = LabelAt(card,"",47,25,smallFont,colors.Muted,CardWidth-40,18);
        var check = AddAction(card,new Rectangle(18,96,116,40),"检查更新",releases.CheckNow,primary:true);
        var view = AddAction(card,new Rectangle(144,96,116,40),"查看新版",()=>
            Process.Start(new ProcessStartInfo(releases.ReleasePage!.AbsoluteUri) { UseShellExecute = true }));
        var download = AddAction(card,new Rectangle(270,96,116,40),"下载更新",DownloadRelease);
        Heading(page,Program.Preview ? "仅正式版可用" : "更新偏好",280);
        AddToggle(page,new("自动检查更新",()=>preferences.AutoUpdate,()=>preferences.AutoUpdate=!preferences.AutoUpdate),
            option => { option.Change(); apply(); },SettingsMark.Refresh,
            Program.Preview ? "试用版不会定时检查新版本" : "启动 30 秒后检查，此后每 12 小时检查一次",
            314,part:RowPart.First).Enabled = !Program.Preview;
        AddLink(page,314+RowHeight,SettingsMark.History,"版本记录",
            Program.Preview ? "正式版可查看 GitHub 上的更新说明" : "在 GitHub 查看每个版本的变化",()=>
            Process.Start(new ProcessStartInfo($"https://github.com/{ReleaseMonitor.Repository}/releases") { UseShellExecute = true }),
            RowPart.Last).Enabled = !Program.Preview;
        if (!Program.Preview)
        {
            LabelAt(page,"点「下载更新」后，桌宠会自动校验并解压安装包。",464,24,smallFont,colors.Muted);
            LabelAt(page,"在下载目录双击「安装.cmd」升级，位置和偏好会一并保留。",490,24,smallFont,colors.Muted);
        }
        return new(status,time,check,view,download);
    }
}
