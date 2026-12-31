using System.Runtime.InteropServices;
using System.Text;

namespace BailongPet;

internal sealed partial class StationWindow
{
    private const int PerPage=5;
    private sealed class Sheet(StationWindow station) : Panel
    {
        protected override void OnPaint(PaintEventArgs e)
        {
            var g=e.Graphics;
            SettingsChrome.Surface(this,g,station.colors,station.colors.Card,radius:15);
            using var line = new Pen(station.colors.Stroke);
            int P(int n) => LogicalToDeviceUnits(n);
            bool compact=Height<P(505);
            int top=P(compact ? 48 : 62),bottom=Height-P(compact ? 47 : 57);
            g.DrawLine(line,P(20),top,Width-P(20),top);
            g.DrawLine(line,P(20),bottom,Width-P(20),bottom);
        }
    }

    private sealed class LetterRow : Panel
    {
        private readonly StationWindow window;
        private readonly Label state, time, subject;
        private readonly Keycap back,remove;
        private readonly bool lastRow;
        private CloudLetter? letter;

        internal LetterRow(StationWindow page, int index)
        {
            window=page;
            Name="Letter"+index;
            Bounds=new Rectangle(19,69+index*86,562,84);
            // The unread and clear buttons come before the five letters.
            TabIndex=index+3;
            lastRow=index==PerPage-1;
            BackColor=page.colors.Card;
            DoubleBuffered=true;
            state=page.LabelAt(this,"",new Rectangle(4,9,91,26),page.heading);
            time=page.LabelAt(this,"",new Rectangle(98,9,278,26),page.small,page.colors.Muted);
            subject=page.LabelAt(this,"",new Rectangle(4,37,409,35));
            back=page.Key(this,"Return"+index,"回到窗口",new Rectangle(416,23,100,38),Return);
            remove=page.Key(this,"Remove"+index,"",new Rectangle(522,23,38,38),() =>
            {
                if (letter!=null) page.inbox.Remove(letter.Id);
            },Style.Plain,"\uE711","移除这封信");
        }

        private void Return()
        {
            if (letter?.Stamp is { } stamp) { window.AddStamp(stamp); return; }
            // Following a letter must not replace the user's pending bookmark.
            window.CancelPick();
            if (letter?.Bookmark?.TryReturn() == true) return;
            window.InboxStatus("窗口已关闭或无法切换，信还留在这里。");
        }

        internal void Bind(CloudLetter? item)
        {
            if (!ReferenceEquals(letter,item))
            {
                // A new question can push a row down between mouse down/up.
                if (back.Capture) back.Capture=false;
                if (remove.Capture) remove.Capture=false;
            }
            letter=item;
            Visible=item!=null;
            if (item==null) return;
            var c=window.colors;
            var (label,tint)=item.State switch
            {
                LetterState.Question => ("等你回答",c.Dark ? Color.FromArgb(255,213,129) : Color.FromArgb(135,86,5)),
                LetterState.Failed => ("出错了",c.Dark ? Color.FromArgb(255,157,174) : Color.FromArgb(171,42,69)),
                _ => ("已完成",c.Dark ? Color.FromArgb(134,223,205) : Color.FromArgb(7,113,99))
            };
            state.Text=label;
            state.ForeColor=SystemInformation.HighContrast ? c.Text : tint;
            time.Text=item.ReceivedAt.LocalDateTime.ToString("MM/dd  HH:mm");
            subject.Text=item.Title;
            remove.AccessibleName="移除来信，"+item.Title;
            back.Rename(item.Stamp!=null ? "盖邮戳" : "回到窗口");
            back.AccessibleName=back.Text+"，"+item.Title;
            window.tips.SetToolTip(subject,item.Title);
            back.Visible=item.Bookmark!=null || item.Stamp!=null;
            if (window.arranged) Arrange(window.Dip(Width),window.Dip(Height));
            AccessibleName=$"{state.Text}，{item.Title}，{time.Text}";
        }

