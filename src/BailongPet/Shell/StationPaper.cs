namespace BailongPet;

internal enum StationPage { Photo, Focus, Inbox, Replies }

// Kept for the lifetime of this pet. The desktop skin changes only on Apply.
// A saved print carries its composition only. Notes, tasks and window
// associations live in memory and are kept outside the editing history.
internal sealed partial class StationPaper : IDisposable
{
    internal StationPaper(Preferences prefs)
    {
        Lead = prefs.Character;
        original = prefs.Original;
        Scene = prefs.Scene;
    }

    private readonly Gesture?[] poses = new Gesture?[CharacterProfile.All.Length];
    private readonly List<Character> group = [];
    internal StationAlbum Album { get; } = new();
    internal event Action<PointF?>? Tapped;

    public void Dispose() => Album.Dispose();
    private int line;
    private bool original,composed;
    private float placement;
    internal Character Lead { get; private set; }
    internal bool Original
    {
        get => original;
        set
        {
            if (original==value) return;
            Remember();
            original=value;
            composed=true;
        }
    }
    internal StationBackdrop Scene { get; private set; }
    internal WindowBookmark? Bookmark { get; set; }
    internal string Note { get; set; } = "";
    internal string FocusDraft { get; set; } = "";
    internal FocusStamp? Stamp { get; private set; }
    internal DateOnly PrintDate => importedDate ?? Stamp?.Date ?? DateOnly.FromDateTime(DateTime.Now);
    internal void StampWith(FocusStamp? stamp)
    {
        if (Stamp==stamp && (stamp==null || PrintDate==stamp.Date)) return;
        Remember();
        importedDate=null;
        Stamp=stamp;
    }
    internal bool Together => group.Count != 0;
    internal bool Effects { get; set; } = SystemInformation.IsMenuAnimationEnabled;
    internal string? Inscription { get; private set; }
    internal Gesture? Pose => poses[(int)Lead];
    internal void PoseAs(Character id,Gesture? gesture)
    {
        if (id==Lead && Pose==gesture) return;
        Remember();
        Choose(id);
        poses[(int)id]=gesture;
    }
    internal SkinProfile Skin => CharacterProfile.All[(int)Lead].SkinFor(Original);
    internal IReadOnlyList<Character> Cast => Together ? group : [Lead];

    internal void Select(Character id)
    {
        if (id==Lead) return;
        Remember();
        Choose(id);
    }

    private void Choose(Character id)
    {
        composed=true;
        if (Together && !group.Contains(id)) group.Add(id);
        Lead = id;
    }

    internal bool FollowDesktop(Preferences prefs)
    {
        if (composed || Lead==prefs.Character && original==prefs.Original) return false;
        Lead=prefs.Character;
        original=prefs.Original;
        SyncUncomposedHistory();
        return true;
    }

    internal static float PlaceOne(float position) =>
        Math.Abs(position-.5f)<.018f ? .5f : Math.Clamp(position,.29f,.71f);

    internal static int NearestSeat(float position,int count)
    {
        int index=0;
        while (index+1<count && position>
            (StationActor.SeatX(index,count)+StationActor.SeatX(index+1,count))*.5f) index++;
        return index;
    }

    internal void Move(Character id,float position)
    {
        if (!float.IsFinite(position)) throw new ArgumentOutOfRangeException(nameof(position));
        if (!Cast.Contains(id)) throw new ArgumentException("只能移动画面里的伙伴。",nameof(id));
        if (id==Lead && (Cast.Count==1 ? Math.Abs(placement-(PlaceOne(position)-.5f))<.0001f :
            group.IndexOf(id)==NearestSeat(position,group.Count))) return;
        Remember();
        Choose(id);
        if (Cast.Count==1) placement=PlaceOne(position)-.5f;
        else
        {
            int index=NearestSeat(position,group.Count);
            group.Remove(id);
            group.Insert(index,id);
        }
    }

    internal void Nudge(int step)
    {
        if (Cast.Count==1) Move(Lead,.5f+placement+step*.07f);
        else Move(Lead,StationActor.SeatX(Math.Clamp(group.IndexOf(Lead)+step,0,group.Count-1),group.Count));
    }

    internal void ToggleGroup()
    {
        Remember();
        composed=true;
        if (Together) group.Clear();
        else group.AddRange(CharacterProfile.All.Select(profile => profile.Id));
    }

    internal void ToggleGuest(Character id)
    {
        if (!Together) { Select(id); return; }
        if (group.Count == 1 && group[0] == id) return;
        Remember();
        if (!group.Remove(id)) { Choose(id); return; }
        if (Lead == id) Lead = group[0];
    }

    internal void Travel(StationBackdrop scene)
    {
        if (Scene==scene) return;
        Remember();
        Scene = scene;
        importedDate=null;
        line = 0;
        SetTap(null);
    }

    internal void TapSky(PointF? touch)
    {
        if (touch is PointF p && !(p.X is >=0 and <=1 && p.Y is >=0 and <=1))
            throw new ArgumentOutOfRangeException(nameof(touch));
        if (touch!=LastTap) Remember();
        SetTap(touch);
    }

    // Replay repeated taps, but only a changed position is an edit. Undo,
    // import and scene changes already have their own history entries.
    private void SetTap(PointF? touch)
    {
        LastTap=touch;
        Tapped?.Invoke(touch);
    }

    private static readonly string[][] Messages =
    [
        ["今晚的星星，分你一半。","寄一朵云给明天的你。","月亮替我们留着灯。","忙完了，一起去看星星吧。"],
        ["等下一班车，也等下一阵风。","把夏天装进一枚贝壳。","听，海风捎来了一声你好。","今天的蓝，刚好够画一片海。"],
        ["翻到有枫叶的那一页。","茶还热着，慢慢读。","这一页的阳光，正好落在你手边。","窗外又有一片秋天经过。"],
        ["雪落得很轻，花也在慢慢开。","窗里有春天，窗外有雪。","把手暖一暖，再往前走。","今天的第一朵雪花，落在窗沿上。"]
    ];

    internal string Caption => Inscription ?? Messages[(int)Scene][line];
    internal void NextMessage()
    {
        var messages=Messages[(int)Scene];
        int current=Array.IndexOf(messages,Caption);
        Remember();
        Inscription = null;
        line = ((current>=0 ? current : line) + 1) % messages.Length;
    }

    internal StationActor[] Portraits()
    {
        var cast = Cast;
        var result = new StationActor[cast.Count];
        for (int i=0; i<result.Length; i++)
        {
            var id = cast[i];
            var pose = poses[(int)id] is Gesture gesture ? Cel.Expression(gesture) : Cel.Neutral;
            result[i] = new StationActor(id,Original,pose,result.Length==1 ? placement : 0);
        }
        return result;
    }
}
