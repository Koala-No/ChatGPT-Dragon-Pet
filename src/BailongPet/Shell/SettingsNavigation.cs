using System.Drawing.Drawing2D;

namespace BailongPet;

internal sealed partial class SettingsWindow
{
    private void ArrangeNavigation(bool center)
    {
        int P(int n) => LogicalToDeviceUnits(n);
        Rectangle Box(int x,int y,int w,int h) => new(P(x),P(y),P(w),P(h));
        AutoScrollPosition = Point.Empty;
        SuspendLayout();
        rail.SuspendLayout();
        bool extended=tabs.Count>5;
        int topBar=extended ? 100 : TopBar;
        compact = SettingsChrome.Fit(this,new Size(NavWidth+PageWidth,PageHeight),center,
            new Size(PageWidth,topBar+PageHeight),extended ? 464 : SettingsChrome.MinimumPageWidth);
        int width = compact ? AutoScrollMinSize.Width : P(PageWidth);
        brand.Visible = version.Visible = !compact || extended;
        rail.Bounds = compact ? new Rectangle(0,0,width,P(topBar)) : Box(0,0,NavWidth,PageHeight);
        int toolsY=P(extended ? 8 : 12);
        picker.Bounds = compact ? new Rectangle(width-P(250),toolsY,P(108),P(40)) : Box(14,244,NavWidth-28,43);
        if (extended) version.Width=compact ? picker.Left-version.Left-P(10) : rail.Width-version.Left-P(20);
        station.Bounds = compact ? new Rectangle(width-P(134),toolsY,P(122),P(40)) : Box(14,52,NavWidth-28,184);
        for (int i=0; i<tabs.Count; i++)
        {
            tabs[i].Bounds = compact ? Box(12,extended ? 56 : 12,62,extended ? 36 : 40) :
                extended ? Box(14,302+34*i+(i>=5 ? 7 : 0),NavWidth-28,31) :
                Box(14,306+46*i,NavWidth-28,41);
        }
        if (compact) SettingsChrome.Columns(tabs,P(12),extended ? width-P(12) : picker.Left-P(8),P(4));
        foreach (var page in pages)
        {
            page.Bounds = compact ? new Rectangle(0,P(topBar),width,P(PageHeight)) : Box(NavWidth,0,PageWidth,PageHeight);
            if (page.Controls["Sky"] is SettingSky sky)
                sky.SetBounds(P(190),P(12),Math.Min(P(200),width-P(340)),P(48));
        }
        SettingsChrome.Columns(playModes,P(Gutter),width-P(Gutter),P(ColumnGap));
        SettingsChrome.Columns(reactions,P(Gutter),width-P(Gutter),P(ColumnGap));
        SettingsChrome.Columns(rates,frame.SegmentLeft+P(4),frame.Width-P(22),P(1));
        SettingsChrome.Columns(startups,P(22),frame.Width-P(22),0);
        SettingsChrome.Columns(homes,P(22),frame.Width-P(22),0);
        if (showcases.Count>0) SettingsChrome.Columns(showcases,P(Gutter),width-P(Gutter),P(10));
        rail.ResumeLayout(true);
        ResumeLayout(true);
        rail.Invalidate(true);
    }

    private sealed class NavigationRail(SettingsWindow page) : Panel
    {
        protected override void OnPaint(PaintEventArgs e)
        {
            int P(int n) => LogicalToDeviceUnits(n);
            var g = e.Graphics;
            using var edge = new Pen(page.colors.Stroke);
            if (page.compact) g.DrawLine(edge,0,Height-1,Width,Height-1);
            if (!page.compact || page.tabs.Count>5)
            {
                if (SystemInformation.HighContrast) SettingsArt.Draw(g,SettingsMark.Cloud,page.colors.Text,P(19),P(10),P(32));
                else
                {
                    using var cloud=CloudPoseArt.Render(CloudPose.Cheer,P(43),0);
                    g.DrawImageUnscaled(cloud,P(13),P(5));
                }
                if (!page.compact)
                {
                    g.DrawLine(edge,P(21),P(296),Width-P(21),P(296));
                    if (page.tabs.Count>5) g.DrawLine(edge,P(21),P(474),Width-P(21),P(474));
                }
            }
            base.OnPaint(e);
        }
    }

