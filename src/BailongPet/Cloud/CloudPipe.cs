using System.Diagnostics;
using System.IO.Pipes;
using System.Runtime.InteropServices;
using System.Security.AccessControl;
using System.Security.Principal;
using Microsoft.Win32.SafeHandles;

namespace BailongPet;

internal sealed class CloudPipe : IDisposable
{
    private static readonly SecurityIdentifier User = CurrentUser();
    private static readonly int Session = CurrentSession();
    private readonly CancellationTokenSource stop = new();
    private readonly Task worker;

    [DllImport("kernel32.dll")]
    private static extern bool GetNamedPipeClientSessionId(SafePipeHandle pipe, out int session);

    [DllImport("kernel32.dll")]
    private static extern bool GetNamedPipeServerSessionId(SafePipeHandle pipe, out int session);

    private static SecurityIdentifier CurrentUser()
    {
        using var identity = WindowsIdentity.GetCurrent();
        return identity.User ?? throw new InvalidOperationException("无法确定桌宠的 Windows 用户。");
    }

    private static int CurrentSession()
    {
        using var process = Process.GetCurrentProcess();
        return process.SessionId;
    }

    internal static string Name(string? channel)
    {
        if (channel != null && !CloudMessage.IsId(channel)) throw new ArgumentException("无效的收信通道。", nameof(channel));
        return $"BailongPet.Cloud.v1.{User.Value}.{Session}" + (channel == null ? "" : "." + channel);
    }

    internal CloudPipe(Action<CloudLetter> receive, string? channel = null)
    {
        ArgumentNullException.ThrowIfNull(receive);
        string name = Name(channel);
        worker = Task.Run(() => Listen(name, receive, stop.Token));
    }

    private static NamedPipeServerStream Open(string name)
    {
        // A local name alone does not exclude remote connections using the same account.
        var security = new PipeSecurity();
        security.SetOwner(User);
        security.SetAccessRuleProtection(true, false);
        var network = new SecurityIdentifier(WellKnownSidType.NetworkSid, null);
        security.AddAccessRule(new PipeAccessRule(network, PipeAccessRights.FullControl, AccessControlType.Deny));
        security.AddAccessRule(new PipeAccessRule(User, PipeAccessRights.FullControl, AccessControlType.Allow));
        return NamedPipeServerStreamAcl.Create(name, PipeDirection.InOut, 1, PipeTransmissionMode.Message,
            PipeOptions.Asynchronous, CloudMessage.MaxBytes, 1, security);
    }

    private static async Task Listen(string name, Action<CloudLetter> receive, CancellationToken stop)
    {
        var bytes = new byte[CloudMessage.MaxBytes];
        while (!stop.IsCancellationRequested)
        {
            try
            {
                using var server = Open(name);
                while (!stop.IsCancellationRequested)
                {
                    await server.WaitForConnectionAsync(stop);
                    await ReceiveOne(server, bytes, receive, stop);
                    server.Disconnect();
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // A previous instance may still own the pipe while the pet restarts.
                await Task.Delay(400, stop);
            }
        }
    }

    private static async Task ReceiveOne(NamedPipeServerStream server, byte[] bytes,
        Action<CloudLetter> receive, CancellationToken stop)
    {
        if (!GetNamedPipeClientSessionId(server.SafePipeHandle, out int session) || session != Session) return;
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(stop);
        timeout.CancelAfter(500);
        try
        {
            int size = await server.ReadAsync(bytes, timeout.Token);
            if (size == 0 || !server.IsMessageComplete ||
                CloudMessage.Decode(bytes.AsSpan(0, size)) is not { } letter) return;
            // Identify the source now, before Windows can recycle its handle.
            if (letter.Window != 0) letter = letter with { Bookmark = WindowBookmark.Capture(letter.Window) };
            receive(letter);
            bytes[0] = 1;
            await server.WriteAsync(bytes.AsMemory(0, 1), timeout.Token);
            // Disconnect discards unread bytes. Give the client time to read its receipt and close.
            _ = await server.ReadAsync(bytes.AsMemory(0, 1), timeout.Token);
        }
        catch (OperationCanceledException) when (timeout.IsCancellationRequested) { }
        catch (IOException) { /* The sender closed its end early. */ }
        finally { Array.Clear(bytes); }
    }

    internal static int Send(string[] args, string? channel = null)
    {
        if (CloudMessage.Encode(args) is not { } payload)
        {
            string name=Path.GetFileName(Environment.ProcessPath) ?? "BailongPet.exe";
            Console.Error.WriteLine($"{name} --notify done|failed|question \"短名\" [--id ID] [--window HWND]");
            Console.Error.WriteLine("短名限 48 个字符。ID 限 64 位英文字母、数字、点、下划线和短横线。");
            return 2;
        }
        try
        {
            using var client = new NamedPipeClientStream(".", Name(channel), PipeDirection.InOut,
                PipeOptions.CurrentUserOnly | PipeOptions.Asynchronous, TokenImpersonationLevel.Identification);
            client.Connect(850);
            if (GetNamedPipeServerSessionId(client.SafePipeHandle, out int session) && session == Session)
            {
                using var timeout = new CancellationTokenSource(1000);
                client.WriteAsync(payload, timeout.Token).AsTask().GetAwaiter().GetResult();
                var receipt = payload.AsMemory(0, 1);
                int size = client.ReadAsync(receipt, timeout.Token).AsTask().GetAwaiter().GetResult();
                if (size == 1 && payload[0] == 1) return 0;
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or TimeoutException
            or OperationCanceledException) { /* Report failure to the invoking script without starting the pet. */ }
        Console.Error.WriteLine("没有收到小云的回执。请确认桌宠已在本机当前会话中运行。");
        return 3;
    }

    public void Dispose()
    {
        if (stop.IsCancellationRequested) return;
        stop.Cancel();
        try { worker.GetAwaiter().GetResult(); }
        catch (OperationCanceledException) when (stop.IsCancellationRequested) { }
        finally { stop.Dispose(); }
    }
}
