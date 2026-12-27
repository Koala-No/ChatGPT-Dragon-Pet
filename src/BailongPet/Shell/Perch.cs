namespace BailongPet;

internal enum Wall { None, Left, Right }

// The bottom of the main window always stays on the desktop side of the taskbar.
internal readonly record struct Perch(Rectangle Bounds, Rectangle WorkArea, int Dpi)
{
    public static Perch On(Screen screen, int dpi) => new(screen.Bounds, screen.WorkingArea, dpi);
    public int Depth => Bounds.Bottom - WorkArea.Bottom;
    public bool Available => Depth >= Dpi / 6;
    public bool Catches(Point feet) => Available && feet.Y >= WorkArea.Bottom - Dpi / 4;

    public Wall NearWall(int centerX, int width)
    {
        int margin = Math.Min(width / 2 + Dpi / 3, WorkArea.Width / 2 - 1);
        if (centerX <= WorkArea.Left + margin) return Wall.Left;
        if (centerX >= WorkArea.Right - margin) return Wall.Right;
        return Wall.None;
    }

    public Rectangle Place(Point feet, Size size, bool seated)
    {
        var side = seated ? NearWall(feet.X, size.Width) : Wall.None;
        int left = side switch
        {
            Wall.Left => WorkArea.Left,
            Wall.Right => WorkArea.Right - size.Width,
            _ => Math.Clamp(feet.X - size.Width / 2, WorkArea.Left, WorkArea.Right - size.Width)
        };
        int bottom = seated ? WorkArea.Bottom : Math.Clamp(feet.Y, WorkArea.Top + size.Height, WorkArea.Bottom);
        return new Rectangle(left, bottom - size.Height, size.Width, size.Height);
    }
}

internal class PetSurface : Form
{
    protected PetSurface()
    {
        AutoScaleMode = AutoScaleMode.None;
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.Manual;
    }

    protected override bool ShowWithoutActivation => true;

    // UpdateLayeredWindow moves the actual HWND without WM_WINDOWPOSCHANGED.
    // Synchronize the managed bounds without issuing a second SetWindowPos.
    internal void PresentedAt(Point origin)
    {
        if (Location != origin)
            UpdateBounds(origin.X,origin.Y,Width,Height,ClientSize.Width,ClientSize.Height);
    }

    protected override CreateParams CreateParams
    {
        get
        {
            var cp = base.CreateParams;
            const int layered = 0x80000, toolWindow = 0x80, appWindow = 0x40000;
            cp.ExStyle = (cp.ExStyle & ~appWindow) | layered | toolWindow;
            return cp;
        }
    }
}

// A decorative layer never captures a click, even over another process.
internal abstract class PassThroughSurface : PetSurface
{
    protected override CreateParams CreateParams
    {
        get
        {
            var cp = base.CreateParams;
            const int transparent = 0x20, noActivate = 0x08000000;
            cp.ExStyle |= transparent | noActivate;
            return cp;
        }
    }
}

internal sealed class Hem : PassThroughSurface;
