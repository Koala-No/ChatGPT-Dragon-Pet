namespace BailongPet;

internal enum LetterState { Question, Failed, Done }

internal sealed record CloudLetter(string Id, string Title, LetterState State,
    DateTimeOffset ReceivedAt, nint Window)
{
    internal WindowBookmark? Bookmark { get; init; }
    internal FocusStamp? Stamp { get; init; }
}

// Owned by the UI thread. Repeating an identical notification must not wake the pet.
internal sealed class CloudInbox
{
    internal const int Capacity = 32;
    private readonly List<CloudLetter> items = new(Capacity);
    private readonly HashSet<string> unread = [];
    internal IReadOnlyList<CloudLetter> Letters { get; }
    internal event Action? Changed;
    internal event Action? Read;
    internal int Unread => unread.Count;
    internal int FirstUnread => items.FindIndex(item => unread.Contains(item.Id));
    internal bool IsUnread(string id) => unread.Contains(id);

    internal CloudInbox() => Letters = items.AsReadOnly();

    internal void Receive(CloudLetter letter) => TryReceive(letter);

    // The open inbox may mark a letter read synchronously in Notify.
    // Only a fresh delivery which remains unread should greet the user.
    internal bool TryReceive(CloudLetter letter)
    {
        int index = items.FindIndex(item => item.Id == letter.Id);
        if (index >= 0)
        {
            var previous = items[index];
            if (previous.Title == letter.Title && previous.State == letter.State &&
                previous.Window == letter.Window)
            {
                // A modal dialog may have disabled the source on first delivery.
                // Fill in a missing link without moving the row or waking the pet.
                if (previous.Bookmark == null && letter.Bookmark != null)
                {
                    items[index] = previous with { Bookmark = letter.Bookmark };
                    Notify();
                }
                return false;
            }
            items.RemoveAt(index);
        }
        int next = items.FindIndex(item => item.State > letter.State ||
            item.State == letter.State && item.ReceivedAt <= letter.ReceivedAt);
        // Do not discard a pending question just to show a completed job.
        if (items.Count == Capacity)
        {
            if (next < 0) return false;
            items.RemoveAt(Capacity - 1);
        }
        items.Insert(next < 0 ? items.Count : next, letter);
        unread.Add(letter.Id);
        Notify();
        return IsUnread(letter.Id);
    }

    internal void MarkRead(int offset,int count)
    {
        if (offset < 0 || offset > items.Count) throw new ArgumentOutOfRangeException(nameof(offset));
        if (count < 0) throw new ArgumentOutOfRangeException(nameof(count));
        int length = Math.Min(items.Count-offset,count);
        int before = unread.Count;
        for (int i=0;i<length;i++) unread.Remove(items[offset+i].Id);
        if (before != unread.Count) Read?.Invoke();
    }

    private void Notify()
    {
        unread.RemoveWhere(id => !items.Any(item => item.Id==id));
        Changed?.Invoke();
    }

    internal void Remove(string id)
    {
        if (items.RemoveAll(item => item.Id == id) > 0) Notify();
    }

    internal void ClearDone()
    {
        if (items.RemoveAll(item => item.State == LetterState.Done) > 0) Notify();
    }
}
