using System.Drawing.Drawing2D;

namespace BailongPet;

// Rows keep their own native focus, tab order and accessibility objects. Only
// the outside ends of a group are rounded, like a single sheet of paper.
internal enum RowPart { Single, First, Middle, Last }

internal static class SettingsChrome
{
    internal const TextFormatFlags Caption = TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix |
        TextFormatFlags.SingleLine | TextFormatFlags.NoPadding;
    internal const TextFormatFlags Center = Caption | TextFormatFlags.HorizontalCenter;
    internal const AnchorStyles Stretch = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
    internal const AnchorStyles AlignRight = AnchorStyles.Top | AnchorStyles.Right;
    internal const int MinimumPageWidth = 488;

    // Reserve the scrollbar before deciding whether the navigation rail fits.
    // Size - ClientSize may already include a scrollbar after a monitor change.
    internal static bool Fit(Form window, Size design, bool center, Size? narrow = null, int minimumWidth = 0)
    {
        var work = Screen.FromControl(window).WorkingArea;
        int barWidth = SystemInformation.GetVerticalScrollBarWidthForDpi(window.DeviceDpi);
        int barHeight = SystemInformation.GetHorizontalScrollBarHeightForDpi(window.DeviceDpi);
        var frame = window.Size-window.ClientSize;
        if (window.VerticalScroll.Visible) frame.Width -= barWidth;
        if (window.HorizontalScroll.Visible) frame.Height -= barHeight;
        Size OuterSize(Size layout)
        {
            var outer = window.LogicalToDeviceUnits(layout)+frame;
            if (outer.Height > work.Height) outer.Width += barWidth;
            if (outer.Width > work.Width) outer.Height += barHeight;
            return outer;
        }
        bool compact = false;
        if (narrow is Size alternate && OuterSize(design).Width > work.Width)
        {
            compact = true;
            design = alternate;
        }
        var target = OuterSize(design);
        if (minimumWidth > 0 && target.Width > work.Width)
        {
            int overflow = (int)Math.Ceiling((target.Width-work.Width)*96d/window.DeviceDpi);
            design.Width = Math.Max(minimumWidth,design.Width-overflow);
            target = OuterSize(design);
        }
        int width = Math.Min(target.Width,work.Width), height = Math.Min(target.Height,work.Height);
        int x = center ? work.Left+(work.Width-width)/2 : Math.Clamp(window.Left,work.Left,work.Right-width);
        int y = center ? work.Top+(work.Height-height)/2 : Math.Clamp(window.Top,work.Top,work.Bottom-height);
        window.AutoScrollMinSize = window.LogicalToDeviceUnits(design);
        window.Bounds = new Rectangle(x,y,width,height);
        return compact;
    }

    // Split the full span first, so fractional scale factors cannot leave an
    // extra gap at the end of a row. Coordinates are already in device pixels.
    internal static void Columns(IReadOnlyList<Control> items,int left,int right,int gap,int columns = 0)
    {
        if (columns == 0) columns = items.Count;
        int span = right-left+gap;
        for (int i=0; i<items.Count; i++)
        {
            int column = i % columns;
            int x = left + span*column/columns;
            int end = left + span*(column+1)/columns-gap;
            items[i].SetBounds(x,0,end-x,0,BoundsSpecified.X | BoundsSpecified.Width);
        }
    }

    internal static bool Hovered(Control control) =>
        control.Enabled && control.ClientRectangle.Contains(control.PointToClient(Cursor.Position));

    internal static Rectangle Surface(Control control, Graphics g, FluentPalette colors, Color fill,
        RowPart part = RowPart.Single, bool selected = false, int radius = 15)
    {
        int P(int n) => control.LogicalToDeviceUnits(n);
        g.Clear(control.Parent?.BackColor ?? colors.Background);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        int border = selected ? P(2) : 1;
        int pad = (border+1)/2;
        var bounds = Rectangle.Inflate(control.ClientRectangle,-pad,-pad);
        int corner = P(radius);
        bool joinedAbove = part is RowPart.Middle or RowPart.Last;
        var sheet = Rectangle.FromLTRB(bounds.Left,joinedAbove ? -corner : bounds.Top,
            bounds.Right,part is RowPart.First or RowPart.Middle ? control.Height+corner : bounds.Bottom);
        var diameter = new Size(corner * 2,corner * 2);
        using var background = new SolidBrush(fill);
        using var outline = new Pen(selected ? colors.Accent : colors.Stroke,border);
        g.FillRoundedRectangle(background,sheet,diameter);
        g.DrawRoundedRectangle(outline,sheet,diameter);
        if (joinedAbove) g.DrawLine(outline,P(52),0,control.Width-P(18),0);
        return bounds;
    }

