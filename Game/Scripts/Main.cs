namespace BlameTheRef.Game;

/// <summary>Moves the match along, one page at a time. It asks the rules everything and decides nothing.</summary>
public sealed partial class Main : Control
{
    private readonly GameData _data = GameData.LoadDefault();
    private readonly AudioStreamPlayer _whistlePlayer = new() { VolumeDb = -12 }, _crowdPlayer = new() { VolumeDb = -8 };
    private Match _match = null!;
    private ulong _seed;
    private bool _allTools;
    private Hud.Numbers _shown;
    private Control _page = null!;

    // What is on screen now, for the automatic player.
    internal Match Match => _match;
    internal PitchView? Pitch { get; private set; }
    internal IncidentView? Incident { get; private set; }
    internal CallPanel? Calls { get; private set; }
    internal Button? Next { get; private set; }
    internal Button? ExtraTools { get; private set; }
    internal Button? Linesman { get; private set; }
    internal LineEdit? Number { get; private set; }

    public override void _Ready()
    {
        AddChild(_whistlePlayer);
        AddChild(_crowdPlayer);
        _seed = (ulong)Time.GetUnixTimeFromSystem() % 100_000;
        ShowKickOff();
        if (AutoPlay.IsWanted) AddChild(new AutoPlay(this));
    }

    internal Control NewPage(Color? background = null)
    {
        _page?.QueueFree();
        (Pitch, Incident, Calls, Next, ExtraTools, Linesman, Number) = (null, null, null, null, null, null, null);
        _page = new Control { MouseFilter = MouseFilterEnum.Pass };
        AddChild(_page);
        _page.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        new ColorRect { Color = background ?? Palette.Panel, MouseFilter = MouseFilterEnum.Ignore }.At(_page, 0, 0, 1280, 720);
        return _page;
    }

    private Hud AddHud(Control page)
    {
        var now = Hud.Numbers.Of(_match);
        var hud = new Hud(_data, _shown, now).At(page, 0, 0, 1280, 62);
        _shown = now;
        return hud;
    }

    private Button AddNext(Control page, string text, Action pressed, float x = 1060, float y = 636, float width = 204)
    {
        var button = Ui.Button(text, 20, primary: true).At(page, x, y, width, 60);
        button.Pressed += pressed;
        return Next = button;
    }

    // ---------------------------------------------------------------- Before the match

    private void ShowKickOff()
    {
        var page = NewPage(Palette.Ink);
        new ColorRect { Color = Palette.Yellow }.At(page, 0, 0, 18, 720);
        Ui.Text("BLAME THE REF", 64).At(page, 60, 30, 800, 80);
        Ui.Text($"{_data.Referee.Name}, retired PE teacher, takes charge of {_data.Teams.Home.Name} v {_data.Teams.Away.Name}.", 20, Palette.Faint).At(page, 64, 116, 1100, 30);

        var x = 60f;
        foreach (var side in new[] { Side.Home, Side.Away })
        {
            var team = _data.Teams.Of(side);
            var sheet = Ui.Panel(Palette.Panel).At(page, x, 176, 400, 210);
            new ColorRect { Color = Palette.Kit(side) }.At(sheet, 0, 0, 400, 8);
            Ui.Text($"{team.Name} ({side.ToString().ToLowerInvariant()})", 22).At(sheet, 20, 22, 360, 30);
            Ui.Text(string.Join("\n\n", team.Notes), 17, Palette.Faint, wrap: true).At(sheet, 20, 62, 360, 130);
            x += 420;
        }

        var how = Ui.Panel(Palette.Panel).At(page, 60, 406, 820, 286);
        Ui.Text("HOW IT WORKS", 16, Palette.Yellow).At(how, 20, 14, 400, 24);
        Ui.Text("\u2022 Eight incidents. Watch each one, then make a call.\n"
            + "\u2022 At corners, pick where to stand and where to look. Bodies block your view. Moving costs Legs.\n"
            + "\u2022 Every call costs Authority and raises Heat. Going against the home side costs most.\n"
            + "\u2022 Authority 0 ends the match. Heat 100 boils over and costs you 25 Authority.\n"
            + "\u2022 Tools soften the blow and cost Nerve. Playing none earns more Nerve. So does showing a card.\n"
            + "\u2022 Nobody tells you whether you were right until full time.\n"
            + "\u2022 Once a match, make a BIG CALL: glory if you're right, disaster if you're not.", 17, Palette.Paper, wrap: true)
            .At(how, 20, 42, 780, 236);

        Ui.Text("Match number", 15, Palette.Faint).At(page, 940, 180, 280, 24);
        var number = Number = new LineEdit { Text = _seed.ToString(), MaxLength = 9 }.At(page, 940, 206, 280, 44);
        number.AddThemeFontSizeOverride("font_size", 20);
        Ui.Text("The same number always gives the same match.", 13, Palette.Faint, wrap: true).At(page, 940, 254, 280, 40);
        var pool = Ui.Button("", 15, toggle: true).At(page, 940, 306, 280, 48);
        void ShowPool() => pool.Text = _allTools ? "Extra tools: ON (12 in the set)" : "Extra tools: OFF (Brenda's usual 8)";
        pool.ButtonPressed = _allTools;
        ShowPool();
        pool.Toggled += on => { _allTools = on; ShowPool(); };
        ExtraTools = pool;
        AddNext(page, "KICK OFF", () => KickOff(ulong.TryParse(number.Text, out var seed) ? seed : _seed), 940, 612, 280);
    }

