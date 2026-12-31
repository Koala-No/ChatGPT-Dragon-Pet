using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace BailongPet;

internal static class MotionPrint
{
    private const ushort Fps = 15;
    private const int Frames = 6 * Fps;

    internal static void Save(Postcard card, string path, IProgress<int>? progress, CancellationToken stop,
        bool overwrite=true)
    {
        stop.ThrowIfCancellationRequested();
        if (card.Actors.Length is <1 or >4) throw new ArgumentOutOfRangeException(nameof(card));
        AtomicPng.Write(path,overwrite,file => Write(file,card,progress,stop),stop);
        progress?.Report(100);
    }

    private static void Write(Stream file, Postcard card, IProgress<int>? progress, CancellationToken stop)
    {
        var text=PostcardFormat.Describe(card);
        // Each export owns its seats, layers and hidden windows on this thread.
        using var scene=new StationScene();
        using var image=new Bitmap(Postcard.Width/2,Postcard.Height/2,PixelFormat.Format32bppPArgb);
        using (var g=Graphics.FromImage(image))
        {
            g.Clear(Postcard.Paper);
            card.Sign(g,image.Width);
        }
        var frame=Postcard.Picture(image.Width);
        var actors=new StationActor[card.Actors.Length];
        int[]? overlap=null;
        ApngWriter.Write(file,image.Size,Frames,Fps,text,(index,pixels) =>
        {
            progress?.Report(index*99/(Frames-1));
            stop.ThrowIfCancellationRequested();
            // Start the preview's blink cycle between gestures so every
            // neutral seat blinks once and no blink is cut by the loop.
            card.Actors.CopyTo(actors,0);
            StationActor.Blink(actors,.2+index/(double)Fps);
            Draw(index,pixels);
            // Snow, leaves and birds move in one direction and have different
            // periods. Dissolve into the second leading up to frame zero so
            // that the loop does not reverse or jump back at the seam.
            if (card.Effects && index>Frames-Fps)
            {
                overlap ??= new int[pixels.Length];
                Draw(index-Frames,overlap);
                double t=(index-Frames+Fps)/(double)Fps;
                int alpha=(int)Math.Round(256*t*t*(3-2*t));
                for (int i=0; i<pixels.Length; i++)
                {
                    int a=pixels[i], b=overlap[i];
                    if (a==b) continue;
                    pixels[i]=unchecked((int)0xff000000) | Mix(a>>16,b>>16,alpha)<<16
                        | Mix(a>>8,b>>8,alpha)<<8 | Mix(a,b,alpha);
                }
            }
            stop.ThrowIfCancellationRequested();
        });

        void Draw(int index, int[] pixels)
        {
            double now=card.Light+index/(double)Fps;
            // Replay the last tap once per loop, even if the user opened
            // the save dialog after the sparkles had faded from the preview.
            SkyTouch? wish=null;
            if (card.Wish is { } tap)
            {
                double period=Frames/(double)Fps;
                double start=card.Light-tap.At>=SkyTouch.Life ? card.Light+.4 : tap.At;
                wish=tap with { At=start+Math.Floor((now-start)/period)*period };
            }
            using (var g=Graphics.FromImage(image))
                scene.Draw(g,frame.Location,frame.Width,card.Scene,actors,now,card.Effects,wish:wish);
            var bits=image.LockBits(new Rectangle(Point.Empty,image.Size),ImageLockMode.ReadOnly,image.PixelFormat);
            try { Marshal.Copy(bits.Scan0,pixels,0,pixels.Length); }
            finally { image.UnlockBits(bits); }
        }
    }

    private static int Mix(int a, int b, int alpha) => ((byte)a*(256-alpha)+(byte)b*alpha+128)>>8;
}
