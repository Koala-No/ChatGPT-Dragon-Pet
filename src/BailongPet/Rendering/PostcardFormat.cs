using System.Buffers.Binary;
using System.Drawing.Imaging;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace BailongPet;

// Only the settings needed to reconstruct the print belong in the public PNG.
// Never serialize the live editor, timer, or a SkyTouch timestamp.
internal static class PostcardFormat
{
    private const int MaxText = 2048;
    private const int MaxFile = 16*1024*1024;
    // Keyword, no compression, method zero, empty language and translated keyword.
    private static ReadOnlySpan<byte> Prefix => "BailongPostcard\0\0\0\0\0"u8;

    private sealed record Actor(string Id, string Expression);
    private sealed record Mark(int Minutes, DateOnly Date);
    private sealed record Tap(float X, float Y);
    private sealed record Edit(int Version, string Scene, bool Original, Actor[] Actors, float Offset,
        string Message, DateOnly Date, Mark? Focus=null, Tap? Wish=null);

    private static readonly JsonSerializerOptions Json = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        RespectRequiredConstructorParameters = true,
        RespectNullableAnnotations = true,
        AllowDuplicateProperties = false,
        MaxDepth = 6
    };

    internal static byte[] Describe(Postcard card)
    {
        Validate(card);
        var first=card.Actors[0];
        var actors=card.Actors.Select(a => new Actor(a.Id.ToString(),
            a.Expression==Cel.Neutral ? "Neutral" : ((Gesture)a.Expression.Column).ToString())).ToArray();
        var edit=new Edit(1,card.Scene.ToString(),first.Original,actors,first.Offset,card.Message,card.Date,
            card.Memory is { } m ? new Mark(m.Minutes,m.Date) : null,
            card.Wish is { } t ? new Tap(t.X,t.Y) : null);
        byte[] data=[..Prefix,..JsonSerializer.SerializeToUtf8Bytes(edit,Json)];
        if (data.Length>MaxText) throw Invalid();
        return data;
    }

    internal static void WriteStill(Stream output, Bitmap image, byte[] text)
    {
        // Allow room for all four illustrated backdrops without repeatedly
        // copying the encoded image as the stream grows.
        using var encoded=new MemoryStream(5*1024*1024);
        image.Save(encoded,ImageFormat.Png);
        var png=encoded.GetBuffer().AsSpan(0,(int)encoded.Length);
        // The PNG signature (8 bytes) and IHDR (25 bytes) always come first.
        output.Write(png[..33]);
        Portrait.Chunk(output,"iTXt"u8,text);
        output.Write(png[33..]);
    }

    internal static Postcard Read(string path)
    {
        using var file=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read,1,FileOptions.RandomAccess);
        if (!Path.GetExtension(path).Equals(".png",StringComparison.OrdinalIgnoreCase) ||
            file.Length is <80 or >MaxFile) throw Invalid();
        try
        {
            Span<byte> signature=stackalloc byte[8];
            file.ReadExactly(signature);
            if (!signature.SequenceEqual((ReadOnlySpan<byte>)[137,80,78,71,13,10,26,10])) throw Invalid();
            var header=Small(file,"IHDR"u8,13);
            if (header.Length!=13 ||
                !header.AsSpan(8).SequenceEqual((ReadOnlySpan<byte>)[8,6,0,0,0])) throw Invalid();
            int width=Number(header), height=Number(header.AsSpan(4));
            bool animated=width==Postcard.Width/2 && height==Postcard.Height/2;
            if (!animated && (width!=Postcard.Width || height!=Postcard.Height)) throw Invalid();
            var card=Decode(Small(file,"iTXt"u8,MaxText));
            if (animated) CheckAnimation(file);
            else CheckPhoto(file);
            Small(file,"IEND"u8,0);
            if (file.Position!=file.Length) throw Invalid();
            return card;
        }
        catch (Exception e) when (e is JsonException or EndOfStreamException)
        {
            throw Invalid(e);
        }
    }

    private static Postcard Decode(ReadOnlySpan<byte> data)
    {
        if (!data.StartsWith(Prefix)) throw Invalid();
        var edit=JsonSerializer.Deserialize<Edit>(data[Prefix.Length..],Json);
        if (edit is not { Version:1, Actors.Length:>=1 and <=4 }) throw Invalid();
        var actors=new StationActor[edit.Actors.Length];
        for (int i=0;i<actors.Length;i++)
        {
            var actor=edit.Actors[i] ?? throw Invalid();
            var pose=actor.Expression=="Neutral" ? Cel.Neutral : Cel.Expression(Name<Gesture>(actor.Expression));
            actors[i]=new StationActor(Name<Character>(actor.Id),edit.Original,pose,edit.Offset);
        }
        var card=new Postcard(Name<StationBackdrop>(edit.Scene),actors,edit.Message,edit.Date,0,true,
            edit.Focus is { } m ? new FocusStamp(m.Minutes,m.Date) : null,
            edit.Wish is { } t ? new SkyTouch(t.X,t.Y,-.9) : null);
        Validate(card);
        return card;
    }

    private static T Name<T>(string name) where T:struct,Enum =>
        Enum.TryParse<T>(name,out var value) && Enum.IsDefined(value) && value.ToString()==name
            ? value : throw Invalid();

    private static void Validate(Postcard card)
    {
        if (!Enum.IsDefined(card.Scene) || card.Actors is not { Length:>=1 and <=4 } ||
            card.Message is not { Length:<=30 } || card.Memory is { Minutes:<1 or >120 } ||
            card.Wish is { } t && !(t.X is >=0 and <=1 && t.Y is >=0 and <=1)) throw Invalid();
        for (int i=0;i<card.Message.Length;i++)
        {
            char c=card.Message[i];
            if (char.IsControl(c) || c is '\u2028' or '\u2029') throw Invalid();
            if (!char.IsSurrogate(c)) continue;
            if (!char.IsSurrogatePair(card.Message,i)) throw Invalid();
            i++;
        }
        var seen=new HashSet<Character>();
        foreach (var actor in card.Actors)
        {
            var pose=actor.Expression;
            if (!Enum.IsDefined(actor.Id) || !seen.Add(actor.Id) ||
                actor.Original!=card.Actors[0].Original ||
                actor.Offset is not (>=-.210001f and <=.210001f) ||
                card.Actors.Length!=1 && actor.Offset!=0 ||
                pose!=Cel.Neutral && (pose.Column is <0 or >15 || pose!=Cel.Expression((Gesture)pose.Column)))
                throw Invalid();
        }
    }

    private static int Number(ReadOnlySpan<byte> data) => BinaryPrimitives.ReadInt32BigEndian(data);

    // Reuse the PNG writer's CRC for the bounded chunks we consume.
    private static byte[] Small(Stream file, ReadOnlySpan<byte> type, int limit)
    {
        Span<byte> tag=stackalloc byte[8];
        file.ReadExactly(tag);
        int length=Number(tag);
        if (length<0 || length>limit || !tag[4..].SequenceEqual(type)) throw Invalid();
        byte[] data=new byte[length];
        file.ReadExactly(data);
        file.ReadExactly(tag[..4]);
        using var check=new MemoryStream(12+length);
        Portrait.Chunk(check,type,data);
        if (!tag[..4].SequenceEqual(check.GetBuffer().AsSpan(8+length,4))) throw Invalid();
        return data;
    }

    // Walk chunk boundaries, skipping all compressed image data. A truncated
    // export must never replace the current draft, even if its JSON is intact.
    private static void CheckPhoto(Stream file)
    {
        Span<byte> tag=stackalloc byte[8];
        long end=file.Length-12;
        int count=0, bytes=0;
        while (file.Position<end)
        {
            if (++count>512) throw Invalid();
            file.ReadExactly(tag);
            int length=Number(tag);
            var type=tag[4..];
            if (length<1 || length>end-file.Position-4) throw Invalid();
            if (type.SequenceEqual("IDAT"u8)) bytes+=length;
            else if (bytes!=0 || !(length==1 && type.SequenceEqual("sRGB"u8) ||
                length==4 && type.SequenceEqual("gAMA"u8) || length==9 && type.SequenceEqual("pHYs"u8)))
                throw Invalid();
            file.Position+=length+4;
        }
        if (bytes<8) throw Invalid();
    }

    private static void CheckAnimation(Stream file)
    {
        var control=Small(file,"acTL"u8,8);
        if (control.Length!=8 || Number(control) is <1 or >180 || Number(control.AsSpan(4))!=0) throw Invalid();
        int frames=Number(control), sequence=0;
        Span<byte> tag=stackalloc byte[12];
        for (int i=0;i<frames;i++)
        {
            var frame=Small(file,"fcTL"u8,26).AsSpan();
            if (frame.Length!=26 || Number(frame)!=sequence++) throw Invalid();
            int w=Number(frame[4..]),h=Number(frame[8..]),x=Number(frame[12..]),y=Number(frame[16..]);
            if (w<=0 || h<=0 || x<0 || y<0 || x>Postcard.Width/2-w || y>Postcard.Height/2-h ||
                i==0 && (w!=Postcard.Width/2 || h!=Postcard.Height/2)) throw Invalid();
            // One image chunk per frame. fdAT's sequence number belongs to
            // the chunk, IDAT starts immediately with its compressed stream.
            file.ReadExactly(tag);
            int length=Number(tag);
            if (length<8 || length>file.Length-file.Position-12 ||
                !tag[4..8].SequenceEqual(i==0 ? "IDAT"u8 : "fdAT"u8) ||
                i!=0 && Number(tag[8..])!=sequence++) throw Invalid();
            file.Position+=length;
        }
    }

    private static InvalidDataException Invalid(Exception? inner=null) => new("这张图片没有可用的小站明信片数据。",inner);
}