    internal static void SegmentRail(Control row, Graphics g, Rectangle box, FluentPalette colors, Color surface)
    {
        int corner = row.LogicalToDeviceUnits(26);
        var radius = new Size(corner,corner);
        using var fill = new SolidBrush(surface);
        using var line = new Pen(colors.Stroke);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.FillRoundedRectangle(fill,box,radius);
        g.DrawRoundedRectangle(line,box,radius);
    }

    internal static void Focus(Control control, Graphics g, Color color)
    {
        int inset = control.LogicalToDeviceUnits(3);
        int corner = control.LogicalToDeviceUnits(10);
        using var pen = new Pen(color,Math.Max(1,control.DeviceDpi/72f));
        g.DrawRoundedRectangle(pen,Rectangle.Inflate(control.ClientRectangle,-inset,-inset),new Size(corner,corner));
    }
}

internal sealed class SettingsSegment : RadioButton
{
    private FluentPalette colors;
    internal void Recolor(FluentPalette palette) { colors=palette; Invalidate(); }

    internal SettingsSegment(FluentPalette colors, string label, Color surface)
    {
        this.colors = colors;
        Text = AccessibleName = label;
        Appearance = Appearance.Button;
        FlatStyle = FlatStyle.Flat;
        UseVisualStyleBackColor = false;
        BackColor = surface;
        TextAlign = ContentAlignment.MiddleCenter;
        Cursor = Cursors.Hand;
        DoubleBuffered = true;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint,true);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(BackColor);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        if (Checked || SettingsChrome.Hovered(this))
        {
            int corner = LogicalToDeviceUnits(20);
            using var fill = new SolidBrush(Checked ? colors.Accent : colors.Hover);
            g.FillRoundedRectangle(fill,ClientRectangle,new Size(corner,corner));
        }
        var ink = Checked ? colors.OnAccent : Enabled ? colors.Text : colors.Muted;
        TextRenderer.DrawText(g,Text,Font,ClientRectangle,ink,SettingsChrome.Center);
        if (Focused && ShowFocusCues) SettingsChrome.Focus(this,g,ink);
    }
}

internal sealed class SettingsButton : Button
{
    private FluentPalette colors;
    internal void Recolor(FluentPalette palette) { colors=palette; Invalidate(); }
    private readonly bool prominent;

    internal SettingsButton(FluentPalette colors,string text,bool primary = false)
    {
        this.colors = colors;
        prominent = primary;
        Text = AccessibleName = text;
        FlatStyle = FlatStyle.Flat;
        Cursor = Cursors.Hand;
        DoubleBuffered = true;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        bool primary = prominent && Enabled;
        bool over = SettingsChrome.Hovered(this);
        Color fill = primary ? colors.Accent : over ? colors.Hover :
            Parent?.BackColor == colors.Card ? colors.Background : colors.Card;
        var g = e.Graphics;
        var ink = primary ? colors.OnAccent : Enabled ? colors.Text : colors.Muted;
        var bounds = SettingsChrome.Surface(this,g,colors,fill,radius:12);
        if (primary && over)
        {
            using var light = new SolidBrush(Color.FromArgb(Capture ? 48 : 24,ink));
            var corner = LogicalToDeviceUnits(24);
            g.FillRoundedRectangle(light,bounds,new Size(corner,corner));
        }
        TextRenderer.DrawText(g,Text,Font,ClientRectangle,ink,SettingsChrome.Center);
        if (Focused && ShowFocusCues) SettingsChrome.Focus(this,g,ink);
    }
}
