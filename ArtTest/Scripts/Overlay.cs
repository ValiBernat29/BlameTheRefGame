namespace BlameTheRef.ArtTest;

/// <summary>What little is written on top of the pitch: scraps of paper, a hand of cards, one meter.</summary>
internal sealed partial class Overlay(Corner corner) : Control
{
    private static readonly Font Marker = GD.Load<Font>("res://Fonts/PermanentMarker.woff2");
    private static readonly Color Ink = new("#120f1c"), Paper = new("#fbf0d6"), Yellow = new("#ffd21a"), Red = new("#e0263c");
    private readonly List<Button> _cards = [];
    private Panel? _tuning;
    private Label? _speed;

    public Restart? Hovered { get; set; }

    /// <summary>The cards on offer, by name, for the automatic player.</summary>
    public Button Card(string name) => _cards.Single(c => c.Name == name);

    public override void _Ready() => MouseFilter = MouseFilterEnum.Ignore;

    public void Refresh()
    {
        foreach (var card in _cards) { RemoveChild(card); card.QueueFree(); }
        _cards.Clear();
        if (!IsInsideTree()) return;
        if (corner.Step == Step.Decide)
        {
            if (corner.Blamed is { } restart)
            {
                Deal("NoCard", "JUST THE\nFOUL", Paper, new(restart));
                Deal("Yellow", "YELLOW", Yellow, new(restart, Rules.Card.Yellow));
                Deal("Red", "RED", Red, new(restart, Rules.Card.Red));
            }
            else
            {
                Deal("PlayOn", "PLAY ON", new("#52cda0"), new(Restart.PlayOn));
                if (corner.Linesman is null) Deal("Linesman", "ASK THE\nLINESMAN", new("#ff8440"), null, corner.AskLinesman, "+3 Heat");
            }
        }
        if (corner.Step == Step.After) Deal("Truth", "WHAT REALLY\nHAPPENED?", Paper, null, corner.ShowTruth);
        if (corner.Step is Step.After or Step.Truth) Deal("Next", corner.Authority == 0 ? "START\nAGAIN" : "NEXT\nCORNER", Yellow, null, corner.NextCorner);
        Fan();
    }

    private void Deal(string name, string text, Color colour, Decision? decision, Action? action = null, string note = "")
    {
        if (decision is { } d)
        {
            var cost = corner.Match.Preview(d, Delivery.Plain).IfRight;
            note = $"Authority {Ui.Signed(cost.Authority)}\nHeat {Ui.Signed(cost.Heat)}";
            action = () => corner.Decide(d);
        }
        var card = new Button { Name = name, Size = new(136, 176), PivotOffset = new(68, 176), FocusMode = FocusModeEnum.None };
        var ink = colour == Red ? Paper : Ink;
        foreach (var state in new[] { "normal", "hover", "pressed" })
        {
            var box = Ui.Box(colour, Ink, 4, 10);
            box.SetExpandMarginAll(0);
            (box.ShadowColor, box.ShadowSize) = (Paper, state == "normal" ? 3 : 6);
            card.AddThemeStyleboxOverride(state, box);
        }
        AddChild(card);
        Label Write(string words, int size, float y, float height)
        {
            var label = Ui.Text(words, size, ink, align: HorizontalAlignment.Center).At(card, 0, y, 136, height);
            label.AddThemeFontOverride("font", Marker);
            label.AddThemeConstantOverride("line_spacing", -4);
            label.VerticalAlignment = VerticalAlignment.Center;
            return label;
        }
        Write(text, text.Contains("REALLY") ? 18 : 22, 12, 88);
        Write(note, 14, 108, 56);
        card.Pressed += () => Callable.From(action!).CallDeferred();
        _cards.Add(card);
    }

    private void Fan()
    {
        for (var i = 0; i < _cards.Count; i++)
        {
            var (card, off) = (_cards[i], i - (_cards.Count - 1) / 2f);
            var place = new Vector2(Size.X / 2 - 68 + off * 128, Size.Y - 174 + Mathf.Abs(off) * 10);
            (card.Position, card.RotationDegrees) = (place, off * 5);
            card.MouseEntered += () => Move(place + new Vector2(0, -34));
            card.MouseExited += () => Move(place);
            void Move(Vector2 to) => card.CreateTween().SetTrans(Tween.TransitionType.Back).SetEase(Tween.EaseType.Out).TweenProperty(card, "position", to, 0.18);
        }
    }

    // ---------------------------------------------------------------- Drawing

    private Vector2 Pixel(Vector3 at) => corner.Camera.UnprojectPosition(at);

    private float WidthOf(string text, int size) => Marker.GetStringSize(text, HorizontalAlignment.Left, -1, size).X;

