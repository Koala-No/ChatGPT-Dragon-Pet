using System.Runtime.InteropServices;
using System.Drawing.Imaging;

namespace BailongPet;

internal enum PrintKind { Photo, View, Motion, Reply, Sheet }

internal sealed partial class StationWindow
{
    private readonly List<Keycap> heads = [], guests = [];
    private readonly Dictionary<Keycap,Gesture?> expressions = [];
    private Keycap group = null!, chibi = null!, original = null!, desktop = null!, allPoses = null!;
    private Keycap print = null!, cleanShot = null!, motionPrint = null!, unstamp = null!;
    private Label poseTitle = null!, feedback = null!;
    private TextBox message = null!;
    private bool writing, saving, closingAfterSave;
    private CancellationTokenSource? cancelPrint;
    private bool? headStyle;
    private const int TightPhotoHeight=442;
    private readonly List<(Control item,int normal,int tight)> photoRows=[];

    private int ArrangePhotoRows(int height)
    {
        // Compress the gaps, never the buttons. Keep two lines for status and history.
        const int range=523-TightPhotoHeight;
        int room=Math.Clamp(height-TightPhotoHeight,0,range);
        int Y(int normal,int tight) => tight+((normal-tight)*room+range/2)/range;
        foreach (var row in photoRows)
            row.item.Top=LogicalToDeviceUnits(Y(row.normal,row.tight));
        return Y(433,352);
    }

    private void BuildPhoto(Panel page)
    {
        void Row(Control item,int tight) => photoRows.Add((item,item.Top,tight));
        LabelAt(page,"谁来入镜",new Rectangle(0,0,110,34),title);
        AddPhotoEditing(page);
        group = Key(page,"Group","合影",new Rectangle(210,0,96,34),() =>
        {
            paper.ToggleGroup();
            RefreshPrint();
        },Style.Choice,"\uE716","打开合影，邀请多位伙伴一起入镜");
        foreach (var profile in CharacterProfile.All)
        {
            var avatar = Key(page,"Actor"+profile.Id,profile.Name,new Rectangle((int)profile.Id*78,42,72,88),
                () => { paper.Select(profile.Id); RefreshPrint(); },Style.Avatar);
            heads.Add(avatar);
            Row(avatar,35);
            var tick = Key(page,"Guest"+profile.Id,"",new Rectangle((int)profile.Id*78+45,81,25,25),
                () => { paper.ToggleGuest(profile.Id); RefreshPrint(); },Style.Guest);
            tick.BringToFront();
            guests.Add(tick);
            Row(tick,74);
        }
        void Ratio(bool full)
        {
            if (paper.Original == full) return;
            paper.Original = full;
            RefreshPrint();
        }
        chibi = Key(page,"Chibi","Q 版",new Rectangle(0,143,70,36),() => Ratio(false));
        original = Key(page,"Original","原画比例",new Rectangle(77,143,93,36),() => Ratio(true));
        desktop = Key(page,"Apply","设为桌宠",new Rectangle(183,143,123,36),() =>
        {
            apply(paper.Skin);
            RefreshDesktop();
        },Style.Plain,"\uE7F4");
        Row(chibi,124);
        Row(original,124);
        Row(desktop,124);

        poseTitle = LabelAt(page,"",new Rectangle(0,204,170,32),heading);
        allPoses = Key(page,"Poses","更多表情",new Rectangle(196,202,110,34),MorePoses,Style.Link,"\uE70D");
        Row(poseTitle,162);
        Row(allPoses,161);
        Gesture?[] gestures=[null,Gesture.Wink,Gesture.Cuddle,Gesture.Laugh,Gesture.Nap,Gesture.Peek];
        for (int i=0;i<gestures.Length;i++)
        {
            var gesture=gestures[i];
            var button=Key(page,"Face"+(gesture?.ToString() ?? "Rest"),"",
                new Rectangle(i%3*104,243+i/3*44,98,37),() => Pose(gesture));
            expressions.Add(button,gesture);
            Row(button,196+i/3*39);
        }

        Row(LabelAt(page,"写在明信片上",new Rectangle(0,347,112,33),heading),274);
        unstamp=Key(page,"Unstamp","",new Rectangle(113,346,91,34),() =>
        {
            paper.StampWith(null);
            RefreshPrint();
        },Style.Choice,"\uE711","移除这枚专注邮戳，恢复今天的日期");
        Row(unstamp,273);
        Row(Key(page,"NextLine","换一句",new Rectangle(206,346,100,34),() =>
        {
            paper.NextMessage();
            RefreshPrint();
        },Style.Link,"\uE72C","换一句场景寄语"),273);
        message = Entry(page,"Caption","写一句想留下的话",new Rectangle(0,387,306,43),30);
        Row(message.Parent!,308);
        message.TextChanged += (_,_) =>
        {
            if (writing) return;
            paper.Write(FirstLine(message.Text,30));
            canvas.RefreshPrint();
            PhotoHint();
        };
        message.LostFocus+=(_,_) => paper.FinishWriting();
        feedback = LabelAt(page,"",new Rectangle(0,438,306,52),small,colors.Muted);
        AddHistoryKeys(page);
        print = Key(page,"Save","保存明信片",new Rectangle(0,509,132,50),
            () => SavePostcard(false),Style.Solid,"\uE74E","保存带寄语和邮戳的 PNG  ·  Ctrl+S");
        motionPrint = Key(page,"Motion","存动图",new Rectangle(139,509,80,50),() =>
        {
            if (cancelPrint!=null) cancelPrint.Cancel();
            else SavePostcard(false,true);
        },hint:"6 秒循环 PNG，会重播最近一次点天空的效果。右键画面清除  ·  Ctrl+Shift+S");
        cleanShot = Key(page,"Clean","纯画面",new Rectangle(226,509,80,50),
            () => SavePostcard(true),hint:"保存不带纸边、寄语和邮戳的 PNG");
    }

