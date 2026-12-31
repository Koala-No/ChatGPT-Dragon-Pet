using BailongPet;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Text.Json;

internal static class CompanionArtCheck
{
    public static void Run(string folder)
    {
        var size = new Size(192, 208);
        var area = new Rectangle(0, 0, 1008, 216);
        using var proof = new Bitmap(area.Width, area.Height*4);
        using var sheet = new Bitmap(size.Width*7, (size.Height+24)*3);
        using var tiles = Graphics.FromImage(sheet);
        using var g = Graphics.FromImage(proof);
        tiles.Clear(Color.FromArgb(44,43,63));
        g.Clear(Color.FromArgb(44,43,63));

        using var layer = new Layer();
        using var rail = new Bitmap(area.Width, area.Height, PixelFormat.Format32bppPArgb);
        using var sprite = new Bitmap(size.Width, size.Height, PixelFormat.Format32bppPArgb);
        using var seat = new Bitmap(size.Width, size.Height + 24, PixelFormat.Format32bppPArgb);
        foreach (var profile in CharacterProfile.All)
        {
            layer.SetCharacter(profile.Id);
            int row = (int)profile.Id;
            bool left = (row & 1) != 0;
            var pose = Cel.Ride(left ? Wall.Left : Wall.Right, row == 2);
            var rider = new Rectangle(128 + row*162, 7, size.Width, size.Height);
            layer.Render(pose, sprite);
            using (var paint = Graphics.FromImage(rail))
            {
                paint.Clear(Color.Transparent);
                paint.SmoothingMode = SmoothingMode.AntiAlias;
                paint.PixelOffsetMode = PixelOffsetMode.HighQuality;
                paint.DrawImageUnscaled(sprite, rider.Location);
                Zipline.Draw(paint, area, rider, layer.Handle(size,pose.Column));
            }
            for (int x=0; x<area.Width; x++)
            {
                int y = 0;
                while (y < 39 && rail.GetPixel(x,y).A < 45) y++;
                if (y >= 39) throw new InvalidOperationException($"{profile.Name} 滑索在 x={x} 处断开。");
            }
            g.DrawImageUnscaled(rail,0,row*area.Height);
            if (row == 0) continue;

            var poses = new[] { Cel.Neutral, Cel.Look(14), Cel.Neutral.AtTaskbar(),
                Cel.Expression(Gesture.HighFive).AtTaskbar(), Cel.Climb(Wall.Left,new ClimbCycle(40,10,.45f,true)),
                Cel.Walk(Wall.Right,2), Cel.Boat(left ? Wall.Left : Wall.Right,2,true) };
            for (int col=0; col<poses.Length; col++)
            {
                var p = poses[col];
                var cell = p.OnEdge ? seat : sprite;
                layer.Render(p,cell,size.Height);
                tiles.DrawImageUnscaled(cell,col*size.Width,(row-1)*seat.Height);
                if (p.OnEdge && !Enumerable.Range(0,cell.Width).Any(x=>cell.GetPixel(x,size.Height).A>100))
                    throw new InvalidOperationException($"{profile.Name} 坐姿未触及任务栏。");
            }
            layer.ReleaseAnimation();
        }
        proof.Save(Path.Combine(folder,"滑索.png"), ImageFormat.Png);
        sheet.Save(Path.Combine(folder,"桌宠.png"), ImageFormat.Png);
        Console.WriteLine($"Cable continuity and landing anchors verified for {area.Width} columns per rider.");
    }
}
