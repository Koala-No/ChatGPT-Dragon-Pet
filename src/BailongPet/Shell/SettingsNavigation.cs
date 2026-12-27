using System.Drawing.Drawing2D;

namespace BailongPet;

internal sealed partial class SettingsWindow
{
    private sealed class NavigationItem : RadioButton
    {
        private readonly SettingsWindow page;
        private readonly string glyph;
        private bool hover;

        public NavigationItem(SettingsWindow page,string label,string glyph)
        {
            this.page = page;
            this.glyph = glyph;
            Text = AccessibleName = label;
            BackColor = page.NavColor;
            Cursor = Cursors.Hand;
            Appearance = Appearance.Button;
            FlatStyle = FlatStyle.Flat;
            UseVisualStyleBackColor = false;
            DoubleBuffered = true;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint,true);
        }

        protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); hover=true; Invalidate(); }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); hover=false; Invalidate(); }
        protected override void OnPaint(PaintEventArgs e)
        {
            int P(int px) => LogicalToDeviceUnits(px);
            var c = page.colors;
            var g = e.Graphics;
            g.Clear(BackColor);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            var bounds = Rectangle.Inflate(ClientRectangle,-1,-1);
            if (Checked || hover)
            {
                using var fill = new SolidBrush(Checked ? c.Hover : c.Card);
                g.FillRoundedRectangle(fill,bounds,new Size(P(20),P(20)));
            }
            if (Checked)
            {
                using var accent = new SolidBrush(c.Accent);
                g.FillRoundedRectangle(accent,new Rectangle(P(1),(Height-P(19))/2,P(4),P(19)),new Size(P(4),P(4)));
            }
            TextRenderer.DrawText(g,glyph,page.symbols,new Rectangle(P(15),0,P(24),Height),
                Checked ? c.Accent : c.Text,TextFlags | TextFormatFlags.HorizontalCenter);
            TextRenderer.DrawText(g,Text,Checked ? page.headingFont : Font,new Rectangle(P(50),0,Width-P(57),Height),
                c.Text,TextFlags);
            if (Focused && ShowFocusCues) ControlPaint.DrawFocusRectangle(g,Rectangle.Inflate(bounds,-3,-3),c.Text,BackColor);
        }
    }

    private sealed class Mascot(SettingsWindow page) : Control
    {
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            int P(int n) => LogicalToDeviceUnits(n);
            var palette = page.colors;
            g.Clear(page.NavColor);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            int seat = Height - P(31);
            var sky = new Rectangle(P(13),P(4),Width-P(26),P(170));
            if (!SystemInformation.HighContrast)
            {
                using var circle = new GraphicsPath();
                circle.AddEllipse(sky);
                using var light = new PathGradientBrush(circle)
                {
                    CenterColor = palette.Dark ? Color.FromArgb(100,161,132,225) : Color.FromArgb(155,192,178,235),
                    SurroundColors = [Color.FromArgb(0,page.NavColor)]
                };
                g.FillEllipse(light,sky);
            }
            using var line = new Pen(palette.Stroke,Math.Max(1,P(1)));
            g.DrawLine(line,P(8),seat,Width-P(8),seat);
            float scale = P(123)/1065f;
            var sprite = page.art.AtScale(scale);
            g.DrawImageUnscaled(sprite,(Width-sprite.Width)/2,seat-(int)Math.Round(1261*scale));
            using var flowers = new FlowerTrail(new Random(26));
            flowers.Settle(new Rectangle(0,0,Width,seat),new Rectangle(0,0,Width,seat),Wall.None,0);
            g.TranslateTransform(0,flowers.Bounds.Y);
            flowers.Draw(g,1500);
        }
    }

    private sealed class CardPanel(SettingsWindow page) : Panel
    {
        protected override void OnPaint(PaintEventArgs e) => page.PaintSurface(this,e.Graphics,false);
    }

    private Panel Surface(Panel parent,int y,int height)
    {
        var card = new CardPanel(this) { Bounds=Box(y,height), BackColor=colors.Card, TabIndex=parent.Controls.Count };
        parent.Controls.Add(card);
        return card;
    }

    private void PaintSurface(Control row,Graphics g,bool hover)
    {
        int P(int n) => row.LogicalToDeviceUnits(n);
        g.Clear(colors.Background);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        using var fill = new SolidBrush(hover ? colors.Hover : colors.Card);
        using var outline = new Pen(colors.Stroke);
        var box = new Rectangle(1,1,row.Width-3,row.Height-3);
        var radius = new Size(P(22),P(22));
        g.FillRoundedRectangle(fill,box,radius);
        g.DrawRoundedRectangle(outline,box,radius);
    }
}
