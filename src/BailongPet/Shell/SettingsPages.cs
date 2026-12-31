using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Security;

namespace BailongPet;

internal sealed partial class SettingsWindow
{
    internal void Navigate(SettingsPage page)
    {
        int selected = Array.IndexOf(pageOrder,page);
        if (selected<0) return;
        if (!tabs[selected].Checked)
        {
            tabs[selected].Checked = true;
            return;
        }
        // Changing the visible page while the former page owns the keyboard
        // can make WinForms scroll back to the former control on layout.
        if (Visible && (pages.Any(p => p.ContainsFocus) || tabs.Any(t => t.Focused))) tabs[selected].Focus();
        AutoScrollPosition = Point.Empty;
        SuspendLayout();
        // Hidden child windows can retain an old scroll offset. Use the
        // navigation panel as the single reference for every page.
        pages[selected].Location = compact ? new Point(rail.Left,rail.Bottom) : new Point(rail.Right,rail.Top);
        pages[selected].Visible = true;
        for (int i=0; i<pages.Count; i++) if (i != selected) pages[i].Visible = false;
        ResumeLayout(true);
        AutoScrollPosition = Point.Empty;
    }

    private Label BuildLaunchOptions(Panel page,int top,bool home,bool condensed=false)
    {
        var surface=Surface(page,top,condensed ? 82 : 124);
        surface.Name=home ? "StationHome" : "Startup";
        surface.AccessibleName=home ? "小站首页" : "开机启动";
        var row=home ? homes : startups;
        int y=condensed ? 33 : 16, height=condensed ? 40 : 44;
        surface.Paint+=(_,e)=>
        {
            int P(int n) => surface.LogicalToDeviceUnits(n);
            SettingsChrome.SegmentRail(surface,e.Graphics,new Rectangle(P(18),P(y),surface.Width-2*P(18),P(height)),
                colors,colors.Background);
        };
        if (condensed)
            LabelAt(surface,"小站首页",5,25,headingFont,colors.Text,85,17).Anchor=AnchorStyles.Top | AnchorStyles.Left;
        var note=condensed ? LabelAt(surface,"",5,25,smallFont,colors.Muted,CardWidth-120,102) :
            LabelAt(surface,"",68,40,smallFont,colors.Muted,CardWidth-36,17);
        void DescribeHome()
        {
            var selected=row[(int)preferences.Home];
            selected.Checked=true;
            note.Text=condensed ? "计时中会先回到专注页。" : $"新开小站时先看「{selected.Text}」。计时期间会先回到专注页。";
        }
        string[] labels=home ? ["留影","专注","收信","回信册"] : ["关闭","登录即启","启动文件夹","延迟启动"];
        for (int i=0;i<labels.Length;i++)
        {
            int index=i;
            var button=new SettingsSegment(colors,labels[index],colors.Background)
                { Top=y+4, Height=height-8, TabIndex=index, Enabled=home || !Program.Preview };
            button.Click+=(_,_)=>
            {
                if (!home) { SetStartup((StartupMode)index); return; }
                preferences.Home=(StationPage)index;
                local!.Save();
                DescribeHome();
            };
            surface.Controls.Add(button);
            row.Add(button);
        }
        if (home) DescribeHome();
        return note;
    }

    private void SetStartup(StartupMode? selected)
    {
        if (Program.Preview)
        {
            if (local==null) launchNote.Text = "试用版不改开机启动项。";
            return;
        }
        try
        {
            if (selected.HasValue) Startup.Current.Mode = selected.Value;
            var mode = Startup.Current.Mode;
            startups[(int)mode].Checked = true;
            launchNote.Text = mode switch
            {
                StartupMode.Off => "需要时手动打开桌宠。开机时程序较多，可以选「延迟启动」。",
                StartupMode.Login => "登录 Windows 后立即打开桌宠。",
                StartupMode.Shortcut => "用启动文件夹里的快捷方式打开桌宠，适合登录启动项受限的情况。",
                StartupMode.Delayed => "登录 15 秒后，等任务栏就绪再出现。手动打开可以立即唤醒她。",
                _ => throw new ArgumentOutOfRangeException(nameof(selected))
            };
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or SecurityException or COMException)
        {
            if (selected.HasValue) SetStartup(null);
            else foreach (var option in startups) option.Checked = false;
            launchNote.Text = ex is IOException ? ex.Message : "Windows 限制了此启动方式，请改用另一种方式。";
        }
    }

