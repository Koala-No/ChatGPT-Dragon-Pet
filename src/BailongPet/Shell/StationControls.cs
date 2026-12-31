using System.Drawing.Drawing2D;

namespace BailongPet;

internal sealed partial class StationWindow
{
    private enum Style { Choice, Solid, Link, Tab, Avatar, Landscape, Plain, Guest, Cloud }

    private sealed class Keycap : Button
    {
        private readonly StationWindow station;
        private readonly Style Kind;
        internal string Symbol;
        internal bool Chosen { get; private set; }
        internal bool Included;
        internal Bitmap? Art { get; private set; }
        private bool over, pressed;
        private string? mouseAction, spaceAction;
        internal bool ActionChangedDuringPress =>
            (mouseAction != null && mouseAction != Text) || (spaceAction != null && spaceAction != Text);

        internal Keycap(StationWindow station,string text,Style kind, string symbol)
        {
            this.station = station;
            Kind = kind;
            Symbol = symbol;
            Text = AccessibleName = text;
            FlatStyle = FlatStyle.Flat;
            UseVisualStyleBackColor = false;
            Cursor = Cursors.Hand;
            DoubleBuffered = true;
            UseMnemonic = false;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint,true);
        }

        internal void Picture(Bitmap image)
        {
            Art?.Dispose();
            Art = image;
            Invalidate();
        }

        internal void SelectValue(bool chosen)
        {
            Chosen = chosen;
            AccessibleDescription = chosen ? "已选中" : "";
            Invalidate();
        }

        internal void Rename(string text)
        {
            if (Text != text) Text = AccessibleName = text;
        }

