namespace BlameTheRef.Game;

/// <summary>What little is written on top of the pitch: scraps of paper, a hand of cards, one meter.</summary>
internal sealed partial class Overlay(Main main) : Control
{
    private const float CardWidth = 136, CardHeight = 208;
    private static readonly Color Ink = Palette.Ink, Paper = Palette.Paper, Yellow = Palette.Yellow, Red = Palette.Red;
    private readonly List<Button> _cards = [];
    private readonly List<Control> _sheets = [];
    private Panel? _tuning;
    private Label? _speed;
    private bool _explaining;

    public Restart? Hovered { get; set; }

    /// <summary>What the call under the mouse would do, if that is certain.</summary>
    public Effect? Considering { get; private set; }

    /// <summary>The match number on the title page.</summary>
    public LineEdit? Number { get; private set; }

    /// <summary>A card on offer, by name, for the automatic player.</summary>
    public Button? Find(string name) => _cards.FirstOrDefault(c => c.Name == name);

    private Stage Stage => main.Stage;

    public override void _Ready() => MouseFilter = MouseFilterEnum.Ignore;

    // ---------------------------------------------------------------- Cards

    /// <summary>Puts out the cards that go with this moment. Any that weren't there already slide in.</summary>
    public void Refresh()
    {
        var before = _cards.Select(c => c.Name.ToString()).ToHashSet();
        foreach (var old in _cards.Concat(_sheets)) { RemoveChild(old); old.QueueFree(); }
        _cards.Clear();
        _sheets.Clear();
        (Number, Considering) = (null, null);
        if (main.Step != Step.Decide) Hovered = null;
        switch (main.Step)
        {
            case Step.Title: DealTitle(); break;
            case Step.Decide: DealTools(); DealCalls(); break;
            case Step.After: Fan(Size.X / 2, [Deal("Next", main.Match.IsOver ? "FULL\nTIME" : "CARRY\nON", Yellow, main.CarryOn)]); break;
            case Step.Report: DealReport(); break;
            case Step.Truth: Fan(Size.X / 2, [Deal("Report", "BACK TO\nTHE REPORT", Yellow, main.BackToReport)]); break;
        }
        foreach (var (card, i) in _cards.Where(c => !before.Contains(c.Name)).Select((c, i) => (c, i)))
        {
            var place = card.Position;
            card.Position = place + new Vector2(0, 220);
            card.CreateTween().SetTrans(Tween.TransitionType.Back).SetEase(Tween.EaseType.Out).TweenProperty(card, "position", place, 0.32).SetDelay(i * 0.04);
        }
    }

    private Button Deal(string name, string text, Color colour, Action action, string note = "", string? whyNot = null, Effect? effect = null)
    {
        var card = new Button { Name = name, Size = new(CardWidth, CardHeight), PivotOffset = new(CardWidth / 2, CardHeight), FocusMode = FocusModeEnum.None, Disabled = whyNot is not null };
        var fill = whyNot is null ? colour : colour.Lerp(new("#3a3450"), 0.72f);
        var ink = colour == Red || colour == Ink || whyNot is not null ? Paper : Ink;
        foreach (var state in new[] { "normal", "hover", "pressed", "disabled" })
        {
            var box = Ui.Box(fill, colour == Ink ? Yellow : Ink, 4, 10);
            (box.ShadowColor, box.ShadowSize) = (whyNot is null ? Paper : Palette.Faint, state is "hover" or "pressed" ? 6 : 3);
            card.AddThemeStyleboxOverride(state, box);
        }
        AddChild(card);
        var lines = name.StartsWith("Tool") || text.Split('\n').Max(l => WidthOf(l, 22)) > CardWidth - 14 ? 17 : 22;
        var title = Ui.Pen(text, lines, colour == Ink ? Yellow : ink, HorizontalAlignment.Center).At(card, 0, text.Count(c => c == '\n') > 1 || name.StartsWith("Tool") ? 24 : 10, CardWidth, 66);
        title.VerticalAlignment = VerticalAlignment.Center;
        Ui.Text(whyNot ?? note, 13, ink, wrap: true, align: HorizontalAlignment.Center).At(card, 7, 88, CardWidth - 14, CardHeight - 94);
        card.Pressed += () => Callable.From(action).CallDeferred();
        if (whyNot is null)
        {
            card.MouseEntered += () => Considering = effect;
            card.MouseExited += () => Considering = null;
        }
        _cards.Add(card);
        return card;
    }

