using BailongPet;
using System.Drawing.Imaging;

internal static class CloudMessengerCheck
{
    internal static void Run(string folder)
    {
        using var board = new Bitmap(800, 320, PixelFormat.Format24bppRgb);
        using (var g = Graphics.FromImage(board))
        {
            g.Clear(Color.FromArgb(246, 246, 252));
            using var night = new SolidBrush(Color.FromArgb(23, 25, 41));
            g.FillRectangle(night, 0, 160, 800, 160);
            (int Count, LetterState State)[] samples =
                [(0, LetterState.Done), (1, LetterState.Question), (7, LetterState.Failed), (32, LetterState.Done)];
            for (int i = 0; i < samples.Length; i++)
            {
                var (count, state) = samples[i];
                using var icon = CloudMessenger.Sticker(162, count, state);
                if (icon.Size != new Size(162, 132) || icon.GetPixel(0, 0).A != 0 ||
                    icon.GetPixel(81, 66).A < 240 || (icon.GetPixel(129, 30).A > 240) != (count > 0))
                    throw new InvalidDataException($"信使可点击区域或计数有误 {count}");
                g.DrawImageUnscaled(icon, 19 + 200 * i, 14);
                g.DrawImageUnscaled(icon, 19 + 200 * i, 174);
            }
        }
        board.Save(Path.Combine(folder, "messenger.png"), ImageFormat.Png);

        var work = new Rectangle(-1920, -80, 1920, 1032);
        foreach (int dpi in new[] { 96, 144, 192 })
        {
            int Px(int dip) => dip * dpi / 96;
            var size = new Size(Px(54), Px(44));
            foreach (int scale in new[] { 60, 100, 200 })
            {
                int w = Px(192) * scale / 100, h = Px(208) * scale / 100;
                var corner = new Rectangle(work.Right - w, work.Bottom - h, w, h);
                var left = new Rectangle(CloudMessenger.Place(work, corner, size, null), size);
                if (!work.Contains(left) || left.Right >= corner.Left + w / 2)
                    throw new InvalidDataException($"靠右侧坐时小云没有避开屏幕边界 {dpi} dpi，{scale}%");
            }
            var pet = new Rectangle(work.Location, new Size(Px(192), Px(208)));
            var badge = new Rectangle(pet.Right, pet.Top, Px(230), Px(76));
            var marker = new Rectangle(CloudMessenger.Place(work, pet, size, badge, Px(5)), size);
            if (!work.Contains(marker) || marker.IntersectsWith(badge))
                throw new InvalidDataException($"小云没有避开额度气泡 {dpi} dpi");
        }
        Console.WriteLine("Cloud messenger: counts, transparency, screen edges and quota avoidance passed.");
    }
}
