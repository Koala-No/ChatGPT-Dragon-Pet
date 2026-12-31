using System.Collections.Concurrent;
using System.IO.Pipes;
using System.Security.AccessControl;
using System.Security.Principal;
using BailongPet;

internal static class CloudCheck
{
    public static void Run()
    {
        Inbox();
        BookmarkRetry();
        Message();
        Delivery();
        Console.WriteLine("Cloud inbox ordering, limits, local pipe permissions, delivery and recovery OK.");
    }

    private static void Inbox()
    {
        var inbox = new CloudInbox();
        int changes = 0;
        inbox.Changed += () => changes++;
        var first = new CloudLetter("paper", "论文排版", LetterState.Failed, DateTimeOffset.UnixEpoch, 0);
        inbox.Receive(first);
        inbox.Receive(first with { ReceivedAt = first.ReceivedAt.AddSeconds(1) });
        inbox.Remove("missing");
        inbox.ClearDone();
        if (changes != 1 || inbox.Letters is not [var original] || original != first)
            throw new InvalidOperationException("Duplicate notices changed the inbox.");

        inbox.Receive(first with { Id = "build", ReceivedAt = first.ReceivedAt.AddSeconds(2) });
        inbox.Receive(first with { Id = "report", State = LetterState.Done });
        inbox.Receive(first with { Id = "run", State = LetterState.Question });
        if (!inbox.Letters.Select(x => x.Id).SequenceEqual(["run", "build", "paper", "report"]))
            throw new InvalidOperationException("Question and recent failures must be shown first.");
        inbox.Receive(first with { Id = "run", State = LetterState.Done });
        inbox.ClearDone();
        inbox.Remove("build");
        if (changes != 7 || inbox.Letters is not [{ Id: "paper" }])
            throw new InvalidOperationException("Replacing, clearing or dismissing a notice failed.");

        for (int i = 0; i < CloudInbox.Capacity + 4; i++)
            inbox.Receive(first with { Id = $"job-{i}", State = LetterState.Done });
        if (inbox.Letters.Count != CloudInbox.Capacity || inbox.Letters[0] != first ||
            inbox.Letters[^1].Id != "job-5")
            throw new InvalidOperationException("Inbox capacity or eviction order changed.");
        for (int i = 0; i < CloudInbox.Capacity; i++)
            inbox.Receive(first with { Id = $"pending-{i}", State = LetterState.Question });
        int before = changes;
        inbox.Receive(first with { State = LetterState.Done });
        if (changes != before || inbox.Letters.Any(x => x.State != LetterState.Question))
            throw new InvalidOperationException("A completion displaced a pending question.");
        inbox.MarkRead(5,5);
        if (inbox.Unread!=CloudInbox.Capacity-5 || inbox.FirstUnread!=0 || inbox.IsUnread(inbox.Letters[7].Id))
            throw new InvalidOperationException("Reading the second page affected the wrong messages.");
        inbox.MarkRead(0,5);
        inbox.MarkRead(10,CloudInbox.Capacity);
        if (inbox.Unread!=0 || inbox.FirstUnread!=-1) throw new InvalidOperationException("Expected no unread messages.");
        inbox.Receive(inbox.Letters[0] with { Title="新问题" });
        if (inbox.Unread!=1 || inbox.FirstUnread!=0) throw new InvalidOperationException("Changed message not marked unread.");
        inbox.Remove(inbox.Letters[0].Id);
        if (inbox.Unread!=0) throw new InvalidOperationException("Deleted unread message still has a badge.");
    }

    private static void BookmarkRetry()
    {
        // The inbox treats a bookmark as an opaque identity. Never inspect or activate a real window.
        static WindowBookmark Link() =>
            (WindowBookmark)System.Runtime.CompilerServices.RuntimeHelpers.GetUninitializedObject(typeof(WindowBookmark));
        var inbox = new CloudInbox();
        var first = new CloudLetter("build", "构建", LetterState.Failed, DateTimeOffset.UnixEpoch, 42);
        var newer = first with { Id = "other", ReceivedAt = first.ReceivedAt.AddSeconds(1) };
        inbox.Receive(first);
        inbox.Receive(newer);
        inbox.MarkRead(1, 1);
        int changes = 0;
        inbox.Changed += () => changes++;
        var retry = first with { Bookmark = Link(), ReceivedAt = first.ReceivedAt.AddSeconds(2) };
        inbox.Receive(retry);
        inbox.Receive(retry with { Bookmark = Link() });
        inbox.Receive(first);
        if (changes != 1 || inbox.Unread != 1 || inbox.IsUnread(first.Id) ||
            inbox.Letters is not [var top, var repaired] || top != newer ||
            repaired != (first with { Bookmark = retry.Bookmark }))
            throw new InvalidOperationException("A duplicate should only restore a missing window link.");
        var pending = newer with { Bookmark = Link() };
        bool shouldGreet=inbox.TryReceive(pending);
        if (changes != 2 || !inbox.IsUnread(newer.Id) || inbox.Letters[0] != pending || shouldGreet)
            throw new InvalidOperationException("Repairing an unread letter must not trigger a second greeting.");
    }

