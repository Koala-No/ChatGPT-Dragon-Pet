using System.ComponentModel;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

namespace BailongPet;

internal sealed partial class SettingsWindow
{
    private sealed class FrameSelector : Control
    {
        private readonly SettingsWindow page;
        private bool train, chosen, over, pressed;
        private Keys heldKey;
        private Bitmap? preview;
        private readonly record struct PreviewKey(bool Train,Size Size,bool Original,StationBackdrop? Scene,Character? Character);
        private PreviewKey painted;

        private PreviewKey KeyFor(Size size)
        {
            // The train has a fixed cast and scenery. Only the proportions follow the desktop.
            var prefs = page.preferences;
            return new(train,size,prefs.Original,train ? null : prefs.Scene,train ? null : prefs.Character);
        }

        internal FrameSelector(SettingsWindow page)
        {
            this.page = page;
            SetStyle(ControlStyles.Selectable | ControlStyles.ResizeRedraw | ControlStyles.UserPaint |
                ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer,true);
            SetStyle(ControlStyles.StandardClick | ControlStyles.StandardDoubleClick,false);
            TabStop = true;
            Cursor = Cursors.Hand;
            AccessibleRole = AccessibleRole.RadioButton;
            Train = false;
        }

        [DefaultValue(false)]
        internal bool Train
        {
            get => train;
            set
            {
                train = value;
                Text = AccessibleName = value ? "四季星轨号" : "桌面相框";
                RefreshPreview();
            }
        }

        [DefaultValue(false)]
        internal bool Chosen
        {
            get => chosen;
            set
            {
                if (chosen == value) return;
                chosen = value;
                Invalidate();
                if (IsHandleCreated) AccessibilityNotifyClients(AccessibleEvents.StateChange,-1);
            }
        }

        private string Description(Preferences prefs) => train
            ? $"四位伙伴同乘，{(prefs.Original ? "原画比例" : "Q 版")}"
            : $"{prefs.Scene.Title()}，{prefs.DesktopSkin.Name}";

        internal void RefreshPreview()
        {
            var prefs = page.preferences;
            AccessibleDescription = Description(prefs);
            if (preview == null || painted != KeyFor(preview.Size)) Invalidate();
        }

        private sealed class ChoiceAccessibility(FrameSelector choice) : ControlAccessibleObject(choice)
        {
            public override string DefaultAction => "选择";
            public override AccessibleStates State => base.State |
                (choice.Chosen ? AccessibleStates.Checked : AccessibleStates.None);
            public override void DoDefaultAction() => choice.PerformClick();
        }

        protected override AccessibleObject CreateAccessibilityInstance() => new ChoiceAccessibility(this);

        internal void PerformClick()
        {
            if (Enabled && !IsDisposed) OnClick(EventArgs.Empty);
        }

        protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); over=true; Invalidate(); }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); over=false; Invalidate(); }
        protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
        protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); heldKey=Keys.None; Invalidate(); }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left) return;
            Focus();
            pressed = true;
            Invalidate();
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (e.Button != MouseButtons.Left) return;
            bool select = pressed && ClientRectangle.Contains(e.Location);
            pressed = false;
            Invalidate();
            if (select) PerformClick();
        }

        protected override void OnMouseCaptureChanged(EventArgs e)
        {
            base.OnMouseCaptureChanged(e);
            if (!Capture) { pressed = false; Invalidate(); }
        }

        protected override bool IsInputKey(Keys keyData) =>
            keyData is Keys.Space or Keys.Enter or Keys.Left or Keys.Right or Keys.Up or Keys.Down ||
            base.IsInputKey(keyData);

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (e.Handled || e.Modifiers != Keys.None) return;
            if (e.KeyCode is Keys.Enter or Keys.Space)
            {
                e.SuppressKeyPress = true;
                if (heldKey == Keys.None) heldKey = e.KeyCode;
                Invalidate();
            }
            else if (e.KeyCode is Keys.Left or Keys.Right or Keys.Up or Keys.Down && Parent != null)
            {
                var other = Parent.Controls.OfType<FrameSelector>().FirstOrDefault(item => item != this && item.CanSelect);
                if (other == null) return;
                e.SuppressKeyPress = true;
                if (other.Focus()) other.PerformClick();
            }
        }

        protected override void OnKeyUp(KeyEventArgs e)
        {
            base.OnKeyUp(e);
            if (heldKey == Keys.None || e.KeyCode != heldKey) return;
            heldKey = Keys.None;
            e.Handled = true;
            Invalidate();
            PerformClick();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            int P(int n) => LogicalToDeviceUnits(n);
            if (Width < P(54) || Height < P(68)) return;
            var g = e.Graphics;
            var c = page.colors;
            bool down = Enabled && (pressed && over || heldKey != Keys.None);
            bool selected = chosen || down;
            SettingsChrome.Surface(this,g,c,selected ? c.Selection : Enabled && over ? c.Hover : c.Card,
                selected:chosen);
            int footer = Height-P(36);
            var box = Rectangle.FromLTRB(P(7),P(7),Width-P(7),footer);
            var prefs = page.preferences;
            var key = KeyFor(box.Size);
            if (preview == null || painted != key)
            {
                using var old = preview;
                preview = RenderPreview(box.Size,prefs,train);
                painted = key;
                AccessibleDescription = Description(prefs);
            }
            using var image = new TextureBrush(preview,WrapMode.Clamp);
            image.TranslateTransform(box.Left,box.Top);
            g.FillRoundedRectangle(image,box,new Size(P(16),P(16)));

            Color ink = !Enabled ? c.Muted : selected ? c.SelectionText : c.Text;
            int w = TextRenderer.MeasureText(g,Text,page.headingFont,Size.Empty,SettingsChrome.Caption).Width;
            int d = P(16), gap = P(7);
            int x = (Width-d-gap-w)/2, y = footer+(Height-footer-d)/2;
            var mark = new Rectangle(x,y,d,d);
            if (chosen)
            {
                using var fill = new SolidBrush(ink);
                using var tick = new Pen(c.Selection,Math.Max(1.5f,d*.12f))
                    { StartCap=LineCap.Round,EndCap=LineCap.Round,LineJoin=LineJoin.Round };
                g.FillEllipse(fill,mark);
                g.DrawLines(tick,[new PointF(x+d*.25f,y+d*.51f),new(x+d*.43f,y+d*.68f),new(x+d*.75f,y+d*.33f)]);
            }
            else
            {
                using var ring = new Pen(selected ? ink : c.Rail,Math.Max(1f,d*.09f));
                g.DrawEllipse(ring,Rectangle.Inflate(mark,-P(1),-P(1)));
            }
            TextRenderer.DrawText(g,Text,page.headingFont,new Rectangle(x+d+gap,footer,w,Height-footer),
                ink,SettingsChrome.Center);
            if (Focused && ShowFocusCues) SettingsChrome.Focus(this,g,selected ? c.SelectionText : c.Accent);
        }

        private static Bitmap RenderPreview(Size size,Preferences prefs,bool train)
        {
            var result = new Bitmap(size.Width,size.Height,PixelFormat.Format32bppPArgb);
            using var g = Graphics.FromImage(result);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            var box = new Rectangle(Point.Empty,size);
            using var sky = new LinearGradientBrush(box,Color.FromArgb(38,41,83),Color.FromArgb(140,125,184),80f);
            g.FillRectangle(sky,box);
            var stars = new Random(47);
            using var light = new SolidBrush(Color.FromArgb(168,255,248,222));
            for (int i=0;i<42;i++)
            {
                float r = size.Height*(i%5==0 ? .016f : .009f);
                g.FillEllipse(light,stars.Next(size.Width),stars.Next(size.Height),r,r);
            }
            if (train) DrawTrain(g,size,prefs);
            else
            {
                int w = Math.Min(size.Width*94/100,size.Height*132/100);
                var frame = DeskFrameArt.SizeFor(w);
                using var layer = new Bitmap(frame.Width,frame.Height,PixelFormat.Format32bppPArgb);
                using var art = new DeskFrameArt();
                art.Draw(layer,prefs.Scene,[new(prefs.Character,prefs.Original,Cel.Neutral)],0,false,"10:08",null,false);
                g.DrawImageUnscaled(layer,(size.Width-frame.Width)/2,(size.Height-frame.Height)/2);
            }
            return result;
        }

        private static void DrawTrain(Graphics g,Size size,Preferences prefs)
        {
            int width=Math.Min(size.Width,size.Height*1500/760);
            Size target=RailCarArt.SizeFor(width);
            // Sample the four seated sprites and thin wheel spokes before reducing the static thumbnail.
            Size car=RailCarArt.SizeFor(Math.Max(750,width));
            using var image=new Bitmap(car.Width,car.Height,PixelFormat.Format32bppPArgb);
            using var train=new RailCarArt();
            Span<StationActor> cast=stackalloc StationActor[4];
            RailCarArt.Board(cast,prefs.Original);
            train.Draw(image,cast,1.2,false,"10:08",-1,false);
            g.InterpolationMode=InterpolationMode.HighQualityBicubic;
            g.PixelOffsetMode=PixelOffsetMode.Half;
            g.DrawImage(image,new Rectangle((size.Width-target.Width)/2,(size.Height-target.Height)/2,
                target.Width,target.Height));
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) preview?.Dispose();
            base.Dispose(disposing);
        }
    }
}
