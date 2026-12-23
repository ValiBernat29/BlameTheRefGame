namespace BlameTheRef.Game;

/// <summary>Moves the match along. It asks the rules everything and decides nothing.</summary>
internal sealed partial class Main : Node3D
{
    private readonly GameData _data = GameData.LoadDefault();
    private readonly AudioStreamPlayer _whistle = new() { VolumeDb = -12 }, _crowd = new() { VolumeDb = -8 }, _murmur = new() { VolumeDb = -24 }, _tick = new() { VolumeDb = -10, Stream = Sounds.Tick() };
    private Overlay _overlay = null!;
    private Spot _hover, _picked;
    private ulong _slowSince;
    private int _slowFrames;

    public GameData Data => _data;
    public Stage Stage { get; private set; } = null!;
    public Match Match { get; private set; } = null!;
    public Step Step => Stage.Step;
    public ulong Seed { get; private set; } = (ulong)Random.Shared.Next(1, 100_000);
    public bool ExtraTools { get; private set; }

    /// <summary>What has happened so far. The last one is what is on the pitch.</summary>
    public List<Happening> Happenings { get; } = [];
    public Happening Now => Happenings[^1];
    public int? Reviewing { get; private set; }

    // The numbers on show, which wait for the reaction before they change.
    public int Authority { get; private set; }
    public int Heat { get; private set; }
    public int Nerve { get; private set; }
    public int LegsLeft { get; private set; }

    // The call being put together.
    public Restart? Blamed { get; private set; }
    public HashSet<int> Raised { get; } = [];
    public int? Kept { get; private set; }
    public bool BigCall { get; private set; }
    public Advice? LinesmanSays => Match.LinesmanSays;
    /// <summary>The time left to decide, or null if there is no hurry.</summary>
    public double? TimeLeft { get; private set; }
    public bool TooSlow { get; private set; }

    // Tools somebody has had in their hand before. A new one stops the clock, so there is time to read it.
    private const string KnownFile = "user://known-tools.txt";
    private readonly HashSet<string> _known = [];
    public bool IsNew(Tool tool) => !_known.Contains(tool.Id);
    public bool NothingRushed { get; private set; }

    private void LearnTools()
    {
        if (!AutoPlay.IsWanted && Godot.FileAccess.FileExists(KnownFile)) _known.UnionWith(Godot.FileAccess.GetFileAsString(KnownFile).Split('\n'));
    }

    private void Remember(IEnumerable<Tool> hand)
    {
        var before = _known.Count;
        _known.UnionWith(hand.Select(t => t.Id));
        if (_known.Count == before || AutoPlay.IsWanted) return;
        using var file = Godot.FileAccess.Open(KnownFile, Godot.FileAccess.ModeFlags.Write);
        file?.StoreString(string.Join('\n', _known));
    }

    /// <summary>The two players the mouse is on before a kick, or -1.</summary>
    public int PointedPair { get; private set; } = -1;
    public CallResult? Result { get; private set; }
    public bool WasBigCall { get; private set; }
    public IReadOnlyList<string> News { get; private set; } = [];

    public string? Blocked { get; private set; }
    public int LegsNeeded => Match.LegsTo(Step == Step.Stand ? _hover : _picked);

    public Delivery Delivery => new(
        Match.Hand.Where((_, i) => BigCall || Raised.Contains(i)).Select(t => t.Id).ToList(),
        BigCall || Kept is null ? null : Match.Hand[Kept.Value].Id, BigCall);

    public override void _Ready()
    {
        LearnTools();
        Stage = new Stage(_data);
        AddChild(Stage);
        Stage.Shown += Watched;
        var layer = new CanvasLayer();
        AddChild(layer);
        var paper = new ColorRect { Material = Stage.Ink, MouseFilter = Control.MouseFilterEnum.Ignore };
        paper.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        layer.AddChild(paper);
        _overlay = new Overlay(this);
        _overlay.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        layer.AddChild(_overlay);
        foreach (var player in new[] { _whistle, _crowd, _murmur, _tick }) AddChild(player);
        _murmur.Stream = Sounds.Murmur();
        _murmur.Play();
        ShowTitle();
        if (AutoPlay.IsWanted) AddChild(new AutoPlay(this, _overlay));
    }

