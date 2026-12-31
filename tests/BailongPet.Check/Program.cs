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
        case "--cloud": CloudCheck.Run(); break;
        case "--station": StationCheck.Run(folder); break;
        case "--station-host": StationHostCheck.Run(folder); break;
        case "--desk-frame": DeskFrameCheck.Run(folder); break;
        case "--train": DeskFrameCheck.Train(folder); break;
        case "--pet-settings": StationSettingsCheck.Run(folder); break;
        case "--layouts": StationCheck.Layouts(folder); break;
        case "--motion-print": MotionPrintCheck.Run(folder); break;
        case "--cards": StationSamples.Run(folder); break;
        case "--verify-exhibit": StationSamples.Verify(folder); break;
        case "--replies": StationCheck.Replies(folder); break;
        case "--cloud-art": CloudMessengerCheck.Run(folder); break;
        case "--fullscreen": FullScreenCheck.Run(folder); break;
        case "--bookmark": WindowBookmarkCheck.Run(); break;
        case "--readme": ReadmeScene.Run(folder); break;
        case "--submenu": SubmenuCheck.Run(folder); break;
        case "--stickers": SubmenuCheck.Stickers(folder); break;
        case "--sticker-windows": StickerWindowCheck.Run(folder); break;
        case "--startup": StartupCheck.Run(folder); break;
        case "--deepseek": DeepSeekCheck.Run(); break;
        case "--antigravity": AntigravityCheck.Run(); break;
        case "--codex": CodexQuotaCheck.Run(); break;
        case "--cancel": CodexQuotaCheck.Cancel(); break;
        case "--usage": UsageMonitorCheck.Run(); break;
        case "--updates": ReleaseCheck.Run(); break;
        case "--packed-update": ReleaseCheck.PackedUpdate(folder); break;
        case "--journey": JourneyCheck.Run(folder); break;
        case "--idle": IdleCheck.Run(); break;
        case "--climb": ClimbCheck.Run(folder); break;
        case "--compact-climb" or "--climb-preview": CompactClimbCheck.Run(folder,mode == "--climb-preview"); break;
        case "--seats": RenderCheck.Seats(); break;
        case "--seat-contact": SeatContactCheck.Run(folder); break;
        case "--corner-depth": CornerDepthCheck.Run(folder); break;
        case "--side-gaze": SideGazeCheck.Run(); break;
        case "--original-seats": OriginalCheck.Seats(folder); break;
        case "--original-anchors": OriginalCheck.Anchors(folder); break;
        case "--original-gestures": OriginalCheck.Gestures(folder); break;
        case "--original-travel": CompanionTravelCheck.Run(folder, original: true); break;
        case "--portable-art": PortableArt.Run(folder); break;
        case "--characters": CharacterCheck.Run(folder); break;
        case "--companion-art": CompanionArtCheck.Run(folder); break;
        case "--companion-travel": CompanionTravelCheck.Run(folder); break;
        case "--skin-sync": SkinSyncCheck.Run(folder); break;
        case "--skin-relay": SkinSyncCheck.Relay(folder).GetAwaiter().GetResult(); break;
        case "--render-cost": RenderCheck.Profile(); break;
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