    /// <summary>Lays cards out like a hand held at the bottom of the screen.</summary>
    private void Fan(float centre, IReadOnlyList<Button> cards, float spacing = 128, Func<int, bool>? raised = null)
    {
        for (var i = 0; i < cards.Count; i++)
        {
            var (card, off) = (cards[i], i - (cards.Count - 1) / 2f);
            var place = new Vector2(centre - CardWidth / 2 + off * spacing, Size.Y - CardHeight + 6 + Mathf.Abs(off) * 6 - (raised?.Invoke(i) == true ? 42 : 0));
            (card.Position, card.RotationDegrees) = (place, off * 3.5f);
            if (card.Disabled) continue;
            card.MouseEntered += () => { card.ZIndex = 1; Move(place + new Vector2(0, -22)); };
            card.MouseExited += () => { card.ZIndex = 0; Move(place); };
            void Move(Vector2 to) => card.CreateTween().SetTrans(Tween.TransitionType.Back).SetEase(Tween.EaseType.Out).TweenProperty(card, "position", to, 0.15);
        }
    }

    private static string TwoLines(string name)
    {
        var middle = Enumerable.Range(0, name.Length).Where(i => name[i] == ' ').MinBy(i => Math.Abs(i - name.Length / 2));
        return name[..middle] + "\n" + name[(middle + 1)..];
    }

    private void DealTools()
    {
        var hand = main.Match.Hand;
        var cards = new List<Button>();
        for (var i = 0; i < hand.Count; i++)
        {
            var (index, tool) = (i, hand[i]);
            var up = main.BigCall || main.Raised.Contains(i);
            var others = main.Raised.Where(r => r != index).Sum(r => hand[r].Nerve);
            var whyNot = main.BigCall || up || others + tool.Nerve <= main.Match.Nerve ? null : "You don't have the Nerve.";
            var card = Deal($"Tool{i}", TwoLines(tool.Name), up ? Yellow : Paper, () => { if (!main.BigCall) main.ToggleTool(index); }, Words.Tool(tool.Id), whyNot);
            var nerve = Ui.Pen(tool.Nerve.ToString(), 18, Ink, HorizontalAlignment.Center).At(card, 8, 6, 24, 24);
            nerve.AddThemeStyleboxOverride("normal", Ui.Box(up ? Paper : Yellow, Ink, 2, 12));
            if (!main.BigCall && !up)
            {
                var kept = main.Kept == i;
                var keep = new Button { Name = $"Keep{i}", Text = kept ? "KEPT" : "KEEP", FocusMode = FocusModeEnum.None, TooltipText = "Hold this one back for the next incident" }.At(card, 35, 7, 42, 21); // On the left, where the next card doesn't cover it.
                foreach (var state in new[] { "normal", "hover", "pressed" }) keep.AddThemeStyleboxOverride(state, Ui.Box(kept ? Ink : state == "hover" ? Yellow : Paper, Ink, 2));
                foreach (var state in new[] { "font_color", "font_hover_color", "font_pressed_color" }) keep.AddThemeColorOverride(state, kept ? Yellow : Ink);
                keep.AddThemeFontSizeOverride("font_size", 12);
                keep.Pressed += () => Callable.From(() => main.ToggleKeep(index)).CallDeferred();
            }
            cards.Add(card);
        }
        Fan(hand.Count > 3 ? 262 : 216, cards, Mathf.Min(130, 358f / Mathf.Max(1, hand.Count - 1)), i => main.BigCall || main.Raised.Contains(i));

        var all = new Delivery(hand.Select(t => t.Id).ToList(), BigCall: true);
        var problem = main.BigCall ? null : main.Match.WhyNot(new(Restart.FoulByDefender, Card.Red), all);
        Fan(Size.X - 92, [Deal("Big", main.BigCall ? "BIG CALL\nIS ON" : "BIG\nCALL", Ink, main.ToggleBigCall,
            main.BigCall ? "Glory if you're right. Disaster if you're not." : $"Your whole hand, for {main.Match.CostOf(all)} Nerve. Once a match.", problem)]);
    }

