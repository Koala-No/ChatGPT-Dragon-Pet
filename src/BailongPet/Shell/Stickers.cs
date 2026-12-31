using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

namespace BailongPet;

internal enum StickerId { Xiaoyun, Xiaoxing }

internal sealed class StickerPrefs
{
    public bool Enabled { get; set; }
    public bool Folded { get; set; }
    public int SizeDip { get; set; } = 196;
    public bool Pinned { get; set; } = true;
    public Point? Feet { get; set; }

    internal static void Validate(StickerPrefs? value, StickerId id)
    {
        if (value is null || value.SizeDip is not (128 or 196 or 288) ||
            (id == StickerId.Xiaoxing && value.Folded) ||
            value.Feet is { X: < -1000000 or > 1000000 } or { Y: < -1000000 or > 1000000 })
            throw new InvalidDataException($"{id} 贴纸设置无效。");
    }
}

internal sealed partial class Companion
{
    private readonly Dictionary<StickerId, StickerWindow> stickers = [];

    private StickerPrefs OptionsFor(StickerId id) => id switch
    {
        StickerId.Xiaoyun => prefs.Xiaoyun,
        StickerId.Xiaoxing => prefs.Xiaoxing,
        _ => throw new ArgumentOutOfRangeException(nameof(id))
    };

    private void ToggleSticker(StickerId id)
    {
        if (stickers.TryGetValue(id, out var window)) window.Close();
        else if (OptionsFor(id) is { Enabled: true } pending) SetStickerEnabled(pending, false);
        else ShowSticker(id);
    }

    // A second shortcut launch must reveal the existing layer, not toggle it off.
    private void ShowSticker(StickerId id)
    {
        var options = OptionsFor(id);
        // During a full-screen presentation keep only the request. The next
        // SyncStickerVisibility creates the window when the pet can reappear.
        if (DeferReveal())
        {
            SetStickerEnabled(options, true);
            return;
        }
        if (!Visible)
        {
            Show();
            PlaceAt(Feet);
        }
        if (stickers.TryGetValue(id, out var existing))
        {
            LayerPosition.Raise(existing, options.Pinned && editor == null);
            return;
        }
        var layer = new StickerWindow(id, options, SaveSticker);
        layer.FormClosed += (_, e) =>
        {
            stickers.Remove(id);
            if (e.CloseReason == CloseReason.UserClosing) SetStickerEnabled(options, false);
        };
        stickers.Add(id, layer);
        layer.Show();
        layer.SyncPin(editor != null);
        SetStickerEnabled(options, true);
    }

    private void SetStickerEnabled(StickerPrefs options, bool enabled)
    {
        if (options.Enabled == enabled) return;
        options.Enabled = enabled;
        SaveSticker();
    }

    private void SaveSticker()
    {
        SyncStickerZOrder();
        // Do not remember a temporary climbing or flight position as home.
        prefs.Save(settingsPath);
    }

    private void SyncStickerVisibility()
    {
        if (!Visible)
        {
            foreach (var layer in stickers.Values) layer.Hide();
            return;
        }
        foreach (var id in Enum.GetValues<StickerId>())
        {
            if (!OptionsFor(id).Enabled) continue;
            if (stickers.TryGetValue(id, out var layer))
            {
                layer.Show();
                layer.SyncPin(editor != null);
            }
            else ShowSticker(id);
        }
    }

    private void SyncStickerZOrder()
    {
        foreach (var layer in stickers.Values) layer.SyncPin(editor != null);
    }

    private void RepositionStickers()
    {
        foreach (var layer in stickers.Values) layer.FitToScreen();
    }

    private void DisposeStickers()
    {
        foreach (var layer in stickers.Values) layer.Dispose();
        stickers.Clear();
    }
}

// A static layered window. USER32 keeps the presented image, so no per-frame
// drawing, retained source bitmaps, polling, or secondary message loop is needed.
internal sealed class StickerWindow : PetSurface
{
    private readonly StickerId id;
    private readonly StickerPrefs options;
    private readonly Action save;
    private Point? grab;
    private bool ready, refitOnDrop;

    internal StickerWindow(StickerId id, StickerPrefs options, Action save)
    {
        this.id = id;
        this.options = options;
        this.save = save;
        Text = AccessibleName = id == StickerId.Xiaoyun ? "小云贴纸" : "小星贴纸";
        AccessibleDescription = "拖动摆放，右键调整贴纸或关闭。";
        Cursor = Cursors.Hand;
        var feet = options.Feet ?? InitialFeet(id, Screen.PrimaryScreen!.WorkingArea);
        Location = new Point(feet.X - Width / 2, feet.Y - Height);
    }

    internal static Point InitialFeet(StickerId id, Rectangle area) =>
        new(area.Left + area.Width * (id == StickerId.Xiaoyun ? 4 : 1) / 5, area.Top + area.Height / 3);

    internal void SyncPin(bool editing) => LayerPosition.Sync(this, options.Pinned && !editing);

    protected override void OnLoad(EventArgs e)
    {
        base.OnLoad(e);
        ready = true;
        FitToScreen();
    }