    private void KickOff(ulong seed)
    {
        _seed = seed;
        _match = new Match(_data, seed, _allTools ? [.. _data.Referee.StartingTools, .. _data.Referee.Pool] : null);
        _shown = Hud.Numbers.Of(_match);
        Blow(0.9f);
        ShowNextIncident();
    }

    private void ShowNextIncident()
    {
        if (_match.IsOver) ShowReport();
        else if (_match.Phase == Phase.Positioning) ShowPositioning();
        else ShowIncident();
    }

    // ---------------------------------------------------------------- Corners

    private void ShowPositioning()
    {
        var page = NewPage();
        AddHud(page);
        var scene = _match.Scene;
        var pitch = Pitch = new PitchView(_match, scene, null, _match.Heat, big: true).At(page, 0, 62, 1280, 658);
        var attackers = _data.Teams.Of(scene.Attackers);
        var box = Ui.Panel(Palette.Ink with { A = 0.88f }).At(page, 14, 566, 396, 140);
        box.MouseFilter = MouseFilterEnum.Ignore;
        Ui.Text($"CORNER TO {attackers.Name.ToUpperInvariant()}", 18, Palette.Kit(scene.Attackers)).At(box, 14, 8, 370, 26);
        Ui.Text($"{attackers.Notes[0]}\nBright is what you'll see. Dotted players are hidden from you. Get within 12 metres for a sharp view.", 14, Palette.Paper, wrap: true)
            .At(box, 14, 36, 370, 100);
        pitch.Chosen += stance =>
        {
            _match.StandAt(stance);
            var incident = _match.Current!;
            var spot = scene.Bodies.First(b => b.Player == incident.Attacker).Spot;
            pitch.TakeKick(spot, ShowIncident);
        };
    }

    // ---------------------------------------------------------------- The incident and the call

    private void ShowIncident()
    {
        var page = NewPage();
        var hud = AddHud(page);
        var incident = _match.Current!;
        var view = Incident = new IncidentView(incident, _match.SightLevel, _match.Heat).At(page, 16, 72, 800, 412);
        AddSidePanel(page, incident, _match.Scene, _match.Stance!, _match.SightLevel);

        var calls = Calls = new CallPanel(_data, _match, hud).At(page, 16, 498, 1248, 212);
        view.Finished += calls.Watched;
        calls.Called += Decide;

        var linesman = Linesman = Ui.Button("Ask the linesman  (+3 Heat, right 3 times in 4)", 14).At(page, 832, 444, 432, 40);
        linesman.Pressed += () => AskLinesman(linesman);
    }