    private void DealCalls()
    {
        var incident = main.Now.Incident!;
        var allowed = main.Data.Calls.DecisionsFor(incident.Situation).ToList();
        var cards = new List<Button>();
        if (main.Blamed is { } restart)
        {
            var plain = restart == Restart.Advantage ? "ADVANTAGE,\nNO CARD" : "JUST THE\nFOUL";
            foreach (var decision in allowed.Where(d => d.Restart == restart))
                cards.Add(Call(decision.Card switch { Card.None => "NoCard", var c => c.ToString() }, decision.Card switch { Card.None => plain, Card.Yellow => "YELLOW", _ => "RED" },
                    decision.Card switch { Card.None => Paper, Card.Yellow => Yellow, _ => Red }, decision));
            cards.Add(Deal("Back", "WAIT,\nNO", Palette.Faint, () => main.Blame(null), "Change your mind"));
        }
        else
        {
            cards.Add(Call("PlayOn", "PLAY ON", Palette.Green, new(Restart.PlayOn)));
            if (allowed.Any(d => d.Restart == Restart.Advantage))
                cards.Add(Deal("Advantage", "ADVANTAGE", Paper, () => main.Blame(Restart.Advantage),
                    incident.Situation.AdvantageOn ? $"Foul by {incident.Defender.Name}, but a team-mate is clear" : $"Foul by {incident.Defender.Name}, but let it run. Nobody is clear"));
            if (main.LinesmanSays is null) cards.Add(Deal("Linesman", "ASK THE\nLINESMAN", Palette.Orange, main.AskLinesman, $"{Ui.Signed(main.Data.Match.Linesman.Heat)} Heat. Right {main.Data.Match.Linesman.RightPercent}% of the time"));
        }
        Fan(Size.X * 0.61f, cards);
    }

    /// <summary>A card that makes the call. It shows what the rules say it will cost.</summary>
    private Button Call(string name, string text, Color colour, Decision decision)
    {
        if (main.Match.WhyNot(decision, main.Delivery) is { } reason) return Deal(name, text, colour, () => { }, whyNot: reason);
        var (right, wrong) = main.Match.Preview(decision, main.Delivery);
        string Cost(Effect e) => $"Authority {Ui.Signed(e.Authority)}\nHeat {Ui.Signed(e.Heat)}";
        var note = right == wrong ? Cost(right) + (main.Match.Heat + right.Heat >= main.Data.Match.Flashpoint.AtHeat ? "\nIT BOILS OVER" : "")
            : $"RIGHT: Auth {Ui.Signed(right.Authority)}\nHeat {Ui.Signed(right.Heat)}\nWRONG: Auth {Ui.Signed(wrong.Authority)}\nHeat {Ui.Signed(wrong.Heat)}";
        return Deal(name, text, colour, () => main.Decide(decision), note, effect: right == wrong ? right : null);
    }

    // ---------------------------------------------------------------- Pages of paper

