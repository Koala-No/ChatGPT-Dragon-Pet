namespace BailongPet;

internal sealed partial class StationWindow
{
    private ReplyCanvas letterCanvas=null!;
    private Keycap turnOver=null!,favorite=null!,saveLetter=null!,saveSheet=null!;
    private Keycap lastShelf=null!,nextShelf=null!;
    private Label miniGuide=null!,replyStatus=null!,shelfNumber=null!,shelfTitle=null!;
    private PictureBox restingCloud=null!;
    private readonly List<Keycap> authors=[],shelf=[];
    private StationReply reply=null!;
    private Postcard replyFront=null!;
    private int shelfPage;
    private const int PerShelf=3;
    internal event Action? ReplyBookChanged;

    private void BuildReplies(Panel page)
    {
        letterCanvas=new ReplyCanvas(paper.Album) { Visible=false,BackColor=colors.Background,TabIndex=0 };
        letterCanvas.Turned+=DescribeSide;
        content.Controls.Add(letterCanvas);
        tips.SetToolTip(letterCanvas,"点一下翻面，按左右键读前后两封信");
        LabelAt(page,"寄信人",new Rectangle(0,0,120,34),title);
        turnOver=Key(page,"TurnLetter","翻到正面",new Rectangle(181,0,125,35),letterCanvas.Turn,
            Style.Choice,"\uE7AD","点信纸也能翻面");
        foreach (var profile in CharacterProfile.All)
        {
            int i=(int)profile.Id;
            var key=Key(page,"Writer"+profile.Id,profile.Name,new Rectangle(i*78,42,72,88),
                ()=>ReadReply(reply.Place,profile.Id),Style.Avatar);
            key.Picture(paper.Album.Head(profile.Id,false));
            authors.Add(key);
        }

        shelfTitle=LabelAt(page,"星标回信",new Rectangle(0,153,135,37),heading);
        favorite=Key(page,"Favorite","收藏",new Rectangle(184,153,122,37),
            ToggleStar,Style.Choice,"\uE734");
        restingCloud=new PictureBox
        {
            Name="SleepingMail",SizeMode=PictureBoxSizeMode.Zoom,Bounds=new Rectangle(97,205,112,105),
            Image=CloudPoseArt.Render(CloudPose.Sleep,280,0),TabStop=false,AccessibleRole=AccessibleRole.Graphic,
            AccessibleName="小云正趴在信封上打盹"
        };
        page.Controls.Add(restingCloud);
        miniGuide=LabelAt(page,"点「收藏」，把喜欢的信夹在这里。",new Rectangle(0,313,306,46),
            small,colors.Muted,ContentAlignment.MiddleCenter);
        for (int i=0;i<PerShelf;i++)
        {
            int k=i;
            var slot=Key(page,"Starred"+k,"",new Rectangle(0,203+k*49,306,44),()=>
            {
                if (shelf[k].Tag is StationReply saved) ReadReply(saved);
            },Style.Choice);
            shelf.Add(slot);
        }
        lastShelf=Key(page,"StarredBefore","",new Rectangle(77,355,38,35),
            ()=>{shelfPage--;RefreshShelf();},Style.Plain,"\uE76B","上一页收藏");
        nextShelf=Key(page,"StarredAfter","",new Rectangle(191,355,38,35),
            ()=>{shelfPage++;RefreshShelf();},Style.Plain,"\uE76C","下一页收藏");
        shelfNumber=LabelAt(page,"",new Rectangle(115,355,76,35),small,colors.Muted,ContentAlignment.MiddleCenter);
        replyStatus=LabelAt(page,"",new Rectangle(0,406,306,75),small,colors.Muted);
        saveLetter=Key(page,"SaveReply","保存回信",new Rectangle(0,509,147,50),()=>SaveLetter(false),
            Style.Solid,"\uE74E","单面信纸 PNG · Ctrl+S");
        saveSheet=Key(page,"SaveSheet","保存折页",new Rectangle(159,509,147,50),()=>SaveLetter(true),
            Style.Choice,"\uE8C0","照片和信纸拼成一张 PNG。打印后沿中线向外对折。Ctrl+Shift+S");
    }

    private void ArrangeReplies(int height)
    {
        bool shortPage=height<505;
        bool snug=height<TightPhotoHeight;
        int footer=height-(snug ? 55 : 50), note=snug ? 340 : shortPage ? 346 : 393;
        Box(turnOver,181,snug ? 3 : 0,125,35);
        shelfTitle.Top=favorite.Top=LogicalToDeviceUnits(shortPage ? 135 : 153);
        restingCloud.Top=LogicalToDeviceUnits(shortPage ? 178 : 205);
        miniGuide.Top=LogicalToDeviceUnits(shortPage ? 284 : 313);
        int first=shortPage ? 177 : 203, step=shortPage ? 43 : 49;
        for (int i=0;i<shelf.Count;i++) Box(shelf[i],0,first+i*step,306,step-5);
        int nav=shortPage ? note-38 : 355;
        Box(lastShelf,77,nav,38,35);
        Box(shelfNumber,115,nav,76,35);
        Box(nextShelf,191,nav,38,35);
        Box(replyStatus,0,note,306,footer-note-4);
        Box(saveLetter,0,footer,147,50);
        Box(saveSheet,159,footer,147,50);
    }

