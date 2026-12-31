using BailongPet;
using System.Diagnostics;
using System.Drawing.Imaging;

internal static class ClimbCheck
{
    public static void Run(string folder)
    {
        Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
        Directory.CreateDirectory(folder);
        using var layer = new Layer();
        using var pose = new Bitmap(576, 624, PixelFormat.Format32bppPArgb);
        CheckSteps(layer, pose, 904, 0, Wall.Right, Path.Combine(folder, "climb.png"));
        CheckSteps(layer, pose, 0, 904, Wall.Left, Path.Combine(folder, "descend.png"));
    }

    private static void CheckSteps(Layer layer, Bitmap pose, int from, int to, Wall wall, string output)
    {
        float scale = ClimbCycle.Scale(pose.Height);
        int count = ClimbCycle.Steps(from - to, pose.Height);
        using var sheet = new Bitmap(4 * 440, 2 * 562);
        using var g = Graphics.FromImage(sheet);
        g.Clear(Color.FromArgb(58, 55, 76));
        int edge = wall == Wall.Right ? 439 : 0;
        var crop = new Rectangle(wall == Wall.Right ? pose.Width - 440 : 0, 26, 440, 562);
        float maxSlip = 0;
        var clock = Stopwatch.StartNew();
        for (int step = 0; step < 2; step++)
        {
            var (top, start) = ClimbCycle.Sample(from, to, pose.Height, (double)step / count);
            bool near = !start.MovingNear;
            var support = ClimbRig.Toe(start.Contact(near, true), near);
            float plantedToe = top + support.Y * scale;
            float plantedHand = top + start.Contact(!near, false).Y * scale;
            float previousGap = ClimbRig.Toe(start.Contact(!near, true), !near).Y - support.Y;
            bool passed = false;
            for (int tick = 0; tick <= 24; tick++)
            {
                var (y, cycle) = ClimbCycle.Sample(from, to, pose.Height, (step + tick / 24d) / count);
                var toe = ClimbRig.Toe(cycle.Contact(near, true), near);
                var hand = cycle.Contact(!near, false);
                maxSlip = Math.Max(maxSlip, Math.Abs(y + toe.Y * scale - plantedToe));
                maxSlip = Math.Max(maxSlip, Math.Abs(y + hand.Y * scale - plantedHand));
                if (toe.X != support.X || hand.Release != 0 || maxSlip > .01f)
                    throw new InvalidOperationException("Wall contact moved during load transfer.");
                var advancing = cycle.Contact(!near, true);
                var freeToe = ClimbRig.Toe(advancing, !near);
                float gap = freeToe.Y - toe.Y;
                if (Math.Abs(gap) > 65 || freeToe.Y > 508)
                    throw new InvalidOperationException($"Foot extends outside the tucked stance: separation {gap:F1}, toe {freeToe.Y:F1}.");
                if (previousGap * gap <= 0)
                {
                    if (toe.X - freeToe.X < 50 || advancing.Roll < 20)
                        throw new InvalidOperationException("The swinging shoe failed to clear the planted one.");
                    passed = true;
                }
                previousGap = gap;
                if (tick == 24)
                {
                    if (!passed || advancing.Release != 0 || advancing.Roll != 0)
                        throw new InvalidOperationException("The step ended before the free foot landed.");
                    break;
                }
                layer.Render(Cel.Climb(wall, cycle), pose);
                if (tick % 6 != 0) continue;
                var dest = new Rectangle(tick / 6 * 440, step * 562, 440, 562);
                g.DrawImage(pose, dest, crop, GraphicsUnit.Pixel);
                g.DrawLine(Pens.Silver, dest.Left + edge, dest.Top, dest.Left + edge, dest.Bottom - 1);
            }
        }
        Console.WriteLine($"{wall}: 48 poses {clock.ElapsedMilliseconds} ms. Support displacement {maxSlip:F5}px.");
        sheet.Save(output, ImageFormat.Png);
    }
}