    private void PhotoHint()
    {
        HistoryButtons();
        if (saving) return;
        tips.SetToolTip(feedback,null);
        feedback.ForeColor=colors.Muted;
        feedback.Text=paper.Together
            ? "点头像选人，点角标增减成员。\n拖动角色调整座位。"
            : $"点她换姿势，拖动换座。点天空{paper.Scene.Surprise()}。";
    }

    private void AddStamp(FocusStamp stamp)
    {
        paper.StampWith(stamp);
        RefreshPrint();
        Navigate(StationPage.Photo);
        feedback.Text=$"已盖 {stamp.Minutes} 分钟邮戳，可改寄语。";
        feedback.ForeColor=colors.Accent;
    }

    private void Pose(Gesture? pose)
    {
        paper.PoseAs(paper.Lead,pose);
        RefreshPrint();
    }

    private void MorePoses()
    {
        using var menu = new ShellPopup(DeviceDpi);
        for (int i=0;i<Reactions.All.Length;i++)
        {
            if (i is 4 or 8 or 12) menu.Separator(menu.Root);
            var gesture=(Gesture)i;
            menu.Add(menu.Root,Reactions.Title(gesture,paper.Lead),() => Pose(gesture),gesture==paper.Pose);
        }
        menu.Track(Handle,allPoses.PointToScreen(new Point(0,allPoses.Height)))?.Invoke();
    }

    internal void RefreshDesktop()
    {
        bool applied = paper.Skin == preferences.DesktopSkin;
        desktop.Rename(applied ? "当前桌宠" : "设为桌宠");
        desktop.Symbol = applied ? "\uE73E" : "\uE7F4";
        desktop.Enabled = !applied;
        tips.SetToolTip(desktop,applied ? "和桌面上的伙伴相同" : $"让{paper.Skin.Name}到桌面上来");
        desktop.Invalidate();
    }