    private Panel Sheet(float x, float y, float w, float h, float tilt, Color? colour = null)
    {
        var sheet = Ui.Sheet(colour ?? Paper, Ink).At(this, x, y, w, h);
        (sheet.PivotOffset, sheet.RotationDegrees) = (new(w / 2, h / 2), tilt);
        _sheets.Add(sheet);
        return sheet;
    }

    private void DealTitle()
    {
        if (_explaining)
        {
            var how = Sheet(Size.X - 510, 26, 480, 522, 0.8f);
            Ui.Pen("HOW IT WORKS", 24, Ink).At(how, 24, 14, 420, 34);
            Ui.Text($"{main.Data.Match.Moments.Count} incidents. Watch each one, then click whoever is to blame, or wave play on.\n\n"
                + "At corners, choose where to stand and where to look. Bodies block your view. Moving costs Legs.\n\n"
                + $"Every call costs Authority and raises Heat. You'll see the Heat in the pitch. Authority 0 ends the match. Heat {main.Data.Match.Flashpoint.AtHeat} boils over and costs you {-main.Data.Match.Flashpoint.Authority} Authority.\n\n"
                + "Tools soften the blow and cost Nerve. Raise them before you make the call. Playing none earns more Nerve, and so does showing a card.\n\n"
                + "Once a match, make a BIG CALL: glory if you're right, disaster if you're not.\n\n"
                + "Nobody tells you whether you were right until full time.", 15, Ink, wrap: true).At(how, 24, 54, 432, 440);
        }
        else
            foreach (var (side, i) in new[] { (Side.Home, 0), (Side.Away, 1) })
            {
                var team = main.Data.Teams.Of(side);
                var sheet = Sheet(Size.X - 400, 56 + i * 212, 350, 192, i == 0 ? 1.4f : -1.1f);
                var band = Ui.Sheet(Palette.Kit(side), Ink).At(sheet, 0, 0, 350, 42);
                Ui.Pen(team.Name, 21, Ink).At(band, 14, 6, 330, 30);
                Ui.Text(string.Join("\n\n", team.Notes), 15, Ink, wrap: true).At(sheet, 16, 52, 320, 120);
            }

        var ticket = Sheet(46, Size.Y - 132, 214, 98, -1.5f);
        Ui.Pen("MATCH NUMBER", 15, Ink).At(ticket, 14, 6, 190, 22);
        Number = new LineEdit { Text = main.Seed.ToString(), MaxLength = 9 }.At(ticket, 12, 30, 190, 36);
        Number.AddThemeFontOverride("font", Ui.Marker);
        Number.AddThemeFontSizeOverride("font_size", 20);
        Number.AddThemeColorOverride("font_color", Ink);
        Number.AddThemeColorOverride("caret_color", Ink);
        foreach (var state in new[] { "normal", "focus" }) Number.AddThemeStyleboxOverride(state, Ui.Box(new("#e8d9b4"), Ink, 2));
        Number.TextSubmitted += _ => Start();
        Ui.Text("Same number, same match", 13, Ink).At(ticket, 14, 70, 190, 20);
        void Start() => main.KickOff(ulong.TryParse(Number!.Text, out var seed) ? seed : main.Seed);
        Fan(Size.X / 2, [
            Deal("How", _explaining ? "THE\nTEAMS" : "HOW IT\nWORKS", Paper, () => { _explaining = !_explaining; Refresh(); }),
            Deal("Kick", "KICK\nOFF", Yellow, Start),
            Deal("Extra", main.ExtraTools ? "EXTRA\nTOOLS: ON" : "EXTRA\nTOOLS: OFF", Palette.Orange, main.ToggleExtraTools, main.ExtraTools ? "All 12 tools" : "Brenda's usual 8"),
        ]);
    }

