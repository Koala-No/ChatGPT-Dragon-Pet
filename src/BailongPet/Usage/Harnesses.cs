using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Security.Cryptography.X509Certificates;
using Microsoft.Win32.SafeHandles;

namespace BailongPet;

internal sealed record Harness(int Id, string Image, Func<CancellationToken, Task<UsageReading>> Read);

internal static class Harnesses
{
    private const StringComparison IgnoreCase = StringComparison.OrdinalIgnoreCase;
    private static readonly string ProgramFiles = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
    private static readonly string WindowsApps = Path.Combine(ProgramFiles, "WindowsApps") + '\\';

    // Recheck one known process before enumerating a whole Electron process group.
    // This also keeps a new renderer from triggering another credits query.
    internal static Func<CancellationToken, Harness?> Track(Func<CancellationToken, Harness?> discover)
    {
        Harness? current = null;
        return token =>
        {
            token.ThrowIfCancellationRequested();
            if (current != null && current.Image.Equals(ImagePath(current.Id), IgnoreCase)) return current;
            return current = discover(token);
        };
    }

    internal static Harness? DeepSeek(CancellationToken cancel)
    {
        foreach (var app in Running(cancel, "DeepSeek Harness", "dsh"))
            return new(app.Id, app.Path, DeepSeekBalance.ReadAsync);
        return null;
    }

    internal static Harness? Antigravity(CancellationToken cancel)
    {
        foreach (var app in Running(cancel, "Antigravity", "Antigravity IDE", "agy"))
            return new(app.Id, app.Path, AntigravityQuota.ReadAsync);
        return null;
    }

    internal static Harness? Codex(CancellationToken cancel)
    {
        Harness? cli = null;
        foreach (var app in Running(cancel, "ChatGPT", "codex"))
        {
            if (StoreExecutable(app.Path) is { } executable)
                return new(app.Id, app.Path, token => CodexQuota.ReadAsync(executable, token));
            if (cli == null && IsCliInstallation(app.Path))
                cli = new(app.Id, app.Path, token => ReadCliAsync(app.Path, token));
        }
        return cli;
    }

    private static IEnumerable<(int Id, string Path)> Running(CancellationToken cancel, params string[] names)
    {
        using var current = Process.GetCurrentProcess();
        int session = current.SessionId;
        foreach (string name in names)
        {
            cancel.ThrowIfCancellationRequested();
            var matches = Process.GetProcessesByName(name);
            try
            {
                foreach (var process in matches)
                {
                    cancel.ThrowIfCancellationRequested();
                    if (process.SessionId != session) continue;
                    var image = ImagePath(process.Id);
                    if (image != null && Path.GetFileName(image).Equals(name + ".exe", IgnoreCase))
                        yield return (process.Id, image);
                }
            }
            finally
            {
                foreach (var process in matches) process.Dispose();
            }
        }
    }

    private static unsafe string? ImagePath(int id)
    {
        const uint QueryLimitedInformation = 0x1000;
        using var process = OpenProcess(QueryLimitedInformation, false, id);
        int length = 32768;
        char* path = stackalloc char[length];
        if (!process.IsInvalid && QueryFullProcessImageNameW(process, 0, path, ref length))
            return new string(path, 0, length);
        int error = Marshal.GetLastPInvokeError();
        // Processes can exit or become inaccessible between the snapshot and the open.
        if (error is 5 or 6 or 87 or 299) return null;
        throw new Win32Exception(error);
    }

    internal static string? StoreExecutable(string image)
    {
        if (!image.StartsWith(WindowsApps, IgnoreCase)) return null;
        int end = image.IndexOf('\\', WindowsApps.Length);
        if (end < 0) return null;
        var package = image[WindowsApps.Length..end];
        if (package.Split('_') is not ["OpenAI.Codex", var version, "x64" or "arm64", "", "2p2nqsd0c76g0"]
            || !Version.TryParse(version, out var parsed) || parsed.Revision < 0)
            return null;
        var app = Path.Combine(WindowsApps, package, "app");
        var executable = Path.Combine(app, @"resources\codex.exe");
        return image.Equals(Path.Combine(app, "ChatGPT.exe"), IgnoreCase) || image.Equals(executable, IgnoreCase)
            ? executable : null;
    }

    internal static bool IsCliInstallation(string image)
    {
        if (!Path.IsPathFullyQualified(image) || !Path.GetFileName(image).Equals("codex.exe", IgnoreCase)
            || Path.GetFullPath(image) != image) return false;
        var local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        if (image.Equals(Path.Combine(local, @"Programs\OpenAI\Codex\bin\codex.exe"), IgnoreCase)) return true;

        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        var install = Path.Combine(home, @".codex\packages\standalone");
        if (image.Equals(Path.Combine(install, @"current\bin\codex.exe"), IgnoreCase) ||
            image.Equals(Path.Combine(install, @"current\codex.exe"), IgnoreCase)) return true;
        var releases = Path.Combine(install, "releases") + '\\';
        if (image.StartsWith(releases, IgnoreCase))
        {
            var parts = image[releases.Length..].Split('\\');
            return parts is ([_, "bin", "codex.exe"] or [_, "codex.exe"]) &&
                (parts[0].EndsWith("-x86_64-pc-windows-msvc", IgnoreCase) ||
                 parts[0].EndsWith("-aarch64-pc-windows-msvc", IgnoreCase));
        }

        var roaming = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        return Npm(Path.Combine(roaming, "npm")) || Npm(Path.Combine(ProgramFiles, "nodejs"));

        bool Npm(string prefix)
        {
            var root = Path.Combine(prefix, @"node_modules\@openai") + '\\';
            if (!image.StartsWith(root, IgnoreCase)) return false;
            var relative = image[root.Length..];
            const string Nested = @"codex\node_modules\@openai\";
            if (relative.StartsWith(Nested, IgnoreCase)) relative = relative[Nested.Length..];
            return relative.Split('\\') is ["codex" or "codex-win32-x64" or "codex-win32-arm64", "vendor",
                "x86_64-pc-windows-msvc" or "aarch64-pc-windows-msvc", "bin" or "codex", "codex.exe"];
        }
    }

