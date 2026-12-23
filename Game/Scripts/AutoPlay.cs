namespace BlameTheRef.Game;

/// <summary>
/// Plays a match with real clicks, checks it as it goes and saves pictures. Run with:
/// godot --path Game -- --autoplay=FOLDER [--seed=N] [--style=right|reds|big|tools|slow] [--extra]
/// Or, with --style=gallery [--only=ID] [--from=METRES], takes pictures of everything that can happen.
/// </summary>
internal sealed partial class AutoPlay(Main main, Overlay overlay) : Node
{
    private static string? Argument(string name) => OS.GetCmdlineUserArgs()
        .Where(a => a == $"--{name}" || a.StartsWith($"--{name}=")).Select(a => a.Contains('=') ? a.Split('=', 2)[1] : "").FirstOrDefault();

    public static bool IsWanted => Argument("autoplay") is not null;

    private readonly string _folder = Argument("autoplay")!;
    private readonly string _style = Argument("style") ?? "right";
    private int _shots;
    private bool _hadHalfTime;
    private bool Clever => _style is "tools" or "big";

    public override async void _Ready()
    {
        try
        {
            if (_style == "gallery") await ShowEverything();
            else await PlayMatch(Argument("seed") ?? "1");
            GD.Print("AUTOPLAY OK");
            GetTree().Quit();
        }
        catch (Exception problem)
        {
            GD.PrintErr($"AUTOPLAY FAILED at {main.Step}: {problem}");
            GetTree().Quit(1);
        }
    }

    /// <summary>Every truth there is, through the referee's eyes and then from the side.</summary>
    private async Task ShowEverything()
    {
        var data = main.Data;
        await Wait(0.5);
        overlay.Hide();
        // Until just before the contact, nothing may show which of them it is going to be. A shirt is held from early on.
        foreach (var odds in data.Incidents.Truths.Where(t => t.Kind != IncidentKind.ShirtPull))
            for (var style = 0; style < 16; style++)
                foreach (var speed in new[] { 0f, 5f })
                    for (var time = -2.5f; time < Acting.ContactOf(odds.Kind) - 0.45f; time += 0.05f)
                    {
                        var cast = new Cast(new(0.4f, 0, 0.3f), new(-0.4f, 0, -0.3f), new(3, 1, 9), Vector3.Forward, speed, style);
                        var (it, any) = (Acting.Act(odds.Id, odds.Kind, cast, time), Acting.Act(Acting.Unseen, odds.Kind, cast, time));
                        Expect(Same(it.Attacker, any.Attacker) && Same(it.Defender, any.Defender) && it.Ball.DistanceTo(any.Ball) < 0.002f && it.Holding == any.Holding, $"{odds.Id} gives itself away at {time:0.00}.");
                    }
        foreach (var odds in data.Incidents.Truths.Where(t => Argument("only") is not { } only || only.Split(',').Contains(t.Id)))
        {
            var seed = int.Parse(Argument("seed") ?? "1");
            var rng = new Rng((ulong)seed);
            var players = data.Teams.AtKickOff().ToList();
            var moment = odds.Kind == IncidentKind.ShirtPull ? Moment.Corner : Moment.OpenPlay;
            Happening happening;
            do
            {
                var incident = data.Incidents.Create(rng, new(moment, 40, players), 2);
                incident = incident with { Truth = odds.In(incident.Situation) };
                var scene = data.Scenes.Create(rng, moment, incident, players, data.Teams, 0);
                var bodies = scene.Bodies.Select(b => b.Player).ToList();
                var (a, d) = (bodies.IndexOf(incident.Attacker), bodies.IndexOf(incident.Defender));
                if (moment == Moment.Corner) (a, d) = (scene.Pairs[0].Attacker, scene.Pairs[0].Defender);
                incident = incident with { Attacker = bodies[a], Defender = bodies[d] };
                var middle = (scene.Spots[a] + scene.Spots[d]) * 0.5;
                var stance = new Stance(moment == Moment.Corner ? middle + new Spot(7, 6) * (double.Parse(Argument("from") ?? "9.2") / 9.2) : scene.RefereeStart, middle);
                happening = new(scene, new(seed % 2 == 0), 0) { Style = seed, Incident = incident, Stance = stance, Level = new Sight(data.Sight).LevelOf(stance, scene.Spots, a, d) };
            }
            while (happening.Incident.Situation.Kind != odds.Kind || happening.Level == SightLevel.Unseen);
            Stage.Load(happening, new Sight(data.Sight));
            foreach (var step in new[] { Step.Watch, Step.Replay })
            {
                Stage.Go(step, cut: true);
                foreach (var at in new[] { 0.9f, Acting.ContactOf(odds.Kind) + 0.04f, Acting.ContactOf(odds.Kind) + 0.35f, 2.7f })
                {
                    await Until(() => Stage.ActedFor >= at);
                    await Shot($"{odds.Id}-{step}-{at:0.0}");
                }
            }
        }
    }

