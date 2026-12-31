namespace BailongPet;

// A reply is selected locally by place and author. Neither the task name nor
// an editor's message is an input. Only the stable bookmark number is stored.
internal sealed record StationReply(int Id,StationBackdrop Place,Character Author,Gesture Pose,
    string Title,string FrontLine,string Text)
{
    internal string Name => CharacterProfile.All[(int)Author].Name;
    // A dated keepsake, outside the 4 x 4 book. Its print number is the year.
    internal static readonly StationReply Ticket=new(2026,StationBackdrop.Observatory,Character.Bailong,Gesture.Wink,
        "第五张车票","新年第一朵烟花，留给坐在窗边的你。",
        "我数了四遍，车票总比乘客多一张。正要去退，小云急得把票含在嘴里。后来我才看见，靠窗的座位上，端端正正写着你的名字。新年快乐，等你上车。");

    private static Postcard TicketFront() => new(StationBackdrop.Observatory,[
        new(Character.Douya,false,Cel.Neutral),new(Character.Lanxi,false,Cel.Expression(Gesture.Cuddle)),
        new(Character.Liuguang,false,Cel.Expression(Gesture.Laugh)),new(Character.Bailong,false,Cel.Expression(Gesture.Wink))
    ],Ticket.FrontLine,new DateOnly(2027,1,1),4.26,true,Wish:new SkyTouch(.444f,.263f,3.31));

    internal static readonly IReadOnlyList<StationReply> All = Array.AsReadOnly<StationReply>(
    [
        new(0,StationBackdrop.Observatory,Character.Bailong,Gesture.Wink,
            "落款","用一滴墨，画一条小龙。",
            "今年第一声春雷响起来，我手一抖，信末落了好大一滴墨。擦不掉，索性添了两只角，又勾了一条尾巴。认出来了吗？这条小龙就算我的签名啦。"),
        new(1,StationBackdrop.Observatory,Character.Lanxi,Gesture.Wave,
            "水涨啦","一只纸船，在等一个名字。",
            "水涨啦，刚好漫过昨天咱们坐着脱鞋的那级石阶。你折的小纸船就在那儿下了水。我沿着河岸跟了它好远，到了桥边才想起，咱们还没给它取名字。"),
        new(2,StationBackdrop.Observatory,Character.Liuguang,Gesture.Peek,
            "最后一滴","你听，雨停了。",
            "春雨早就停了，我还竖着两只耳朵。紫藤叶上的水往铁皮信箱上滴，嗒，嗒。等了好久，我刚把耳朵放平，嗒。你说，这回该是最后一滴了吧？"),
        new(3,StationBackdrop.Observatory,Character.Douya,Gesture.Pat,
            "小土帽","两片薄荷，给你留着。",
            "窗台那盆薄荷冒了两个尖尖。我抱着豆包趴下去看，左边那个还戴着一顶小土帽。我忍住没碰，想让你也看一眼它这副模样。"),
        new(4,StationBackdrop.Seaside,Character.Bailong,Gesture.Cuddle,
            "歪了几行","尾巴知道我在想什么。",
            "给你写信时，海风老把纸角掀起来。我腾不出手，就拿尾巴压着。要是末尾那几行字有点歪，是我想到你拆信的样子，尾巴尖先翘起来了。"),
        new(5,StationBackdrop.Seaside,Character.Lanxi,Gesture.Laugh,
            "分风","两个人，一阵风。",
            "午后，旧电扇摇到你那边，我就扇扇鳍耳。摇到我这边，你拿书给自己扇风。后来你把椅子挪过来一点，我们俩的头发一起乱了。"),
        new(6,StationBackdrop.Seaside,Character.Liuguang,Gesture.Ear,
            "泡泡里的海","一颗泡泡装得下整片海。",
            "你吹的泡泡晃晃悠悠飘到我鼻尖。里面有一小片海，还有两个挨得很近的脑袋。我连耳朵都不敢动。你一笑，它就带着咱俩飞走了。"),
        new(7,StationBackdrop.Seaside,Character.Douya,Gesture.Wink,
            "再坐一会儿","错过这一班也没关系。",
            "海边风大，你替我扎了两回马尾，还是散了。我把蓝发圈套回手腕。你说，下一班也行。咱俩就坐在站台的长椅上，听这趟车慢慢开远。"),
        new(8,StationBackdrop.Maple,Character.Bailong,Gesture.Stretch,
            "一个懒腰","让阳光在你手上多睡一会儿。",
            "趴在桌上打了个盹，晒着我袖口的那点太阳就跑到你手背上去了。翅膀才张开一半，你手背上那点亮就没了。这个懒腰，等会儿再伸吧。"),
        new(9,StationBackdrop.Maple,Character.Lanxi,Gesture.Pat,
            "信里的桂花","把桂花的香气折好。",
            "回到家，你从我鳍耳后头拈下一粒桂花。我这才明白，怎么离那棵树那么远了，一路上还是香的。我把它夹在这道折痕里，你闻见了吗？"),
        new(10,StationBackdrop.Maple,Character.Liuguang,Gesture.Hush,
            "黄昏","今天的书签是一截尾巴。",
            "你去添茶时，托我帮你压着书页。我把尾巴尖轻轻搭在你读到的那一行。窗外又落了七片枫叶。你看，我还记得，是左边那页的「黄昏」。"),
        new(11,StationBackdrop.Maple,Character.Douya,Gesture.HighFive,
            "多出一瓣","最后一瓣，我们一人一半。",
            "入秋头一个橘子，我分成两半，数了数，你那边少了一瓣。我掰了一瓣放过去，这下又轮到我少了。要不，咱俩把这一瓣也分了吧。"),
        new(12,StationBackdrop.Winter,Character.Bailong,Gesture.Nap,
            "小声的雪","嘘，下雪啦。",
            "我差点儿就喊出声了。窗外飘起了今年的第一场雪，怀里的小云刚刚睡着，翻了个身。我只好把想喊的那句话写在这里。下雪啦！"),
        new(13,StationBackdrop.Winter,Character.Lanxi,Gesture.Peek,
            "两扇小窗","给你擦一扇低一点的窗。",
            "雪下得密，玻璃上全是白雾。你用袖口擦了一个圆。我踮起脚，还是看不见外头。过了一会儿，你在下面又擦了一个，正对着我的眼睛。"),
        new(14,StationBackdrop.Winter,Character.Liuguang,Gesture.Cuddle,
            "小马达","把呼噜声藏进围巾。",
            "我只是想凑近一点，闻闻你围巾上晒过太阳的味道。你问哪儿有台小马达在响。我把嘴闭得紧紧的，咦，怎么还是呼噜呼噜的？"),
        new(15,StationBackdrop.Winter,Character.Douya,Gesture.Laugh,
            "烤红薯","一只烤红薯，暖了两只手。",
            "给你带的烤红薯实在太烫了。一路上，我把纸袋从左手换到右手，又从右手换回左手。都走到车站了，才想起没戴手套。两只手倒都暖和啦。"),
    ]);

    internal static StationReply For(StationBackdrop place,Character author) =>
        All.First(letter=>letter.Place==place && letter.Author==author);

    internal bool Fits(Postcard front) => Place==front.Scene && front.Actors.Any(actor=>actor.Id==Author);

    internal Postcard Front(Postcard draft) => this==Ticket ? TicketFront() : Fits(draft) ? draft :
        new Postcard(Place,[new StationActor(Author,false,Cel.Expression(StationActor.Seated(Pose)),.055f)],
            FrontLine,DateOnly.FromDateTime(DateTime.Now),3.1,true,Wish:new SkyTouch(.244f,.32f,2.2));
}