    public override void _ExitTree()
    {
        Rig.Forget();
        // Godot complains if C# still holds on to its things when the game closes.
        GC.Collect();
        GC.WaitForPendingFinalizers();
    }

    private void Go(Step step, bool cut = false)
    {
        Stage.Go(step, cut);
        _overlay.Refresh();
    }

    // ---------------------------------------------------------------- Before the match

    private void SetUp(ulong seed)
    {
        Seed = seed;
        Match = new Match(_data, seed, ExtraTools ? [.. _data.Referee.StartingTools, .. _data.Referee.Pool] : null);
        Happenings.Clear();
        (Authority, Heat, Nerve, LegsLeft, Reviewing) = (Match.Authority, Match.Heat, Match.Nerve, Match.Legs, null);
        Stage.Heat = Match.Heat;
        Load();
    }

    public void ShowTitle()
    {
        SetUp(Seed);
        Go(Step.Title, cut: true);
    }

    public void NewMatch()
    {
        Seed = (ulong)Random.Shared.Next(1, 100_000);
        ShowTitle();
    }

    public void ToggleExtraTools()
    {
        ExtraTools = !ExtraTools;
        _overlay.Refresh();
    }

    /// <summary>The same number and the same choices always give the same match.</summary>
    public void KickOff(ulong seed)
    {
        SetUp(seed);
        Blow(0.9f);
        Begin();
    }

    // ---------------------------------------------------------------- From one incident to the next

    private void Load()
    {
        var corner = Match.Phase == Phase.Positioning;
        // Home attack one end before half-time and the other end after it.
        var place = new Placement(Match.Scene.Attackers == Side.Away != Match.CallsMade >= _data.Match.Moments.Count / 2);
        Happenings.Add(new(Match.Scene, place, Match.CallsMade) { Style = new Random((int)(Seed % 100_000) * 8 + Match.CallsMade).Next(1000) });
        if (!corner) Witness();
        (Result, Blamed, Kept, BigCall, TooSlow, PointedPair, News) = (null, null, null, false, false, -1, []);
        Raised.Clear();
        Stage.Load(Now, Match.Sight);
        (TimeLeft, NothingRushed) = (null, Match.Hand.Any(IsNew));
    }

    /// <summary>Something has happened, and the rules say how much of it was seen.</summary>
    private void Witness() => (Now.Incident, Now.Stance, Now.Level) = (Match.Current!, Match.Stance!, Match.SightLevel);

    private void Begin()
    {
        _hover = Now.Scene.RefereeStart;
        Go(Now.IsSetPiece ? Step.Stand : Step.Run, cut: true);
    }

    public void CarryOn()
    {
        if (Match.IsOver) { ShowReport(); return; }
        if (Match.Phase == Phase.HalfTime)
        {
            Blow(0.9f);
            Stage.Load(null, Match.Sight);
            Go(Step.HalfTime, cut: true);
            return;
        }
        Load();
        Begin();
    }

    /// <summary>Half-time is spent one way, and the second half starts.</summary>
    public void SpendHalfTime(string id)
    {
        Match.SpendHalfTime(id);
        ShowMeters();
        Blow(0.9f);
        CarryOn();
    }

    private void Kick()
    {
        Match.StandAt(new(_picked, _hover));
        ShowMeters();
        Witness();
        Stage.Stance = Now.Stance;
        Stage.Involve();
        Go(Step.Kick);
    }

    private void Watched()
    {
        if (Step == Step.Watch && !NothingRushed) TimeLeft ??= Match.SecondsToDecide;
        Go(Step == Step.Watch ? Step.Decide : Step.After);
    }