    internal void FitToScreen()
    {
        if (!ready || IsDisposed) return;
        if (grab.HasValue) { refitOnDrop = true; return; }
        var feet = options.Feet ?? InitialFeet(id, Screen.PrimaryScreen!.WorkingArea);
        var screen = Perch.On(Screen.FromPoint(new Point(feet.X, feet.Y - 1)), DeviceDpi);
        using var buffer = new DibSurface();
        var bounds = Draw(id, options, screen, feet, buffer);
        Size = bounds.Size;
        buffer.Present(Handle, bounds.Location, bounds.Size, Point.Empty);
        PresentedAt(bounds.Location);
        options.Feet = new Point(bounds.X + bounds.Width / 2, bounds.Bottom);
    }

    internal static Rectangle Draw(StickerId id, StickerPrefs options, Perch screen, Point feet, DibSurface buffer)
    {
        string name = id == StickerId.Xiaoxing ? "Xiaoxing" : options.Folded ? "Folded" : "Standing";
        using var stream = Layer.Asset($"Sticker.{name}.png");
        using var source = new Bitmap(stream);
        var crop = Ink(source);
        var area = screen.WorkArea;
        int pixels = Math.Min(Math.Min(area.Width, area.Height), (options.SizeDip * screen.Dpi + 48) / 96);
        int longest = Math.Max(crop.Width, crop.Height);
        int Scale(int value) => (value * pixels + longest - 1) / longest;
        var size = new Size(Scale(crop.Width), Scale(crop.Height));
        using var g = Graphics.FromImage(buffer.Prepare(size));
        g.CompositingMode = CompositingMode.SourceCopy;
        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
        g.PixelOffsetMode = PixelOffsetMode.Half;
        g.DrawImage(source, new Rectangle(Point.Empty, size), crop, GraphicsUnit.Pixel);
        return screen.Place(feet, size, false);
    }

    // Measure the opaque silhouette, not the padded canvas or faint edge noise.
    private static unsafe Rectangle Ink(Bitmap image)
    {
        int left = image.Width, top = image.Height, right = -1, bottom = -1;
        var data = image.LockBits(new Rectangle(Point.Empty, image.Size), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
        try
        {
            for (int y = 0; y < data.Height; y++)
            {
                var row = new ReadOnlySpan<uint>((byte*)data.Scan0 + y * data.Stride, data.Width);
                int first = row.IndexOfAnyInRange(0x80000000u, uint.MaxValue);
                if (first < 0) continue;
                left = Math.Min(first, left);
                right = Math.Max(right, row.LastIndexOfAnyInRange(0x80000000u, uint.MaxValue));
                top = Math.Min(top, y);
                bottom = y;
            }
        }
        finally { image.UnlockBits(data); }
        if (right < left) throw new InvalidDataException("贴纸没有可见内容。");
        return Rectangle.FromLTRB(left, top, right + 1, bottom + 1);
    }

    protected override void OnDpiChanged(DpiChangedEventArgs e)
    {
        base.OnDpiChanged(e);
        if (ready) BeginInvoke(FitToScreen);
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == 0x21 && MouseButtons == MouseButtons.Left)
        {
            m.Result = 3; // MA_NOACTIVATE while dragging.
            return;
        }
        base.WndProc(ref m);
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (e.Button != MouseButtons.Left) return;
        grab = e.Location;
        Capture = true;
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (grab is not Point offset) return;
        var point = PointToScreen(e.Location);
        var area = Screen.FromPoint(point).WorkingArea;
        Location = new Point(Math.Clamp(point.X - offset.X, area.Left, Math.Max(area.Left, area.Right - Width)),
            Math.Clamp(point.Y - offset.Y, area.Top, Math.Max(area.Top, area.Bottom - Height)));
    }

    protected override void OnMouseCaptureChanged(EventArgs e)
    {
        base.OnMouseCaptureChanged(e);
        if (Capture || !grab.HasValue || Disposing) return;
        grab = null;
        var feet = new Point(Left + Width / 2, Bottom);
        if (feet == options.Feet && !refitOnDrop) return;
        options.Feet = feet;
        if (refitOnDrop)
        {
            refitOnDrop = false;
            FitToScreen();
        }
        save();
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        if (e.Button == MouseButtons.Left) Capture = false;
        if (e.Button != MouseButtons.Right || grab.HasValue) return;
        using var menu = new ShellPopup(DeviceDpi);
        void Change(bool folded, int dip)
        {
            if (options.Folded == folded && options.SizeDip == dip) return;
            options.Folded = folded;
            options.SizeDip = dip;
            FitToScreen();
            save();
        }
        if (id == StickerId.Xiaoyun)
        {
            menu.Add(menu.Root, "小云捧信", () => Change(false, options.SizeDip), !options.Folded);
            menu.Add(menu.Root, "小云伴月", () => Change(true, options.SizeDip), options.Folded);
            menu.Separator(menu.Root);
        }
        foreach (var (dip, label) in new[] { (128, "小号"), (196, "中号"), (288, "大号") })
            menu.Add(menu.Root, label, () => Change(options.Folded, dip), options.SizeDip == dip);
        menu.Separator(menu.Root);
        menu.Add(menu.Root, "窗口置顶", () => { options.Pinned = !options.Pinned; save(); }, options.Pinned);
        menu.Add(menu.Root, "关闭贴纸", Close);
        menu.Track(Handle, PointToScreen(e.Location))?.Invoke();
    }
}
