using BailongPet;

internal static class StationSamples
{
    internal static void Verify(string directory)
    {
        var settings=new Preferences();
        using var paper=new StationPaper(settings);
        foreach (var scene in Enum.GetValues<StationBackdrop>())
        {
            string path=Path.Combine(directory,scene.Title());
            using var still=new Bitmap(path+".png");
            using var motion=new Bitmap(path+"-动图.png");
            using var view=new Bitmap(path+"-纯画面.png");
            using var letter=new Bitmap(path+"-回信.png");
            if (still.Size!=new Size(1600,1240) || motion.Size!=new Size(800,620) ||
                view.Size!=new Size(1536,1024) || letter.Size!=still.Size)
                throw new InvalidDataException($"Incorrect sample dimensions: {scene}");
            var original=PostcardFormat.Read(path+".png");
            var loop=PostcardFormat.Read(path+"-动图.png");
            if (original.Scene!=scene || original.Wish==null || !original.Actors.SequenceEqual(loop.Actors) ||
                original!=loop with { Actors=original.Actors })
                throw new InvalidDataException($"The two prints must restore the same scene: {scene}");
            foreach (var card in new[] {original,loop})
            {
                paper.OpenPhoto(card);
                if (paper.Scene!=scene || !paper.Portraits().SequenceEqual(card.Actors) || paper.Caption!=card.Message ||
                    paper.PrintDate!=card.Date || paper.LastTap!=new PointF(card.Wish!.Value.X,card.Wish.Value.Y))
                    throw new InvalidOperationException($"Editor failed to restore {scene}");
            }
            foreach (var suffix in new[] { "-纯画面.png","-回信.png" })
            {
                try
                {
                    PostcardFormat.Read(path+suffix);
                    throw new InvalidOperationException("A clean view or letter carried editing data.");
                }
                catch (InvalidDataException) { }
            }
            Console.WriteLine($"OK {scene}: opened both originals, clean image and letter have no draft");
        }
    }

    internal static void Run(string directory)
    {
        var day=DateOnly.FromDateTime(DateTime.Now);
        StationActor Sit(Character id,Gesture? pose=null,bool full=false,float offset=0) =>
            new(id,full,pose.HasValue ? Cel.Expression(pose.Value) : Cel.Neutral,offset);
        const Character star=Character.Bailong,sea=Character.Lanxi,cat=Character.Liuguang,sprout=Character.Douya;

        Postcard[] samples=
        [
            new(StationBackdrop.Observatory,[Sit(star,Gesture.Wink,offset:.095f)],
                "把今晚的烟花，寄给明天的你。",day,4.47,true,Wish:new SkyTouch(.267f,.346f,3.48)),
            new(StationBackdrop.Seaside,[Sit(sea),Sit(star,Gesture.Cuddle),Sit(cat),Sit(sprout,Gesture.Wink)],
                "下一站，去海边吹风。",day,2.54,true,Wish:new SkyTouch(.46f,.39f,1.58)),
            new(StationBackdrop.Maple,[Sit(cat,full:true),Sit(star,full:true)],
                "把秋天夹进读到一半的书里。",day,1.2,true,Wish:new SkyTouch(.22f,.46f,.35)),
            new(StationBackdrop.Winter,[Sit(sprout,null,offset:-.1f)],
                "窗外在下雪，窗里的花开了。",day,3.52,true,Wish:new SkyTouch(.768f,.35f,2.55))
        ];
        foreach (var sample in samples)
        {
            string s=Path.Combine(directory,sample.Scene.ToString());
            sample.Save(s+".png",false);
            sample.Save(s+"-view.png",true);
            var reply=StationReply.For(sample.Scene,sample.Actors[0].Id);
            using (var letter=ReplyPaper.Draw(reply,sample.Date))
                letter.Save(s+"-reply.png",System.Drawing.Imaging.ImageFormat.Png);
            Task.Run(() => MotionPrint.Save(sample,s+"-loop.png",null,CancellationToken.None)).GetAwaiter().GetResult();
            using var photo=new Bitmap(s+".png");
            using var view=new Bitmap(s+"-view.png");
            using var loop=new Bitmap(s+"-loop.png");
            if (photo.Size!=new Size(1600,1240) || view.Size!=new Size(1536,1024) || loop.Size!=new Size(800,620))
                throw new InvalidDataException("Incorrect postcard output dimensions");
            Console.WriteLine($"OK {sample.Scene}: full, view and loop ({new FileInfo(s+"-loop.png").Length:N0} bytes)");
        }
    }
}
