using System.Globalization;
using System.Text;

namespace BailongPet;

// A single pipe message has exactly four UTF-8 fields. No paths, command lines or timestamps.
internal static class CloudMessage
{
    internal const int MaxBytes = 320;
    private static readonly UTF8Encoding Utf8 = new(false, true);

    internal static bool IsId(string value) => value.Length is > 0 and <= 64 &&
        value.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_' or '.');

    private static bool IsTitle(string title)
    {
        if (title.Length is 0 or > 96) return false;
        int count = 0;
        bool visible = false;
        foreach (var rune in title.EnumerateRunes())
        {
            if (++count > 48 || rune == Rune.ReplacementChar) return false;
            var category = Rune.GetUnicodeCategory(rune);
            if (category is UnicodeCategory.Control or UnicodeCategory.LineSeparator or UnicodeCategory.ParagraphSeparator ||
                category == UnicodeCategory.Format && rune.Value != 0x200d) return false;
            // Preserve joined emoji, but reject an entirely invisible title.
            if (category is not (UnicodeCategory.Format or UnicodeCategory.SpaceSeparator or
                UnicodeCategory.NonSpacingMark or UnicodeCategory.EnclosingMark)) visible = true;
        }
        return visible;
    }

    private static bool TryWindow(ReadOnlySpan<char> value, out nint window)
    {
        window = 0;
        if (value.IsEmpty) return true;
        bool hex = value.StartsWith("0x", StringComparison.OrdinalIgnoreCase);
        return value.Length <= 19 && !value.Contains('\0') && nint.TryParse(hex ? value[2..] : value,
            hex ? NumberStyles.AllowHexSpecifier : NumberStyles.None, CultureInfo.InvariantCulture, out window) &&
            window > 0;
    }

    private static CloudLetter? Parse(string state, string title, string id, string window)
    {
        LetterState? kind = state switch
        {
            "question" => LetterState.Question,
            "failed" => LetterState.Failed,
            "done" => LetterState.Done,
            _ => null
        };
        if (kind == null || !IsTitle(title) || !IsId(id) || !TryWindow(window, out var handle)) return null;
        return new CloudLetter(id, title.Trim(), kind.Value, DateTimeOffset.Now, handle);
    }

    internal static byte[]? Encode(string[] args)
    {
        if (args is not ["--notify", var state, var title, ..] || args.Length is not (3 or 5 or 7))
            return null;
        string? id = null, window = null;
        for (int i = 3; i < args.Length; i += 2)
        {
            if (args[i] == "--id" && id == null) id = args[i + 1];
            else if (args[i] == "--window" && window == null && args[i + 1].Length > 0) window = args[i + 1];
            else return null;
        }
        id ??= Guid.NewGuid().ToString("N");
        window ??= "";
        if (Parse(state, title, id, window) == null) return null;
        return Utf8.GetBytes(string.Join('\n', state, title, id, window));
    }

    internal static CloudLetter? Decode(ReadOnlySpan<byte> message)
    {
        if (message.Length is 0 or > MaxBytes) return null;
        try
        {
            return Utf8.GetString(message).Split('\n') is [var state, var title, var id, var window]
                ? Parse(state, title, id, window) : null;
        }
        catch (DecoderFallbackException) { return null; }
    }
}