        protected override void OnSizeChanged(EventArgs e)
        {
            base.OnSizeChanged(e);
            if (Kind!=Style.Guest || Width<=0 || Height<=0) return;
            using var round=new GraphicsPath();
            round.AddEllipse(ClientRectangle);
            Region=new Region(round);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) Art?.Dispose();
            base.Dispose(disposing);
        }

        protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); over=true; Invalidate(); }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); over=pressed=false; Invalidate(); }
        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left) mouseAction = Text;
            base.OnMouseDown(e);
            pressed = e.Button == MouseButtons.Left;
            Invalidate();
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            // Button raises Click from the base release handler. Keep the original action until it returns.
            base.OnMouseUp(e);
            if (e.Button == MouseButtons.Left) mouseAction = null;
            pressed = false;
            Invalidate();
        }

        protected override void OnMouseCaptureChanged(EventArgs e)
        {
            if (!Capture) mouseAction = null;
            base.OnMouseCaptureChanged(e);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyData == Keys.Space) spaceAction ??= Text;
            base.OnKeyDown(e);
        }

        protected override void OnKeyUp(KeyEventArgs e)
        {
            base.OnKeyUp(e);
            if (e.KeyCode == Keys.Space) spaceAction = null;
        }

        protected override void OnLostFocus(EventArgs e)
        {
            spaceAction = null;
            base.OnLostFocus(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            int P(int n) => LogicalToDeviceUnits(n);
            var c = station.colors;
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Parent?.BackColor ?? c.Background);
            var box = Rectangle.Inflate(ClientRectangle,-1,-1);
            bool hot = Enabled && over;
            bool solid = Kind == Style.Solid && Enabled;
            Color ink = !Enabled ? c.Muted : solid ? c.OnAccent : Chosen ? c.SelectionText :
                Kind == Style.Link ? c.Accent : c.Text;
            if (Kind == Style.Cloud && Art!=null)
            {
                int pad=pressed ? P(4) : hot ? 0 : P(2);
                box.Inflate(-pad,-pad);
                g.InterpolationMode=InterpolationMode.HighQualityBicubic;
                g.PixelOffsetMode=PixelOffsetMode.Half;
                g.DrawImage(Art,box);
            }
            else if (Kind == Style.Avatar) Avatar(g,box,c,hot);
            else if (Kind == Style.Landscape) Landscape(g,box,c,hot);
            else if (Kind == Style.Guest)
            {
                using var tint = new SolidBrush(Chosen ? c.Accent : c.Card);
                using var outline = new Pen(hot ? c.Text : c.Accent,hot ? P(2) : 1);
                var circle=Rectangle.Inflate(box,-1,-1);
                g.FillEllipse(tint,circle);
                g.DrawEllipse(outline,circle);
                TextRenderer.DrawText(g,Chosen ? "\uE73E" : "\uE710",station.smallIcons,box,
                    Chosen ? c.OnAccent : c.Accent,SettingsChrome.Center);
            }
            else
            {
                var radius = new Size(P(18),P(18));
                bool link = Kind is Style.Link or Style.Plain or Style.Tab;
                Color fillColor = solid ? c.Accent :
                    Chosen && Kind != Style.Tab ? c.Selection : hot ? c.Hover : link ? BackColor : c.Card;
                if (solid && hot) fillColor = ControlPaint.Light(fillColor,.18f);
                if (pressed) fillColor = ControlPaint.Dark(fillColor,.08f);
                if (!link || hot)
                {
                    using var fill = new SolidBrush(fillColor);
                    g.FillRoundedRectangle(fill,box,radius);
                    if (!link && !solid)
                    {
                        using var border = new Pen(Chosen ? c.Accent : c.Stroke);
                        g.DrawRoundedRectangle(border,box,radius);
                    }
                }
                if (Kind == Style.Tab && Chosen)
                {
                    ink = c.Accent;
                    using var underline = new SolidBrush(ink);
                    int bar = P(34);
                    g.FillRoundedRectangle(underline,new Rectangle((Width-bar)/2,Height-P(4),bar,P(3)),new Size(P(3),P(3)));
                }
                var font = Kind == Style.Tab && Chosen || solid ? station.heading : Font;
                if (Symbol.Length > 0 && (Kind!=Style.Tab || Width>=P(Text.Length>2 ? 94 : 80)))
                {
                    int w = Text.Length > 0 ? TextRenderer.MeasureText(g,Text,font,Size.Empty,SettingsChrome.Caption).Width : 0;
                    int inset = w == 0 ? 0 : P(24);
                    int x = (Width-w-inset)/2;
                    var symbolBox = w == 0 ? box : new Rectangle(x,0,P(18),Height);
                    TextRenderer.DrawText(g,Symbol,station.icons,symbolBox,ink,SettingsChrome.Center);
                    box.X += inset;
                    box.Width -= inset;
                }
                TextRenderer.DrawText(g,Text,font,box,ink,SettingsChrome.Center | TextFormatFlags.EndEllipsis);
            }
            if (Focused && ShowFocusCues) SettingsChrome.Focus(this,g,solid ? c.OnAccent : c.Accent);
        }

        private void Avatar(Graphics g, Rectangle box, FluentPalette c, bool hot)
        {
            int P(int n) => LogicalToDeviceUnits(n);
            var r = new Rectangle((Width-P(58))/2,P(3),P(58),P(58));
            using var circle = new GraphicsPath();
            circle.AddEllipse(r);
            using var fill = new SolidBrush(Chosen ? c.Selection : hot ? c.Hover : c.Card);
            g.FillPath(fill,circle);
            if (Art != null)
            {
                var state = g.Save();
                g.SetClip(circle,CombineMode.Intersect);
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.DrawImage(Art,r);
                g.Restore(state);
            }
            using var line = new Pen(Chosen || Included ? c.Accent : c.Stroke,Chosen ? P(2) : 1);
            g.DrawEllipse(line,r);
            var title = Rectangle.FromLTRB(0,r.Bottom+P(3),Width,box.Bottom);
            TextRenderer.DrawText(g,Text,Chosen ? station.heading : Font,title,
                Chosen ? c.Accent : c.Text,SettingsChrome.Center);
        }

        private void Landscape(Graphics g,Rectangle box,FluentPalette c,bool hot)
        {
            int P(int n) => LogicalToDeviceUnits(n);
            box.Inflate(-P(3),-P(3));
            int r = P(17);
            var corners = new Size(r,r);
            using var path = new GraphicsPath();
            path.AddRoundedRectangle(box,corners);
            var state = g.Save();
            g.SetClip(path,CombineMode.Intersect);
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            if (Art != null)
            {
                int h = box.Width*2/3;
                g.DrawImage(Art,new Rectangle(box.X,box.Y-(h-box.Height)/2,box.Width,h));
            }
            using var gradient = new LinearGradientBrush(box,
                Color.FromArgb(hot ? 0 : 10,24,20,49),Color.FromArgb(225,20,16,42),90f);
            gradient.Blend = new Blend { Factors=[0,0,1], Positions=[0,.35f,1] };
            g.FillRectangle(gradient,box);
            g.Restore(state);
            TextRenderer.DrawText(g,Text,Width>=P(94) ? station.heading : station.small,
                new Rectangle(box.X,box.Bottom-P(30),box.Width,P(24)),Color.White,SettingsChrome.Center);
            if (Chosen || hot)
            {
                using var pen = new Pen(c.Accent,Chosen ? P(2) : 1);
                g.DrawRoundedRectangle(pen,Rectangle.Inflate(box,P(2),P(2)),new Size(P(21),P(21)));
            }
        }
    }

    private sealed class EntryFrame(StationWindow station) : Panel
    {
        protected override void OnPaint(PaintEventArgs e) =>
            SettingsChrome.Surface(this,e.Graphics,station.colors,station.colors.Card,selected:ContainsFocus,radius:9);
    }

    // Keep the native edit, selection and IME. Only empty, unfocused fields need a cue.
    private sealed class EntryBox(string cue,Color color) : TextBox
    {
        protected override void WndProc(ref Message m)
        {
            const int PaintMessage=0x000F, PrintClient=0x0318;
            base.WndProc(ref m);
            if (m.Msg is not (PaintMessage or PrintClient) || Focused || TextLength!=0) return;
            using var g=m.WParam==0 ? CreateGraphics() : Graphics.FromHdc(m.WParam);
            TextRenderer.DrawText(g,cue,Font,ClientRectangle,color,SettingsChrome.Caption | TextFormatFlags.EndEllipsis);
        }
    }

    private Keycap Key(Control parent,string name,string label,Rectangle bounds,Action click,
        Style kind=Style.Choice,string symbol="",string hint="")
    {
        var button = new Keycap(this,label,kind,symbol)
        {
            Bounds=bounds,Name=name,TabIndex=parent.Controls.Count,BackColor=parent.BackColor
        };
        if (hint.Length > 0)
        {
            tips.SetToolTip(button,hint);
            if (label.Length == 0) button.AccessibleName = hint;
            else button.AccessibleDescription = hint;
        }
        button.Click += (_,_) => click();
        parent.Controls.Add(button);
        return button;
    }

    private Label LabelAt(Control parent,string text,Rectangle bounds,Font? font=null,Color? color=null,
        ContentAlignment align=ContentAlignment.MiddleLeft)
    {
        var label = new Label
        {
            Text=text,Font=font ?? Font,ForeColor=color ?? colors.Text,Bounds=bounds,
            TextAlign=align,UseMnemonic=false,TabStop=false,AutoEllipsis=true
        };
        parent.Controls.Add(label);
        return label;
    }

    internal static string FirstLine(string value,int limit)
    {
        int count = Math.Min(value.Length,limit);
        if (count > 0 && char.IsHighSurrogate(value[count-1])) count--;
        return string.Create(count,value,static (line,source) =>
        {
            for (int i=0;i<line.Length;i++)
            {
                char c = source[i];
                bool orphan=char.IsHighSurrogate(c) && (i+1==line.Length || !char.IsLowSurrogate(source[i+1])) ||
                    char.IsLowSurrogate(c) && (i==0 || !char.IsHighSurrogate(source[i-1]));
                line[i] = orphan || char.IsControl(c) || c is '\u2028' or '\u2029' ? ' ' : c;
            }
        });
    }

    private TextBox Entry(Control parent,string name,string description,Rectangle bounds,int limit)
    {
        var frame = new EntryFrame(this) { Name=name+"Frame", Bounds=bounds,BackColor=colors.Card,TabIndex=parent.Controls.Count };
        var input = new EntryBox(description,colors.Muted)
        {
            AccessibleName=description,Name=name,MaxLength=limit,
            BorderStyle=BorderStyle.None,BackColor=colors.Card,ForeColor=colors.Text,
            Bounds=new Rectangle(12,(bounds.Height-20)/2,bounds.Width-24,20)
        };
        input.GotFocus += (_,_) => frame.Invalidate(true);
        input.LostFocus += (_,_) => frame.Invalidate(true);
        frame.Controls.Add(input);
        parent.Controls.Add(frame);
        return input;
    }

}