    private static bool Same(Pose a, Pose b) =>
        Mathf.Abs(a.Hip - b.Hip) + Mathf.Abs(Mathf.AngleDifference(a.Yaw, b.Yaw)) + new[] { a.Root - b.Root, a.Pelvis - b.Pelvis, a.Chest - b.Chest, a.Head - b.Head, a.HandL - b.HandL, a.HandR - b.HandR, a.FootL - b.FootL, a.FootR - b.FootR }.Sum(v => v.Length()) < 0.01f;

    private async Task PlayMatch(string seed)
    {
        await Wait(1);
        await Shot("title");
        await Click("How");
        await Wait(0.3);
        await Shot("how");
        await Click("Laws");
        await Wait(0.3);
        await Shot("laws");
        await Click("Laws");
        if (Argument("extra") is not null) await Click("Extra");
        overlay.Number!.Text = seed;
        await Click("Kick");
        await Until(() => main.Step is Step.Run or Step.Stand);
        var match = main.Match;
        while (main.Step != Step.Report)
        {
            if (main.Step == Step.HalfTime) await SpendHalfTime(match);
            await PlayIncident(match);
        }
        Expect(match.CallsMade <= 4 || _hadHalfTime, "There was no half-time.");
        await Wait(1);
        await Shot("report");
        GD.Print($"{match.Report.Verdict}: {match.CallsMade} calls, accuracy {match.Accuracy:0.00}, Authority {match.Authority}");
        var row = overlay.FindChildren("Row*", owned: false).Cast<Button>().Last();
        await Click(row.GetGlobalTransform() * new Vector2(90, 20));
        await Until(() => main.Step == Step.Truth);
        await Wait(3.4);
        await Shot("truth");
        await Click("Report");
        await Until(() => main.Step == Step.Report);
        await Wait(0.5);
        await Click("New");
        await Until(() => main.Step == Step.Title);
        await Wait(0.3);
    }

    private async Task SpendHalfTime(Match match)
    {
        await Wait(0.8);
        await Shot("half-time");
        var talk = _style switch { "slow" or "reds" => "captains", "right" => "tunnel", _ => "tea" };
        await PointAt(overlay.Find(talk)!.GetGlobalTransform() * new Vector2(30, 80));
        await Wait(0.3);
        await Click(talk);
        await Until(() => main.Step is Step.Run or Step.Stand);
        Expect(match.CallsMade == 4 && main.Authority == match.Authority && main.Heat == match.Heat, "Half-time went wrong.");
        _hadHalfTime = true;
    }