    internal void RefreshPrint()
    {
        canvas.RefreshPrint();
        DescribeCloud();
        SceneChanged?.Invoke();
        group.SelectValue(paper.Together);
        tips.SetToolTip(group,paper.Together ? "结束合影，只留下当前选中的伙伴" : "打开合影，邀请多位伙伴一起入镜");
        foreach (var profile in CharacterProfile.All)
        {
            var head = heads[(int)profile.Id];
            if (headStyle != paper.Original) head.Picture(paper.Album.Head(profile.Id,paper.Original));
            head.Included = paper.Cast.Contains(profile.Id);
            head.SelectValue(paper.Lead == profile.Id);
            string action = !paper.Together || head.Included ? "选择" : "加入合影并选择";
            tips.SetToolTip(head,$"{action} · {profile.Name}");
            head.AccessibleName=$"{action}，{profile.Name}";
            var tick=guests[(int)profile.Id];
            tick.Visible=paper.Together;
            tick.Enabled=!head.Included || paper.Cast.Count>1;
            tick.SelectValue(head.Included);
            tick.AccessibleName=!tick.Enabled ? "至少留一位伙伴" :
                head.Included ? $"从合影中移出{profile.Name}" : $"邀请{profile.Name}加入合影";
            tips.SetToolTip(tick,tick.AccessibleName);
        }
        headStyle = paper.Original;
        chibi.SelectValue(!paper.Original);
        original.SelectValue(paper.Original);
        RefreshDesktop();
        unstamp.Visible=paper.Stamp!=null;
        if (paper.Stamp is { } stamp)
        {
            unstamp.Rename($"{stamp.Minutes} 分");
            unstamp.AccessibleName=$"移除 {stamp.Minutes} 分钟的专注邮戳";
        }
        poseTitle.Text = $"{CharacterProfile.All[(int)paper.Lead].Name}的表情";
        foreach (var (button,gesture) in expressions)
        {
            button.Rename(gesture == null ? "自然" : Reactions.Title(gesture.Value,paper.Lead));
            button.SelectValue(gesture == paper.Pose);
        }
        allPoses.Rename(paper.Pose is Gesture pose && !expressions.ContainsValue(pose)
            ? Reactions.Title(pose,paper.Lead) : "更多表情");
        if (current!=StationPage.Replies)
            foreach (var scene in Enum.GetValues<StationBackdrop>())
                places[(int)scene].SelectValue(paper.Scene == scene);
        writing=true;
        if (message.Text!=paper.Caption)
        {
            message.Text=paper.Caption;
            message.SelectionStart=message.TextLength;
        }
        writing=false;
        PhotoHint();
    }

    private async void SavePostcard(bool clean, bool motion=false)
    {
        if (saving || opening) return;
        var kind=motion ? PrintKind.Motion : clean ? PrintKind.View : PrintKind.Photo;
        string title=motion ? "保存动态明信片 · 6 秒循环" : clean ? "保存画面" : "保存明信片";
        string label=$"{paper.Scene.Title()}-{(paper.Together ? "合影" : paper.Skin.Name)}";
        var file=SelectOutput(title,motion ? label+"-动图" : label,motion);
        if (file==null) return;
        await PrintTo(canvas.CaptureCard(),file.Value.Path,kind,file.Value.Overwrite);
    }

