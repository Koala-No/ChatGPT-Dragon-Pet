using System.Buffers.Binary;
using System.Text;
using System.Text.Json;
using BailongPet;

internal static class PostcardFormatCheck
{
    internal static void Run(string folder)
    {
        string path=Path.Combine(folder,"回信.PNG");
        var day=new DateOnly(2024,2,29);
        var card=new Postcard(StationBackdrop.Seaside,
            [new(Character.Lanxi,true,Cel.Expression(Gesture.Hush),.29f-.5f)],
            "海风🌊"+new string('。',26),day,194.558,false,
            new FocusStamp(120,day.AddDays(-1)),new SkyTouch(0,1,193.789));
        try
        {
            card.Save(path,false);
            var read=PostcardFormat.Read(path);
            var expected=card with { Light=0, Effects=true, Wish=new SkyTouch(0,1,-.9) };
            if (!read.Actors.SequenceEqual(card.Actors) || read with { Actors=card.Actors }!=expected)
                throw new InvalidOperationException("The postcard did not round-trip");
            var png=File.ReadAllBytes(path);
            int size=BinaryPrimitives.ReadInt32BigEndian(png.AsSpan(33));
            string data=Encoding.UTF8.GetString(png,41,size);
            const string prefix="BailongPostcard\0\0\0\0\0";
            if (!png.AsSpan(37,4).SequenceEqual("iTXt"u8) || !data.StartsWith(prefix,StringComparison.Ordinal) ||
                !data.Contains("海风") || data.Contains("194.558") || data.Contains("193.789"))
                throw new InvalidOperationException("Unexpected public text or private timing information");
            using var json=JsonDocument.Parse(data[prefix.Length..]);
            Only(json.RootElement,"version","scene","original","actors","offset","message","date","focus","wish");
            Only(json.RootElement.GetProperty("actors")[0],"id","expression");
            Only(json.RootElement.GetProperty("focus"),"minutes","date");
            Only(json.RootElement.GetProperty("wish"),"x","y");

            // Recompute the CRC after each change so this tests parsing and
            // validation independently from the envelope integrity checks.
            string actor=json.RootElement.GetProperty("actors")[0].GetRawText();
            string offset=json.RootElement.GetProperty("offset").GetRawText();
            Alter("BailongPostcard","OtherPostcard");
            Alter("\"version\":1","\"version\":2");
            Alter("\"version\":1","\"version\":1,\"version\":1");
            Alter("\"version\":1","\"version\":1,\"path\":\"ignored\"");
            Alter("Seaside","0");
            Alter("Lanxi","Unknown");
            Alter("Hush","Wave");
            Alter(actor,"");
            Alter(actor,"null");
            Alter(actor,actor+","+actor,zeroOffset:true);
            Alter(actor,actor+","+actor.Replace("Lanxi","Bailong"));
            Alter(offset,"0.22");
            Alter(offset,"1e99");
            Alter("海风","海风吹");
            Alter("海风","\\n");
            Alter("海风","\\ud800");
            Alter("2024-02-29","2025-02-29");
            Alter("\"minutes\":120","\"minutes\":121");
            Alter("\"x\":0","\"x\":-0.01");
            Alter("\"y\":1","\"y\":1.01");
            Alter("海风",new string('x',2048));

            foreach (int position in new[] { 0, 32, 41+size, png.Length-1 })
            {
                png[position]^=1;
                File.WriteAllBytes(path,png);
                Reject("corrupt PNG at "+position);
                png[position]^=1;
            }
            File.WriteAllBytes(path,png.AsSpan(0,png.Length-13));
            Reject("truncated print");
            using (var file=File.OpenWrite(path)) file.SetLength(16*1024*1024+1);
            Reject("oversized image");
            card.Save(path,true);
            if (File.ReadAllBytes(path).AsSpan().IndexOf("BailongPostcard"u8)>=0)
                throw new InvalidOperationException("Clean view contains editor settings");
            Reject("clean view");
            Console.WriteLine("OK editable postcard: public fields, Unicode, bounds, corruption and clean view");

            void Alter(string old, string value, bool zeroOffset=false)
            {
                string altered=data.Replace(old,value);
                if (altered==data) throw new InvalidOperationException("Missing test value "+old);
                if (zeroOffset) altered=altered.Replace(offset,"0");
                using (var file=File.Create(path))
                {
                    file.Write(png.AsSpan(0,33));
                    Portrait.Chunk(file,"iTXt"u8,Encoding.UTF8.GetBytes(altered));
                    file.Write(png.AsSpan(45+size));
                }
                Reject(old);
            }
        }
        finally { File.Delete(path); }

        void Reject(string reason)
        {
            try { PostcardFormat.Read(path); }
            catch (InvalidDataException) { return; }
            throw new InvalidOperationException("Accepted invalid postcard: "+reason);
        }
    }

    private static void Only(JsonElement item, params string[] fields)
    {
        if (!item.EnumerateObject().Select(p => p.Name).Order().SequenceEqual(fields.Order()))
            throw new InvalidOperationException("Unexpected public postcard fields");
    }
}