        internal void Arrange(int width,int height)
        {
            int y=(height-38)/2;
            window.Box(back,width-146,y,100,38);
            window.Box(remove,width-40,y,38,38);
            bool action=letter?.Bookmark!=null || letter?.Stamp!=null;
            int edge=action ? width-154 : width-50;
            bool stacked=width<405 && action;
            int offset=Math.Max(1,(height-66)/2);
            window.Box(state,4,offset,91,26);
            window.Box(time,98,offset,(stacked ? width-4 : edge)-98,26);
            window.Box(subject,4,offset+28,edge-4,35);
            if (stacked)
            {
                window.Box(back,width-146,height-39,100,35);
                window.Box(remove,width-40,height-39,38,35);
            }
        }

        internal bool SubjectInView(Rectangle visible)
        {
            if (letter==null || !Visible) return false;
            var region=subject.Bounds;
            region.Offset(Left,Top);
            return visible.Contains(region);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            if (lastRow) return;
            using var pen = new Pen(window.colors.Stroke);
            e.Graphics.DrawLine(pen,0,Height-1,Width,Height-1);
        }
    }

    private Sheet mailbox = null!;
    private PictureBox empty = null!;
    private Label inboxTitle = null!, noMail = null!, info = null!, pageNumber = null!, bookmarkHint = null!;
    private Keycap clear = null!, previous = null!, next = null!, example = null!, pick = null!, unpin = null!;
    private Keycap resume = null!, unread = null!;
    private Label runTitle=null!, runHint=null!;
    private Keycap copyCommand=null!;
    private TextBox note = null!;
    private readonly List<LetterRow> rows = [];
    private WindowPick? picking;
    private int mailPage;
    private bool pendingRead;

    private void BuildInbox(Panel page)
    {
        mailbox = new Sheet(this)
        {
            Name="Mailbox",Bounds=new Rectangle(24,0,600,559),BackColor=colors.Card,TabIndex=0,Visible=false
        };
        content.Controls.Add(mailbox);
        mailbox.LocationChanged+=(_,_) => QueueRead();
        content.ClientSizeChanged+=(_,_) => QueueRead();
        inboxTitle=LabelAt(mailbox,"小云捎信",new Rectangle(22,10,157,43),title);
        unread=Key(mailbox,"FindUnread","",new Rectangle(187,14,158,35),FindUnread,Style.Link,"\uE715");
        clear=Key(mailbox,"ClearDone","清除已完成",new Rectangle(453,14,128,35),
            () => inbox.ClearDone(),Style.Link);
        for (int i=0; i<PerPage; i++)
        {
            var row=new LetterRow(this,i);
            rows.Add(row);
            mailbox.Controls.Add(row);
        }
        empty=new PictureBox
        {
            Image=CloudMessenger.Sticker(400),SizeMode=PictureBoxSizeMode.Zoom,TabStop=false,
            Bounds=new Rectangle(204,137,192,155),AccessibleName="小云抱着信封"
        };
        mailbox.Controls.Add(empty);
        noMail=LabelAt(mailbox,"小云还没收到信",new Rectangle(50,306,500,36),title,colors.Text,ContentAlignment.MiddleCenter);
        example=Key(mailbox,"Example","试收一封",new Rectangle(228,364,144,42),() =>
        {
            receive(new CloudLetter(Guid.NewGuid().ToString("N"),"来自小云的第一封信 · 收信成功",LetterState.Done,
                DateTimeOffset.Now,0));
        },Style.Solid,"\uE715");
        info=LabelAt(mailbox,"",new Rectangle(22,510,391,39),small,colors.Muted);
        previous=Key(mailbox,"Previous","",new Rectangle(433,511,36,36),() =>
        {
            mailPage--;
            content.AutoScrollPosition=Point.Empty;
            RefreshLetters();
        },Style.Plain,"\uE76B","上一页");
        pageNumber=LabelAt(mailbox,"",new Rectangle(471,511,68,36),small,colors.Muted,ContentAlignment.MiddleCenter);
        next=Key(mailbox,"Next","",new Rectangle(541,511,36,36),() =>
        {
            mailPage++;
            content.AutoScrollPosition=Point.Empty;
            RefreshLetters();
        },Style.Plain,"\uE76C","下一页");

        LabelAt(page,"记住这里",new Rectangle(0,0,183,35),title);
        unpin=Key(page,"Unpin","清除记录",new Rectangle(208,0,98,35),() =>
        {
            CancelPick();
            paper.Bookmark=null;
            note.Clear();
            RefreshBookmark();
        },Style.Link,hint:"清空这条留言和它记住的窗口");
        note=Entry(page,"Note","留一句话，提醒自己从哪儿接着写",new Rectangle(0,50,306,45),48);
        note.Text=paper.Note;
        note.TextChanged+=(_,_) => { paper.Note=note.Text; RefreshBookmark(); };
        pick=Key(page,"Pick","记住窗口",new Rectangle(0,109,148,40),PickWindow,Style.Choice,"\uE8A7");
        resume=Key(page,"Resume","接着写",new Rectangle(158,109,148,40),() =>
        {
            if (paper.Bookmark?.TryReturn()!=true)
                bookmarkHint.Text=paper.Note.Length>0 ? "暂时回不去。留言还在，可以重新选择窗口。" :
                    "暂时回不去，请重新选择窗口。";
        },Style.Solid,"\uE72A");
        bookmarkHint=LabelAt(page,"",new Rectangle(0,157,306,63),small,colors.Muted);
        RefreshBookmark();

        runTitle=LabelAt(page,"跑完叫我",new Rectangle(0,263,306,34),title);
        runHint=LabelAt(page,"把示例接在构建或训练命令的下一行。成功或出错，小云都会带回一封信。",
            new Rectangle(0,305,306,78),Font,colors.Muted);
        copyCommand=Key(page,"CopyCommand","复制 PowerShell 示例",new Rectangle(0,398,306,44),CopyExample,
            Style.Choice,"\uE8C8","把可执行的回信示例复制到剪贴板");
        privacy=LabelAt(page,"本机最多保留 32 封信。退出桌宠时，信件、留言和窗口书签一起清空。",
            new Rectangle(0,468,306,84),small,colors.Muted);
    }