    /// <summary>Words on a torn, slightly crooked scrap of paper.</summary>
    private Rect2 Scrap(string text, Vector2 centre, int size = 18, Color? colour = null, float tilt = -0.02f)
    {
        var half = new Vector2(WidthOf(text, size) / 2 + 12, size * 0.5f + 8);
        centre = new(Mathf.Clamp(centre.X, half.X + 8, Size.X - half.X - 8), Mathf.Clamp(centre.Y, half.Y + 8, Size.Y - half.Y - 8));
        DrawSetTransform(centre, tilt);
        Vector2[] torn = [new(-half.X, -half.Y + 2), new(-half.X * 0.3f, -half.Y - 1), new(half.X - 2, -half.Y), new(half.X + 2, half.Y * 0.2f), new(half.X - 1, half.Y), new(-half.X * 0.1f, half.Y + 2), new(-half.X + 3, half.Y - 1)];
        DrawColoredPolygon(torn, colour ?? Paper);
        DrawPolyline([.. torn, torn[0]], Ink, 2.5f, true);
        DrawString(Marker, new(-half.X + 12, size * 0.36f), text, HorizontalAlignment.Left, -1, size, colour == Red || colour == Ink ? Paper : Ink);
        DrawSetTransform(Vector2.Zero);
        return new(centre - half, half * 2);
    }

    private void Written(string text, Vector2 at, int size, Color colour)
    {
        DrawStringOutline(Marker, at, text, HorizontalAlignment.Left, -1, size, 10, Ink);
        DrawString(Marker, at, text, HorizontalAlignment.Left, -1, size, colour);
    }

    public override void _Draw()
    {
        if (_speed is not null) _speed.Text = $"{Engine.GetFramesPerSecond():0} frames a second";
        DrawAuthority();
        switch (corner.Step)
        {
            case Step.Stand or Step.Aim: DrawChoosing(); break;
            case Step.Kick or Step.Watch: DrawWatching(); break;
            case Step.Decide: DrawBlame(); break;
            case Step.Card or Step.After: DrawReaction(); break;
            case Step.Truth: DrawTruth(); break;
        }
        if (corner.Impact is { } hit) DrawBurst(Pixel(hit.At), hit.Age);
    }

    private void DrawAuthority()
    {
        Written("AUTHORITY", new(22, 34), 18, Paper);
        DrawRect(new(22, 44, 204, 18), Ink);
        DrawRect(new(24, 46, 2f * corner.Authority, 14), Paper);
        for (var x = 0; x < corner.Authority * 2 - 6; x += 9) DrawLine(new(26 + x, 60), new(31 + x, 46), Ink with { A = 0.35f }, 1.5f, true);
        DrawPolyline([new(20, 43), new(228, 41), new(227, 64), new(21, 63), new(20, 43)], Paper, 2, true);
    }

    private void DrawChoosing()
    {
        Rect2? last = null;
        foreach (var (head, text) in corner.Tells.OrderByDescending(t => t.Head.Z))
        {
            var at = Pixel(head) + new Vector2(0, -34);
            if (last is { } other && new Rect2(at - new Vector2(110, 16), new(220, 32)).Intersects(other)) at.Y = other.Position.Y - 22;
            DrawLine(Pixel(head) - new Vector2(0, 4), at, Paper, 2.5f, true);
            last = Scrap(text, at, 14);
        }
        var (from, to) = (Pixel(corner.Start), Pixel(corner.RefereeFeet));
        if (from.DistanceTo(to) > 24)
        {
            DrawDashedLine(from, to, Yellow, 3, 12);
            DrawArc(from, 9, 0, Mathf.Tau, 20, Yellow, 2.5f, true);
        }
        var hint = corner.Blocked
            ?? (corner.Step == Step.Aim ? "Now click where to look" : corner.Legs switch { 0 => "Stand here: free", 1 => "Stand here: 1 Leg", var n => $"Stand here: {n} Legs" });
        Scrap(hint, to + new Vector2(0, 30), 17, corner.Blocked is null ? Yellow : Red, 0.015f);
        Scrap(corner.Match.Scene.Attackers == Side.Home ? "Corner to Grimble Town" : "Corner to Port Addle Athletic", new(Size.X / 2, 32), 20, corner.Match.Scene.Attackers == Side.Home ? new("#ff5a3c") : new("#3fb6ff"));
    }

    private void DrawWatching()
    {
        if (corner.SlowMotion) Scrap("Sharp view: once more, slowly", new(Size.X / 2, 34), 18, Yellow);
        else if (corner.Step == Step.Watch && corner.Match.SightLevel == SightLevel.Unseen) Scrap("Somebody's back is in the way", new(Size.X / 2, 34), 18, Ink);
    }