    private void BuildPlay(Panel page,PetOption[] options,Action<PetOption> toggle,Action<Gesture> react)
    {
        Heading(page,"动作偏好",66);
        const int compact = 48;
        playModes.Add(AddToggle(page,options[0],toggle,SettingsMark.Eye,"",FirstRow,compact));
        playModes.Add(AddToggle(page,options[1],toggle,SettingsMark.Footsteps,"",FirstRow,compact));
        foreach (var item in playModes) item.Anchor = AnchorStyles.Top | AnchorStyles.Left;

        const int top = FirstRow+compact+ColumnGap, height = 60;
        AddToggle(page,options[2],toggle,SettingsMark.Route,"爬墙或乘气球上升，再搭滑索、飞艇或专属坐骑",top,height,RowPart.First);
        AddToggle(page,options[6],toggle,SettingsMark.Descent,"下爬时偶尔失手，落地后点点她就能安慰她",top+height,height,RowPart.Middle);
        AddToggle(page,options[7],toggle,SettingsMark.Balloon,"放大云朵、气球和飞艇，滑索始终横贯屏幕",top+2*height,height,RowPart.Middle);
        AddToggle(page,options[3],toggle,SettingsMark.Flower,"走过时开花，坐下后两侧花丛保留约 20 秒",top+3*height,height,RowPart.Middle);
        AddToggle(page,options[4],toggle,SettingsMark.Pause,"",top+4*height,compact,RowPart.Last);
        Heading(page,"和她玩",456);
        foreach (var gesture in new[] { Gesture.Peek, Gesture.HighFive, Gesture.Laugh, Gesture.Hush })
            reactions.Add(AddAction(page,Box(488,40),Reactions.All[(int)gesture].Title,()=>
            {
                station.Greet(gesture);
                react(gesture);
            }));
    }

    private (ToggleRow,ToggleRow,ToggleRow) BuildUsage(Panel page,Action apply)
    {
        void Use(PetOption option)
        {
            if (Program.Preview) return;
            option.Change();
            apply();
        }
        const int refreshX = PageWidth-Gutter-105;
        AddAction(page,new Rectangle(refreshX-ColumnGap-132,18,132,36),"DeepSeek 密钥",OpenEnvironment,
            description:"在 Windows 环境变量中设置 DEEPSEEK_API_KEY").Anchor = SettingsChrome.AlignRight;
        AddAction(page,new Rectangle(refreshX,18,105,36),"立即刷新",RefreshRequested,primary:true)
            .Anchor = SettingsChrome.AlignRight;
        if (Program.Preview)
            LabelAt(page,"试用版不连接账户，也不会读取密钥或查询用量。",66,25,smallFont,colors.Muted);
        else Heading(page,"运行时显示",66);
        const int height = 84;
        var first = AddToggle(page,new("Codex",()=>preferences.ShowCodex,()=>preferences.ShowCodex=!preferences.ShowCodex),
            Use,SettingsMark.Code,"显示 5 小时和每周的剩余额度",FirstRow,height,RowPart.First);
        var second = AddToggle(page,new("DeepSeek Harness",()=>preferences.ShowDeepSeek,
            ()=>preferences.ShowDeepSeek=!preferences.ShowDeepSeek),Use,SettingsMark.Wallet,
            "使用 DEEPSEEK_API_KEY 查询官方 API 余额",FirstRow+height,height,RowPart.Middle);
        var third = AddToggle(page,new("Antigravity",()=>preferences.ShowAntigravity,
            ()=>preferences.ShowAntigravity=!preferences.ShowAntigravity),Use,SettingsMark.Sparkle,
            "用本机 agy 查看 AI 积分，点「立即刷新」更新",FirstRow+2*height,height,RowPart.Last);
        Heading(page,"桌面气泡",372);
        AddToggle(page,new("显示在头顶",()=>preferences.ShowBadge,()=>preferences.ShowBadge=!preferences.ShowBadge),
            Use,SettingsMark.Chat,"气泡允许点击穿透。关闭后，额度只在此页显示",406);
        string note = "Codex、DeepSeek 每 3 分钟刷新。Antigravity 开启时查，可手动刷新。";
        if (Program.Preview)
        {
            foreach (var control in page.Controls.OfType<ButtonBase>()) control.Enabled = false;
            note = "在正式版中，只有开启对应的开关才会查询用量。";
        }
        LabelAt(page,note,486,36,smallFont,colors.Muted);
        return (first,second,third);
    }

    internal void RefreshUsage()
    {
        if (Program.Preview || codex==null || deepSeek==null || antigravity==null) return;
        static void Set(UsageReading reading, ToggleRow row, bool enabled)
        {
            if (!enabled) row.Describe("","");
            else row.Describe(reading.Summary,reading.Detail);
        }
        Set(usage.Codex,codex,preferences.ShowCodex);
        Set(usage.DeepSeek,deepSeek,preferences.ShowDeepSeek);
        Set(usage.Antigravity,antigravity,preferences.ShowAntigravity);
    }

    private void RefreshRequested()
    {
        if (codex==null || deepSeek==null || antigravity==null) return;
        if (!preferences.ShowCodex && !preferences.ShowDeepSeek && !preferences.ShowAntigravity)
        {
            codex.Describe("","打开右侧开关即可查看 Codex 额度");
            deepSeek.Describe("","打开右侧开关即可查看 API 余额");
            antigravity.Describe("","打开右侧开关即可查看 AI 积分");
            return;
        }
        RefreshUsage();
        usage.Refresh();
    }