    private void DealReport()
    {
        var report = main.Match.Report;
        var (title, text) = Words.Verdict(report.Verdict);
        var good = report.Verdict == Verdict.Respected;
        var sheet = Sheet(Size.X - 868, 28, 836, 640, 0.6f);
        Ui.Pen(title, 40, good ? new("#1c8573") : Red).At(sheet, 28, 8, 780, 56);
        Ui.Text(text, 16, Ink, wrap: true).At(sheet, 30, 66, 500, 50);
        Ui.Pen($"Accuracy {Ui.Percent(report.Accuracy)}\nAuthority {report.Authority}", 22, Ink, HorizontalAlignment.Right).At(sheet, 540, 60, 268, 60);
        Ui.Text("THE ASSESSOR'S REPORT. Click a call to see what really happened.", 13, new("#5a5068")).At(sheet, 30, 124, 700, 20);
        for (var i = 0; i < report.Calls.Count; i++)
        {
            var (index, call) = (i, report.Calls[i]);
            var row = new Button { Name = $"Row{i}", FocusMode = FocusModeEnum.None }.At(sheet, 22, 148 + i * 59, 792, 55);
            foreach (var state in new[] { "normal", "hover", "pressed" }) row.AddThemeStyleboxOverride(state, Ui.Box(state == "normal" ? new("#efe0bd") : Yellow, Ink, 2));
            row.Pressed += () => Callable.From(() => main.Review(index)).CallDeferred();
            var (mark, colour) = call.Score switch { >= 1 => ("RIGHT", new Color("#12665f")), > 0 => ("HALF", new Color("#a65a00")), _ => ("WRONG", Red) };
            Ui.Pen($"{Minute(i)}'", 18, Ink).At(row, 12, 14, 50, 26);
            Ui.Pen(mark, 18, colour).At(row, 62, 14, 84, 26);
            Ui.Text($"You gave: {Words.Call(call.Decision, call.Incident)}. {call.Sight switch { SightLevel.Sharp => "(sharp view)", SightLevel.Seen => "(in view)", _ => "(unseen)" }}", 14, Ink).At(row, 152, 6, 630, 22);
            Ui.Text(Words.Truth(call.Incident), 14, new("#5a5068")).At(row, 152, 28, 630, 22);
        }
        Fan(206, [Deal("Again", "SAME\nMATCH", Paper, () => main.KickOff(main.Seed), $"Number {main.Seed}"), Deal("New", "NEW\nMATCH", Yellow, main.NewMatch)]);
    }

    private int Minute(int number) => ((number + 1) * 90 - 40) / main.Data.Match.Moments.Count;

    // ---------------------------------------------------------------- Drawing

    private static float WidthOf(string text, int size) => Ui.Marker.GetStringSize(text, HorizontalAlignment.Left, -1, size).X;

    /// <summary>Words on a torn, slightly crooked scrap of paper.</summary>
    private Rect2 Scrap(string text, Vector2 centre, int size = 18, Color? colour = null, float tilt = -0.02f)
    {
        var half = new Vector2(WidthOf(text, size) / 2 + 12, size * 0.5f + 8);
        centre = new(Mathf.Clamp(centre.X, half.X + 8, Mathf.Max(half.X + 8, Size.X - half.X - 8)), Mathf.Clamp(centre.Y, half.Y + 8, Size.Y - half.Y - 8));
        DrawSetTransform(centre, tilt);
        Vector2[] torn = [new(-half.X, -half.Y + 2), new(-half.X * 0.3f, -half.Y - 1), new(half.X - 2, -half.Y), new(half.X + 2, half.Y * 0.2f), new(half.X - 1, half.Y), new(-half.X * 0.1f, half.Y + 2), new(-half.X + 3, half.Y - 1)];
        DrawColoredPolygon(torn, colour ?? Paper);
        DrawPolyline([.. torn, torn[0]], colour == Ink ? Paper : Ink, 2.5f, true);
        DrawString(Ui.Marker, new(-half.X + 12, size * 0.36f), text, HorizontalAlignment.Left, -1, size, colour == Red || colour == Ink ? Paper : Ink);
        DrawSetTransform(Vector2.Zero);
        return new(centre - half, half * 2);
    }