    private void AddSidePanel(Control page, Incident incident, Scene scene, Stance stance, SightLevel sight)
    {
        new PitchView(_match, scene, stance, _shown.Heat, big: false).At(page, 832, 72, 432, 214).MouseFilter = MouseFilterEnum.Ignore;
        var info = Ui.Panel(Palette.Ink).At(page, 832, 294, 432, 142);
        Ui.Text(Words.Headline(incident, sight), 15).At(info, 14, 8, 404, 24);
        AddName(info, incident.Attacker, 36);
        AddName(info, incident.Defender, 60);
        Ui.Text(Words.View(sight), 13, sight == SightLevel.Unseen ? Palette.Bad : Palette.Faint, wrap: true).At(info, 14, 90, 404, 48);
    }

    private void AddName(Control parent, Player player, float y)
    {
        var state = _match.Players.First(p => p.Player == player);
        var notes = new List<string>();
        if (state.Booked) notes.Add("booked");
        if (state.Mood == Mood.Behaving) notes.Add("behaving");
        if (state.Mood == Mood.WoundUp) notes.Add("wound up");
        new ColorRect { Color = Palette.Kit(player.Side) }.At(parent, 14, y + 3, 12, 18);
        Ui.Text(player.Name + (notes.Count > 0 ? $" ({string.Join(", ", notes)})" : ""), 15).At(parent, 34, y, 380, 24);
    }

    private void AskLinesman(Button button)
    {
        var incident = _match.Current!;
        var opinion = _match.AskLinesman();
        button.Disabled = true;
        button.Text = $"Linesman: \"{Words.Call(opinion, incident)}. I think.\"";
        button.AddThemeColorOverride("font_disabled_color", Palette.Yellow);
        Calls!.Refresh();
    }

    // ---------------------------------------------------------------- The reaction

    private void Decide(Decision decision, Delivery delivery)
    {
        var (incident, scene, stance, sight, heat) = (_match.Current!, _match.Scene, _match.Stance!, _match.SightLevel, _match.Heat);
        var legs = _match.Legs;
        var result = _match.Decide(decision, delivery);
        var againstHome = incident.Situation.GoesAgainst(decision.Restart) == Side.Home;
        Blow(delivery.BigCall ? 1.4f : 0.35f);
        _crowdPlayer.Stream = Sounds.Crowd(2.5f, Mathf.Clamp(result.Effect.Heat / 30f, 0.1f, 1));
        _crowdPlayer.Play();

        var page = NewPage(delivery.BigCall ? Palette.Ink : null);
        AddSidePanel(page, incident, scene, stance, sight);
        AddHud(page);
        // A replay is the only time the truth comes out before full time.
        var view = result.Replay is { } right
            ? new IncidentView(incident, SightLevel.Sharp, heat, right, delivery.BigCall)
            : new IncidentView(incident, sight, heat);
        Incident = view.At(page, 16, 72, 800, 412);
        if (result.Replay is null) view.FreezeAt(99);

        var panel = Ui.Panel(delivery.BigCall ? new("#3a2f08") : Palette.Ink, delivery.BigCall ? Palette.Yellow : null).At(page, 16, 498, 1030, 206);
        Ui.Text((delivery.BigCall ? "BIG CALL: " : "") + Words.Call(decision, incident) + ".", 24, Palette.Yellow).At(panel, 20, 12, 990, 36);
        Ui.Text(Words.Reaction(result, againstHome, _match.CallsMade), 18, wrap: true).At(panel, 20, 54, 990, 52);
        Ui.Text($"Authority {Ui.Signed(result.Effect.Authority)}", 24, result.Effect.Authority < 0 ? Palette.Bad : Palette.Good).At(panel, 20, 112, 220, 36);
        Ui.Text($"Heat {Ui.Signed(result.Effect.Heat)}", 24, result.Effect.Heat > 0 ? Palette.Bad : Palette.Good).At(panel, 240, 112, 200, 36);

        var news = new List<string>();
        if (result.Flashpoint) news.Add($"FLASHPOINT: {Ui.Signed(_data.Match.Flashpoint.Authority)} more Authority, and Heat settles at {_data.Match.Flashpoint.HeatAfter}.");
        if (result.SentOff is { } off) news.Add($"{off.Name} is sent off.");
        if (result.Replay is not null) news.Add("The stadium screen is showing the replay.");
        if (_match.CallsMade == _data.Match.Moments.Count / 2 && !_match.IsOver)
            news.Add($"HALF-TIME. A sit-down and an orange: Legs {legs} to {_match.Legs}.");
        Ui.Text(string.Join("  ", news), 16, Palette.Yellow, wrap: true).At(panel, 20, 152, 990, 48);

        AddNext(page, _match.IsOver ? "FULL TIME" : "CONTINUE", ShowNextIncident);
    }

