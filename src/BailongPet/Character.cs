using System.Text.Json.Serialization;

namespace BailongPet;

[JsonConverter(typeof(JsonStringEnumConverter<Character>))]
internal enum Character { Bailong, Lanxi, Liuguang, Douya }

internal sealed record CharacterProfile(Character Id, string Name, string Title, string Key, string IconFile)
{
    internal static readonly CharacterProfile[] All =
    [
        new(Character.Bailong, "星眠", "白龙娘", "xingmian", "Pet.ico"),
        new(Character.Lanxi, "澜汐", "小鲸娘", "lanxi", "Lanxi.ico"),
        new(Character.Liuguang, "琉光", "小猫娘", "liuguang", "Liuguang.ico"),
        new(Character.Douya, "豆芽", "豆包", "douya", "Douya.ico")
    ];

    public string Caption => $"{Name} · {Title}";
    private readonly SkinProfile chibi = new(Key, Name, IconFile, Id);
    private readonly SkinProfile full = new(Key + "-original", Name + "·原画", $"{Id}Original.ico", Id, Original:true);
    public SkinProfile SkinFor(bool original) => original ? full : chibi;
}

[JsonConverter(typeof(JsonStringEnumConverter<SkinSource>))]
internal enum SkinSource { FollowCharacter, [JsonStringEnumMemberName("Nailoong")] Legacy }

internal sealed record SkinProfile(string Key, string Name, string IconFile, Character? Character,
    SkinSource Source = SkinSource.FollowCharacter, bool Original = false)
{
    public Icon LoadIcon()
    {
        using var source = Layer.Asset(IconFile);
        using var icon = new Icon(source, 32, 32);
        return (Icon)icon.Clone();
    }
}
