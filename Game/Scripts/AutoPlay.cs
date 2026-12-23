namespace BlameTheRef.Game;

/// <summary>
/// Plays a match with real clicks, checks it as it goes and saves pictures. Run with:
/// godot --path Game -- --autoplay=FOLDER [--seed=N] [--style=right|reds|big|tools|slow] [--extra]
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
            await PlayMatch(Argument("seed") ?? "1");
            GD.Print("AUTOPLAY OK");
            GetTree().Quit();
        }
        catch (Exception problem)
        {
            GD.PrintErr($"AUTOPLAY FAILED at {main.Step}: {problem}");
            GetTree().Quit(1);
        }
    }

    private async Task PlayMatch(string seed)
    {
        await Wait(1);
        await Shot("title");
        await Click("How");
        await Wait(0.3);
        await Shot("how");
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
        GD.Print($"{match.CallsMade + 1}: {match.Scene.Moment}, {incident.Truth.Id}, {main.Now.Level}, box {incident.Situation.InBox}, advantage {incident.Situation.AdvantageOn}, Authority {match.Authority}, Heat {match.Heat}, Nerve {match.Nerve}, Legs {match.Legs}");
        await Wait(1.35);
        await Shot($"watch-{main.Now.Level}");
        if (Stage.Again) await PressKey(Key.Space);
        await Until(() => main.Step == Step.Decide || Stage.Again);
        if (main.Step == Step.Watch) { await Wait(1.9); await Shot("slow"); await PressKey(Key.Space); }
        await Until(() => main.Step == Step.Decide);
        Expect(main.TimeLeft is not null == (match.SecondsToDecide is not null && !match.Hand.Any(main.IsNew)), "The clock is wrong.");
        await Wait(1.6);
        await Shot("decide");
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
