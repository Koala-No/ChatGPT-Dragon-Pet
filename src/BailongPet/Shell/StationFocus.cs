using System.Drawing.Drawing2D;

namespace BailongPet;

internal sealed partial class StationWindow
{
    private sealed class Dial : Control
    {
        private readonly StationWindow window;
        internal Dial(StationWindow window)
        {
            this.window = window;
            DoubleBuffered = true;
            SetStyle(ControlStyles.ResizeRedraw,true);
            AccessibleRole = AccessibleRole.Clock;
            TabStop = false;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g=e.Graphics;
            var c=window.colors;
            var clock=window.focus;
            g.Clear(BackColor);
            g.SmoothingMode=SmoothingMode.AntiAlias;
            int P(int n) => LogicalToDeviceUnits(n);
            float ratio=clock.Active || clock.State==FocusState.Finished ? (float)clock.Progress : 0;
            using var ring=new Pen(c.Stroke,P(5));
            using var accent=new Pen(c.Accent,P(5)) { StartCap=LineCap.Round,EndCap=LineCap.Round };
            void Star()
            {
                var glow = SystemInformation.HighContrast ? c.Text : c.Dark ? Color.FromArgb(255,219,135) : Color.FromArgb(179,106,37);
                using var dot=new SolidBrush(glow);
                using var cutout=new SolidBrush(c.Background);
                g.FillEllipse(cutout,-P(11),-P(11),P(22),P(22));
                g.FillPolygon(dot,[new Point(0,-P(11)),new(P(3),-P(3)),new(P(10),0),new(P(3),P(3)),
                    new(0,P(11)),new(-P(3),P(3)),new(-P(10),0),new(-P(3),-P(3))]);
            }
            string label=clock.State switch
            {
                FocusState.Running => "正在专注",
                FocusState.Paused => "已暂停",
                FocusState.Finished => "休息一下吧",
                _ => "准备开始"
            };
            if (Height<P(150))
            {
                TextRenderer.DrawText(g,clock.Display,window.digits,new Rectangle(0,0,Width,P(55)),
                    c.Text,SettingsChrome.Center);
                TextRenderer.DrawText(g,label,window.Font,new Rectangle(0,P(52),Width,P(26)),
                    c.Muted,SettingsChrome.Center);
                int edge=P(11),y=Height-P(7);
                float hand=edge+(Width-2*edge)*ratio;
                ring.StartCap=ring.EndCap=LineCap.Round;
                g.DrawLine(ring,edge,y,Width-edge,y);
                if (ratio>0) g.DrawLine(accent,edge,y,hand,y);
                var marker=g.Save();
                g.TranslateTransform(hand,y);
                g.ScaleTransform(.54f,.54f);
                Star();
                g.Restore(marker);
                return;
            }
            int diameter=Math.Min(Width,Height)-P(25);
            var dial=new Rectangle((Width-diameter)/2,(Height-diameter)/2,diameter,diameter);
            g.DrawEllipse(ring,dial);
            ClockHand.Draw(g,accent,dial,-90,360*ratio);
            var state=g.Save();
            g.TranslateTransform(Width/2f,Height/2f);
            using var tick=new Pen(c.Rail,Math.Max(1,P(1)));
            float r=diameter/2f;
            for (int i=0;i<60;i++)
            {
                tick.Color=i<60*ratio ? c.Accent : i%5==0 ? c.Rail : c.Stroke;
                g.DrawLine(tick,0,-r+P(10),0,-r+P(i%5==0 ? 17 : 13));
                g.RotateTransform(6);
            }
            g.RotateTransform(360*ratio);
            g.TranslateTransform(0,-r);
            Star();
            g.Restore(state);
            TextRenderer.DrawText(g,clock.Display,window.digits,new Rectangle(0,Height/2-P(47),Width,P(69)),
                c.Text,SettingsChrome.Center);
            TextRenderer.DrawText(g,label,window.Font,new Rectangle(0,Height/2+P(21),Width,P(27)),
                c.Muted,SettingsChrome.Center);
        }
    }

    private Dial dial = null!;
    private Label focusTitle = null!,sessionCount = null!,focusHint = null!,taskLabel = null!;
    private TextBox task = null!;
    private readonly Dictionary<Keycap,int> intervals = [];
    private Keycap minus = null!,plus = null!, start = null!, end = null!;

