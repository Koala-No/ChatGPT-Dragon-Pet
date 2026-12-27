using Microsoft.Win32;
using System.Runtime.InteropServices;

namespace BailongPet;

internal enum StartupMode { Off, Login, Shortcut, Delayed }

internal sealed class Startup(string executable, string runPath, string startupFolder)
{
    private const string Name = "BailongPet";
    internal const string DelayedArgument = "--after-login";
    private readonly string shortcutPath = Path.Combine(startupFolder, Name + ".lnk");
    private readonly string command = $"\"{executable}\"";

    internal static Startup Current { get; } = new(Application.ExecutablePath,
        @"Software\Microsoft\Windows\CurrentVersion\Run",
        Environment.GetFolderPath(Environment.SpecialFolder.Startup, Environment.SpecialFolderOption.DoNotVerify));

    internal StartupMode Mode
    {
        get => ReadRun() switch
        {
            RunEntry.Login => StartupMode.Login,
            RunEntry.Delayed => StartupMode.Delayed,
            _ => Shortcut(create: false) ? StartupMode.Shortcut : StartupMode.Off
        };
        set
        {
            var previous = ReadRun();
            switch (value)
            {
                case StartupMode.Login:
                case StartupMode.Delayed:
                    if (previous == RunEntry.Foreign)
                        throw new IOException("登录启动项 BailongPet 已被其他程序占用。可以改用启动文件夹。");
                    using (var key = Registry.CurrentUser.CreateSubKey(runPath))
                    {
                        if (Shortcut(create: false)) File.Delete(shortcutPath);
                        key.SetValue(Name, value == StartupMode.Login ? command : $"{command} {DelayedArgument}");
                    }
                    break;
                case StartupMode.Off:
                case StartupMode.Shortcut:
                    using (var key = previous is RunEntry.Login or RunEntry.Delayed
                        ? Registry.CurrentUser.OpenSubKey(runPath, writable: true) : null)
                    {
                        if (value == StartupMode.Shortcut) Shortcut(create: true);
                        else if (Shortcut(create: false)) File.Delete(shortcutPath);
                        key?.DeleteValue(Name, throwOnMissingValue: false);
                    }
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(value));
            }
        }
    }

    private enum RunEntry { Empty, Foreign, Login, Delayed }

    private RunEntry ReadRun()
    {
        using var key = Registry.CurrentUser.OpenSubKey(runPath);
        var value = key?.GetValue(Name);
        if (value is null) return RunEntry.Empty;
        if (value is not string text) return RunEntry.Foreign;
        text = text.Trim();
        string target = text.StartsWith('"') ? command : executable;
        if (!text.StartsWith(target, StringComparison.OrdinalIgnoreCase) ||
            (text.Length > target.Length && !char.IsWhiteSpace(text[target.Length])))
            return RunEntry.Foreign;
        return text[target.Length..].Trim() == DelayedArgument ? RunEntry.Delayed : RunEntry.Login;
    }

    // A matching filename alone never establishes ownership of a shortcut.
    private bool Shortcut(bool create)
    {
        bool exists = File.Exists(shortcutPath);
        if (!exists && !create) return false;
        if (!exists) Directory.CreateDirectory(startupFolder);
        dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell", throwOnError: true)!)!;
        try
        {
            dynamic link = shell.CreateShortcut(shortcutPath);
            try
            {
                if (exists)
                {
                    bool ours = string.Equals((string)link.TargetPath, executable, StringComparison.OrdinalIgnoreCase);
                    if (!ours && create)
                        throw new IOException("启动文件夹中的 BailongPet.lnk 指向其他程序。可以改用登录即启。");
                    return ours;
                }
                link.TargetPath = executable;
                link.WorkingDirectory = Path.GetDirectoryName(executable)!;
                link.IconLocation = $"{executable},0";
                link.Description = "白龙娘桌宠";
                link.Save();
                return true;
            }
            finally { Marshal.FinalReleaseComObject((object)link); }
        }
        finally { Marshal.FinalReleaseComObject((object)shell); }
    }

    // Hold the instance mutex throughout the delay. Replay a consumed wake-up
    // for the frame thread so that a settings or tour request reaches the UI.
    internal static bool WaitForDesktop(EventWaitHandle exit, EventWaitHandle recall,
        EventWaitHandle settings, EventWaitHandle tour)
    {
        EventWaitHandle[] commands = [exit, recall, settings, tour];
        int signal = WaitHandle.WaitAny(commands, 15_000);
        while (signal == WaitHandle.WaitTimeout && FindWindowW("Shell_TrayWnd", null) == 0)
            signal = WaitHandle.WaitAny(commands, 500);
        if (signal == 0) return false;
        if (signal != WaitHandle.WaitTimeout) commands[signal].Set();
        return true;
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern nint FindWindowW(string className, string? windowName);
}
