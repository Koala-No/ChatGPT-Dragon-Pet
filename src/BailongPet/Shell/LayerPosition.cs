using System.ComponentModel;
using System.Runtime.InteropServices;

namespace BailongPet;

internal static class LayerPosition
{
    private const int Top = 0, TopMost = -1, NotTopMost = -2;

    // Form.TopMost may activate a form on each Show, even when the form
    // requests ShowWithoutActivation. Use the native style for these layers.
    internal static bool IsPinned(Form surface)
    {
        const int extendedStyle = -20, topMost = 0x8;
        return surface.IsHandleCreated && (GetWindowLongW(surface.Handle, extendedStyle) & topMost) != 0;
    }

    internal static void Sync(Form surface, Form owner) => Sync(surface, IsPinned(owner));

    internal static void ShowOwned(Form surface, Form owner)
    {
        if (surface.Visible) return;
        surface.Show(owner);
        Sync(surface, owner);
    }

    internal static bool Sync(Form surface, bool desired)
    {
        if (!surface.IsHandleCreated || IsPinned(surface) == desired) return false;
        Position(surface, desired ? TopMost : NotTopMost);
        return true;
    }

    // A shortcut can target an already pinned window hidden behind another.
    internal static void Raise(Form surface, bool pinned) => Position(surface, pinned ? TopMost : Top);

    private static void Position(Form surface, nint after)
    {
        const uint noSize = 1, noMove = 2, noActivate = 0x10, noOwnerZOrder = 0x200;
        if (!SetWindowPos(surface.Handle, after, 0, 0, 0, 0, noSize | noMove | noActivate | noOwnerZOrder))
            throw new Win32Exception();
    }

    [DllImport("user32.dll")] private static extern int GetWindowLongW(nint window, int index);
    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool SetWindowPos(nint window, nint after, int x, int y, int width, int height, uint flags);
}
