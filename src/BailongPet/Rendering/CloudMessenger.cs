using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

namespace BailongPet;

// Only the painted cloud receives clicks. Unlike the quota label it can be
// opened, but receiving mail and showing the cloud never activate a window.
internal sealed class CloudMessenger : PetSurface
{
    private readonly Action open;
    private readonly System.Windows.Forms.Timer reaction = new() { Interval = 50 };
    private DibSurface? buffer;
    private long began;
    private (Size Size, int Count, LetterState State, bool Contrast)? rendered;

    internal CloudMessenger(Action open)
    {
        this.open = open;
        reaction.Tick += (_,_) => Advance();
        Text = "小云捎信";
        Cursor = Cursors.Hand;
        AccessibleRole = AccessibleRole.PushButton;
        AccessibleDescription = "单击查看来信，右键打开桌宠菜单。";
    }

    protected override CreateParams CreateParams
    {
        get
        {
            var cp = base.CreateParams;
            cp.ExStyle |= 0x08000000; // WS_EX_NOACTIVATE
            return cp;
        }
    }

    internal void UpdateFor(Companion owner, int count, LetterState state, Rectangle? avoid, int? crown = null)
    {
        if (count <= 0 || !owner.Visible)
        {
            Hide();
            return;
        }
        var work = Screen.FromRectangle(owner.Bounds).WorkingArea;
        int width = Math.Min((54 * owner.DeviceDpi + 48) / 96, Math.Min(work.Width, work.Height));
        if (width <= 0) { Hide(); return; }
        var size = Dimensions(width);
        var position = Place(work, owner.Bounds, size, avoid, crown);
        if (Location != position || Size != size) Bounds = new Rectangle(position, size);
        var face = (size, count, state, SystemInformation.HighContrast);
        if (face != rendered || !Visible)
        {
            if (rendered?.State != state || !Visible) reaction.Stop();
            Present(size, count, state);
            string status = state switch
            {
                LetterState.Question => "有问题等你回答",
                LetterState.Failed => "有任务出错",
                LetterState.Done => "任务已完成",
                _ => throw new ArgumentOutOfRangeException(nameof(state))
            };
            AccessibleName = $"小云捎信，{count} 封来信，{status}";
            rendered = face;
        }
        if (!Visible) Show(owner);
        LayerPosition.Sync(this, owner);
    }

    // The owner coalesces arrivals. Repositioning, recolouring and changing
    // the count only redraw the current frame and never start a new cycle.
    private const int Duration = 550;
    private bool MayPlay => Visible && !Capture && Owner is Companion { AnimateMessenger: true };

    internal void Greet()
    {
        if (!MayPlay || reaction.Enabled) return;
        began = Environment.TickCount64;
        reaction.Start();
    }

    private void Advance()
    {
        if (!MayPlay || Environment.TickCount64 - began >= Duration) reaction.Stop();
        if (Visible && rendered is { } face) Present(face.Size, face.Count, face.State);
    }