    private void DrawBlame()
    {
        foreach (var (head, name, restart, side) in new[]
        {
            (corner.AttackerHead, corner.Incident.Attacker.Name, Restart.FoulByAttacker, corner.Incident.Attacker.Side),
            (corner.DefenderHead, corner.Incident.Defender.Name, Restart.FoulByDefender, corner.Incident.Defender.Side),
        })
        {
            var chosen = corner.Blamed == restart;
            var at = Pixel(head) - new Vector2(0, chosen || Hovered == restart ? 40 : 26);
            Scrap(chosen ? $"{name}!" : name, at, chosen || Hovered == restart ? 24 : 17, chosen || Hovered == restart ? Yellow : side == Side.Home ? new("#ff5a3c") : new("#3fb6ff"), restart == Restart.FoulByAttacker ? -0.04f : 0.04f);
        }
        Scrap(corner.Blamed switch
        {
            Restart.FoulByDefender => $"Penalty. {corner.Incident.Defender.Name} is to blame. How bad was it?",
            Restart.FoulByAttacker => $"Free kick out. {corner.Incident.Attacker.Name} is to blame. How bad was it?",
            _ => "Click whoever is to blame, or play on",
        }, new(Size.X / 2, 34), 20);
        if (corner.Linesman is { } says) Scrap($"Linesman: \"{says}. I think.\"", new(Size.X / 2, 76), 16, new("#ff8440"), 0.015f);
    }

    private void DrawReaction()
    {
        if (corner.Result is not { } result) return;
        var home = corner.Incident.Situation.GoesAgainst(Restart.FoulByDefender) == Side.Home;
        if (corner.Match.Report.Calls[0].Decision.Restart is Restart.PlayOn or Restart.FoulByAttacker) home = !home;
        Scrap(Words.Reaction(result, home, corner.Seed), new(Size.X / 2, 34), 18);
        if (corner.Step == Step.After) Scrap($"Authority {Ui.Signed(result.Effect.Authority)}    Heat {Ui.Signed(result.Effect.Heat)}", new(Size.X / 2, 76), 18, Ink, 0.015f);
    }

    private void DrawTruth()
    {
        var call = corner.Match.Report.Calls[0];
        Scrap(Words.Truth(corner.Incident), new(Size.X / 2, 34), 20);
        Scrap(call.Score >= 1 ? "You were right" : call.Score > 0 ? "You were half right" : "You were wrong", new(Size.X / 2, 80), 24, call.Score >= 1 ? new("#52cda0") : Red, 0.02f);
    }

    private void DrawBurst(Vector2 at, float age)
    {
        var grow = 1 - Mathf.Exp(-age * 18);
        for (var i = 0; i < 11; i++)
        {
            var way = Vector2.FromAngle(i * Mathf.Tau / 11 + 0.2f * Mathf.Sin(i * 5));
            var length = (26 + 16 * Mathf.Sin(i * 3.7f)) * grow;
            DrawLine(at + way * 20 * grow, at + way * (20 * grow + length), Ink, 8, true);
            DrawLine(at + way * 20 * grow, at + way * (20 * grow + length), Paper, 4, true);
        }
    }

    // ---------------------------------------------------------------- The tuning panel, on Tab

    public void ToggleTuning()
    {
        if (_tuning is not null) { _tuning.QueueFree(); (_tuning, _speed) = (null, null); return; }
        _tuning = Ui.Panel(Ink, Paper).At(this, Size.X - 316, 16, 300, 452);
        _speed = Ui.Text("", 15, Yellow).At(_tuning, 14, 10, 270, 24);
        var y = 40f;
        void Slide(string name, float max, float now, Action<float> change)
        {
            Ui.Text(name, 14).At(_tuning!, 14, y, 130, 24);
            var slider = new HSlider { MaxValue = max, Step = max / 100, Value = now, FocusMode = FocusModeEnum.None }.At(_tuning!, 146, y, 138, 24);
            slider.ValueChanged += value => change((float)value);
            y += 36;
        }
        void Drawn(string name, string parameter, float max)
        {
            var now = corner.Ink.GetShaderParameter(parameter);
            Slide(name, max, now.VariantType == Variant.Type.Nil ? 1 : now.AsSingle(), v => corner.Ink.SetShaderParameter(parameter, v));
        }
        Slide("Heat", 100, corner.Heat, v => corner.SetHeat((int)v));
        Slide("Redraws a second", 30, corner.RedrawsPerSecond, v => corner.RedrawsPerSecond = Mathf.Max(1, v));
        Drawn("Wobble", "wobble", 3);
        Drawn("Pen", "pen", 3);
        Drawn("Pale edge", "pale", 2);
        Drawn("Hatching", "hatching", 1);
        Drawn("Colour slip", "slip", 4);
        Drawn("Paper grain", "grain", 3);
        Drawn("Dot size", "dots", 1.5f);
        Drawn("Hatch on body", "body_fixed", 1);
        Ui.Text("B: Big Call look.  F11: full screen.", 13, Palette.Faint).At(_tuning, 14, y + 6, 280, 24);
    }
}
