using System.Buffers.Binary;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO.Compression;

namespace BailongPet;

internal static class Portrait
{
    private static readonly Lock ExportLock = new();

    internal static string Export(Character character, bool fullLength)
    {
        string data = Program.DataDirectory;
        bool originalFile = !fullLength && character == Character.Bailong;
        if (originalFile && !Program.Preview) return Path.Combine(data, "白龙娘-8K.png");
        string name = fullLength ? character + "Original" : character.ToString();
        string path = Path.Combine(data, $"{name}-8K.png");
        lock (ExportLock)
        {
            if (File.Exists(path)) return path;
            Directory.CreateDirectory(data);
            string temporary = path + ".tmp";
            try
            {
                using var asset = Layer.Asset(originalFile ? "BailongPortrait.png" : $"{name}.png");
                using (var file = File.Create(temporary))
                {
                    if (originalFile) asset.CopyTo(file);
                    else
                    {
                        using var original = new Bitmap(asset);
                        WritePng(original,file);
                    }
                }
                File.Move(temporary, path);
            }
            finally { File.Delete(temporary); }
        }
        return path;
    }

    // Scale directly from the original into small strips. A full 8192² ARGB
    // canvas alone would consume 256 MiB before the PNG encoder runs.
    private static unsafe void WritePng(Bitmap original, Stream output)
    {
        const int rows = 128;
        double scale = 8192d / Math.Max(original.Width, original.Height);
        int w = (int)Math.Round(original.Width * scale), h = (int)Math.Round(original.Height * scale);
        output.Write([137, 80, 78, 71, 13, 10, 26, 10]);
        Span<byte> header = stackalloc byte[13];
        BinaryPrimitives.WriteInt32BigEndian(header, w);
        BinaryPrimitives.WriteInt32BigEndian(header[4..], h);
        header[8] = 8;
        header[9] = 6; // RGBA
        header[10..].Clear();
        Chunk(output, "IHDR"u8, header);

        using var tile = new Bitmap(w, rows, PixelFormat.Format32bppArgb);
        using var edges = new ImageAttributes();
        edges.SetWrapMode(WrapMode.TileFlipXY);
        using var compressed = new MemoryStream();
        byte[] scanline = new byte[1 + 4 * w];
        scanline[0] = 1; // PNG Sub filter
        using (var zlib = new ZLibStream(compressed, CompressionLevel.Fastest, leaveOpen: true))
        {
            for (int top = 0; top < h; top += rows)
            {
                using (var g = Graphics.FromImage(tile))
                {
                    g.CompositingMode = CompositingMode.SourceCopy;
                    g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    g.PixelOffsetMode = PixelOffsetMode.Half;
                    g.DrawImage(original, new Rectangle(0, -top, w, h), 0, 0,
                        original.Width, original.Height, GraphicsUnit.Pixel, edges);
                }
                var area = new Rectangle(0, 0, w, Math.Min(h - top, rows));
                var bits = tile.LockBits(area, ImageLockMode.ReadOnly, tile.PixelFormat);
                try
                {
                    for (int y = 0; y < area.Height; ++y)
                    {
                        byte* pixel = (byte*)bits.Scan0 + y * bits.Stride;
                        int r = 0, g = 0, b = 0, a = 0;
                        for (int j = 1; j < scanline.Length; j += 4, pixel += 4)
                        {
                            scanline[j] = (byte)(pixel[2] - r);
                            scanline[j + 1] = (byte)(pixel[1] - g);
                            scanline[j + 2] = (byte)(pixel[0] - b);
                            scanline[j + 3] = (byte)(pixel[3] - a);
                            r = pixel[2]; g = pixel[1]; b = pixel[0]; a = pixel[3];
                        }
                        zlib.Write(scanline);
                    }
                }
                finally { tile.UnlockBits(bits); }
                if (compressed.Length >= 262144) EmitData();
            }
        }
        EmitData();
        Chunk(output, "IEND"u8, []);

        void EmitData()
        {
            Chunk(output, "IDAT"u8, compressed.GetBuffer().AsSpan(0, (int)compressed.Length));
            compressed.SetLength(0);
        }
    }

    private static readonly uint[] CrcTable = Enumerable.Range(0, 256).Select(value =>
    {
        uint crc = (uint)value;
        for (int i = 0; i < 8; ++i) crc = (crc >> 1) ^ ((crc & 1) == 1 ? 0xedb88320u : 0);
        return crc;
    }).ToArray();

    internal static void Chunk(Stream output, ReadOnlySpan<byte> type, ReadOnlySpan<byte> bytes)
    {
        Span<byte> word = stackalloc byte[4];
        BinaryPrimitives.WriteInt32BigEndian(word, bytes.Length);
        output.Write(word);
        output.Write(type);
        output.Write(bytes);
        uint crc = uint.MaxValue;
        foreach (byte b in type) crc = CrcTable[(byte)(crc ^ b)] ^ (crc >> 8);
        foreach (byte b in bytes) crc = CrcTable[(byte)(crc ^ b)] ^ (crc >> 8);
        BinaryPrimitives.WriteUInt32BigEndian(word, ~crc);
        output.Write(word);
    }
}