    /// <summary>Brings the meters up to date, and makes a fuss of whatever changed.</summary>
    private void ShowMeters()
    {
        _overlay.Changed(Match.Authority - Authority, Match.Heat - Heat, Match.Nerve - Nerve, Match.Legs - LegsLeft);
        (Authority, Heat, Nerve, LegsLeft) = (Match.Authority, Match.Heat, Match.Nerve, Match.Legs);
        Stage.Heat = Heat;
    }

    public void MindWall(WallMinder minder)
    {
        Match.MindWall(minder);
        _hover = Match.Scene.RefereeStart;
        Stage.Rearrange(Match.Scene);
        _overlay.Refresh();
    }

    private void Warn(int pair)
    {
        Match.Warn(pair);
        (Stage.Warned, PointedPair) = (pair, -1);
        Blow(0.12f);
        ShowMeters();
    }

    public void LookAgain()
    {
        Match.LookAgain();
        ShowMeters();
        Stage.LookAgain();
        _overlay.Refresh();
    }

    // ---------------------------------------------------------------- The call

    public void Blame(Restart? restart)
    {
        Blamed = restart;
        _overlay.Refresh();
    }

    public void ToggleTool(int index)
    {
        if (!Raised.Remove(index)) Raised.Add(index);
        if (Kept == index) Kept = null;
        _overlay.Refresh();
    }

    public void ToggleKeep(int index)
    {
        Kept = Kept == index ? null : index;
        Raised.Remove(index);
        _overlay.Refresh();
    }

    public void ToggleBigCall()
    {
        Stage.BigCall = BigCall = !BigCall;
        if (BigCall) Blow(0.15f);
        _overlay.Refresh();
    }

    public void AskLinesman()
    {
        Match.AskLinesman();
        _overlay.Refresh();
    }

    public void Decide(Decision decision) => Finish(decision, BigCall, () => Match.Decide(decision, Delivery));

    private void RunOutOfTime()
    {
        TooSlow = true;
        Stage.BigCall = false;
        Finish(new(Restart.PlayOn), false, Match.RunOutOfTime);
    }

    private void Finish(Decision decision, bool bigCall, Func<CallResult> decide)
    {
        var (legs, respected, ignored, seconds) = (Match.Legs, Match.Respected, Match.Ignored, Match.SecondsToDecide);
        Remember(Match.Hand);
        Now.Decision = decision;
        WasBigCall = bigCall;
        var result = Result = decide();
        _overlay.Changed(result.Authority - Authority, (result.Flashpoint ? 100 : result.Heat) - Heat, result.Nerve - Nerve, 0);
        (Authority, Heat, Nerve) = (result.Authority, result.Flashpoint ? 100 : result.Heat, result.Nerve);
        Stage.Brawl = result.Flashpoint;
        Stage.Heat = result.Flashpoint ? 100 : result.Heat;
        Stage.SentOff = result.SentOff;

        var flashpoint = _data.Match.Flashpoint;
        var news = new List<string>();
        if (result.Flashpoint) news.Add($"Flashpoint! {Ui.Signed(flashpoint.Authority)} more Authority. Heat settles at {flashpoint.HeatAfter}.");
        if (Now.Level == SightLevel.Sharp) news.Add($"You saw it clearly and everybody knows it: {Ui.Signed(_data.Sight.SharpAuthority)} Authority");
        if (result.SentOff is { } off) news.Add($"{off.Name} is sent off");
        if (Match.CallsMade == _data.Match.Moments.Count / 2 && !Match.IsOver)
            news.Add($"Half-time. An orange: Legs {legs} to {Match.Legs}");
        if (!Match.IsOver)
        {
            var respect = _data.Match.Respect;
            if (Match.Ignored && !ignored) news.Add($"They've stopped listening. Tools cost {respect.ExtraNerve} more Nerve, and nobody takes a warning");
            else if (respected && !Match.Respected) news.Add($"You've lost their respect. Your calls stir up more Heat again");
            else if (!respected && Match.Respected) news.Add($"They respect you. Your calls stir up {respect.SavesHeat} less Heat");
            if (Match.SecondsToDecide is { } now && (seconds is null || now < seconds)) news.Add($"It's boiling. You get {now} seconds for the next call");
            else if (Match.SecondsToDecide is null && seconds is not null) news.Add("It has calmed down. Take your time again");
            if (Now.Decision.Restart is Restart.FoulByAttacker or Restart.FoulByDefender && Match.Phase == Phase.Positioning && Match.Scene.FreeKick is not null) news.Add("Now they have to take it");
        }
        News = news;

        Blow(WasBigCall ? 1.4f : 0.35f);
        _crowd.Stream = Sounds.Crowd(result.Flashpoint ? 5 : 2.5f, result.Flashpoint ? 1 : Mathf.Clamp(result.Effect.Heat / 30f, 0.1f, 1));
        _crowd.Play();
        Go(Step.Card);
    }

