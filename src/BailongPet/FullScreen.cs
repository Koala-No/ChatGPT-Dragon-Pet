namespace BailongPet;

internal sealed partial class Companion
{
    private FullScreenWatch? fullScreenWatch;
    internal bool FullScreenPaused { get; private set; }

    private void ConfigureFullScreen()
    {
        if (prefs.HideInFullScreen)
        {
            EnsureFullScreenWatch()?.Check();
            return;
        }
        DisposeFullScreen();
        ApplyFullScreen(false);
    }

    // A shortcut revokes manual hiding. Check before Show so a full-screen
    // window never sees the pet or a sticker while the first event is pending.
    private bool DeferReveal()
    {
        if (Visible) return false;
        if (FullScreenPaused) return true;
        FullScreenPaused = EnsureFullScreenWatch(revealing: true)?.BlocksReveal() == true;
        return FullScreenPaused;
    }

    private FullScreenWatch? EnsureFullScreenWatch(bool revealing = false)
    {
        if (Disposing || IsDisposed || !prefs.HideInFullScreen) return null;
        if (!Visible && !FullScreenPaused && !revealing) return null;
        return fullScreenWatch ??= new FullScreenWatch(() => CurrentScreen.Bounds, ApplyFullScreen);
    }

    private void RefreshFullScreen() => EnsureFullScreenWatch()?.Refresh();

    internal void ApplyFullScreen(bool covered)
    {
        if (Disposing || IsDisposed || !placed) return;
        // A pet the user had already hidden must not wake up on return.
        if (covered ? !Visible : !FullScreenPaused) return;
        if (fullScreenWatch != null && (menuOpen || press.HasValue || stickers.Values.Any(s => s.Capture)))
        {
            fullScreenWatch.Refresh(160);
            return;
        }
        if (covered)
        {
            HidePet();
            FullScreenPaused = true;
            return;
        }
        FullScreenPaused = false;
        if (Visible) return;
        // PetSurface.ShowWithoutActivation keeps the returning app focused.
        Show();
        PlaceAt(Feet);
        if (!prefs.Quiet && !focus.Active) React(Gesture.Peek);
    }

    private void DisposeFullScreen()
    {
        fullScreenWatch?.Dispose();
        fullScreenWatch = null;
    }
}