    private static async Task<UsageReading> ReadCliAsync(string image, CancellationToken cancel)
    {
        // Hold the verified file open without write/delete sharing through process launch.
        using var file = File.OpenHandle(image, FileMode.Open, FileAccess.Read, FileShare.Read);
        var executable = FinalPath(file);
        if (!IsCliInstallation(executable) || !PublisherSignature.Verify(executable, file, "OpenAI OpCo, LLC"))
            return new("", "请使用 OpenAI 官方签名的 Codex CLI");
        cancel.ThrowIfCancellationRequested();
        return await CodexQuota.ReadAsync(executable, cancel).ConfigureAwait(false);
    }

    // The official installer uses a "current" junction. Resolve it before checking the
    // actual release path and launch the same resolved name that Authenticode verified.
    internal static unsafe string FinalPath(SafeFileHandle handle)
    {
        const int Capacity = 32768;
        char* path = stackalloc char[Capacity];
        uint length = GetFinalPathNameByHandleW(handle, path, Capacity, 0);
        if (length == 0) throw new Win32Exception(Marshal.GetLastPInvokeError());
        if (length >= Capacity) throw new PathTooLongException();
        var name = new string(path, 0, (int)length);
        return name.StartsWith(@"\\?\", StringComparison.Ordinal) ? name[4..] : name;
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern SafeProcessHandle OpenProcess(uint access, bool inherit, int id);

    [DllImport("kernel32.dll", ExactSpelling = true, SetLastError = true)]
    private static extern unsafe bool QueryFullProcessImageNameW(SafeProcessHandle process, int flags,
        char* path, ref int size);

    [DllImport("kernel32.dll", ExactSpelling = true, SetLastError = true)]
    private static extern unsafe uint GetFinalPathNameByHandleW(SafeFileHandle handle, char* path, uint size, int flags);
}

internal static unsafe class PublisherSignature
{
    [StructLayout(LayoutKind.Sequential)]
    private struct TrustFile
    {
        public uint Size;
        public char* Path;
        public nint Handle, Subject;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct TrustData
    {
        public uint Size;
        public nint Policy, Callback;
        public uint Ui, Revocation, Choice;
        public TrustFile* File;
        public uint Action;
        public nint State, Url;
        public uint Flags, Context;
        public nint SignatureSettings;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct ProviderCertificate
    {
        public uint Size;
        public nint Certificate;
    }

    public static bool Verify(string path, SafeFileHandle handle, string publisher)
    {
        const uint NoUi = 2, FileChoice = 1, VerifyAction = 1, CloseAction = 2, CacheOnly = 0x1000;
        var policy = new Guid("00AAC56B-CD44-11D0-8CC2-00C04FC295EE");
        fixed (char* name = path)
        {
            var file = new TrustFile { Size = (uint)sizeof(TrustFile), Path = name, Handle = handle.DangerousGetHandle() };
            var data = new TrustData
            {
                Size = (uint)sizeof(TrustData), Ui = NoUi, Choice = FileChoice,
                File = &file, Action = VerifyAction, Flags = CacheOnly
            };
            try
            {
                if (WinVerifyTrust(-1, &policy, &data) != 0) return false;
                // Read the signer from the same verified chain, including for multi-signature files.
                var provider = WTHelperProvDataFromStateData(data.State);
                if (provider == 0) return false;
                var signer = WTHelperGetProvSignerFromChain(provider, 0, false, 0);
                if (signer == 0) return false;
                var leaf = WTHelperGetProvCertFromChain(signer, 0);
                if (leaf == null || leaf->Certificate == 0) return false;
                using var certificate = new X509Certificate2(leaf->Certificate);
                return certificate.GetNameInfo(X509NameType.SimpleName, false) == publisher;
            }
            finally
            {
                data.Action = CloseAction;
                WinVerifyTrust(-1, &policy, &data);
                GC.KeepAlive(handle);
            }
        }
    }

    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [DllImport("wintrust.dll", ExactSpelling = true)]
    private static extern int WinVerifyTrust(nint window, Guid* policy, TrustData* data);
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [DllImport("wintrust.dll", ExactSpelling = true)]
    private static extern nint WTHelperProvDataFromStateData(nint state);
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [DllImport("wintrust.dll", ExactSpelling = true)]
    private static extern nint WTHelperGetProvSignerFromChain(nint provider, uint index, bool counter, uint counterIndex);
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [DllImport("wintrust.dll", ExactSpelling = true)]
    private static extern ProviderCertificate* WTHelperGetProvCertFromChain(nint signer, uint index);
}
