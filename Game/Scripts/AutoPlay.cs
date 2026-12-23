namespace BlameTheRef.Game;

/// <summary>
/// Plays a match through the real interface and saves screenshots, to check that everything works.
/// Run with: godot --path Game -- --autoplay=FOLDER [--seed=N] [--extra] [--truths]
/// </summary>
internal sealed partial class AutoPlay(Main main) : Node
{
    private static string? Argument(string name) => OS.GetCmdlineUserArgs()
        .Where(a => a == $"--{name}" || a.StartsWith($"--{name}=")).Select(a => a.Contains('=') ? a.Split('=', 2)[1] : "").FirstOrDefault();

    public static bool IsWanted => Argument("autoplay") is not null;

    private readonly string _folder = Argument("autoplay")!;
    private int _shots;

    public override async void _Ready()
    {
        try
        {
            if (Argument("truths") is not null) await ShowTruths();
            else await PlayMatch(ulong.Parse(Argument("seed") ?? "1"));
            GD.Print("AUTOPLAY OK");
            GetTree().Quit();
        }
        catch (Exception problem)
        {
            GD.PrintErr($"AUTOPLAY FAILED: {problem}");
            GetTree().Quit(1);
        }
    }

    private async Task PlayMatch(ulong seed)
    {
        await Shot("kickoff");
        if (Argument("extra") is not null) await Click(main.ExtraTools!);
        main.Number!.Text = seed.ToString();
        await Click(main.Next!);
        var match = main.Match;
        while (!match.IsOver)
        {
            if (match.Phase == Phase.Positioning)
            {
                var start = match.Scene.RefereeStart;
                var spot = new[] { 9.0, 6, 3, 0 }.Select(d => start - new Spot(0, d)).First(s => match.WhyNotStandAt(s) is null);
                await PointAt(main.Pitch!.PixelOf(spot));
                await Shot("corner");
                await Click(main.Pitch.PixelOf(spot));
                await PointAt(main.Pitch.PixelOf(new(1, 6)));
                await Shot("aim");
                await Click(main.Pitch.PixelOf(new(1, 6)));
            }
            await Until(() => main.Calls is not null);
            var calls = main.Calls!;
            var incident = match.Current!;
            var decision = new Decision(incident.Truth.Restart, incident.Truth.Card);
            if (match.SightLevel == SightLevel.Unseen) await Click(main.Linesman!);
            await Wait(0.9);
            await Shot($"incident-{match.SightLevel}");
            await Click(calls.ButtonFor(decision.Restart));
            if (decision.Card != Card.None) await Click(calls.ButtonFor(decision.Card));

            var expected = Delivery.Plain;
            var everything = new Delivery(match.Hand.Select(t => t.Id).ToList(), BigCall: true);
            if (match.Heat >= 55 && match.WhyNot(decision, everything) is null)
            {
                await Click(calls.BigCallButton);
                expected = everything;
            }
            else
                for (var i = 0; i < match.Hand.Count; i++)
                    if (match.WhyNot(decision, new([match.Hand[i].Id])) is null)
                    {
                        await Click(calls.ToolButton(i));
                        expected = new([match.Hand[i].Id]);
                        await Click(calls.KeepButton((i + 1) % match.Hand.Count));
                        break;
                    }
            await Until(() => !calls.Whistle.Disabled);
            await Shot("call");
            var made = match.CallsMade;
            var nerve = Mathf.Max(0, match.Nerve - match.CostOf(expected));
            await Click(calls.Whistle);
            if (match.CallsMade != made + 1) throw new InvalidOperationException("The whistle did nothing.");
            if (match.Nerve < nerve) throw new InvalidOperationException("The wrong tools were played.");
            await Wait(1.2);
            await Shot("reaction");
            await Click(main.Next!);
        }
        await Wait(0.3);
        await Shot("report");
        await Click(main.Next!);
        if (main.Number is null) throw new InvalidOperationException("New match did nothing.");
    }

    private Task Click(Control control) => control is Button { Disabled: true } button
        ? throw new InvalidOperationException($"'{button.Text}' can't be clicked.")
        : Click(control.GetGlobalRect().GetCenter());

    /// <summary>Clicks the way a person would, through the window.</summary>
    private async Task Click(Vector2 at)
    {
        await PointAt(at);
        foreach (var pressed in new[] { true, false })
        {
            GetViewport().PushInput(new InputEventMouseButton { Position = at, GlobalPosition = at, ButtonIndex = MouseButton.Left, Pressed = pressed }, true);
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        }
    }

    private async Task PointAt(Vector2 at)
    {
        GetViewport().PushInput(new InputEventMouseMotion { Position = at, GlobalPosition = at }, true);
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    }

    /// <summary>Every possible incident, frozen at a few moments, side by side.</summary>
    private async Task ShowTruths()
    {
        var data = GameData.LoadDefault();
        foreach (var truth in data.Incidents.Truths.Select(t => t.Truth))
        {
            var page = main.NewPage(Palette.Ink);
            var shirt = truth.Type == IncidentType.ShirtPull;
            var incident = new Incident(new(truth.LooksLike, Side.Home, true), truth, new("Sugden", Side.Home), new("Kettle", Side.Away));
            float[] times = shirt ? [0.6f, 1.0f, 1.4f, 1.6f, 1.9f, 2.6f] : [0.7f, 0.9f, 1.02f, 1.15f, 1.4f, 2.2f];
            for (var i = 0; i < 6; i++)
            {
                var view = new IncidentView(incident, SightLevel.Sharp, 45).At(page, i % 3 * 426, i / 3 * 340 + 36, 420, 330);
                view.FreezeAt(times[i]);
            }
            Ui.Text($"{truth.Id}   at {string.Join(", ", times)} s", 20).At(page, 10, 4, 900, 30);
            await Shot(truth.Id);
        }
    }

    private async Task Until(Func<bool> ready)
    {
        for (var i = 0; !ready(); i++)
        {
            if (i > 200) throw new TimeoutException("The next page never came.");
            await Wait(0.05);
        }
    }

    private async Task Wait(double seconds) => await ToSignal(GetTree().CreateTimer(seconds), SceneTreeTimer.SignalName.Timeout);

    private async Task Shot(string name)
    {
        for (var i = 0; i < 2; i++) await ToSignal(RenderingServer.Singleton, RenderingServerInstance.SignalName.FramePostDraw);
        GetViewport().GetTexture().GetImage().SavePng($"{_folder}/{_shots++:00}-{name}.png");
    }
}
