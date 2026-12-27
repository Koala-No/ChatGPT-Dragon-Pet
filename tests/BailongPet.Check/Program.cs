using BailongPet;
using System.Runtime.InteropServices;

// Report failures to the invoking terminal, including checks that run in an isolated desktop.
[DllImport("kernel32.dll")]
static extern uint SetErrorMode(uint mode);
SetErrorMode(0x0001 | 0x0002 | 0x8000);

if (args is ["app-server","--listen","stdio://"])
{
    // A child of the cancellation check. Keep its pipes open until the timeout.
    Console.ReadLine();
    Thread.Sleep(TimeSpan.FromSeconds(6));
    return 0;
}

if (args is not [var mode,var path])
{
    Console.Error.WriteLine("Check <mode> <output-directory>");
    return 2;
}
var folder=Path.GetFullPath(path);
Directory.CreateDirectory(folder);
var ui = new Thread(() =>
{
    switch (mode)
    {
        case "--readme": ReadmeScene.Run(folder); break;
        case "--submenu": SubmenuCheck.Run(folder); break;
        case "--startup": StartupCheck.Run(folder); break;
        case "--deepseek": DeepSeekCheck.Run(); break;
        case "--codex": CodexQuotaCheck.Run(); break;
        case "--cancel": CodexQuotaCheck.Cancel(); break;
        case "--usage": UsageMonitorCheck.Run(); break;
        case "--updates": ReleaseCheck.Run(); break;
        case "--journey": JourneyCheck.Run(folder); break;
        case "--idle": IdleCheck.Run(); break;
        case "--climb": ClimbCheck.Run(folder); break;
        case "--shell": ShellCheck.Run(folder); break;
        case "--pace" or "--profile" or "--interactions": ActivityCheck.Run(mode,folder); break;
        case "--edges" or "--overlays" or "--movie" or "--balloon-movie": EdgeCheck.Run(folder,mode); break;
        default: throw new ArgumentException($"未知检查模式 {mode}");
    }
});
ui.SetApartmentState(ApartmentState.STA);
ui.Start();
ui.Join();
return 0;