    private void BuildFocus(Panel page)
    {
        focusTitle=LabelAt(page,"陪我一会儿",new Rectangle(0,0,155,34),title);
        sessionCount=LabelAt(page,"",new Rectangle(152,2,154,32),small,colors.Muted,ContentAlignment.MiddleRight);
        dial=new Dial(this) { Name="Dial",Bounds=new Rectangle(41,37,224,224) };
        page.Controls.Add(dial);
        minus=Key(page,"Less","",new Rectangle(0,132,36,36),() => AdjustDuration(-1),Style.Plain,"\uE738","减少 1 分钟");
        plus=Key(page,"More","",new Rectangle(270,132,36,36),() => AdjustDuration(1),Style.Plain,"\uE710","增加 1 分钟");
        foreach (int n in new[] { 15,25,45,60 })
        {
            var key=Key(page,$"Minutes{n}",$"{n} 分",new Rectangle(intervals.Count*78,274,72,36),
                () => focus.Prepare(n));
            intervals.Add(key,n);
        }
        taskLabel=LabelAt(page,"这段时间想做什么？",new Rectangle(0,335,280,32),heading);
        task=Entry(page,"FocusName","可留空，例如读完第三章",new Rectangle(0,375,306,43),32);
        task.Text=paper.FocusDraft;
        task.TextChanged += (_,_) => paper.FocusDraft=task.Text;
        task.KeyDown += (_,e) =>
        {
            if (e.KeyCode!=Keys.Enter || focus.Active) return;
            e.SuppressKeyPress=true;
            StartFocus();
        };
        focusHint=LabelAt(page,"",new Rectangle(0,428,306,66),small,colors.Muted);
        start=Key(page,"StartFocus","开始专注",new Rectangle(0,509,194,50),() =>
        {
            // The deadline can turn Pause into Restart while the button is held.
            if (!start.ActionChangedDuringPress) StartFocus();
        },Style.Solid,"\uE768");
        end=Key(page,"StopFocus","结束",new Rectangle(204,509,102,50),() =>
        {
            if (end.ActionChangedDuringPress) return;
            if (focus.Active)
            {
                if (MessageBox.Show(this,"提前结束不会计入完成次数，收好的信会一起送来。","结束本次专注？",
                    MessageBoxButtons.OKCancel,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)==DialogResult.OK)
                    focus.Stop();
            }
            else if (focus.State==FocusState.Finished && focus.LastStamp is { } stamp) AddStamp(stamp);
            else Navigate(StationPage.Inbox);
        });
    }

    private void ArrangeFocusTools(int height,int available)
    {
        // Put the timer, presets and primary action within the first viewport.
        bool tight=height<505, meter=height<434, tiny=available<220;
        var (controls,input,note,footer)=height switch
        {
            >=505 => (274,375,422,height-50),
            >=434 => (261,301,346,height-50),
            _ when available>=280 => (126,169,290,219),
            _ when available>=220 => (126,236,290,166),
            _ => (86,236,290,126)
        };
        int adjust=tiny ? 11 : meter ? 53 : tight ? 128 : 132;
        focusTitle.Visible=!tiny;
        Box(sessionCount,152,tiny ? 182 : 2,154,32);
        Box(dial,41,tiny ? 0 : tight ? 34 : 37,224,tiny ? 84 : meter ? 88 : 224);
        Box(minus,0,adjust,36,36);
        Box(plus,270,adjust,36,36);
        foreach (var key in intervals.Keys) key.Top=LogicalToDeviceUnits(controls);
        taskLabel.Text=tight ? "任务" : "这段时间想做什么？";
        Box(taskLabel,0,tight ? input : 335,tight ? 36 : 280,tight ? 43 : 32);
        int inset=tight ? 40 : 0;
        var entry=task.Parent!;
        entry.SetBounds(LogicalToDeviceUnits(inset),LogicalToDeviceUnits(input),
            LogicalToDeviceUnits(PageWidth-inset),entry.Height);
        task.Width=LogicalToDeviceUnits(PageWidth-inset-24);
        entry.TabIndex=input>footer ? end.TabIndex+1 : start.TabIndex-1;
        Box(focusHint,0,note,306,Math.Min(77,(meter ? height : footer)-note-1));
        Box(start,0,footer,194,50);
        Box(end,204,footer,102,50);
    }

    private void AdjustDuration(int delta)
    {
        if (!focus.Active) focus.Prepare(Math.Clamp(focus.Minutes+delta,1,120));
    }

    private void StartFocus()
    {
        if (!focus.Active) focus.Start(FirstLine(task.Text,32));
        else focus.PauseOrResume();
    }

    internal void RefreshClock()
    {
        UnreadLabel();
        var state=focus.State;
        dial.AccessibleName=$"专注计时 {focus.Display}";
        dial.Invalidate();
        sessionCount.Text=focus.Completed==0 ? "" : $"已完成 {focus.Completed} 次 · {focus.TotalMinutes} 分";
        minus.Enabled=!focus.Active && focus.Minutes>1;
        plus.Enabled=!focus.Active && focus.Minutes<120;
        foreach (var (key,n) in intervals)
        {
            key.Enabled=!focus.Active;
            if (key.Chosen != (n==focus.Minutes)) key.SelectValue(n==focus.Minutes);
        }
        task.ReadOnly=focus.Active;
        start.Symbol = state==FocusState.Running ? "\uE769" : "\uE768";
        start.Rename(state switch
        {
            FocusState.Running => "暂停",
            FocusState.Paused => "继续专注",
            FocusState.Finished => "再来一次",
            _ => "开始专注"
        });
        end.Rename(focus.Active ? "提前结束" : state==FocusState.Finished ? "盖邮戳" : "看信");
        focusHint.Text = state switch
        {
            FocusState.Finished => $"完成了 {focus.Minutes} 分钟专注。给明信片盖一枚邮戳，只印日期和时长。",
            FocusState.Running => "可以关掉小站，桌宠会继续计时。结束后，小云再把这段时间的信一起送来。",
            FocusState.Paused => "时间停在这里，小云还在收信。回来后点「继续专注」。",
            _ => "专注时桌宠会安静待着。小云替你收信，时间到了再提醒你。"
        };
    }
}