    private async Task PlayIncident(Match match)
    {
        if (main.Step == Step.Stand)
        {
            await Wait(0.6);
            if (match.Scene.FreeKick is not null)
            {
                await Shot("wall-mine");
                var his = match.CallsMade % 4 == 1 || _style == "right";
                await Click("His");
                Expect(match.Scene.FreeKick!.Minder == WallMinder.Linesman, "The linesman didn't take the wall.");
                await Wait(1.2);
                await Shot("wall-his");
                if (!his) await Click("Mine");
                await Wait(1);
            }
            if (Clever && match.WhyNotWarn(0) is null)
            {
                var (pair, nerve) = (match.Scene.Pairs.ToList().FindIndex(p => match.Scene.Bodies[p.Attacker].Tell is not null), match.Nerve);
                var at = Stage.Pixel((Stage.HeadOfPair(pair) with { Y = 0.9f }));
                await PointAt(at);
                await Wait(0.2);
                await Shot("word");
                await Click(at);
                Expect(match.Warned == pair && match.Nerve == nerve - main.Data.Match.Word.Nerve, "The quiet word didn't happen.");
                await Wait(0.4);
            }
            var scene = match.Scene;
            var trouble = scene.Bodies.First(b => b.Tell is not null).Spot;
            var spot = Enumerable.Range(0, 30).Select(i => scene.RefereeStart + (trouble - scene.RefereeStart) * ((13 - i * 0.5) / scene.RefereeStart.DistanceTo(trouble))).First(s => match.WhyNotStandAt(s) is null && Stage.PairUnder(Stage.Pixel(s)) < 0);
            await PointAt(Stage.Pixel(spot));
            await Wait(0.3);
            await Shot("stand");
            await Click(Stage.Pixel(spot));
            Expect(main.Step == Step.Aim, $"The click to stand did nothing: {main.Blocked}, pair {main.PointedPair}, wanted {spot}, Legs {match.Legs}, {match.Scene.Moment}, mouse on {GetViewport().GuiGetHoveredControl()?.Name}.");
            await PointAt(Stage.Pixel(trouble));
            await Wait(0.3);
            await Click(Stage.Pixel(trouble));
        }
        else
        {
            await Wait(0.6);
            await Shot("run");
        }
        await Until(() => main.Step == Step.Watch);
        var incident = main.Now.Incident!;
        GD.Print($"{match.CallsMade + 1}: {match.Scene.Moment}, {incident.Truth.Id}, {main.Now.Level}, {incident.Situation.Attack}, {incident.Situation.Where.X:0},{incident.Situation.Where.Y:0}, box {incident.Situation.InBox}, linesman {match.LinesmanMetres:0} m {match.LinesmanPercent:0}%, advantage {incident.Situation.AdvantageOn}, Authority {match.Authority}, Heat {match.Heat}, Nerve {match.Nerve}, Legs {match.Legs}");
        await Wait(0.8);
        await Shot($"before-{main.Now.Level}");
        await Wait(0.55);
        await Shot($"watch-{main.Now.Level}-{incident.Truth.Id}");
        await Wait(0.5);
        await Shot("fell");
        await Until(() => main.Step == Step.Decide);
        Expect((Stage.Excuse is null) == (main.Now.Level != SightLevel.Unseen), "The excuse is wrong.");
        Expect(main.TimeLeft is not null == (match.SecondsToDecide is not null && !match.Hand.Any(main.IsNew)), "The clock is wrong.");
        await Wait(1.6);
        await Shot("decide");
        if (match.CallsMade == 1)
        {
            await PressKey(Key.L);
            Expect(overlay.IsReading, "The Laws didn't open.");
            await Wait(0.2);
            await Shot("book");
            await PressKey(Key.L);
            Expect(!overlay.IsReading, "The Laws didn't close.");
        }
        if (Clever && match.WhyNotLookAgain() is null)
        {
            var nerve = match.Nerve;
            await Click("Again");
            Expect(match.LookedAgain && match.Nerve < nerve && main.Step == Step.Watch, "The second look didn't happen.");
            await Wait(1.5);
            await Shot("again");
            await Until(() => main.Step == Step.Decide);
            await Wait(1);
        }
        if (_style == "slow" && main.TimeLeft is not null)
        {
            await Until(() => main.TimeLeft < 4);
            await Shot("hurry");
            await Until(() => main.Step == Step.Card);
            Expect(main.TooSlow && main.Now.Decision.Restart == Restart.PlayOn, "Running out of time did something else.");
        }
        else await MakeCall(match, incident);
        await Wait(1.3);
        await Shot("card");
        if (main.Result!.Replay is not null)
        {
            await Until(() => main.Step == Step.Replay);
            await Wait(2.6);
            await Shot("replay");
        }
        await Until(() => main.Step == Step.After);
        await Wait(0.7);
        await Shot("after");
        Expect(main.Authority == match.Authority && main.Heat == match.Heat && main.Nerve == match.Nerve && main.LegsLeft == match.Legs, "The meters don't match the rules.");
        await Click("Next");
        await Until(() => main.Step is Step.Run or Step.Stand or Step.HalfTime or Step.Report);
    }

