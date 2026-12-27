using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace BailongPet;

// The sprite stream is a view over the assembly resource. Rust decodes directly
// into the PArgb surface used by GDI+, at the requested resolution.
internal sealed class Texture : IDisposable
{
    internal readonly string Name;
    private readonly int[] index = new int[9];
    private readonly Bitmap?[] frames = new Bitmap?[4];
    private float currentScale;

    internal Texture(string name)
    {
        Name = name;
        using var stream = Layer.Asset(Name + ".sprite");
        stream.ReadExactly(MemoryMarshal.AsBytes(index.AsSpan()));
        if (index[4] != 36 || index[8] != stream.Length) throw new InvalidDataException(name);
    }

    internal Bitmap Bitmap => AtScale(1);
    internal Bitmap AtScale(float scale)
    {
        if (currentScale != scale)
        {
            Evict();
            currentScale = scale;
        }
        return frames[0] ??= DecodeTile(0,index[0],index[1],scale);
    }

    internal void Paint(Graphics g, RectangleF target, Rectangle source)
    {
        int col = source.X >= index[2] ? 1 : 0;
        int row = source.Y >= index[3] ? 1 : 0;
        int tile = row * 2 + col;
        int w = col==0 ? index[2] : index[0]-index[2];
        int h = row==0 ? index[3] : index[1]-index[3];
        source.Offset(-col*index[2],-row*index[3]);
        var bitmap = frames[tile] ??= DecodeTile(tile,w,h,1);
        g.DrawImage(bitmap,target,source,GraphicsUnit.Pixel);
    }

    private unsafe Bitmap DecodeTile(int tile,int width,int height,float scale)
    {
        using var stream = (UnmanagedMemoryStream)Layer.Asset(Name + ".sprite");
        stream.Position = index[4+tile];
        nuint length = (nuint)(index[5+tile]-index[4+tile]);
        int w = (int)Math.Round(width * scale);
        int h = (int)Math.Round(height * scale);
        var bitmap = new Bitmap(w,h,PixelFormat.Format32bppPArgb);
        var map = bitmap.LockBits(new Rectangle(0,0,w,h), ImageLockMode.WriteOnly, bitmap.PixelFormat);
        int status;
        try { status = Decode(stream.PositionPointer,length,map.Scan0,map.Stride,w,h); }
        finally { bitmap.UnlockBits(map); }
        if (status == 0) return bitmap;
        bitmap.Dispose();
        throw new InvalidDataException($"无法加载动画贴图 {Name} ({status})");
    }

    public void Evict()
    {
        foreach (var bitmap in frames) bitmap?.Dispose();
        Array.Clear(frames);
    }

    public void Dispose() => Evict();

    [DllImport("bailong_pixels.dll", EntryPoint = "sprite_decode", ExactSpelling = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.AssemblyDirectory | DllImportSearchPath.System32)]
    private static extern unsafe int Decode(byte* src, nuint length, nint dst, int stride, int width, int height);
}
