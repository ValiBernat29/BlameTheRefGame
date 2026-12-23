namespace BlameTheRef.ArtTest;

/// <summary>
/// Plays corners with real clicks and saves pictures. Run with:
/// godot --path ArtTest -- --autoplay=FOLDER [--seed=N] [--heat=N] [--corners=N] [--ahead=METRES] [--truth=ID] [--view=Sharp|Seen|Unseen]
/// </summary>
internal sealed partial class AutoPlay(Corner corner, Overlay overlay) : Node
{
    public static string? Argument(string name) => OS.GetCmdlineUserArgs()
        .Where(a => a.StartsWith($"--{name}=")).Select(a => a.Split('=', 2)[1]).FirstOrDefault();

    public static bool IsWanted => Argument("autoplay") is not null;

    private readonly string _folder = Argument("autoplay")!;
    private int _shots;

    public override async void _Ready()
    {
        try
        {
            for (var i = int.Parse(Argument("corners") ?? "1"); i > 0; i--) await PlayCorner(i > 1);
            GD.Print("AUTOPLAY OK");
            GetTree().Quit();
        }
        catch (Exception problem)
        {
            GD.PrintErr($"AUTOPLAY FAILED: {problem}");
            GetTree().Quit(1);
        }
    }

    private async Task PlayCorner(bool more)
    {
        await Wait(1.2);
        var match = corner.Match;
        var ahead = double.Parse(Argument("ahead") ?? "11");
        var start = match.Scene.RefereeStart;
        var trouble = match.Scene.Bodies.First(b => b.Tell is not null).Spot;
        var spot = Enumerable.Range(0, 20).Select(i => start + (trouble - start) * ((ahead - i * 0.5) / start.DistanceTo(trouble))).First(s => match.WhyNotStandAt(s) is null);
        if (Argument("view") is { } view && corner.StanceWith(Enum.Parse<SightLevel>(view)) is { } stance) (spot, trouble) = (stance.Position, stance.LookAt);
        await PointAt(PixelOf(spot));
        await Wait(0.5);
        await Shot("stand");
        await Click(PixelOf(spot));
        await PointAt(PixelOf(trouble));
        await Wait(0.4);
        await Shot("aim");
        await Click(PixelOf(trouble));
        await Until(() => corner.Step == Step.Watch);
        GD.Print($"seed {corner.Seed}: {corner.Incident.Truth.Id}, {match.SightLevel}");
        foreach (var wait in new[] { 0.7, 0.55, 0.3, 0.3, 0.5 }) { await Wait(wait); await Shot("watch"); }
        if (match.SightLevel == SightLevel.Sharp)
        {
            await Until(() => corner.SlowMotion || corner.Step == Step.Decide);
            foreach (var wait in new[] { 1.5, 0.6, 0.6 }) { await Wait(wait); await Shot("slow"); }
        }
        await Until(() => corner.Step == Step.Decide);
        await Wait(1.8);
        await Shot("decide");
        var truth = corner.Incident.Truth;
        if (match.SightLevel == SightLevel.Unseen) await Click(overlay.Card("Linesman").GetGlobalRect().GetCenter() - new Vector2(0, 30));
        if (truth.Restart == Restart.PlayOn) await ClickCard("PlayOn");
        else
        {
            await Click(corner.Camera.UnprojectPosition((truth.Restart == Restart.FoulByAttacker ? corner.AttackerHead : corner.DefenderHead) - new Vector3(0, 0.6f, 0)));
            if (corner.Blamed != truth.Restart) throw new InvalidOperationException($"Clicked for {truth.Restart} and got {corner.Blamed}.");
            await Wait(0.4);
            await Shot("blame");
            await ClickCard(truth.Card == Card.None ? "NoCard" : truth.Card.ToString());
        }
        await Until(() => corner.Result is not null);
        if (match.Report.Calls[0].Score < 1) throw new InvalidOperationException("The right call was scored as wrong.");
        await Wait(1.5);
        await Shot("card");
        await Until(() => corner.Step == Step.After);
        await Wait(0.6);
        await Shot("after");
        await ClickCard("Truth");
        await Until(() => corner.Step == Step.Truth);
        await Wait(3.6);
        await Shot("truth");
        if (!more)
        {
            foreach (var key in new[] { Key.Tab, Key.B })
                GetViewport().PushInput(new InputEventKey { Keycode = key, Pressed = true }, true);
            await Wait(1);
            await Shot("extras");
            return;
        }
        await ClickCard("Next");
        await Until(() => corner.Step == Step.Stand);
    }

    private Vector2 PixelOf(Spot spot) => corner.Camera.UnprojectPosition(new((float)spot.X, 0, (float)spot.Y));

    private Task ClickCard(string name) => Click(overlay.Card(name).GetGlobalTransform() * new Vector2(68, 60));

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

    private async Task Until(Func<bool> ready)
    {
        for (var frames = 0; !ready(); frames++)
        {
            if (frames > 3000) throw new TimeoutException($"Stuck at {corner.Step}.");
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        }
    }

    private async Task Wait(double seconds) => await ToSignal(GetTree().CreateTimer(seconds), SceneTreeTimer.SignalName.Timeout);

    private async Task Shot(string name)
    {
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        GetViewport().GetTexture().GetImage().SavePng($"{_folder}/{_shots++:00}-{name}.png");
    }
}
