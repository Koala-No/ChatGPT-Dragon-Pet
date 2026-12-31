namespace BailongPet;

internal sealed partial class Companion
{
    private readonly StationPaper paper;
    private readonly CloudInbox inbox = new();
    private readonly FocusSession focus = new();
    private readonly System.Windows.Forms.Timer minuteHand = new() { Interval = 1000 };
    private readonly System.Windows.Forms.Timer greeting = new() { Interval = 650 };
    private readonly HashSet<string> arrivals = [];
    private CloudPipe? receiver;
    private StationWindow? station;
    private DeskFrame? deskFrame;
    private CloudMessenger? messenger;
    private FocusRibbon? ribbon;
    private bool wasFocusing;
    private string InboxMenuText => inbox.Letters.Count > 0 ? $"小云捎信(&M)   {inbox.Letters.Count}" :
        paper.Bookmark != null ? "接着写(&M)" : "查看留言(&M)";

    private void ConnectStation()
    {
        focus.Changed += SyncFocus;
        minuteHand.Tick += (_,_) =>
        {
            focus.Tick();
            if (focus.State!=FocusState.Running) return;
            minuteHand.Interval=focus.NextTickMilliseconds;
            station?.RefreshClock();
            deskFrame?.RefreshClock();
            UpdateMessenger();
        };
        inbox.Read += SyncArrivals;
        inbox.Changed += () =>
        {
            station?.RefreshLetters();
            SyncArrivals();
        };
        greeting.Tick += (_,_) =>
        {
            greeting.Stop();
            if (arrivals.Count == 0) return;
            arrivals.Clear();
            if (!CanGreet || inbox.Unread == 0) return;
            messenger?.Greet();
            if (Active) return;
            var state = inbox.Letters[inbox.FirstUnread].State;
            React(state switch
            {
                LetterState.Question => Gesture.Peek,
                LetterState.Failed => Gesture.Pout,
                _ => Gesture.Wave
            });
        };
    }

    internal void ListenForLetters(string? channel)
    {
        if (receiver != null) throw new InvalidOperationException("收信通道已开启。");
        // Capture the WinForms dispatcher on the UI thread. A receipt only
        // schedules work. The pipe never waits for the message pump to run.
        var ui = SynchronizationContext.Current ?? throw new InvalidOperationException("收信需要窗口消息循环。");
        receiver = new CloudPipe(letter => ui.Post(_ =>
        {
            if (!Disposing && !IsDisposed) ReceiveLetter(letter);
        },null),channel);
    }

    private bool CanGreet => Visible && !Disposing && !IsDisposed && !FullScreenPaused &&
        !prefs.Quiet && !prefs.MuteMail && !focus.Active && !menuOpen && !dragging &&
        !press.HasValue && !stickers.Values.Any(s => s.Capture);

    internal bool AnimateMessenger => paper.Effects && !prefs.HideMail && CanGreet;

    private void SyncArrivals()
    {
        arrivals.RemoveWhere(id => !inbox.IsUnread(id));
        if (arrivals.Count == 0) greeting.Stop();
        UpdateMessenger();
        settings?.RefreshLocal();
    }

    internal void ReceiveLetter(CloudLetter letter)
    {
        if (!inbox.TryReceive(letter) || !Visible || FullScreenPaused || prefs.Quiet || prefs.MuteMail) return;
        arrivals.Add(letter.Id);
        if (!focus.Active && !greeting.Enabled) greeting.Start();
    }

    private void SyncFocus()
    {
        if (focus.State == FocusState.Running) minuteHand.Interval=focus.NextTickMilliseconds;
        minuteHand.Enabled = focus.State == FocusState.Running;
        bool changed = wasFocusing != focus.Active;
        wasFocusing = focus.Active;
        if (changed && focus.Active)
        {
            greeting.Stop();
            if (Visible && automaticActivity && press == null) StopActivity();
            ClearFlowers();
            if (Visible && !Active && press == null) Rest();
        }
        if (changed && !focus.Active)
        {
            schedule.Reset(clock.ElapsedMilliseconds);
            if (Visible && !Active && press == null) timer.Rate = IdleRate;
            if (focus.State == FocusState.Finished)
            {
                string title = focus.TaskName.Length == 0 ? "专注" : focus.TaskName;
                ReceiveLetter(new CloudLetter(Guid.NewGuid().ToString("N"),
                    $"{title} · {focus.Minutes} 分钟",LetterState.Done,DateTimeOffset.Now,0)
                    { Stamp=focus.LastStamp });
            }
        }
        // Resume only unannounced mail, never a previous batch on a timer preset change.
        if (changed && !focus.Active && arrivals.Count > 0 && !greeting.Enabled) greeting.Start();
        station?.RefreshClock();
        UpdateMessenger();
    }

