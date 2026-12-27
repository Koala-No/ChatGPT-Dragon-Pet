using System.Diagnostics;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Security;

namespace BailongPet;

internal sealed partial class SettingsWindow
{
    internal void Navigate(SettingsPage page)
    {
        int selected = (int)page;
        if (!tabs[selected].Checked)
        {
            tabs[selected].Checked = true;
            return;
        }
        SuspendLayout();
        AutoScrollPosition = Point.Empty;
        for (int i=0; i<pages.Count; i++) pages[i].Visible = i == selected;
        ResumeLayout(true);
    }

    private void SetStartup(StartupMode? selected)
    {
        try
        {
            if (selected.HasValue) Startup.Current.Mode = selected.Value;
            var mode = Startup.Current.Mode;
            startups[(int)mode].Checked = true;
            launchNote.Text = mode switch
            {
                StartupMode.Off => "手动打开白龙娘。开机程序较多时，推荐延迟启动。",
                StartupMode.Login => "登录 Windows 时随系统启动，适合希望尽早看到她的电脑。",
                StartupMode.Shortcut => "由启动文件夹的快捷方式打开，适合登录启动项受限的情况。",
                StartupMode.Delayed => "登录后等 15 秒，任务栏就绪再出现。手动打开会直接唤醒她。",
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
        Heading(page,"动作偏好",72);
        AddToggle(page,options[0],toggle,"\uE7B3","",FirstRow,48);
        AddToggle(page,options[1],toggle,"\uE805","",158,48);
        AddToggle(page,options[2],toggle,"\uE895","随机爬墙或乘气球上升，再乘飞艇或滑绳到对面",212);
        AddToggle(page,options[6],toggle,"\uE896","下爬时偶尔失手，落地后点她可以安慰她",280);
        AddToggle(page,options[3],toggle,"\uEB51","走过时开花，坐下后两侧花丛保留约 20 秒",348);
        AddToggle(page,options[4],toggle,"\uE769","",416,48);
        foreach (var gesture in new[] { Gesture.Peek, Gesture.HighFive, Gesture.Laugh, Gesture.Hush })
        {
            int index = (int)gesture - (int)Gesture.Peek;
            var box = new Rectangle(Gutter+index*(OptionWidth+ColumnGap),488,OptionWidth,38);
            AddAction(page,box,Reactions.All[(int)gesture].Title,()=>react(gesture));
        }
    }

    private (ToggleRow,ToggleRow) BuildUsage(Panel page,Action apply)
    {
        void Use(PetOption option)
        {
            option.Change();
            apply();
        }
        AddAction(page,new Rectangle(PageWidth-Gutter-105,23,105,36),"立即刷新",RefreshRequested);
        Heading(page,"运行时显示",72);
        var first = AddToggle(page,new("Codex",()=>preferences.ShowCodex,()=>preferences.ShowCodex=!preferences.ShowCodex),
            Use,"\uE943","从本机账户读取 5 小时和每周的剩余额度",FirstRow,94);
        var second = AddToggle(page,new("DeepSeek Harness",()=>preferences.ShowDeepSeek,
            ()=>preferences.ShowDeepSeek=!preferences.ShowDeepSeek),Use,"\uE8C7",
            "使用 DEEPSEEK_API_KEY 查询官方 API 余额",204,94);
        AddLink(page,304,"\uE90F","环境变量","在 Windows 中添加或修改 DeepSeek API 密钥",OpenEnvironment);
        Heading(page,"桌面气泡",394);
        AddToggle(page,new("显示在头顶",()=>preferences.ShowBadge,()=>preferences.ShowBadge=!preferences.ShowBadge),
            Use,"\uE8F2","气泡允许点击穿透。关闭后，额度只在此页显示",426);
        LabelAt(page,"每 3 分钟刷新一次。退出对应应用后，气泡会自动收起。",498,28,smallFont,colors.Muted);
        return (first,second);
    }

    internal void RefreshUsage()
    {
        static void Set(UsageReading reading, ToggleRow row, bool enabled)
        {
            if (reading.Summary.Length > 0) row.Describe(reading.Summary,reading.Detail,true);
            else row.Describe("",enabled ? reading.Detail : "",false);
        }
        Set(usage.Codex,codex,preferences.ShowCodex);
        Set(usage.DeepSeek,deepSeek,preferences.ShowDeepSeek);
    }

    private void RefreshRequested()
    {
        if (!preferences.ShowCodex && !preferences.ShowDeepSeek)
        {
            codex.Describe("","打开右侧开关即可查看 Codex 额度",false);
            deepSeek.Describe("","打开右侧开关即可查看 API 余额",false);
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
        Heading(page,"项目与作者",72);
        AddLink(page,FirstRow,"\uE8A5","ChatGPT 龙娘桌宠",$"Windows x64   ·   {VersionText}   ·   GitHub",
            ()=>Open($"https://github.com/{ReleaseMonitor.Repository}"));
        AddLink(page,172,"\uE77B","Koa  ·  @Koala-No","在 GitHub 上查看作者主页",()=>Open("https://github.com/Koala-No"));
        Heading(page,"致谢与许可",263);
        AddLink(page,295,"\uEB9F","角色参考","Pixiv  ·  148186519  ·  第 4 张",()=>Open("https://www.pixiv.net/artworks/148186519"));
        AddLink(page,363,"\uE8A5","设计参考","jingh12312-rgb / bailong-desktop-pet",()=>Open("https://github.com/jingh12312-rgb/bailong-desktop-pet"));
        AddLink(page,431,"\uE8A1","软件许可","MIT-FC 1.0   ·   © 2026 Koala-No",()=>
            Process.Start(new ProcessStartInfo(Path.Combine(Environment.SystemDirectory,"notepad.exe"))
            { ArgumentList = { Path.Combine(AppContext.BaseDirectory,"LICENSE") } }));
    }

    private static Rectangle Box(int top,int height) => new(Gutter,top,CardWidth,height);

    private static Label LabelAt(Control parent,string text,int top,int h,Font font,Color color,int width=CardWidth,int x=Gutter-2)
    {
        var label = new Label { Text=text, Font=font, ForeColor=color, TextAlign=ContentAlignment.MiddleLeft,
            Bounds = new Rectangle(x,top,width,h), TabStop=false, UseMnemonic=false };
        parent.Controls.Add(label);
        return label;
    }

    private void Heading(Panel page,string label,int y) => LabelAt(page,label,y,25,headingFont,colors.Text);

    private ToggleRow AddToggle(Panel page,PetOption option,Action<PetOption> toggle,string glyph,string note,int y,int height=RowHeight)
    {
        var row = new ToggleRow(this,glyph,note)
        {
            Text=option.Label, AccessibleName=option.Label, AccessibleDescription=note,
            AutoCheck=false, Cursor=Cursors.Hand, TabIndex=page.Controls.Count,
            Bounds=Box(y,height)
        };
        row.Click += (_,_) => toggle(option);
        page.Controls.Add(row);
        switches.Add((row,option));
        return row;
    }

    private void AddLink(Panel page,int y,string glyph,string title,string description,Action click) =>
        AddAction(page,Box(y,RowHeight),title,click,glyph,description);

    private Button AddAction(Panel page,Rectangle box,string text,Action click,string glyph="",string description="")
    {
        var button = new ActionButton(this,glyph,description)
        {
            Text=text, AccessibleName=text, AccessibleDescription=description,
            Cursor=Cursors.Hand, Bounds=box, TabIndex=page.Controls.Count,
            FlatStyle=FlatStyle.Flat, BackColor=page.BackColor
        };
        button.Click += (_,_)=>click();
        page.Controls.Add(button);
        return button;
    }

    private sealed class ActionButton(SettingsWindow page,string glyph,string note) : Button
    {
        protected override void OnPaint(PaintEventArgs e)
        {
            var c = page.colors;
            var g = e.Graphics;
            bool hover = ClientRectangle.Contains(PointToClient(Cursor.Position));
            if (glyph.Length != 0)
            {
                page.Card(this,g,glyph,Text,note,hover);
                int unit=LogicalToDeviceUnits(18);
                TextRenderer.DrawText(g,"\uE76C",page.symbols,new Rectangle(Width-2*unit,0,unit,Height),c.Muted,
                    TextFlags | TextFormatFlags.HorizontalCenter);
                return;
            }
            g.Clear(BackColor);
            g.SmoothingMode=SmoothingMode.AntiAlias;
            var r = new Rectangle(1,1,Width-3,Height-3);
            var radius = new Size(r.Height,r.Height);
            using var brush = new SolidBrush(hover ? c.Hover : BackColor == c.Card ? c.Background : c.Card);
            using var pen = new Pen(Focused ? c.Accent : c.Stroke);
            g.FillRoundedRectangle(brush,r,radius);
            g.DrawRoundedRectangle(pen,r,radius);
            TextRenderer.DrawText(g,Text,Font,r,c.Text,TextFlags | TextFormatFlags.HorizontalCenter);
        }
    }
}