    private static void OpenEnvironment()
    {
        Process.Start(new ProcessStartInfo(Path.Combine(Environment.SystemDirectory,"rundll32.exe"),
            "sysdm.cpl,EditEnvironmentVariables") { UseShellExecute = false });
    }

    private void BuildAbout(Panel page)
    {
        void Open(string target) => Process.Start(new ProcessStartInfo(target) { UseShellExecute = true });
        Heading(page,"项目与作者",66);
        AddLink(page,FirstRow,SettingsMark.Project,"ChatGPT 龙娘桌宠",$"Windows x64   ·   {VersionText}   ·   GitHub",
            ()=>Open($"https://github.com/{ReleaseMonitor.Repository}"),RowPart.First);
        AddLink(page,FirstRow+RowHeight,SettingsMark.Author,"Koa  ·  @Koala-No","在 GitHub 上查看作者主页",
            ()=>Open("https://github.com/Koala-No"),RowPart.Last);
        Heading(page,"致谢与许可",256);
        AddLink(page,290,SettingsMark.Paint,"角色参考","Pixiv  ·  148186519  ·  第 1、4、5、11 张",
            ()=>Open("https://www.pixiv.net/artworks/148186519"),RowPart.First);
        AddLink(page,290+RowHeight,SettingsMark.Code,"设计参考","jingh12312-rgb / bailong-desktop-pet",
            ()=>Open("https://github.com/jingh12312-rgb/bailong-desktop-pet"),RowPart.Middle);
        AddLink(page,290+2*RowHeight,SettingsMark.Book,"软件许可","MIT-FC 1.0   ·   © 2026 Koala-No",()=>
            Process.Start(new ProcessStartInfo(Path.Combine(Environment.SystemDirectory,"notepad.exe"))
            { ArgumentList = { Path.Combine(AppContext.BaseDirectory,"LICENSE") } }),RowPart.Last);
    }

    private static Rectangle Box(int top,int height) => new(Gutter,top,CardWidth,height);

    private static Label LabelAt(Control parent,string text,int top,int h,Font font,Color color,int width=CardWidth,int x=Gutter-2)
    {
        var label = new Label { Text=text, Font=font, ForeColor=color, TextAlign=ContentAlignment.MiddleLeft,
            Bounds = new Rectangle(x,top,width,h), TabStop=false, UseMnemonic=false };
        if (parent is not NavigationRail) label.Anchor = SettingsChrome.Stretch;
        parent.Controls.Add(label);
        return label;
    }

    private void Heading(Panel page,string label,int y) => LabelAt(page,label,y,25,headingFont,colors.Text);

    private ToggleRow AddToggle(Panel page,PetOption option,Action<PetOption> toggle,SettingsMark glyph,string note,int y,
        int height=RowHeight,RowPart part=RowPart.Single)
    {
        var row = new ToggleRow(this,glyph,note,part)
        {
            Text=option.Label, AccessibleName=option.Label, AccessibleDescription=note,
            Cursor=Cursors.Hand, TabIndex=page.Controls.Count,
            Bounds=Box(y,height), Anchor=SettingsChrome.Stretch
        };
        row.Click += (_,_) =>
        {
            if (!row.Enabled) { row.Checked = option.Read(); return; }
            // 原生复选框已切换，先绘制这一行，再通知桌宠应用设置。
            if (!row.Checked) row.Describe("","");
            row.Update();
            toggle(option);
        };
        page.Controls.Add(row);
        switches.Add((row,option));
        return row;
    }

    private Button AddLink(Panel page,int y,SettingsMark glyph,string title,string description,Action click,RowPart part)
    {
        var button = new LinkButton(this,glyph,description,part)
        {
            Text=title, AccessibleName=title, AccessibleDescription=description,
            Cursor=Cursors.Hand, Bounds=Box(y,RowHeight), TabIndex=page.Controls.Count,
            FlatStyle=FlatStyle.Flat, BackColor=page.BackColor, Anchor=SettingsChrome.Stretch
        };
        button.Click += (_,_)=> { if (button.Enabled) click(); };
        page.Controls.Add(button);
        return button;
    }

    private Button AddAction(Panel page,Rectangle box,string text,Action click,string description="",bool primary=false)
    {
        var button = new SettingsButton(colors,text,primary)
        {
            AccessibleDescription=description, Bounds=box, TabIndex=page.Controls.Count
        };
        button.Click += (_,_)=> { if (button.Enabled) click(); };
        page.Controls.Add(button);
        return button;
    }

    private sealed class LinkButton(SettingsWindow page,SettingsMark glyph,string note,RowPart part) : Button
    {
        protected override void OnPaint(PaintEventArgs e)
        {
            page.Card(this,e.Graphics,glyph,Text,note,SettingsChrome.Hovered(this),part:part);
            int unit=LogicalToDeviceUnits(18);
            SettingsArt.Draw(e.Graphics,SettingsMark.Next,page.colors.Muted,Width-2*unit,(Height-unit)/2,unit);
        }
    }
}