    private async Task MakeCall(Match match, Incident incident)
    {
        var call = _style == "reds" ? new Decision(Restart.FoulByDefender, Card.Red) : new Decision(incident.Truth.Restart, incident.Truth.Card);
        if (main.Now.Level == SightLevel.Unseen && main.LinesmanSays is null && match.WhyNotAskLinesman() is null) { await Click("Linesman"); Expect(main.LinesmanSays is not null, "The linesman said nothing."); }

        var expected = Delivery.Plain;
        var whole = new Delivery(match.Hand.Select(t => t.Id).ToList(), BigCall: true);
        if (_style == "big" && match.WhyNot(call, whole) is null)
        {
            await Click("Big");
            expected = whole;
            await Wait(0.8);
            await Shot("bigcall");
        }
        else if (_style is "tools" or "big")
            for (var i = 0; i < match.Hand.Count; i++)
            {
                if (match.WhyNot(call, new([match.Hand[i].Id])) is not null) continue;
                await Click($"Tool{i}");
                var keep = (i + 1) % match.Hand.Count;
                await Click(overlay.Find($"Tool{keep}")!.GetNode<Button>($"Keep{keep}").GetGlobalTransform() * new Vector2(20, 10));
                expected = new([match.Hand[i].Id], match.Hand[keep].Id);
                break;
            }
        Expect(main.Delivery.Tools.SequenceEqual(expected.Tools) && main.Delivery.Keep == expected.Keep && main.Delivery.BigCall == expected.BigCall, $"Wanted {Show(expected)} and got {Show(main.Delivery)} from {string.Join(", ", match.Hand.Select(t => t.Id))}.");
        static string Show(Delivery d) => $"[{string.Join(", ", d.Tools)}; keep {d.Keep ?? "nothing"}; big {d.BigCall}]";

        if (call.Restart != Restart.PlayOn)
        {
            await Click(Stage.Pixel((call.Restart == Restart.FoulByAttacker ? Stage.AttackerHead : Stage.DefenderHead) - new Vector3(0, 0.6f, 0)));
            Expect(main.Blamed == call.Restart, $"Clicked for {call.Restart} and got {main.Blamed}.");
            await Wait(0.5);
        }
        var name = call.Restart == Restart.PlayOn ? "PlayOn" : call.Card == Card.None ? "NoCard" : call.Card.ToString();
        await PointAt(overlay.Find(name)!.GetGlobalTransform() * new Vector2(68, 60));
        await Wait(0.4);
        await Shot("call");
        var (made, preview) = (match.CallsMade, match.Preview(call, expected));
        await Click(name);
        await Until(() => main.Result is not null);
        Expect(match.CallsMade == made + 1 && main.Now.Decision == call, "The wrong call was made.");
        Expect(main.Result!.Effect == preview.IfRight || main.Result.Effect == preview.IfWrong, "The call cost something else.");
    }

    private Stage Stage => main.Stage;

    private static void Expect(bool fine, string problem)
    {
        if (!fine) throw new InvalidOperationException(problem);
    }

    private Task Click(string name)
    {
        var card = overlay.Find(name) ?? throw new InvalidOperationException($"There is no {name} card.");
        Expect(!card.Disabled, $"The {name} card can't be clicked.");
        return Click(card.GetGlobalTransform() * new Vector2(30, 80));
    }

    /// <summary>Clicks the way a person would, through the window.</summary>
    private async Task Click(Vector2 at)
    {
        await PointAt(at);
        foreach (var pressed in new[] { true, false })
        {
            GetViewport().PushInput(new InputEventMouseButton { Position = at, GlobalPosition = at, ButtonIndex = MouseButton.Left, Pressed = pressed }, true);
            await Frame();
        }
        await Frame();
    }

    private async Task PointAt(Vector2 at)
    {
        GetViewport().PushInput(new InputEventMouseMotion { Position = at, GlobalPosition = at }, true);
        await Frame();
    }

    private async Task PressKey(Key key)
    {
        GetViewport().PushInput(new InputEventKey { Keycode = key, Pressed = true }, true);
        await Frame();
    }

    private async Task Frame() => await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);

    private async Task Until(Func<bool> ready)
    {
        for (var frames = 0; !ready(); frames++)
        {
            Expect(frames < 1500, "Stuck.");
            await Frame();
        }
    }

    private async Task Wait(double seconds) => await ToSignal(GetTree().CreateTimer(seconds), SceneTreeTimer.SignalName.Timeout);

    private async Task Shot(string name)
    {
        if (_folder == "") return;
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        GetViewport().GetTexture().GetImage().SavePng($"{_folder}/{_shots++:00}-{name}.png");
    }
}
