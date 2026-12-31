using System.Buffers.Binary;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using BailongPet;

internal static class MotionPrintCheck
{
    private sealed class Progress(Action<int> report) : IProgress<int>
    {
        public void Report(int value) => report(value);
    }

    private static void Require(bool ok, string message)
    {
        if (!ok) throw new InvalidOperationException(message);
    }

    internal static void Run(string folder)
    {
        var card=new Postcard(StationBackdrop.Winter,[
            new(Character.Bailong,false,Cel.Neutral),
            new(Character.Lanxi,false,Cel.Expression(Gesture.Wink)),
            new(Character.Liuguang,false,Cel.Neutral),
            new(Character.Douya,false,Cel.Neutral)
        ],"今天的第一朵雪花，落在窗沿上。",new DateOnly(2026,12,31),0,true);
        var scratch=Directory.CreateTempSubdirectory("Bailong-MotionPrint-");
        string path=Path.Combine(scratch.FullName,"冬日来信.png");
        void Export(IProgress<int>? progress=null, CancellationToken token=default, bool overwrite=true) =>
            Task.Run(() => MotionPrint.Save(card,path,progress,token,overwrite)).GetAwaiter().GetResult();
        void CheckOriginal() => Require(File.ReadAllText(path)=="keep" && scratch.GetFiles().Length==1,
            "An interrupted export changed the destination or left a temporary file");

        try
        {
            // No destination at selection time. A second writer finishes while
            // we are still rendering. The last attempted frame must not claim 100%.
            int last=-1;
            try
            {
                Export(new Progress(p =>
                {
                    if (p==0) AtomicPng.Write(path,false,file => file.Write("keep"u8));
                    last=p;
                }),overwrite:false);
                throw new InvalidOperationException("Replaced a file created during rendering");
            }
            catch (IOException) when (last==99) { }
            CheckOriginal();
            try
            {
                card.Save(path,clean:false,overwrite:false);
                throw new InvalidOperationException("A still print replaced an unapproved file");
            }
            catch (IOException) { }
            CheckOriginal();

            using var late=new CancellationTokenSource();
            try
            {
                AtomicPng.Write(path,true,file =>
                {
                    file.Write("discard"u8);
                    late.Cancel();
                },late.Token);
                throw new InvalidOperationException("Published after cancellation");
            }
            catch (OperationCanceledException) when (late.IsCancellationRequested) { }
            CheckOriginal();

            using var stop=new CancellationTokenSource();
            try
            {
                Export(new Progress(p => { if (p>=10) stop.Cancel(); }),stop.Token);
                throw new InvalidOperationException("The export ignored cancellation");
            }
            catch (OperationCanceledException) when (stop.IsCancellationRequested) { }
            CheckOriginal();

            using (File.Open(path,FileMode.Open,FileAccess.Read,FileShare.Read))
            {
                try
                {
                    Export();
                    throw new InvalidOperationException("Replaced a locked file");
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
            }
            CheckOriginal();

            var ticks=new List<int>();
            Export(new Progress(ticks.Add));
            Require(ticks is [0,..,100] && ticks.SequenceEqual(ticks.Distinct().Order()),"Progress out of order");
            Require(scratch.GetFiles().Length==1,"A successful export left a temporary file");
            Inspect(path);
            CheckStill(path,card);
            PostcardFormatCheck.Run(scratch.FullName);
            var read=PostcardFormat.Read(path);
            Require(read.Actors.SequenceEqual(card.Actors) && read with { Actors=card.Actors }==card,
                "Motion postcard lost its editor settings");
            File.Copy(path,Path.Combine(folder,"冬日来信.png"),true);
            Console.WriteLine($"OK motion postcard: 90 frames, {new FileInfo(path).Length:N0} bytes, collisions, cancellation and recovery");
        }
        finally
        {
            File.Delete(path);
            scratch.Delete();
        }
    }

    private static void Inspect(string path)
    {
        using var file=File.OpenRead(path);
        Require(file.Length<8*1024*1024,"Motion postcard over 8 MiB");
        file.Position=8;
        var header=Chunk("IHDR"u8);
        Require(header[8]==8 && header[9]==6,"Expected truecolor RGBA");
        Require(Chunk("iTXt"u8).AsSpan().StartsWith("BailongPostcard\0\0\0\0\0"u8),"Missing editor data");
        var animation=Chunk("acTL"u8);
        Require(Number(animation)==90 && Number(animation.AsSpan(4))==0,"Expected a looping animation");
        int sequence=0;
        for (int i=0; i<90; i++)
        {
            var frame=Chunk("fcTL"u8).AsSpan();
            Require(Number(frame)==sequence++ && BinaryPrimitives.ReadUInt16BigEndian(frame[20..])==1 &&
                BinaryPrimitives.ReadUInt16BigEndian(frame[22..])==15,"APNG order or delay");
            var area=new Rectangle(Number(frame[12..]),Number(frame[16..]),Number(frame[4..]),Number(frame[8..]));
            Require(area.Width>0 && area.Height>0 && new Rectangle(0,0,800,620).Contains(area),"Out-of-bounds frame");
            Require(frame[24]==0 && frame[25]==(i==0 ? 0 : 1),"Unexpected frame blending");
            if (i==0) Chunk("IDAT"u8);
            else Require(Number(Chunk("fdAT"u8))==sequence++,"APNG data order");
        }
        Require(Chunk("IEND"u8).Length==0 && file.Position==file.Length,"Missing PNG end");

        static int Number(ReadOnlySpan<byte> data) => BinaryPrimitives.ReadInt32BigEndian(data);
        byte[] Chunk(ReadOnlySpan<byte> expected)
        {
            Span<byte> tag=stackalloc byte[8];
            file.ReadExactly(tag);
            Require(tag[4..].SequenceEqual(expected),"Unexpected PNG chunk");
            var bytes=new byte[Number(tag)];
            file.ReadExactly(bytes);
            file.Position+=4;
            return bytes;
        }
    }

    private static void CheckStill(string path, Postcard card)
    {
        using var actual=new Bitmap(path);
        Require(actual.Size==new Size(800,620),"Static fallback size");
        using var reference=new Bitmap(800,620,PixelFormat.Format32bppPArgb);
        using var scene=new StationScene();
        using (var g=Graphics.FromImage(reference))
        {
            g.Clear(Postcard.Paper);
            var photo=Postcard.Picture(reference.Width);
            scene.Draw(g,photo.Location,photo.Width,card.Scene,card.Actors,card.Light,card.Effects);
            card.Sign(g,reference.Width);
        }
        Require(Pixels(actual).AsSpan().SequenceEqual(Pixels(reference)),"Fallback changed the photo or signature");

        static int[] Pixels(Bitmap image)
        {
            var pixels=new int[image.Width*image.Height];
            var bits=image.LockBits(new Rectangle(Point.Empty,image.Size),ImageLockMode.ReadOnly,PixelFormat.Format32bppArgb);
            try { Marshal.Copy(bits.Scan0,pixels,0,pixels.Length); }
            finally { image.UnlockBits(bits); }
            return pixels;
        }
    }
}