    internal void ReadReply(StationBackdrop scene,Character author) => ReadReply(StationReply.For(scene,author));

    internal void ReadReply(StationReply letter)
    {
        reply=letter;
        var scene=letter.Place;
        var author=letter.Author;
        var photo=canvas.CaptureCard();
        replyFront=reply.Front(photo);
        letterCanvas.Bind(reply,replyFront);
        foreach (var profile in CharacterProfile.All) authors[(int)profile.Id].SelectValue(profile.Id==author);
        foreach (var place in Enum.GetValues<StationBackdrop>()) places[(int)place].SelectValue(place==scene);
        var index=Starred.IndexOf(reply);
        if (index>=0) shelfPage=index/PerShelf;
        RefreshShelf();
        DescribeSide();
    }

    private void ChangeReply(int dir)
    {
        int count=StationReply.All.Count;
        int index=reply==StationReply.Ticket ? (dir>0 ? 0 : count-1) : (reply.Id+count+dir)%count;
        ReadReply(StationReply.All[index]);
    }

    private List<StationReply> Starred
    {
        get
        {
            var list=StationReply.All.Where(x=>preferences.HasReply(x.Id)).ToList();
            if (preferences.TicketKept) list.Add(StationReply.Ticket);
            return list;
        }
    }

    private bool IsStarred => reply==StationReply.Ticket ? preferences.TicketKept : preferences.HasReply(reply.Id);

    private void ToggleStar()
    {
        if (reply==StationReply.Ticket) preferences.TicketKept=!preferences.TicketKept;
        else if (!preferences.SetReply(reply.Id,!IsStarred)) return;
        int index=Starred.IndexOf(reply);
        if (index>=0) shelfPage=index/PerShelf;
        RefreshShelf();
        ReplyBookChanged?.Invoke();
    }

    private void DescribeSide()
    {
        bool front=letterCanvas.FaceUp;
        turnOver.Rename(front ? "读回信" : "翻到正面");
        replyStatus.ForeColor=colors.Muted;
        string cover=reply==StationReply.Ticket ? "正面是我们四个的零点合影" :
            reply.Fits(canvas.CaptureCard()) ? "正面是你的留影" : $"正面是{reply.Name}的配图";
        replyStatus.Text=$"{cover}。\n折页打印后沿虚线对折，图文朝外。";
        tips.SetToolTip(replyStatus,replyStatus.Text);
    }

    private void RefreshShelf()
    {
        var collection=Starred;
        int total=collection.Count;
        int pages=(total+PerShelf-1)/PerShelf;
        shelfPage=Math.Clamp(shelfPage,0,Math.Max(0,pages-1));
        bool liked=IsStarred;
        favorite.Symbol=liked ? "\uE735" : "\uE734";
        favorite.Rename(liked ? "已收藏" : "收藏");
        favorite.SelectValue(liked);
        tips.SetToolTip(favorite,liked ? "从星标回信中取出" : "在本机收藏这封信，只保存它的编号");
        favorite.AccessibleName=liked ? "取消收藏" : "收藏这封信";
        miniGuide.Visible=restingCloud.Visible=total==0;
        for (int i=0;i<shelf.Count;i++)
        {
            var button=shelf[i];
            int index=shelfPage*PerShelf+i;
            button.Visible=index<total;
            button.Tag=null;
            if (index>=total) continue;
            var letter=collection[index];
            button.Tag=letter;
            button.Rename($"{letter.Name}　·　{letter.Title}");
            button.AccessibleName=$"{letter.Place.Title()}，{letter.Name}的《{letter.Title}》";
            button.SelectValue(reply==letter);
            tips.SetToolTip(button,button.AccessibleName);
        }
        lastShelf.Visible=nextShelf.Visible=shelfNumber.Visible=pages>1;
        lastShelf.Enabled=shelfPage>0;
        nextShelf.Enabled=shelfPage<pages-1;
        if (pages>1) shelfNumber.Text=$"{shelfPage+1} / {pages}";
    }

    private async void SaveLetter(bool fold)
    {
        if (saving || opening) return;
        var letter=reply;
        var cover=replyFront;
        string title=fold ? "折页" : "回信";
        var file=SelectOutput("保存"+title,$"{letter.Name}-{letter.Title}-{title}",false);
        if (file==null) return;
        await PrintTo(cover,file.Value.Path,fold ? PrintKind.Sheet : PrintKind.Reply,file.Value.Overwrite,letter);
    }
}
