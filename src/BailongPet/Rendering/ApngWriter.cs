using System.Buffers.Binary;
using System.IO.Compression;
using static BailongPet.Portrait;

namespace BailongPet;

// The first frame is a complete PNG. Later frames draw only changed pixels
// over that canvas, so a moving snowflake costs very little even on a photo.
internal static class ApngWriter
{
    internal static void Write(Stream output, Size size, int frames, ushort fps, ReadOnlySpan<byte> text,
        Action<int,int[]> render)
    {
        output.Write([137,80,78,71,13,10,26,10]);
        Span<byte> header = stackalloc byte[13];
        BinaryPrimitives.WriteInt32BigEndian(header,size.Width);
        BinaryPrimitives.WriteInt32BigEndian(header[4..],size.Height);
        header[8]=8;
        header[9]=6; // RGBA
        header[10..].Clear();
        Chunk(output,"IHDR"u8,header);
        Chunk(output,"iTXt"u8,text);
        BinaryPrimitives.WriteInt32BigEndian(header,frames);
        header[4..8].Clear(); // loop forever
        Chunk(output,"acTL"u8,header[..8]);

        // A short match search compresses the long transparent runs while
        // keeping exports responsive even on scenes with many moving lights.
        var compression = new ZLibCompressionOptions { CompressionLevel = 3 };
        using var compressed = new MemoryStream();
        var row = new byte[1 + size.Width * 4];
        var pixels = new int[size.Width * size.Height];
        var last = new int[pixels.Length];
        Span<byte> frame = stackalloc byte[26];
        int sequence = 0;
        for (int i=0; i<frames; i++)
        {
            render(i,pixels);
            bool first = i==0;
            var area = first ? new Rectangle(Point.Empty,size) : Changes(size,pixels,last);
            BinaryPrimitives.WriteInt32BigEndian(frame,sequence++);
            BinaryPrimitives.WriteInt32BigEndian(frame[4..],area.Width);
            BinaryPrimitives.WriteInt32BigEndian(frame[8..],area.Height);
            BinaryPrimitives.WriteInt32BigEndian(frame[12..],area.X);
            BinaryPrimitives.WriteInt32BigEndian(frame[16..],area.Y);
            BinaryPrimitives.WriteUInt16BigEndian(frame[20..],1);
            BinaryPrimitives.WriteUInt16BigEndian(frame[22..],fps);
            frame[24]=0; // retain the composited frame
            frame[25]=(byte)(first ? 0 : 1); // SOURCE, then OVER
            Chunk(output,"fcTL"u8,frame);

            compressed.SetLength(0);
            if (!first)
            {
                BinaryPrimitives.WriteInt32BigEndian(frame,sequence++);
                compressed.Write(frame[..4]);
            }
            using (var zlib = new ZLibStream(compressed,compression,leaveOpen:true))
            {
                row[0]=(byte)(first ? 1 : 0); // Sub for the photo, None for sparse updates
                for (int y=area.Top; y<area.Bottom; y++)
                {
                    int p=y*size.Width+area.Left, left=0, j=1;
                    for (int x=0; x<area.Width; x++,p++)
                    {
                        // The paper and scene are opaque. Transparent black
                        // therefore means exactly "keep the previous pixel".
                        int color=first || pixels[p]!=last[p] ? pixels[p] : 0;
                        row[j++]=(byte)((color>>16)-(left>>16));
                        row[j++]=(byte)((color>>8)-(left>>8));
                        row[j++]=(byte)(color-left);
                        row[j++]=(byte)((color>>24)-(left>>24));
                        if (first) left=color;
                    }
                    zlib.Write(row,0,j);
                }
            }
            Chunk(output,first ? "IDAT"u8 : "fdAT"u8,compressed.GetBuffer().AsSpan(0,(int)compressed.Length));
            (pixels,last)=(last,pixels);
        }
        Chunk(output,"IEND"u8,[]);
    }

    private static Rectangle Changes(Size size, ReadOnlySpan<int> pixels, ReadOnlySpan<int> last)
    {
        int left=size.Width, right=0, top=size.Height, bottom=0;
        for (int y=0; y<size.Height; y++)
        {
            int start=y*size.Width;
            var row=pixels.Slice(start,size.Width);
            var previous=last.Slice(start,size.Width);
            if (row.SequenceEqual(previous)) continue;
            top=Math.Min(top,y);
            bottom=y+1;
            int x=0;
            while (x<left && row[x]==previous[x]) x++;
            left=x;
            x=size.Width;
            while (x>right && row[x-1]==previous[x-1]) x--;
            right=x;
        }
        // APNG forbids empty rectangles. One transparent pixel holds the pose.
        return right==0 ? new Rectangle(0,0,1,1) : Rectangle.FromLTRB(left,top,right,bottom);
    }
}