    private void Written(string text, Vector2 at, int size, Color colour, int outline = 10)
    {
        DrawStringOutline(Ui.Marker, at, text, HorizontalAlignment.Left, -1, size, outline, Ink);
        DrawString(Ui.Marker, at, text, HorizontalAlignment.Left, -1, size, colour);
    }

    private void Headline(string text, Color? colour = null) => Scrap(text, new(Size.X / 2, 34), 20, colour);
    private void Below(string text, int line, Color? colour = null) => Scrap(text, new(Size.X / 2, 34 + line * 42), 17, colour, line % 2 == 0 ? -0.012f : 0.015f);

    public override void _Draw()
    {
        if (_speed is not null) _speed.Text = $"{Engine.GetFramesPerSecond():0} frames a second";
        if (main.Step is not (Step.Title or Step.Report or Step.Truth)) DrawMeters();
        switch (main.Step)
        {
            case Step.Title: DrawTitle(); break;
            case Step.Run: Headline(main.Now.Incident!.Situation.InBox ? "Trouble in the box" : "Open play"); break;
            case Step.Stand or Step.Aim: DrawChoosing(); break;
            case Step.Kick or Step.Watch: DrawWatching(); break;
            case Step.Decide: DrawBlame(); break;
            case Step.Replay: Headline("The stadium screen is showing the replay", Ink); break;
            case Step.Card or Step.After: DrawReaction(); break;
            case Step.Truth: DrawTruth(); break;
        }
        if (Stage.Impact is { } hit) DrawBurst(Stage.Pixel(hit.At), hit.Age);
    }

    private void DrawTitle()
    {
        DrawSetTransform(new(46, 150), -0.045f);
        Written("BLAME", new(0, 0), 104, Paper, 26);
        Written("THE REF", new(14, 98), 104, Yellow, 26);
        DrawSetTransform(Vector2.Zero);
        Scrap($"{main.Data.Referee.Name}, retired PE teacher, has the whistle", new(270, 296), 17);
    }

    private void DrawMeters()
    {
        var cost = main.Step == Step.Decide ? Considering?.Authority ?? 0 : 0;
        Written("AUTHORITY", new(22, 32), 17, Paper);
        DrawRect(new(22, 40, 204, 18), Ink);
        var scale = 200f / main.Data.Referee.Authority;
        var after = Mathf.Clamp(main.Authority + cost, 0, main.Data.Referee.Authority);
        DrawRect(new(24, 42, scale * main.Authority, 14), cost < 0 ? Red : Paper);
        DrawRect(new(24, 42, scale * Mathf.Min(after, main.Authority), 14), Paper);
        if (cost > 0) DrawRect(new(24 + scale * main.Authority, 42, scale * (after - main.Authority), 14), Palette.Green);
        for (var x = 0f; x < scale * Mathf.Min(after, main.Authority) - 6; x += 9) DrawLine(new(26 + x, 56), new(31 + x, 42), Ink with { A = 0.35f }, 1.5f, true);
        DrawPolyline([new(20, 39), new(228, 37), new(227, 60), new(21, 59), new(20, 39)], Paper, 2, true);

        var spent = main.Step == Step.Decide ? main.Match.CostOf(main.Delivery) : 0;
        DrawPips("NERVE", 84, main.Nerve, main.Data.Match.Nerve.Max, spent, Yellow);
        if (main.Step is Step.Stand or Step.Aim) DrawPips("LEGS", 108, main.LegsLeft, main.Data.Match.Legs.Start, main.Blocked is null ? main.LegsNeeded : 0, Paper);

        var total = main.Data.Match.Moments.Count;
        var clock = $"{Minute(main.Now.Number)}'";
        Written(clock, new(Size.X - 24 - WidthOf(clock, 34), 44), 34, Paper);
        for (var i = 0; i < total; i++)
        {
            var at = new Vector2(Size.X - 30 - (total - 1 - i) * 17, 62);
            DrawCircle(at, 6.5f, Ink, true, -1, true);
            DrawCircle(at, 4.5f, i < main.Now.Number ? Yellow : i == main.Now.Number ? Paper : new("#4a4460"), true, -1, true);
        }
    }

