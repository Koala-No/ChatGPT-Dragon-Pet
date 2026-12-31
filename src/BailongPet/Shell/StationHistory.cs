namespace BailongPet;

internal sealed partial class StationPaper
{
    private sealed record Composition(StationBackdrop Scene,Character Lead,bool Original,bool Composed,
        Character[] Guests,Gesture?[] Poses,float Placement,int Line,string? Text,
        DateOnly? Date,FocusStamp? Stamp,PointF? Tap);

    private readonly List<Composition> undo=[],redo=[];
    private Composition? beforeWriting;
    private DateOnly? importedDate;
    internal PointF? LastTap { get; private set; }
    internal bool CanUndo => beforeWriting!=null || undo.Count>0;
    internal bool CanRedo => beforeWriting==null && redo.Count>0;
    internal long Revision { get; private set; }

    private Composition Capture() => new(Scene,Lead,original,composed,[..group],[..poses],placement,
        line,Inscription,importedDate,Stamp,LastTap);

    // External changes while following the desktop apply to unposed photos,
    // including the other end of a pending text edit. Applying a posed photo
    // to the desktop must not rewrite the prior selection in the undo stack.
    private void SyncUncomposedHistory()
    {
        Revision++;
        Composition Sync(Composition item) => item.Composed ? item : item with { Lead=Lead,Original=original };
        if (beforeWriting!=null) beforeWriting=Sync(beforeWriting);
        for (int i=0;i<undo.Count;i++) undo[i]=Sync(undo[i]);
        for (int i=0;i<redo.Count;i++) redo[i]=Sync(redo[i]);
    }

    private void Remember()
    {
        FinishWriting();
        Push(Capture());
        Revision++;
    }

    private void Push(Composition item)
    {
        if (undo.Count==32) undo.RemoveAt(0);
        undo.Add(item);
        redo.Clear();
    }

    internal void Write(string text)
    {
        if (text==Inscription) return;
        Revision++;
        // Keep the redo branch intact if the user types and then backspaces
        // to the initial caption before leaving the input.
        beforeWriting ??= Capture();
        if (text==(beforeWriting.Text ?? Messages[(int)Scene][line]))
        {
            Inscription=beforeWriting.Text;
            beforeWriting=null;
        }
        else Inscription=text;
    }

    internal void FinishWriting()
    {
        if (beforeWriting==null) return;
        Push(beforeWriting);
        beforeWriting=null;
    }

    internal bool Step(bool forward)
    {
        if (forward ? !CanRedo : !CanUndo) return false;
        FinishWriting();
        var from=forward ? redo : undo;
        Revision++;
        (forward ? undo : redo).Add(Capture());
        var item=from[^1];
        from.RemoveAt(from.Count-1);
        bool refreshTap=Scene!=item.Scene || LastTap!=item.Tap;
        Scene=item.Scene;
        Lead=item.Lead;
        original=item.Original;
        composed=item.Composed;
        group.Clear();
        group.AddRange(item.Guests);
        item.Poses.CopyTo(poses,0);
        placement=item.Placement;
        line=item.Line;
        Inscription=item.Text;
        importedDate=item.Date;
        Stamp=item.Stamp;
        if (refreshTap) SetTap(item.Tap);
        return true;
    }

    // Reopening the same print or clearing an already blank photo must not
    // consume an undo slot. Hidden poses, the original date and desktop
    // following still matter even if the two prints look identical.
    private void CommitPhoto(Composition before,PointF? tap)
    {
        if (before.Scene==Scene && before.Lead==Lead && before.Original==original &&
            before.Composed==composed && before.Placement==placement && before.Line==line &&
            before.Text==Inscription && before.Date==importedDate && before.Stamp==Stamp &&
            before.Tap==tap && before.Guests.SequenceEqual(group) && before.Poses.SequenceEqual(poses))
            return;
        Push(before);
        Revision++;
        SetTap(tap);
    }

    internal void NewPhoto(Preferences prefs)
    {
        FinishWriting();
        var before=Capture();
        group.Clear();
        Array.Clear(poses);
        Lead=prefs.Character;
        original=prefs.Original;
        composed=false;
        placement=0;
        line=0;
        Inscription=null;
        importedDate=null;
        Stamp=null;
        CommitPhoto(before,null);
    }

    // The reader has already validated the list of seats, expressions and offsets.
    // A stamp is decoration here. Reopening a card never increments a focus timer.
    internal void OpenPhoto(Postcard card)
    {
        FinishWriting();
        var before=Capture();
        Scene=card.Scene;
        Lead=card.Actors[0].Id;
        original=card.Actors[0].Original;
        composed=true;
        group.Clear();
        Array.Clear(poses);
        foreach (var actor in card.Actors)
        {
            if (card.Actors.Length>1) group.Add(actor.Id);
            if (actor.Expression.Reacting) poses[(int)actor.Id]=(Gesture)actor.Expression.Column;
        }
        placement=card.Actors[0].Offset;
        line=0;
        Inscription=card.Message;
        importedDate=card.Date;
        Stamp=card.Memory;
        CommitPhoto(before,card.Wish is { } tap ? new PointF(tap.X,tap.Y) : null);
    }
}
