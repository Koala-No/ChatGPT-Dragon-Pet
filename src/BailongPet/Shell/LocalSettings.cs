namespace BailongPet;

// Both editions use the same paper, inbox and frame as the station.
// Nothing here polls a window or a server.
internal sealed record StationAccess(StationPaper Paper,CloudInbox Inbox,Func<DeskFrame?> Frame,
    Action<bool> Toggle,Action<StationPage> Open,Action<CloudLetter> Deliver,Action Save,Action MotionChanged);

internal sealed partial class SettingsWindow
{
    private readonly List<FrameSelector> showcases=[];
    private ToggleRow? showClock,pinFrame,motion,mailBadge,mailGreeting;
    private Button? closeFrame,sample;
    private Label? mailCount,frameNote;
    private PictureBox? courier;

    private void BuildFramePage(Panel page,StationAccess access)
    {
        // The desktop edition keeps Windows startup on General, so its
        // station home selector shares this page with the two live views.
        bool includeHome=!Program.Preview;
        if (!includeHome) Heading(page,"选一扇窗，留在桌面上",66);
        int tileTop=includeHome ? 72 : FirstRow, tileHeight=includeHome ? 154 : 166;
        int optionsTop=includeHome ? 262 : 317, rowHeight=includeHome ? 58 : 67;
        closeFrame=AddAction(page,new Rectangle(PageWidth-Gutter-108,18,108,36),"收起相框",()=>
        {
            if (access.Frame() is { } open) access.Toggle(open.Train);
        });
        closeFrame.Name="CloseFrame";
        closeFrame.Anchor=SettingsChrome.AlignRight;
        foreach (var train in new[]{false,true})
        {
            var tile=new FrameSelector(this)
            {
                Train=train,Name=train ? "TrainChoice" : "PhotoChoice",TabIndex=page.Controls.Count,
                Bounds=new Rectangle(Gutter+(train ? CardWidth/2+5 : 0),tileTop,CardWidth/2-5,tileHeight)
            };
            hints.SetToolTip(tile,train ? "让四季星轨号出发，双击车窗读信。" : "在桌面看留影，拖动摆放，滚轮缩放。");
            tile.Click+=(_,_)=>{ if (access.Frame()?.Train!=train) access.Toggle(train); };
            showcases.Add(tile);
            page.Controls.Add(tile);
        }
        frameNote=LabelAt(page,"",tileTop+tileHeight+3,includeHome ? 30 : 40,smallFont,colors.Muted);
        void Change(PetOption option) { option.Change(); RefreshLocal(); }
        showClock=AddToggle(page,new("时钟与倒计时",()=>access.Frame()?.Clock==true,()=>
        {
            if (access.Frame() is { } open) open.ShowClock(!open.Clock);
        }),Change,SettingsMark.History,"开始专注后，时钟会换成剩余时间",optionsTop,rowHeight,RowPart.First);
        pinFrame=AddToggle(page,new("相框置顶",()=>access.Frame()?.Pinned==true,()=>
        {
            if (access.Frame() is { } open) open.Pin(!open.Pinned);
        }),Change,SettingsMark.Pin,"让相框或列车停在其他窗口上方",optionsTop+rowHeight,rowHeight,RowPart.Middle);
        motion=AddToggle(page,new("画面动效",()=>access.Paper.Effects,()=>
        {
            access.Paper.Effects=!access.Paper.Effects;
            access.MotionChanged();
        }),Change,SettingsMark.Sparkle,"小站与相框共用，暂停自动动作时静止",
            optionsTop+2*rowHeight,rowHeight,RowPart.Last);
        if (includeHome) BuildLaunchOptions(page,448,home:true,condensed:true);
    }

    private void BuildDeliveryPage(Panel page,StationAccess access)
    {
        Heading(page,"本机信箱",66);
        var status=Surface(page,FirstRow,126);
        courier=new PictureBox
        {
            Image=CloudPoseArt.Render(CloudPose.Peek,224,0),SizeMode=PictureBoxSizeMode.Zoom,
            AccessibleRole=AccessibleRole.Graphic,AccessibleName="小云捧着一封信",TabStop=false,
            Bounds=new Rectangle(16,13,104,100)
        };
        status.Controls.Add(courier);
        mailCount=LabelAt(status,"",12,42,headingFont,colors.Text,CardWidth-159,135);
        sample=AddAction(status,new Rectangle(136,64,114,39),"试收一封",()=>
        {
            if (access.Inbox.Letters.Count>=CloudInbox.Capacity) return;
            access.Deliver(new CloudLetter(Guid.NewGuid().ToString("N"),
                "小云来报到 · 已收到测试信",LetterState.Done,DateTimeOffset.Now,0));
        });
        sample.Name="TrialDelivery";
        AddAction(status,new Rectangle(260,64,114,39),"打开信箱",()=>access.Open(StationPage.Inbox),primary:true).Name="ReadInbox";
        Heading(page,"有新信时",247);
        void Change(PetOption option) { option.Change(); access.Save(); RefreshLocal(); }
        mailBadge=AddToggle(page,new("显示小云",()=>!preferences.HideMail,()=>preferences.HideMail=!preferences.HideMail),
            Change,SettingsMark.Cloud,"在桌宠头顶显示未读数量，点一下就能拆信",282,74,RowPart.First);
        mailGreeting=AddToggle(page,new("打个招呼",()=>!preferences.MuteMail,()=>preferences.MuteMail=!preferences.MuteMail),
            Change,SettingsMark.Paw,"让伙伴用表情提醒你，专注时先把信收好",356,74,RowPart.Last);
        LabelAt(page,"信箱只接收本机主动投递的短消息，最多 32 封。\n退出桌宠后，信件、留言和窗口书签会清空。",441,81,smallFont,colors.Muted);
    }

    internal void RefreshLocal()
    {
        if (local==null || mailCount==null || IsDisposed || Disposing) return;
        var open=local.Frame();
        closeFrame!.Enabled=showClock!.Enabled=pinFrame!.Enabled=open!=null;
        showClock.Checked=open?.Clock==true;
        pinFrame.Checked=open?.Pinned==true;
        motion!.Checked=local.Paper.Effects;
        frameNote!.Text=open==null ? "点上方的图打开相框。两种样式随时可以切换。" :
            open.Train ? "双击车窗读信，双击车头取票。滚轮调大小。" :
            "拖动相框摆放，用滚轮调大小。双击照片回到小站。";
        foreach (var view in showcases)
        {
            view.Chosen=open?.Train==view.Train;
            view.RefreshPreview();
        }
        mailBadge!.Checked=!preferences.HideMail;
        mailGreeting!.Checked=!preferences.MuteMail;
        int count=local.Inbox.Letters.Count,unread=local.Inbox.Unread;
        sample!.Enabled=count<CloudInbox.Capacity;
        sample.Text=sample.AccessibleName=sample.Enabled ? "试收一封" : "信箱已满";
        mailCount.Text=count==0 ? "还没有来信，试着给自己寄一封。" : $"收到 {count} 封信　·　{unread} 封未读";
    }
}