    private sealed class NavigationItem : RadioButton
    {
        private readonly SettingsWindow page;
        private readonly SettingsMark glyph;

        internal NavigationItem(SettingsWindow page,string label,SettingsMark glyph)
        {
            this.page = page;
            this.glyph = glyph;
            Text = AccessibleName = label;
            BackColor = page.colors.Navigation;
            Cursor = Cursors.Hand;
            Appearance = Appearance.Button;
            FlatStyle = FlatStyle.Flat;
            UseVisualStyleBackColor = false;
            DoubleBuffered = true;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint,true);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            int P(int px) => LogicalToDeviceUnits(px);
            var c = page.colors;
            var g = e.Graphics;
            g.Clear(BackColor);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            if (Checked || SettingsChrome.Hovered(this))
            {
                using var fill = new SolidBrush(Checked ? c.Selection : c.Card);
                g.FillRoundedRectangle(fill,ClientRectangle,new Size(P(20),P(20)));
            }
            var ink = Checked ? c.SelectionText : c.Text;
            if (Checked && !page.compact)
            {
                SettingsArt.Draw(g,SettingsMark.Star,ink,Width-P(33),(Height-P(15))/2,P(15));
                SettingsArt.Draw(g,SettingsMark.Star,ink,Width-P(41),P(10),P(7));
            }
            bool textOnly = page.compact && page.tabs.Count>5 ? page.rail.Width<P(480) : Width<P(60);
            if (!textOnly)
            {
                int size = P(page.compact ? 18 : 21);
                SettingsArt.Draw(g,glyph,Checked ? ink : c.Muted,P(page.compact ? 6 : 13),(Height-size)/2,size);
            }
            var label = textOnly ? ClientRectangle : page.compact
                ? new Rectangle(P(27),0,Width-P(28),Height) : new Rectangle(P(48),0,Width-P(80),Height);
            TextRenderer.DrawText(g,Text,Checked ? page.headingFont : Font,label,ink,textOnly ? SettingsChrome.Center : TextFlags);
            if (Focused && ShowFocusCues) SettingsChrome.Focus(this,g,ink);
        }
    }

    private sealed class CharacterPicker(SettingsWindow page) : Button
    {
        protected override void OnPaint(PaintEventArgs e)
        {
            int P(int n) => LogicalToDeviceUnits(n);
            var g = e.Graphics;
            var c = page.colors;
            SettingsChrome.Surface(this,g,c,SettingsChrome.Hovered(this) ? c.Hover : c.Card,radius:10);
            g.DrawIcon(page.Icon!,new Rectangle(P(10),(Height-P(24))/2,P(24),P(24)));
            TextRenderer.DrawText(g,page.compact ? page.preferences.Profile.Name : Text,Font,
                new Rectangle(P(35),0,Width-P(70),Height),c.Text,SettingsChrome.Center);
            SettingsArt.Draw(g,SettingsMark.Down,c.Muted,Width-P(32),(Height-P(20))/2,P(20));
            if (Focused && ShowFocusCues) SettingsChrome.Focus(this,g,c.Accent);
        }
    }

    private sealed class StationButton : Button
    {
        private readonly SettingsWindow page;
        private readonly System.Windows.Forms.Timer motion=new() { Interval=65 };
        private readonly StationScene landscape=new();
        private Gesture greeting;
        private long started;
        private Bitmap? preview;
        private (StationBackdrop Scene,SkinProfile Skin,int Width) painted;
        private (StationBackdrop Scene,SkinProfile Skin,int Width) PreviewKey =>
            (page.preferences.Scene,page.preferences.DesktopSkin,
                page.compact ? LogicalToDeviceUnits(42) : Width-2*LogicalToDeviceUnits(6));

        internal StationButton(SettingsWindow page)
        {
            this.page=page;
            DoubleBuffered=true;
            motion.Tick+=(_,_) =>
            {
                if (!CanAnimate || Environment.TickCount64-started>=1560) StopMotion();
                else Invalidate();
            };
        }

        private bool CanAnimate => Visible && !page.compact && !page.preferences.Quiet &&
            page.local?.Paper.Effects!=false && !SystemInformation.HighContrast &&
            page.WindowState!=FormWindowState.Minimized && page.ContainsFocus;

        internal void Greet(Gesture gesture)
        {
            if (!CanAnimate) return;
            greeting=StationActor.Seated(gesture);
            started=Environment.TickCount64;
            motion.Start();
            Invalidate();
        }

        private void StopMotion()
        {
            if (!motion.Enabled) return;
            motion.Stop();
            painted=default;
            Invalidate();
        }

        protected override void OnMouseEnter(EventArgs e)
        {
            base.OnMouseEnter(e);
            if (!motion.Enabled) Greet(Gesture.Wink);
        }

        internal void RefreshPreview()
        {
            if (painted == PreviewKey) return;
            StopMotion();
            AccessibleDescription = $"{page.preferences.Scene.Title()}，{page.preferences.DesktopSkin.Name}";
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            int P(int n) => LogicalToDeviceUnits(n);
            var g = e.Graphics;
            var c = page.colors;
            bool over = SettingsChrome.Hovered(this);
            SettingsChrome.Surface(this,g,c,over ? c.Hover : c.Card);
            var key = PreviewKey;
            if (preview == null || painted != key || motion.Enabled)
            {
                if (preview?.Width!=key.Width)
                {
                    preview?.Dispose();
                    preview=new Bitmap(key.Width,(key.Width*2+1)/3,System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
                }
                using var canvas=Graphics.FromImage(preview);
                var t=motion.Enabled ? (Environment.TickCount64-started)/1000d : 0;
                var pose=motion.Enabled && t<1.12 ? Cel.Expression(greeting) : Cel.Neutral;
                landscape.Draw(canvas,Point.Empty,key.Width,key.Scene,[new(page.preferences.Character,key.Skin.Original,pose)],
                    t,motion.Enabled);
                painted = key;
            }
            int inset = P(6), top = page.compact ? (Height-preview.Height)/2 : inset;
            int footer = top + preview.Height;
            using var image = new TextureBrush(preview,WrapMode.Clamp);
            image.TranslateTransform(inset,top);
            int corner = P(page.compact ? 10 : 16);
            g.FillRoundedRectangle(image,new Rectangle(inset,top,preview.Width,preview.Height),new Size(corner,corner));
            var label = page.compact ? new Rectangle(P(48),0,Width-P(50),Height) : new Rectangle(P(10),footer,P(78),Height-footer);
            TextRenderer.DrawText(g,Text,page.headingFont,label,c.Text,SettingsChrome.Center);
            if (!page.compact)
            {
                TextRenderer.DrawText(g,key.Scene.Title(),page.smallFont,
                    new Rectangle(P(90),footer,Width-P(120),label.Height),c.Muted,SettingsChrome.Center);
                SettingsArt.Draw(g,SettingsMark.Next,c.Accent,Width-P(over ? 26 : 29),footer+(label.Height-P(18))/2,P(18));
            }
            if (Focused && ShowFocusCues) SettingsChrome.Focus(this,g,c.Accent);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                motion.Dispose();
                landscape.Dispose();
                preview?.Dispose();
            }
            base.Dispose(disposing);
        }
    }

    private sealed class CardPanel(SettingsWindow page) : Panel
    {
        protected override void OnPaint(PaintEventArgs e)
        {
            SettingsChrome.Surface(this,e.Graphics,page.colors,page.colors.Card);
            base.OnPaint(e);
        }
    }

    private Panel Surface(Panel parent,int y,int height)
    {
        var card = new CardPanel(this) { Bounds=Box(y,height), BackColor=colors.Card, TabIndex=parent.Controls.Count,
            Anchor=SettingsChrome.Stretch };
        parent.Controls.Add(card);
        return card;
    }
}