    internal static string ExampleCommand(string executable)
    {
        // PowerShell also recognizes curly single quotes as string delimiters.
        var app = new StringBuilder(executable.Length);
        foreach (char c in executable)
        {
            app.Append(c);
            if (c == '\'' || c is >= '\u2018' and <= '\u201B') app.Append(c);
        }
        return $"if ($?) {{ & '{app}' --notify done '构建' | Out-Null }} else {{ & '{app}' --notify failed '构建' | Out-Null }}";
    }

    private void CopyExample()
    {
        try
        {
            Clipboard.SetText(ExampleCommand(Application.ExecutablePath));
            InboxStatus("已复制。把它接在 PowerShell 命令的下一行。");
        }
        catch (ExternalException)
        {
            InboxStatus("剪贴板正忙，请稍后再试。");
        }
    }

    private void RefreshBookmark()
    {
        bool active=paper.Bookmark!=null;
        unpin.Visible=active || paper.Note.Length>0;
        resume.Enabled=active && picking==null;
        pick.Rename(picking!=null ? "取消选择" : active ? "换个窗口" : "记住窗口");
        bookmarkHint.Text=picking!=null ? $"请在 {WindowPick.TimeoutSeconds} 秒内点一下目标窗口，或用 Alt+Tab 切过去。" :
            active ? "已记住。回来点「接着写」，就能切回那个窗口。" :
            paper.Note.Length>0 ? "留言已暂存。还可以点「记住窗口」，切到要回来的地方。" :
            "点「记住窗口」，再切到想回来的地方。小云不会读窗口里的内容。";
    }

