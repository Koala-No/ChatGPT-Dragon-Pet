using BailongPet;
using Microsoft.Win32;

internal static class StartupCheck
{
    internal static void Run(string folder)
    {
        string id = Guid.NewGuid().ToString("N");
        string keyPath = $@"Software\BailongPet.Check.{id}";
        string directory = Directory.CreateDirectory(Path.Combine(folder, "startup-" + id)).FullName;
        string shortcut = Path.Combine(directory, "BailongPet.lnk");
        string target = Path.Combine(directory, "白龙娘 Demo.exe");
        var startup = new Startup(target, keyPath, directory);
        var other = new Startup(Path.Combine(directory, "Other.exe"), keyPath, directory);
        try
        {
            using var key = Registry.CurrentUser.CreateSubKey(keyPath);
            void Check(StartupMode mode, string? command, bool link)
            {
                if (startup.Mode != mode || (string?)key.GetValue("BailongPet") != command ||
                    File.Exists(shortcut) != link)
                    throw new InvalidOperationException($"Unexpected startup entries for {mode}.");
            }

            Check(StartupMode.Off, null, false);
            string login = $"\"{target}\"";
            key.SetValue("BailongPet", login);
            Check(StartupMode.Login, login, false);
            startup.Mode = StartupMode.Delayed;
            Check(StartupMode.Delayed, login + " --after-login", false);
            startup.Mode = StartupMode.Shortcut;
            Check(StartupMode.Shortcut, null, true);
            startup.Mode = StartupMode.Login;
            Check(StartupMode.Login, login, false);
            startup.Mode = StartupMode.Off;
            Check(StartupMode.Off, null, false);

            other.Mode = StartupMode.Shortcut;
            startup.Mode = StartupMode.Delayed;
            ExpectConflict(() => startup.Mode = StartupMode.Shortcut);
            Check(StartupMode.Delayed, login + " --after-login", true);
            startup.Mode = StartupMode.Off;
            if (other.Mode != StartupMode.Shortcut) throw new InvalidOperationException("Foreign shortcut changed.");

            other.Mode = StartupMode.Login;
            startup.Mode = StartupMode.Shortcut;
            ExpectConflict(() => startup.Mode = StartupMode.Login);
            if (startup.Mode != StartupMode.Shortcut) throw new InvalidOperationException("Lost shortcut on conflict.");
            startup.Mode = StartupMode.Off;
            if (other.Mode != StartupMode.Login || File.Exists(shortcut))
                throw new InvalidOperationException("Foreign Run entry changed or owned shortcut remained.");
        }
        finally
        {
            try { Registry.CurrentUser.DeleteSubKey(keyPath, throwOnMissingSubKey: false); }
            finally
            {
                File.Delete(shortcut);
                Directory.Delete(directory);
            }
        }

        using var exit = new AutoResetEvent(true);
        using var recall = new AutoResetEvent(false);
        using var settings = new AutoResetEvent(false);
        using var tour = new AutoResetEvent(false);
        if (Startup.WaitForDesktop(exit, recall, settings, tour))
            throw new InvalidOperationException("Quit did not cancel delayed startup.");
        foreach (var command in new[] { recall, settings, tour })
        {
            command.Set();
            if (!Startup.WaitForDesktop(exit, recall, settings, tour) || !command.WaitOne(0))
                throw new InvalidOperationException("Wake request was lost during delayed startup.");
        }
        Console.WriteLine("Startup modes, ownership conflicts and delayed wake-up passed.");
    }

    private static void ExpectConflict(Action change)
    {
        try { change(); }
        catch (IOException exception) when (exception.Message.Contains("BailongPet")) { return; }
        throw new InvalidOperationException("Expected a startup entry conflict.");
    }
}