    // ---------------------------------------------------------------- Full time

    private void ShowReport()
    {
        Blow(1.6f);
        BackToReport();
    }

    public void BackToReport()
    {
        Reviewing = null;
        Stage.Load(null, Match.Sight);
        Go(Step.Report, cut: true);
    }

    /// <summary>Shows what really happened. The rules only hand over the report once the match is over.</summary>
    public void Review(int index)
    {
        _ = Match.Report;
        Reviewing = index;
        Stage.Load(Happenings[index], Match.Sight);
        Go(Step.Truth, cut: true);
    }

    // ---------------------------------------------------------------- Every frame

    public override void _Process(double delta)
    {
        WatchTheSpeed();
        delta = Math.Min(delta, 0.1);
        if (Step == Step.Stand)
        {
            Blocked = Match.WhyNotStandAt(_hover);
            var showing = Blocked is null || Blocked.StartsWith("You don't");
            if (showing) (Stage.RefereeAt, Stage.Stance) = (Now.Place.World(_hover), new(_hover, LooksAt));
            Stage.ShowCone = Blocked is null;
        }
        else (Blocked, Stage.ShowCone) = (null, true);
        if (Step == Step.Aim)
        {
            Stage.RefereeAt = Now.Place.World(_picked);
            Stage.Stance = new(_picked, _picked.DistanceTo(_hover) > 0.5 ? _hover : new(0, 6));
        }

        Stage.Tired = 1 - (float)LegsLeft / _data.Match.Legs.Start;
        if (Step == Step.Decide && Stage.StepClock > 1 && TimeLeft is { } left && !_overlay.IsTuning)
        {
            TimeLeft = left - delta;
            if (left < 6 && (int)left != (int)(left - delta)) _tick.Play();
            if (TimeLeft <= 0) RunOutOfTime();
        }
        if (Stage.Arrived || Step == Step.Kick && Stage.StepClock > Stage.KickLength) Go(Step.Watch);
        else if (Step == Step.Card && Stage.StepClock > (Result!.Flashpoint ? 4.2 : 2.2))
        {
            ShowMeters();
            Stage.Brawl = false;
            Go(Result.Replay is null ? Step.After : Step.Replay);
        }
        if (Step == Step.Decide)
            Stage.Heat = Mathf.Clamp(Match.Heat + (_overlay.Considering?.Heat ?? 0), 0, 100); // Hovering over a call warms the pitch.
        _murmur.VolumeDb = Mathf.Lerp(-30, -16, Stage.Heat / 100);
        Stage.Tick(delta);
        _overlay.QueueRedraw();
    }

    /// <summary>Which way she faces until told otherwise: the goalmouth, or the wall if she is standing next to it.</summary>
    private Spot LooksAt => Match.Scene.FreeKick is { Minder: WallMinder.Referee } kick && _hover.DistanceTo(kick.ByWall) < 4
        ? Match.Scene.Spots[kick.Wall[0]] : new(0, 6);