    private void DrawPips(string name, float y, int have, int max, int spending, Color colour)
    {
        Written(name, new(22, y), 14, Paper, 8);
        for (var i = 0; i < max; i++)
        {
            var at = new Vector2(88 + i * 14.5f, y - 5);
            DrawCircle(at, 6.5f, Ink, true, -1, true);
            if (i < have - spending) DrawCircle(at, 4.8f, colour, true, -1, true);
            else if (i < have) DrawArc(at, 4, 0, Mathf.Tau, 16, Red, 2, true);
        }
    }

    private void DrawChoosing()
    {
        Rect2? last = null;
        foreach (var (head, text) in Stage.Tells.OrderByDescending(t => t.Head.Z))
        {
            var at = Stage.Pixel(head) + new Vector2(0, -34);
            if (last is { } other && new Rect2(at - new Vector2(110, 16), new(220, 32)).Intersects(other)) at.Y = other.Position.Y - 22;
            DrawLine(Stage.Pixel(head) - new Vector2(0, 4), at, Paper, 2.5f, true);
            last = Scrap(text, at, 14);
        }
        var (from, to) = (Stage.Pixel(main.Now.Scene.RefereeStart), Stage.Pixel(Stage.RefereeAt));
        if (from.DistanceTo(to) > 24)
        {
            DrawDashedLine(from, to, Yellow, 3, 12);
            DrawArc(from, 9, 0, Mathf.Tau, 20, Yellow, 2.5f, true);
        }
        var hint = main.Blocked
            ?? (main.Step == Step.Aim ? "Now click where to look" : main.LegsNeeded switch { 0 => "Stand here: free", 1 => "Stand here: 1 Leg", var n => $"Stand here: {n} Legs" });
        Scrap(hint, to + new Vector2(0, 30), 17, main.Blocked is null ? Yellow : Red, 0.015f);
        var team = main.Data.Teams.Of(main.Now.Scene.Attackers);
        Headline($"Corner to {team.Name}", Palette.Kit(main.Now.Scene.Attackers));
        Below(team.Notes[0], 1);
    }

    private void DrawWatching()
    {
        if (main.Step == Step.Kick) return;
        if (Stage.Again) Headline("Sharp view: once more, slowly", Yellow);
        else if (main.Now.Level == SightLevel.Unseen) Headline("Somebody's back is in the way", Ink);
    }

    private void DrawBlame()
    {
        var incident = main.Now.Incident!;
        foreach (var (head, player, restart) in new[] { (Stage.AttackerHead, incident.Attacker, Restart.FoulByAttacker), (Stage.DefenderHead, incident.Defender, Restart.FoulByDefender) })
        {
            var picked = main.Blamed == restart || Hovered == restart || (restart == Restart.FoulByDefender && main.Blamed == Restart.Advantage);
            var state = main.Match.Players.First(p => p.Player == player);
            var notes = new List<string>();
            if (state.Booked) notes.Add("booked");
            if (state.Mood == Mood.Behaving) notes.Add("behaving");
            if (state.Mood == Mood.WoundUp) notes.Add("wound up");
            var at = Stage.Pixel(head) - new Vector2(0, picked ? 40 : 26);
            Scrap(player.Name + (notes.Count > 0 ? $" ({string.Join(", ", notes)})" : ""), at, picked ? 22 : 17, picked ? Yellow : Palette.Kit(player.Side), restart == Restart.FoulByAttacker ? -0.04f : 0.04f);
        }
        if (Stage.Runner is { } runner && !Stage.Behind(runner.Head)) Scrap($"{runner.Name} is clear!", Stage.Pixel(runner.Head) - new Vector2(0, 20), 14);
        var spot = incident.Situation.InBox ? "Penalty" : "Free kick";
        Headline(main.Blamed switch
        {
            Restart.FoulByDefender => $"{spot}. {incident.Defender.Name} is to blame. How bad was it?",
            Restart.FoulByAttacker => $"Free kick the other way. {incident.Attacker.Name} is to blame. How bad was it?",
            Restart.Advantage => $"Advantage. {incident.Defender.Name} is to blame. How bad was it?",
            _ => main.BigCall ? "BIG CALL. Who is to blame?" : "Click whoever is to blame, or play on",
        });
        if (main.LinesmanSays is { } says) Below($"Linesman: \"{Words.Call(says, incident)}. I think.\"", 1, Palette.Orange);
    }

