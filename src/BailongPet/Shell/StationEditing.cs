using System.Runtime.InteropServices;

namespace BailongPet;

internal sealed partial class StationWindow
{
    private Keycap openPhoto=null!,undoPhoto=null!,redoPhoto=null!;
    private bool opening;

    private void AddHistoryKeys(Panel page)
    {
        undoPhoto=Key(page,"Undo","",new Rectangle(225,449,38,38),
            () => Step(false),Style.Plain,"\uE7A7","撤销上一步 · Ctrl+Z");
        redoPhoto=Key(page,"Redo","",new Rectangle(268,449,38,38),
            () => Step(true),Style.Plain,"\uE7A6","重做上一步 · Ctrl+Y");
    }

    private void AddPhotoEditing(Panel page)
    {
        openPhoto=Key(page,"OpenPhoto","打开",new Rectangle(112,0,88,34),
            OpenPhotoDialog,Style.Link,"\uE8E5","打开或拖入小站原图 · Ctrl+O\n重新拍一张 · Ctrl+N");
        AllowDrop=true;
        DragEnter+=(_,e) => e.Effect=CanOpen(e) ? DragDropEffects.Copy : DragDropEffects.None;
        DragDrop+=async (_,e) =>
        {
            if (!CanOpen(e)) return;
            object? data;
            try { data=e.Data?.GetData(DataFormats.FileDrop,false); }
            catch (ExternalException) { OpenError("拖入失败，请点「打开」重试。"); return; }
            if (data is string[] { Length:1 } paths) await LoadPhoto(paths[0]);
            else OpenError("一次只能拖入一张明信片。");
        };
    }

    private bool CanOpen(DragEventArgs e)
    {
        if (saving || opening || (e.AllowedEffect&DragDropEffects.Copy)==0) return false;
        try { return e.Data?.GetDataPresent(DataFormats.FileDrop,false)==true; }
        catch (ExternalException) { return false; }
    }

    private void OnPaperTapped(PointF? _) => HistoryButtons();

    private void HistoryButtons()
    {
        bool show=(paper.CanUndo || paper.CanRedo) && !saving && !opening;
        undoPhoto.Visible=redoPhoto.Visible=show;
        undoPhoto.Enabled=paper.CanUndo;
        redoPhoto.Enabled=paper.CanRedo;
        openPhoto.Enabled=!saving && !opening;
        if (!saving) print.Enabled=cleanShot.Enabled=motionPrint.Enabled=!opening;
        if (!arranged) return;
        int h=Dip(feedback.Height);
        int top=Dip(feedback.Top)+Math.Max(0,(h-38)/2);
        Box(undoPhoto,225,top,38,Math.Min(h,38));
        Box(redoPhoto,268,top,38,Math.Min(h,38));
        feedback.Width=LogicalToDeviceUnits(show ? 218 : 306);
    }

    private void Step(bool forward)
    {
        if (saving || opening) return;
        var before=paper.Scene;
        if (!paper.Step(forward)) return;
        if (before!=paper.Scene) travel();
        RefreshPrint();
    }

    private void EditStatus(string text)
    {
        feedback.Text=text;
        feedback.ForeColor=colors.Accent;
        tips.SetToolTip(feedback,text);
    }

    private void OpenError(string text)
    {
        if (IsDisposed || Disposing) return;
        if (current==StationPage.Photo) EditStatus(text);
        // Dropping a bad file must not switch tabs or cancel a window pick.
        // Keep the explanation visible even when the tools are below the fold.
        if (!Visible || WindowState==FormWindowState.Minimized) return;
        if (current==StationPage.Photo &&
            content.RectangleToScreen(content.ClientRectangle).Contains(feedback.RectangleToScreen(feedback.ClientRectangle)))
            return;
        var tab=tabs[(int)StationPage.Photo];
        tips.Show(text,tab,0,tab.Height,3600);
    }

    private async void OpenPhotoDialog()
    {
        if (saving || opening) return;
        using var dialog=new OpenFileDialog
        {
            Title="打开小站保存的明信片",
            Filter="小站明信片或动态明信片|*.png",
            CheckFileExists=true,RestoreDirectory=true
        };
        if (dialog.ShowDialog(this)==DialogResult.OK) await LoadPhoto(dialog.FileName);
    }

    internal async Task LoadPhoto(string path)
    {
        if (saving || opening) return;
        if (string.IsNullOrWhiteSpace(path) || path.Contains('\0') || !Path.IsPathFullyQualified(path) ||
            !Path.GetExtension(path).Equals(".png",StringComparison.OrdinalIgnoreCase))
        {
            OpenError("请选择小站保存的 PNG 原图。");
            return;
        }
        var page=current;
        var tools=panels[(int)page];
        bool leftPage=false;
        void PageChanged(object? sender,EventArgs e) => leftPage|=current!=page;
        tools.VisibleChanged+=PageChanged;
        long revision=paper.Revision;
        opening=true;
        HistoryButtons();
        const string loading="正在打开明信片…";
        if (page==StationPage.Photo) EditStatus(loading);
        Postcard card;
        try
        {
            card=await Task.Run(() => PostcardFormat.Read(path));
        }
        catch (InvalidDataException)
        {
            if (!leftPage) OpenError("缺少编辑信息，请用小站原图。");
            return;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or NotSupportedException)
        {
            if (!leftPage) OpenError("读图失败，请检查文件和权限。");
            return;
        }
        finally
        {
            tools.VisibleChanged-=PageChanged;
            opening=false;
            if (!IsDisposed && !Disposing)
            {
                if (leftPage && feedback.Text==loading) PhotoHint();
                else HistoryButtons();
            }
        }
        if (IsDisposed || Disposing || leftPage || current!=page) return;
        // A slow read may finish after an edit, even midway through a sentence.
        if (paper.Revision!=revision)
        {
            OpenError("已保留新修改，未打开图片。");
            return;
        }
        var before=paper.Scene;
        paper.OpenPhoto(card);
        if (paper.Scene!=before) travel();
        if (current!=StationPage.Photo) Navigate(StationPage.Photo);
        RefreshPrint();
        EditStatus("已打开。Ctrl+Z 返回上一张。");
    }
}