    protected override void OnVisibleChanged(EventArgs e)
    {
        if (!Visible) reaction.Stop();
        base.OnVisibleChanged(e);
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        if (reaction.Enabled)
        {
            reaction.Stop();
            if (rendered is { } face) Present(face.Size, face.Count, face.State);
        }
        base.OnMouseDown(e);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            reaction.Dispose();
            buffer?.Dispose();
            buffer = null;
        }
        base.Dispose(disposing);
    }

    private void Present(Size size, int count, LetterState state)
    {
        float phase = reaction.Enabled ? Math.Clamp((Environment.TickCount64 - began) / (float)Duration, 0, 1) : 0;
        buffer ??= new DibSurface();
        Draw(buffer.Prepare(size), count, state, phase);
        buffer.Present(Handle, Location, size, Point.Empty);
    }

    internal static Point Place(Rectangle work, Rectangle pet, Size size, Rectangle? avoid, int? crown = null)
    {
        int gap = Math.Max(1, size.Width / 18);
        int x = pet.Right - pet.Width / 6;
        int mirrored = pet.Left + pet.Width / 6 - size.Width;
        int y = pet.Top + (crown ?? pet.Height / 8) + pet.Height / 8 - size.Height / 2;
        int ClampY(int top) => Math.Clamp(top, work.Top, work.Bottom - size.Height);
        int ClampX(int left) => Math.Clamp(left, work.Left, work.Right - size.Width);
        // A 200% side-seated pose leans all the way into the corner even
        // when its outer sixth is wide enough to contain a complete cloud.
        int near = pet.Right < work.Right && x <= work.Right - size.Width ? x : mirrored;
        int far = near == x ? mirrored : x;
        if (avoid is not { } quota) return new Point(ClampX(near), ClampY(y));

        near = ClampX(near);
        far = ClampX(far);
        quota.Inflate(gap, gap);
        // The quota moves beside the head if the pet is already at the top
        // of the screen. Try both shoulders before moving away from the pet.
        ReadOnlySpan<Point> options =
        [
            new(near, ClampY(y)), new(far, ClampY(y)),
            new(near, quota.Bottom), new(far, quota.Bottom),
            new(quota.Right, ClampY(y)), new(quota.Left - size.Width, ClampY(y)),
            new(near, quota.Top - size.Height)
        ];
        foreach (var point in options)
        {
            var candidate = new Rectangle(point, size);
            if (work.Contains(candidate) && !candidate.IntersectsWith(quota)) return point;
        }
        return new Point(near, ClampY(y));
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == 0x21) // WM_MOUSEACTIVATE
        {
            m.Result = 3; // MA_NOACTIVATE
            return;
        }
        base.WndProc(ref m);
        const int systemColorsChanged = 0x15, settingChanged = 0x1a, themeChanged = 0x31a;
        if (m.Msg is systemColorsChanged or settingChanged or themeChanged && Visible && rendered is { } face)
        {
            face.Contrast = SystemInformation.HighContrast;
            if (m.Msg == settingChanged && face == rendered) return;
            Present(face.Size, face.Count, face.State);
            rendered = face;
        }
    }

    protected override void OnMouseClick(MouseEventArgs e)
    {
        base.OnMouseClick(e);
        if (e.Button == MouseButtons.Left) open();
        else if (e.Button == MouseButtons.Right && Owner is Companion pet)
            pet.ShowMenu(PointToScreen(e.Location));
    }

    private static Size Dimensions(int width) => new(width, (width * 44 + 27) / 54);

    internal static Bitmap Sticker(int width, int count = 0, LetterState state = LetterState.Done)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(width);
        var size = Dimensions(width);
        var image = new Bitmap(size.Width, size.Height, PixelFormat.Format32bppPArgb);
        Draw(image, count, state);
        return image;
    }

    private static void Draw(Bitmap image, int count, LetterState state, float phase = 0)
    {
        var pose = state switch
        {
            LetterState.Question => CloudPose.Peek,
            LetterState.Failed => CloudPose.Worry,
            LetterState.Done => CloudPose.Cheer,
            _ => throw new ArgumentOutOfRangeException(nameof(state))
        };
        using var g = Graphics.FromImage(image);
        g.Clear(Color.Transparent);
        CloudPoseArt.PaintBadge(g, image.Size, pose, phase);
        if (count <= 0) return;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.ScaleTransform(image.Width / 54f, image.Height / 44f);
        DrawCount(g, count, state);
    }

    private static void DrawCount(Graphics g, int count, LetterState state)
    {
        var (fill, text) = state switch
        {
            LetterState.Question => (Color.FromArgb(255, 182, 76), Color.FromArgb(76, 33, 28)),
            LetterState.Failed => (Color.FromArgb(203, 55, 84), Color.White),
            LetterState.Done => (Color.FromArgb(96, 223, 228), Color.FromArgb(27, 49, 91)),
            _ => throw new ArgumentOutOfRangeException(nameof(state))
        };
        if (SystemInformation.HighContrast) (fill, text) = (SystemColors.Highlight, SystemColors.HighlightText);
        using var paper = new SolidBrush(fill);
        using var numeral = new SolidBrush(text);
        using var edge = new Pen(Color.FromArgb(74, 56, 116), 1.1f);
        g.FillEllipse(Brushes.White, 33.5f, 1, 19, 19);
        g.DrawEllipse(edge, 33.5f, 1, 19, 19);
        g.FillEllipse(paper, 35, 2.5f, 16, 16);
        using var digits = new GraphicsPath();
        using var font = new FontFamily("Segoe UI");
        using var style = StringFormat.GenericTypographic;
        digits.AddString(count > 99 ? "99+" : count.ToString(), font, (int)FontStyle.Bold,
            count > 99 ? 8 : count > 9 ? 10.5f : 13, PointF.Empty, style);
        var bounds = digits.GetBounds();
        g.TranslateTransform(43 - bounds.X - bounds.Width / 2, 10.5f - bounds.Y - bounds.Height / 2);
        g.FillPath(numeral, digits);
    }
}