    /// <summary>On a slow computer, the picture is drawn at 1280 by 720 and enlarged.</summary>
    private void WatchTheSpeed()
    {
        _slowFrames++;
        var now = Time.GetTicksMsec();
        if (_slowSince == 0) (_slowSince, _slowFrames) = (now, 0);
        if (now - _slowSince < 4000) return;
        var perSecond = _slowFrames * 1000.0 / (now - _slowSince);
        (_slowSince, _slowFrames) = (now, 0);
        if (perSecond < 40 && now > 8000 && !AutoPlay.IsWanted && GetWindow().HasFocus()) SetFast(true);
    }

    private void SetFast(bool fast) => GetWindow().ContentScaleMode = fast ? Window.ContentScaleModeEnum.Viewport : Window.ContentScaleModeEnum.CanvasItems;

    // ---------------------------------------------------------------- The mouse and the keys

    public override void _UnhandledInput(InputEvent input)
    {
        if (input is InputEventMouseMotion motion) Point(motion.Position);
        if (input is InputEventMouseButton { Pressed: true } click)
        {
            Point(click.Position);
            if (click.ButtonIndex == MouseButton.Left) Press(click.Position);
            if (click.ButtonIndex == MouseButton.Right) Back();
        }
        if (input is not InputEventKey { Pressed: true, Echo: false } key) return;
        switch (key.Keycode)
        {
            case Key.Space or Key.Enter: Hurry(); break;
            case Key.L when !Stage.Eyes && Step != Step.Title: _overlay.ToggleLaws(); break;
            case Key.Tab: _overlay.ToggleTuning(); break;
            case Key.F10: SetFast(GetWindow().ContentScaleMode != Window.ContentScaleModeEnum.Viewport); break;
            case Key.F11: GetWindow().Mode = GetWindow().Mode == Window.ModeEnum.Fullscreen ? Window.ModeEnum.Windowed : Window.ModeEnum.Fullscreen; break;
            case Key.Escape when GetWindow().Mode == Window.ModeEnum.Fullscreen: GetWindow().Mode = Window.ModeEnum.Windowed; break;
        }
    }

    private void Hurry()
    {
        if (Step is Step.Run or Step.Card or Step.Watch && Stage.Again) Stage.Skip();
        else if (Step == Step.After) CarryOn();
    }

    private void Point(Vector2 pixel)
    {
        PointedPair = Step == Step.Stand && Match.Warned is null ? Stage.PairUnder(pixel) : -1;
        if (Step is Step.Stand or Step.Aim && PointedPair < 0 && Stage.SpotUnder(pixel) is { } spot) _hover = Step == Step.Stand ? Reachable(spot) : spot;
        if (Step == Step.Decide) _overlay.Hovered = Stage.PlayerUnder(pixel);
    }

    public bool AtFullStretch { get; private set; }

    /// <summary>As close to a spot as her Legs will take her.</summary>
    private Spot Reachable(Spot spot)
    {
        var start = Match.Scene.RefereeStart;
        AtFullStretch = start.DistanceTo(spot) > Match.Reach - 0.01;
        return AtFullStretch ? start + (spot - start) * ((Match.Reach - 0.01) / start.DistanceTo(spot)) : spot;
    }

    private void Press(Vector2 pixel)
    {
        if (PointedPair >= 0)
        {
            if (Match.WhyNotWarn(PointedPair) is null) Warn(PointedPair);
        }
        else if (Step == Step.Stand && Match.WhyNotStandAt(_hover) is null)
        {
            _picked = _hover;
            Go(Step.Aim);
        }
        else if (Step == Step.Aim && _picked.DistanceTo(_hover) > 0.5) Kick();
        else if (Step == Step.Decide && Stage.PlayerUnder(pixel) is { } restart) Blame(restart);
    }

    private void Back()
    {
        if (Step == Step.Aim) Go(Step.Stand);
        if (_overlay.IsReading) _overlay.ToggleLaws();
        else if (Step == Step.Decide) Blame(null);
    }

    private void Blow(float seconds)
    {
        _whistle.Stream = Sounds.Whistle(seconds);
        _whistle.Play();
    }
}