    private void DrawReaction()
    {
        if (main.Result is not { } result) return;
        var home = main.Now.Incident!.Situation.GoesAgainst(main.Now.Decision.Restart) == Side.Home;
        Headline(Words.Reaction(result, home, main.Now.Number));
        if (main.Step == Step.Card)
        {
            Below((main.WasBigCall ? "BIG CALL: " : "") + Words.Call(main.Now.Decision, main.Now.Incident), 1, main.WasBigCall ? Yellow : Ink);
            return;
        }
        Below($"Authority {Ui.Signed(result.Effect.Authority)}    Heat {Ui.Signed(result.Effect.Heat)}", 1, Ink);
        var line = 2;
        if (result.Replay is { } right) Below(right ? "The replay says you were right" : "The replay says you were wrong", line++, right ? Palette.Green : Red);
        foreach (var news in main.News) Below(news, line++, Yellow);
    }

    private void DrawTruth()
    {
        var call = main.Match.Report.Calls[main.Reviewing!.Value];
        Headline(Words.Truth(call.Incident));
        Below($"You gave: {Words.Call(call.Decision, call.Incident)}", 1);
        Below(call.Score >= 1 ? "Right" : call.Score > 0 ? "Half right" : "Wrong", 2, call.Score >= 1 ? Palette.Green : Red);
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
        _tuning = Ui.Sheet(Ink, Paper).At(this, Size.X - 316, 90, 300, 410);
        _speed = Ui.Text("", 15, Yellow).At(_tuning, 14, 10, 270, 24);
        var y = 40f;
        void Slide(string name, float max, float now, Action<float> change)
        {
            Ui.Text(name, 14, Paper).At(_tuning!, 14, y, 130, 24);
            var slider = new HSlider { MaxValue = max, Step = max / 100, Value = now, FocusMode = FocusModeEnum.None }.At(_tuning!, 146, y, 138, 24);
            slider.ValueChanged += value => change((float)value);
            y += 34;
        }
        void Drawn(string name, string parameter, float max)
        {
            var now = Stage.Ink.GetShaderParameter(parameter);
            Slide(name, max, now.VariantType == Variant.Type.Nil ? 1 : now.AsSingle(), v => Stage.Ink.SetShaderParameter(parameter, v));
        }
        Slide("Redraws a second", 30, Stage.RedrawsPerSecond, v => Stage.RedrawsPerSecond = Mathf.Max(1, v));
        Drawn("Wobble", "wobble", 3);
        Drawn("Pen", "pen", 3);
        Drawn("Pale edge", "pale", 2);
        Drawn("Hatching", "hatching", 1);
        Drawn("Colour slip", "slip", 4);
        Drawn("Paper grain", "grain", 3);
        Drawn("Dot size", "dots", 1.5f);
        Drawn("Hatch on body", "body_fixed", 1);
        Ui.Text("F10: faster or sharper picture\nF11: full screen", 13, Palette.Faint).At(_tuning, 14, y + 4, 280, 40);
    }
}