    private (string Path,bool Overwrite)? SelectOutput(string title,string name,bool motion)
    {
        if (saving || opening || IsDisposed || Disposing) return null;
        (string Path,bool Overwrite)? approved=null;
        using var dialog = new SaveFileDialog
        {
            Title=title,
            Filter=motion ? "动态 PNG 图片（APNG）|*.png" : "PNG 图片|*.png",
            AddExtension=true,DefaultExt="png",OverwritePrompt=false,RestoreDirectory=true,
            FileName=$"{name}-{DateTime.Now:yyyyMMdd-HHmmss}.png"
        };
        dialog.FileOk += (_,e) =>
        {
            approved=null;
            string path=dialog.FileName;
            if (!Path.GetExtension(path).Equals(".png",StringComparison.OrdinalIgnoreCase))
            {
                e.Cancel=true;
                MessageBox.Show(this,"文件名请以 .png 结尾。","保存图片",MessageBoxButtons.OK,MessageBoxIcon.Information);
                return;
            }
            bool replace=File.Exists(path);
            if (replace) e.Cancel=MessageBox.Show(this,$"已存在「{Path.GetFileName(path)}」，要替换它吗？",
                title,MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.Yes;
            if (!e.Cancel) approved=(path,replace);
        };
        // The modal dialog pumps messages, including a tray or --exit request.
        // Keep a pending close only if we are about to render the approved file.
        saving=true;
        bool accepted=false;
        try
        {
            accepted=dialog.ShowDialog(this)==DialogResult.OK && approved!=null && !IsDisposed && !Disposing;
            return accepted ? approved : null;
        }
        finally
        {
            saving=false;
            if (!accepted)
            {
                closingAfterSave=false;
                quitAfterSave=null;
                if (!IsDisposed && !Disposing) HistoryButtons();
            }
        }
    }

    internal async Task PrintTo(Postcard shot,string path,PrintKind kind,bool overwrite=false,StationReply? author=null)
    {
        if (saving || opening || IsDisposed) return;
        bool motion=kind==PrintKind.Motion;
        bool letter=kind is PrintKind.Reply or PrintKind.Sheet;
        if (letter && author==null) throw new ArgumentNullException(nameof(author));
        long revision=paper.Revision;
        var draft=(paper.Note,paper.Bookmark,paper.FocusDraft,focus.Minutes,focus.State,current);
        bool saved=false;
        using var cancel = new CancellationTokenSource();
        cancelPrint=cancel;
        saving=true;
        HistoryButtons();
        var status=letter ? replyStatus : feedback;
        saveLetter.Enabled=saveSheet.Enabled=false;
        print.Enabled=cleanShot.Enabled=false;
        motionPrint.Enabled=motion;
        if (motion) motionPrint.Rename("取消");
        tips.SetToolTip(status,null);
        status.ForeColor=colors.Muted;
        status.Text="正在冲印…";
        try
        {
            if (motion)
            {
                var progress=new Progress<int>(n =>
                {
                    if (!IsDisposed && cancelPrint==cancel) feedback.Text=$"正在绘制动态明信片…   {n}%";
                });
                await Task.Run(() => MotionPrint.Save(shot,path,progress,cancel.Token,overwrite));
            }
            else if (letter)
            {
                await Task.Run(()=>AtomicPng.Write(path,overwrite,stream=>
                {
                    using var image=kind==PrintKind.Sheet ? ReplyPaper.Fold(author!,shot) : ReplyPaper.Draw(author!,shot.Date);
                    image.Save(stream,ImageFormat.Png);
                },cancel.Token));
            }
            else await Task.Run(() => shot.Save(path,kind==PrintKind.View,overwrite));
            saved=true;
            if (IsDisposed) return;
            status.Text=motion ? "动图已保存，用浏览器打开可以播放。" : kind==PrintKind.Sheet ?
                "折页已保存。打印后沿虚线对折，图文朝外。" : $"已保存 {Path.GetFileName(path)}";
            status.ForeColor=colors.Accent;
            tips.SetToolTip(status,path);
        }
        catch (OperationCanceledException) when (cancel.IsCancellationRequested)
        {
            if (!IsDisposed) status.Text="已取消冲印。";
        }
        catch (InvalidDataException)
        {
            if (!IsDisposed) status.Text="内容不完整，请重新选择后再保存。";
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ExternalException)
        {
            if (!IsDisposed)
            {
                status.Text="没有保存，请换个位置重试。";
                MessageBox.Show(this,$"请换个位置再保存。\n{ex.Message}","图片未保存",MessageBoxButtons.OK,MessageBoxIcon.Warning);
            }
        }
        finally
        {
            cancelPrint=null;
            saving=false;
            bool changed=paper.Revision!=revision;
            bool close=closingAfterSave && saved && !changed &&
                draft==(paper.Note,paper.Bookmark,paper.FocusDraft,focus.Minutes,focus.State,current);
            var resume=quitAfterSave;
            closingAfterSave=false;
            quitAfterSave=null;
            if (!IsDisposed)
            {
                HistoryButtons();
                saveLetter.Enabled=saveSheet.Enabled=true;
                print.Enabled=cleanShot.Enabled=motionPrint.Enabled=true;
                motionPrint.Rename("存动图");
                if (saved && changed && !letter) EditStatus("已保存旧稿。新改动还没保存。");
                if (close)
                {
                    Close();
                    resume?.Invoke();
                }
            }
        }
    }
}