    // ---------------------------------------------------------------- Full time

    private void ShowReport()
    {
        Blow(1.6f);
        var report = _match.Report;
        var page = NewPage(Palette.Ink);
        var (title, text) = Words.Verdict(report.Verdict);
        var good = report.Verdict == Verdict.Respected;
        new ColorRect { Color = good ? Palette.Good : Palette.Yellow }.At(page, 0, 0, 18, 720);
        Ui.Text(title, 48, good ? Palette.Good : Palette.Yellow).At(page, 50, 18, 900, 64);
        Ui.Text(text, 18, Palette.Paper, wrap: true).At(page, 54, 84, 780, 56);
        Ui.Text($"Accuracy {Ui.Percent(report.Accuracy)}", 28).At(page, 900, 24, 340, 40);
        Ui.Text($"Authority {report.Authority}", 28).At(page, 900, 62, 340, 40);
        Ui.Text($"Accurate is {Ui.Percent(_data.Match.Ratings.Accurate)} or more. High Authority is {_data.Match.Ratings.HighAuthority} or more.", 13, Palette.Faint, wrap: true).At(page, 900, 104, 340, 40);

        Ui.Text("THE ASSESSOR'S REPORT", 15, Palette.Faint).At(page, 54, 148, 500, 24);
        for (var i = 0; i < report.Calls.Count; i++)
        {
            var call = report.Calls[i];
            var row = Ui.Panel(i % 2 == 0 ? Palette.Panel : Palette.PanelLight).At(page, 50, 174 + i * 55, 1190, 51);
            var (mark, colour) = call.Score switch { 1 => ("RIGHT", Palette.Good), 0.5 => ("HALF", Palette.Yellow), _ => ("WRONG", Palette.Bad) };
            Ui.Text($"{Hud.Minute(i + 1, _data.Match.Moments.Count)}'", 17, Palette.Faint).At(row, 14, 13, 50, 26);
            Ui.Text(mark, 17, colour).At(row, 62, 13, 80, 26);
            Ui.Text(call.Sight switch { SightLevel.Sharp => "sharp view", SightLevel.Seen => "in view", _ => "unseen" }, 14, Palette.Faint).At(row, 142, 15, 90, 24);
            Ui.Text($"You gave: {Words.Call(call.Decision, call.Incident)}", 15).At(row, 236, 14, 440, 24);
            Ui.Text(Words.Truth(call.Incident), 15, Palette.Faint).At(row, 672, 14, 510, 24);
        }

        AddNext(page, "NEW MATCH", () => { _seed = (ulong)Time.GetTicksMsec() % 100_000; ShowKickOff(); }, 1000, 644, 240);
        var again = Ui.Button($"Replay match {_seed}", 16).At(page, 760, 644, 226, 60);
        again.Pressed += () => KickOff(_seed);
    }

    private void Blow(float seconds)
    {
        _whistlePlayer.Stream = Sounds.Whistle(seconds);
        _whistlePlayer.Play();
    }
}