    private static void Message()
    {
        string title = string.Concat(Enumerable.Repeat("🌊", 48));
        var data = CloudMessage.Encode(["--notify", "question", title, "--window", "0x1aB", "--id", new string('x', 64)]);
        if (data == null || CloudMessage.Decode(data) is not { Window: 427, Id.Length: 64, State: LetterState.Question } full ||
            full.Title != title)
            throw new InvalidOperationException("Unicode title or optional window did not round-trip.");
        string[][] invalid =
        [
            [], ["--notify", "bad", "测试"], ["--notify", "done", ""], ["--notify", "done", " \u200d"],
            ["--notify", "done", title + "x"], ["--notify", "done", "换\n行"], ["--notify", "done", "\ud800"],
            ["--notify", "done", "误导\u202e方向"], ["--notify", "done", "测试", "--id", "a/b"],
            ["--notify", "done", "测试", "--id", new string('y', 65)], ["--notify", "done", "测试", "--id"],
            ["--notify", "done", "测试", "--id", "1", "--id", "2"], ["--notify", "done", "测试", "--unknown", "x"],
            ["--notify", "done", "测试", "--window", "0"], ["--notify", "done", "测试", "--window", "-1"],
            ["--notify", "done", "测试", "--window", "0xffffffffffffffff"]
        ];
        if (invalid.Any(args => CloudMessage.Encode(args) != null) ||
            CloudMessage.Decode([0xff]) != null || CloudMessage.Decode("done\na\nx\n10\nextra"u8) != null ||
            CloudMessage.Decode("done\na\nx\n1\0"u8) != null || CloudMessage.Decode("done\na\nbad/id\n"u8) != null ||
            CloudMessage.Decode("done\n\nx\n"u8) != null)
            throw new InvalidOperationException("Invalid arguments or pipe data passed validation.");
    }

    private static void Delivery()
    {
        string channel = "check-" + Guid.NewGuid().ToString("N");
        int ui = Environment.CurrentManagedThreadId;
        var received = new ConcurrentQueue<(CloudLetter Letter, int Thread)>();
        using var listener = new CloudPipe(letter => received.Enqueue((letter, Environment.CurrentManagedThreadId)), channel);
        NamedPipeClientStream Connect()
        {
            var pipe = new NamedPipeClientStream(".", CloudPipe.Name(channel), PipeDirection.InOut);
            pipe.Connect(2000);
            return pipe;
        }
        using (var invalid = Connect())
        {
            using var identity = WindowsIdentity.GetCurrent();
            var security = invalid.GetAccessControl();
            var rules = security.GetAccessRules(true, true, typeof(SecurityIdentifier)).Cast<PipeAccessRule>().ToArray();
            if (!identity.User!.Equals(security.GetOwner(typeof(SecurityIdentifier))) ||
                !rules.Any(r => r.AccessControlType == AccessControlType.Deny &&
                    ((SecurityIdentifier)r.IdentityReference).IsWellKnown(WellKnownSidType.NetworkSid)) ||
                rules.Any(r => r.AccessControlType == AccessControlType.Allow && !r.IdentityReference.Equals(identity.User)))
                throw new InvalidOperationException("Pipe permits non-local or other-user access.");
            invalid.Write(new byte[CloudMessage.MaxBytes + 1]);
        }

        // An idle sender must not keep a real task from posting its result.
        using (var stalled = Connect())
            if (CloudPipe.Send(["--notify", "failed", "  构建 💭  ", "--id", "build-1", "--window", "4321"], channel) != 0)
                throw new InvalidOperationException("A stalled sender blocked the next letter.");
        if (!received.TryDequeue(out var record) || record.Thread == ui || !received.IsEmpty ||
            record.Letter is not { Id: "build-1", State: LetterState.Failed, Title: "构建 💭", Window: 4321 })
            throw new InvalidOperationException("Delivery must be on a worker thread with validated data.");
        var burst = new[] { "question", "failed", "done" }.Select(state =>
            Task.Factory.StartNew(() => CloudPipe.Send(["--notify", state, "本机任务"], channel),
                TaskCreationOptions.LongRunning)).ToArray();
        if (Task.WhenAll(burst).GetAwaiter().GetResult().Any(code => code != 0) ||
            received.Select(x => x.Letter.Id).Distinct().Count() != 3 ||
            received.Select(x => x.Letter.State).Distinct().Count() != 3)
            throw new InvalidOperationException("Concurrent tasks lost notices or shared an ID.");
        using var idle = Connect();
        listener.Dispose();
    }
}