    private void HideStationIndicators()
    {
        if (!Visible || FullScreenPaused)
        {
            greeting.Stop();
            arrivals.Clear();
        }
        messenger?.Hide();
        ribbon?.Hide();
    }

    private void UpdateMessenger()
    {
        if ((prefs.Quiet || prefs.MuteMail) && arrivals.Count > 0)
        {
            greeting.Stop();
            arrivals.Clear();
        }
        if (!Visible || !placed || dragging || circuit != null || motion.Walking || cel.Row == (int)Act.Jump)
        {
            HideStationIndicators();
            return;
        }
        Rectangle? avoid = badge?.Visible == true ? badge.Bounds : null;
        if (focus.Active)
        {
            messenger?.Hide();
            ribbon ??= new FocusRibbon();
            int center = Reactions.Eyes(prefs.Character,ClientSize,Pose,layer.Depth,prefs.Original).X;
            ribbon.UpdateFor(this,focus.Display,focus.Progress,focus.State == FocusState.Paused,avoid,layer.Crown,center);
            return;
        }
        ribbon?.Hide();
        if (inbox.Unread == 0 || prefs.HideMail) { messenger?.Hide(); return; }
        var state = inbox.Letters[inbox.FirstUnread].State;
        messenger ??= new CloudMessenger(() => OpenStation(StationPage.Inbox));
        messenger.UpdateFor(this,inbox.Unread,state,avoid,layer.Crown);
    }

    private void SyncDeskFrame() => deskFrame?.Sync(Visible,prefs.Quiet,prefs.HideInFullScreen);

    internal void ToggleDeskFrame() => ToggleFrame(false);

    internal void ToggleFrame(bool train)
    {
        if (deskFrame!=null)
        {
            if (deskFrame.Train==train) deskFrame.Close();
            else deskFrame.SwitchView(train);
            return;
        }
        if (!Visible && !FullScreenPaused) Summon();
        var area = Screen.FromControl((Form?)station ?? this).WorkingArea;
        deskFrame = new DeskFrame(paper,focus,area,() => OpenStation(StationPage.Photo),
            () => { station?.RefreshEffects(); settings?.RefreshLocal(); },letter=>
            {
                OpenStation(StationPage.Replies);
                station!.ReadReply(letter);
            },train);
        deskFrame.ViewChanged+=FrameChanged;
        deskFrame.Disposed += (sender,_) =>
        {
            if (!ReferenceEquals(sender,deskFrame)) return;
            deskFrame.ViewChanged-=FrameChanged;
            deskFrame = null;
            if (!Disposing) FrameChanged();
        };
        SyncDeskFrame();
        FrameChanged();
    }

    private void FrameChanged()
    {
        if (station is { IsDisposed:false }) station.ShowFrameStatus(deskFrame!=null,deskFrame?.Train==true);
        if (settings is { IsDisposed:false }) settings.RefreshLocal();
    }

    private StationAccess StationControls() => new(
        paper,inbox,()=>deskFrame,ToggleFrame,page=>OpenStation(page),ReceiveLetter,
        () => { prefs.Save(settingsPath); UpdateMessenger(); },
        () => { station?.RefreshEffects(); deskFrame?.RefreshScene(); });

    internal void OpenStation(StationPage? page = null)
    {
        if (station == null)
        {
            station = new StationWindow(paper,prefs,focus,inbox,ChangeDesktop,OpenSettings,
                ReceiveLetter,() =>
                {
                    prefs.Scene = paper.Scene;
                    prefs.Save(settingsPath);
                    settings?.RefreshCharacter(portrait);
                });
            station.FrameRequested += ToggleDeskFrame;
            station.TrainRequested += ()=>ToggleFrame(true);
            station.ReplyBookChanged += () => prefs.Save(settingsPath);
            station.SceneChanged += () => { deskFrame?.RefreshScene(); settings?.RefreshLocal(); };
            station.ShowFrameStatus(deskFrame != null,deskFrame?.Train==true);
            station.FormClosed += (_,_) => station = null;
        }
        station.Navigate(page ?? (focus.Active ? StationPage.Focus : prefs.Home));
        ShowEditor(station);
    }

    private void DisposeStation()
    {
        receiver?.Dispose();
        deskFrame?.Dispose();
        station?.Dispose();
        paper.Dispose();
        greeting.Dispose();
        minuteHand.Dispose();
        messenger?.Dispose();
        ribbon?.Dispose();
    }
}