    private void PickWindow()
    {
        if (picking!=null) { CancelPick(); return; }
        picking=new WindowPick(target =>
        {
            picking=null;
            if (target!=null) paper.Bookmark=target;
            RefreshBookmark();
            if (target==null)
                bookmarkHint.Text=paper.Bookmark!=null || paper.Note.Length>0 ?
                    "这次没选到窗口，之前的记录还在。" : "这次没选到窗口。点「记住窗口」再试一次。";
        });
        RefreshBookmark();
    }

    private void CancelPick()
    {
        if (picking==null) return;
        picking.Dispose();
        picking=null;
        RefreshBookmark();
    }

    private void InboxStatus(string label)
    {
        info.Text=label;
        info.ForeColor=colors.Accent;
    }

    private void FindUnread()
    {
        int index=inbox.FirstUnread;
        if (index>=0) mailPage=index/PerPage;
        BindLetters();
        if (index>=0 && mailbox.Visible)
        {
            var row=rows[index%PerPage];
            if (mailbox.Top+row.Bottom>content.ClientSize.Height)
            {
                // Start the next group at the unread subject, with a little room above it.
                int end=Math.Max(0,mailbox.Height-content.ClientSize.Height);
                content.AutoScrollPosition=new Point(0,Math.Min(row.Top-LogicalToDeviceUnits(8),end));
            }
            else content.ScrollControlIntoView(row);
        }
        ReadPage();
    }

    private void UnreadLabel()
    {
        int count=inbox.Unread;
        unread.Visible=count>0;
        unread.Rename($"还有 {count} 封未读");
        var tab=tabs[(int)StationPage.Inbox];
        bool waiting=count>0 && !focus.Active;
        tab.Rename(waiting ? $"收信 {count}" : "收信");
        string hint=waiting ? "跳到下一封未读信    Ctrl+3" : "收信    Ctrl+3";
        if (tips.GetToolTip(tab)!=hint) tips.SetToolTip(tab,hint);
        if (arranged) LayoutMailLabels();
    }

    private void QueueRead()
    {
        // Mouse wheel, keyboard focus and scrollbar movement all relocate
        // the sheet. Wait for the final bounds after WinForms has laid it out.
        if (!ReadingMail || pendingRead || IsDisposed || !IsHandleCreated) return;
        pendingRead=true;
        BeginInvoke(() =>
        {
            pendingRead=false;
            if (!IsDisposed && ReadingMail) ReadPage();
        });
    }

    private void ReadPage()
    {
        if (ReadingMail && mailbox.Visible && inbox.Unread>0)
        {
            var visible=content.ClientRectangle;
            visible.Offset(-mailbox.Left,-mailbox.Top);
            int first=rows.FindIndex(r=>r.SubjectInView(visible));
            if (first>=0)
            {
                int last=rows.FindLastIndex(r=>r.SubjectInView(visible));
                inbox.MarkRead(mailPage*PerPage+first,last-first+1);
            }
        }
        UnreadLabel();
    }

    internal void RefreshLetters()
    {
        BindLetters();
        ReadPage();
    }

    private void BindLetters()
    {
        int count=inbox.Letters.Count;
        int pages=Math.Max(1,(count+PerPage-1)/PerPage);
        mailPage=Math.Clamp(mailPage,0,pages-1);
        int done=inbox.Letters.Count(x => x.State==LetterState.Done);
        inboxTitle.Text=count==0 ? "小云捎信" : $"小云捎信   {count}";
        clear.Visible=done>0;
        for (int i=0;i<rows.Count;i++)
        {
            int index=mailPage*PerPage+i;
            rows[i].Bind(index<count ? inbox.Letters[index] : null);
        }
        noMail.Visible=empty.Visible=example.Visible=count==0;
        info.ForeColor=colors.Muted;
        info.Text=count==0 ? "信件只在这次运行期间保留。" : $"待处理 {count-done} 封     已完成 {done} 封";
        previous.Visible=pageNumber.Visible=next.Visible=pages>1;
        previous.Enabled=mailPage>0;
        next.Enabled=mailPage+1<pages;
        pageNumber.Text=$"{mailPage+1} / {pages}";
    }
}
