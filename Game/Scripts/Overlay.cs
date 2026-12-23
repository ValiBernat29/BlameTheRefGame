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
    private bool _explaining, _reading;

    public Restart? Hovered { get; set; }
    public bool IsTuning => _tuning is not null;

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
            case Step.Stand when main.Match.Scene.FreeKick is { } kick: DealWall(kick.Minder); break;
            case Step.Decide: DealTools(); DealCalls(); break;
            case Step.After:
                if (!main.Match.IsOver) DealNextHand();
                Fan(Size.X / 2, [Deal("Next", main.Match.IsOver ? "FULL\nTIME" : main.Match.Phase == Phase.HalfTime ? "HALF\nTIME" : "CARRY\nON", Yellow, main.CarryOn)]);
                break;
            case Step.HalfTime: DealHalfTime(); break;
            case Step.Report: DealReport(); break;
            case Step.Truth when !_reading: Fan(Size.X / 2, [Deal("Report", "BACK TO\nTHE REPORT", Yellow, main.BackToReport)]); break;
        }
        if (main.Step != Step.Title && !Stage.Eyes) DealLaws();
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
        var lines = name.StartsWith("Tool") || name.StartsWith("Hand") || text.Split('\n').Max(l => WidthOf(l, 22)) > CardWidth - 14 ? 17 : 22;
        var title = Ui.Pen(text, lines, colour == Ink ? Yellow : ink, HorizontalAlignment.Center).At(card, 0, text.Count(c => c == '\n') > 1 || name.StartsWith("Tool") || name.StartsWith("Hand") ? 24 : 10, CardWidth, 66);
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

    /// <summary>A gain in big letters with the small print under it.</summary>
    private void Explain(Button card, string gain, string small, Color ink)
    {
        var size = 20;
        while (WidthOf(gain, size) > CardWidth - 16) size--;
        Ui.Pen(gain, size, ink, HorizontalAlignment.Center).At(card, 0, 84, CardWidth, 28);
        Ui.Text(small, 14, ink, wrap: true, align: HorizontalAlignment.Center).At(card, 7, 114, CardWidth - 14, CardHeight - 118);
    }

    private void MarkNew(Button card)
    {
        var tag = Ui.Sheet(Red, Ink).At(card, CardWidth - 50, 5, 46, 23);
        Ui.Pen("NEW", 14, Paper, HorizontalAlignment.Center).At(tag, 0, 0, 46, 22);
    }

    /// <summary>The tools for the next incident, to read while nothing is happening.</summary>
    private void DealNextHand()
    {
        var hand = main.Match.Hand;
        var cards = new List<Button>();
        for (var i = 0; i < hand.Count; i++)
        {
            var card = Deal($"Hand{i}", TwoLines(hand[i].Name), Paper, () => { });
            var (gain, small) = Words.Tool(hand[i]);
            Explain(card, gain, small, Ink);
            Price(card, hand[i], Yellow);
            if (main.IsNew(hand[i])) MarkNew(card);
            cards.Add(card);
        }
        FanHand(cards);
    }

    private void Price(Button card, Tool tool, Color colour)
    {
        var nerve = Ui.Pen(main.Match.CostOf(tool).ToString(), 18, Ink, HorizontalAlignment.Center).At(card, 8, 6, 24, 24);
        nerve.AddThemeStyleboxOverride("normal", Ui.Box(colour, Ink, 2, 12));
    }

    private void FanHand(List<Button> cards, Func<int, bool>? raised = null) =>
        Fan(cards.Count > 3 ? 262 : 216, cards, Mathf.Min(130, 358f / Mathf.Max(1, cards.Count - 1)), raised);

    private void DealHalfTime()
    {
        var sheet = Sheet(Size.X / 2 - 260, 150, 520, 176, -0.8f);
        Ui.Pen("HALF-TIME", 40, Ink, HorizontalAlignment.Center).At(sheet, 0, 10, 520, 56);
        Ui.Text("Fifteen minutes, and the kettle takes twelve. There is time for one thing. No hurry.", 17, Ink, wrap: true, align: HorizontalAlignment.Center).At(sheet, 40, 78, 440, 80);
        Fan(Size.X / 2, main.Data.Match.HalfTime.Select(talk =>
        {
            var gains = new[] { (talk.Heat, "HEAT"), (talk.Authority, "AUTHORITY"), (talk.Nerve, "NERVE"), (talk.Legs, "LEGS") }.Where(g => g.Item1 != 0).Select(g => $"{Ui.Signed(g.Item1)} {g.Item2}").ToList();
            var (title, small) = Words.HalfTime(talk.Id);
            var card = Deal(talk.Id, title, Yellow, () => main.SpendHalfTime(talk.Id));
            Explain(card, gains[0], (gains.Count > 1 ? string.Join(", ", gains.Skip(1)) + ". " : "") + small, Ink);
            return card;
        }).ToList(), 150);
    }

    private void DealWall(WallMinder minder)
    {
        var mine = minder == WallMinder.Referee;
        // On the other side from the wall, so they never cover the place to stand.
        Fan(main.Now.KickSpot.X < 0 ? Size.X - 158 : 158,
        [
            Deal("Mine", "I'LL MIND\nTHE WALL", mine ? Yellow : Paper, () => main.MindWall(WallMinder.Referee), $"{Ui.Signed(main.Data.Match.Wall.Heat)} Heat, and they behave for you. But the box is a long way off"),
            Deal("His", "LINESMAN\nMINDS IT", mine ? Paper : Yellow, () => main.MindWall(WallMinder.Linesman), "You start by the box. The wall creeps up, and he can't help you with the box"),
        ]);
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
            var others = main.Raised.Where(r => r != index).Sum(r => main.Match.CostOf(hand[r]));
            var whyNot = main.BigCall || up || others + main.Match.CostOf(tool) <= main.Match.Nerve ? null : "You don't have the Nerve.";
            var card = Deal($"Tool{i}", TwoLines(tool.Name), up ? Yellow : Paper, () => { if (!main.BigCall) main.ToggleTool(index); });
            card.Disabled = whyNot is not null;
            if (whyNot is not null) card.Modulate = new(0.62f, 0.6f, 0.72f); // Still readable.
            var (gain, small) = Words.Tool(tool);
            Explain(card, gain, whyNot ?? small, Ink);
            Price(card, tool, up ? Paper : Yellow);
            if (main.IsNew(tool)) MarkNew(card);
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
        FanHand(cards, i => main.BigCall || main.Raised.Contains(i));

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
            if (main.Now.Level != SightLevel.Unseen && !main.Match.LookedAgain)
                cards.Add(Deal("Again", "LOOK\nAGAIN", Yellow, main.LookAgain, $"{main.Data.Match.LookAgainNerve} Nerve. Go over it in your head, slowly", main.Match.WhyNotLookAgain()));
            if (main.LinesmanSays is null)
            {
                var (match, linesman) = (main.Match, main.Data.Match.Linesman);
                var card = Deal("Linesman", "ASK THE\nLINESMAN", Palette.Orange, main.AskLinesman, whyNot: match.WhyNotAskLinesman());
                if (!card.Disabled) Explain(card, $"RIGHT {match.LinesmanPercent:0}%", $"{match.LinesmanMetres:0} m away.{(match.LinesmanMetres > linesman.CardWithin ? " Can't judge a card." : "")} {Ui.Signed(linesman.Heat)} Heat", Ink);
                cards.Add(card);
            }
        }
        Fan(Size.X * 0.61f, cards);
    }

    /// <summary>A card that makes the call. It shows what the rules say it will cost.</summary>
    private Button Call(string name, string text, Color colour, Decision decision)
    {
        if (main.Match.WhyNot(decision, main.Delivery) is { } reason) return Deal(name, text, colour, () => { }, whyNot: reason);
        var (right, wrong) = main.Match.Preview(decision, main.Delivery);
        if (right != wrong)
            return Deal(name, text, colour, () => main.Decide(decision), $"RIGHT: Auth {Ui.Signed(right.Authority)}\nHeat {Ui.Signed(right.Heat)}\nWRONG: Auth {Ui.Signed(wrong.Authority)}\nHeat {Ui.Signed(wrong.Heat)}");
        var card = Deal(name, text, colour, () => main.Decide(decision), effect: right);
        var tag = Ui.Sheet(Paper, Ink).At(card, 7, 88, CardWidth - 14, 68);
        Line("AUTHORITY", right.Authority, right.Authority > 0, 5);
        Line("HEAT", right.Heat, right.Heat < 0, 35);
        if (main.Match.Heat + right.Heat >= main.Data.Match.Flashpoint.AtHeat) Ui.Pen("IT BOILS OVER", 14, colour == Red ? Paper : Ink, HorizontalAlignment.Center).At(card, 0, 162, CardWidth, 24);
        return card;

        void Line(string what, int amount, bool good, float y)
        {
            var ink = amount == 0 ? Ink : good ? new Color("#12665f") : Red;
            Ui.Pen(what, 12, Ink).At(tag, 7, y + 4, 80, 20);
            Ui.Pen(Ui.Signed(amount), 19, ink, HorizontalAlignment.Right).At(tag, 60, y - 1, CardWidth - 14 - 67, 26);
        }
    }

    // ---------------------------------------------------------------- The Laws

    /// <summary>Opens or closes the pocket book of Laws. The clock doesn't wait for it.</summary>
    public void ToggleLaws()
    {
        _reading = !_reading;
        Refresh();
    }

    public bool IsReading => _reading;

    private void DealLaws()
    {
        if (_reading)
        {
            var book = Sheet(Size.X / 2 - 520, 34, 1040, 600, 0);
            book.ZIndex = 5;
            book.Size = new(1040, WriteLaws(book, 1040, 58));
            Ui.Pen("THE LAWS, IN SHORT", 26, Ink).At(book, 24, 10, 500, 40);
        }
        if (main.Step is Step.Report && !_reading) return; // The report needs the room.
        var button = new Button { Name = "Laws", Text = _reading ? "CLOSE (L)" : "LAWS (L)", FocusMode = FocusModeEnum.None, ZIndex = 6 }
            .At(this, _reading ? Size.X / 2 + 390 : Size.X - 126, _reading ? 46 : 76, 104, 30);
        foreach (var state in new[] { "normal", "hover", "pressed" }) button.AddThemeStyleboxOverride(state, Ui.Box(state == "normal" ? Paper : Yellow, Ink, 3));
        foreach (var state in new[] { "font_color", "font_hover_color", "font_pressed_color" }) button.AddThemeColorOverride(state, Ink);
        button.AddThemeFontOverride("font", Ui.Marker);
        button.AddThemeFontSizeOverride("font_size", 15);
        button.Pressed += () => Callable.From(ToggleLaws).CallDeferred();
        _sheets.Add(button);
        LawsButton = button;
    }

    public Button? LawsButton { get; private set; }

    /// <summary>Returns how much paper it took.</summary>
    private float WriteLaws(Panel sheet, float width, float y)
    {
        const float names = 172;
        foreach (var (name, text) in Words.LawBook(main.Data))
        {
            var lines = Mathf.CeilToInt(ThemeDB.FallbackFont.GetStringSize(text, HorizontalAlignment.Left, -1, 15).X * 1.06f / (width - names - 44));
            var size = 15;
            while (WidthOf(name, size) > names - 14) size--;
            Ui.Pen(name, size, Red).At(sheet, 24, y - 2, names, 24);
            Ui.Text(text, 15, Ink, wrap: true).At(sheet, 24 + names, y, width - names - 44, lines * 21);
            y += lines * 21 + 12;
        }
        return y + 4;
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
        if (_reading)
        {
            var book = Sheet(Size.X / 2 - 520, 14, 1040, 480, 0);
            book.ZIndex = 5;
            book.Size = new(1040, WriteLaws(book, 1040, 14));
        }
        else if (_explaining)
        {
            var how = Sheet(Size.X - 510, 26, 480, 522, 0.8f);
            Ui.Pen("HOW IT WORKS", 24, Ink).At(how, 24, 14, 420, 34);
            var m = main.Data.Match;
            Ui.Text($"{m.Moments.Count} incidents, seen from where you stand. Click whoever is to blame, then pick a card. The Laws decide what was right, and you find out at full time.\n\n"
                + "THE CROWD IS AT HOME, IN RED. A call against blue wins you Authority and cools things down. A call against red does the opposite. The truth doesn't care either way.\n\n"
                + $"TAKING SIDES: from the {Ordinal(m.Lean.From)} call in a row against the same team, everybody notices. Each one costs more.\n\n"
                + $"THE LINESMAN keeps to his line. Near him he is right {m.Linesman.NearPercent:0}% of the time, on the far side {m.Linesman.FarPercent:0}%.\n\n"
                + $"AUTHORITY: at 0 it's over. From {m.Respect.From} they respect you, and every call adds less Heat. A clear view of an incident adds {main.Data.Sight.SharpAuthority}.\n\n"
                + $"HEAT: from {m.Clock[0].FromHeat} there is a clock on your calls. At {m.Flashpoint.AtHeat} it all kicks off: {Ui.Signed(m.Flashpoint.Authority)} Authority.\n\n"
                + "NERVE buys tools, a second look, and a quiet word before a kick. LEGS get you across the box.", 14, Ink, wrap: true).At(how, 24, 54, 432, 440);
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
            Deal("Laws", _reading ? "CLOSE\nTHE LAWS" : "READ\nTHE LAWS", Paper, ToggleLaws, _reading ? "" : "What is a foul, and what is a card"),
            Deal("How", _explaining ? "THE\nTEAMS" : "HOW IT\nWORKS", Paper, () => { (_explaining, _reading) = (!_explaining, false); Refresh(); }),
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
            Ui.Text($"{(call.TooSlow ? "You ran out of time" : "You gave")}: {Words.Call(call.Decision, call.Incident)}. {call.Sight switch { SightLevel.Sharp => "(sharp view)", SightLevel.Seen => "(in view)", _ => "(unseen)" }}", 14, Ink).At(row, 152, 6, 630, 22);
            Ui.Text($"{Words.Truth(call.Incident)} {(call.Score >= 1 ? "" : $"Should be: {Words.Due(call.Incident)}")}", 14, new("#5a5068")).At(row, 152, 28, 630, 22).ClipText = true;
        }
        Fan(206, [Deal("Again", "SAME\nMATCH", Paper, () => main.KickOff(main.Seed), $"Number {main.Seed}"), Deal("New", "NEW\nMATCH", Yellow, main.NewMatch)]);
    }

    private int Minute(int number) => ((number + 1) * 90 - 40) / main.Data.Match.Moments.Count;

    // ---------------------------------------------------------------- Drawing

    private static string Ordinal(int n) => n switch { 1 => "1st", 2 => "2nd", 3 => "3rd", _ => $"{n}th" };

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
    private void Below(string text, int line, Color? colour = null) => Scrap(text, new(Size.X / 2, 38 + line * 36), 16, colour, line % 2 == 0 ? -0.01f : 0.012f);

    public override void _Draw()
    {
        if (_speed is not null) _speed.Text = $"{Engine.GetFramesPerSecond():0} frames a second";
        if (main.Step is not (Step.Title or Step.Report or Step.Truth)) DrawMeters();
        switch (main.Step)
        {
            case Step.Title: DrawTitle(); break;
            case Step.Run:
                Headline($"{main.Data.Teams.Of(main.Now.Scene.Attackers).Name} have it", Palette.Kit(main.Now.Scene.Attackers));
                if (main.LegsLeft <= 4) Below("Tired legs. You're watching this one from further away", 1);
                break;
            case Step.Stand or Step.Aim: DrawChoosing(); break;
            case Step.Kick or Step.Watch: DrawWatching(); break;
            case Step.Decide: DrawBlame(); DrawClock(); break;
            case Step.Replay: Headline("The stadium screen is showing the replay", Ink); break;
            case Step.Card or Step.After: DrawReaction(); break;
            case Step.Truth: DrawTruth(); break;
        }
        if (main.Step == Step.After && _cards.Any(c => c.Name == "Hand0")) Scrap("Your next hand. No hurry", new(216, Size.Y - 236), 16, Yellow);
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

    private readonly List<(string Text, Vector2 At, bool Good, ulong Since)> _changes = [];

    /// <summary>Numbers that jump out of a meter when it moves.</summary>
    public void Changed(int authority, int heat, int nerve, int legs)
    {
        void Add(int amount, float y, bool good)
        {
            if (amount != 0) _changes.Add((Ui.Signed(amount), new(238, y), good, Time.GetTicksMsec()));
        }
        Add(authority, 50, authority > 0);
        Add(heat, 92, heat < 0);
        Add(nerve, 118, nerve > 0);
        Add(legs, 142, legs > 0);
    }

    private void DrawMeters()
    {
        var (match, settings) = (main.Match, main.Data.Match);
        var deciding = main.Step == Step.Decide;
        var considering = deciding ? Considering : null;
        var respect = settings.Respect;
        var listening = main.Authority >= respect.From ? $"respected: {Ui.Signed(-respect.SavesHeat)} Heat a call" : main.Authority < respect.IgnoredBelow ? $"ignored: tools +{respect.ExtraNerve} Nerve" : "they're testing you";
        DrawBar("AUTHORITY", listening, 26, main.Authority, main.Data.Referee.MaxAuthority, considering?.Authority ?? 0, Paper, main.Authority < respect.IgnoredBelow, [respect.IgnoredBelow, respect.From], false);
        var seconds = match.SecondsAt(main.Heat);
        DrawBar("HEAT", main.Heat >= settings.Flashpoint.AtHeat ? "it's all kicking off" : seconds is null ? "calm: take your time" : $"{seconds} seconds a call", 68, main.Heat, settings.Flashpoint.AtHeat, considering?.Heat ?? 0,
            seconds is null ? Palette.Green : seconds < settings.Clock[0].Seconds ? Red : Palette.Orange, seconds < settings.Clock[0].Seconds, settings.Clock.Select(c => c.FromHeat), true);

        var word = main.PointedPair >= 0 && match.WhyNotWarn(main.PointedPair) is null ? settings.Word.Nerve : 0;
        DrawPips("NERVE", 114, main.Nerve, settings.Nerve.Max, deciding ? match.CostOf(main.Delivery) : word, Yellow);
        DrawPips("LEGS", 138, main.LegsLeft, settings.Legs.Start, main.Step is Step.Stand or Step.Aim && main.Blocked is null && main.PointedPair < 0 ? main.LegsNeeded : 0, Paper);

        _changes.RemoveAll(c => Time.GetTicksMsec() - c.Since > 2200);
        foreach (var (text, at, good, since) in _changes)
        {
            var age = (Time.GetTicksMsec() - since) / 1000f;
            var size = (int)(24 + 16 * Mathf.Exp(-age * 7));
            Written(text, at + new Vector2(0, -6 * age), size, (good ? Palette.Green : new Color("#ff6a4d")) with { A = Mathf.Clamp(2.2f - age, 0, 1) }, 9);
        }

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

    /// <summary>A hand-drawn bar with marks where something changes, and a few words on what it means now.</summary>
    private void DrawBar(string name, string meaning, float y, int value, int max, int change, Color colour, bool alarm, IEnumerable<int> marks, bool upIsBad)
    {
        const float left = 24, width = 200;
        Written(name, new(22, y), 15, Paper, 8);
        var x = 30 + WidthOf(name, 15);
        var beat = alarm ? 0.6f + 0.4f * Mathf.Sin(Time.GetTicksMsec() / 130f) : 1;
        DrawStringOutline(ThemeDB.FallbackFont, new(x, y - 1), meaning, HorizontalAlignment.Left, -1, 13, 6, Ink);
        DrawString(ThemeDB.FallbackFont, new(x, y - 1), meaning, HorizontalAlignment.Left, -1, 13, alarm ? Paper.Lerp(new("#ff6a4d"), beat) : Paper);
        var scale = width / max;
        var after = Mathf.Clamp(value + change, 0, max);
        DrawRect(new(left - 2, y + 6, width + 4, 16), Ink);
        DrawRect(new(left, y + 8, scale * Mathf.Max(value, after), 12), (change > 0) == upIsBad ? Red : Palette.Green);
        DrawRect(new(left, y + 8, scale * Mathf.Min(value, after), 12), colour);
        for (var i = left; i < left + scale * Mathf.Min(value, after) - 6; i += 9) DrawLine(new(i + 2, y + 20), new(i + 7, y + 8), Ink with { A = 0.3f }, 1.5f, true);
        foreach (var mark in marks) DrawLine(new(left + scale * mark, y + 3), new(left + scale * mark, y + 25), Yellow, 2.5f, true);
        DrawPolyline([new(left - 4, y + 5), new(left + width + 4, y + 3), new(left + width + 3, y + 24), new(left - 3, y + 23), new(left - 4, y + 5)], Paper, 2, true);
    }

    /// <summary>The time left, big enough to worry about.</summary>
    private void DrawClock()
    {
        if (main.NothingRushed && main.Match.SecondsToDecide is not null)
        {
            Scrap("New card: no clock", new(Size.X - 110, 130), 15, Palette.Green);
            return;
        }
        if (main.TimeLeft is not { } left || main.Match.SecondsAt(main.Heat) is not { } whole) return;
        var (at, hurry) = (new Vector2(Size.X - 74, 166), left < 5.5);
        var radius = 40 + (hurry ? 5 * Mathf.Exp(-(float)(Math.Ceiling(left) - left) * 5) : 0);
        DrawCircle(at, radius + 5, Ink, true, -1, true);
        DrawCircle(at, radius, hurry ? Red : Paper, true, -1, true);
        DrawArc(at, radius - 5, -Mathf.Pi / 2, -Mathf.Pi / 2 + Mathf.Tau * (float)Math.Clamp(left / whole, 0, 1), 48, hurry ? Paper : Ink, 7, true);
        var text = Math.Ceiling(Math.Max(0, left)).ToString("0");
        DrawString(Ui.Marker, at + new Vector2(-WidthOf(text, 36) / 2, 13), text, HorizontalAlignment.Left, -1, 36, hurry ? Paper : Ink);
        if (hurry) DrawRect(new(Vector2.Zero, Size), Red with { A = 0.35f + 0.35f * Mathf.Exp(-(float)(Math.Ceiling(left) - left) * 4) }, false, 14);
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
        if (main.Step == Step.Stand && main.Match.Reach < 40)
        {
            // As far as her Legs will take her.
            var start = main.Now.Scene.RefereeStart;
            for (var i = 0; i < 72; i += 2)
                DrawLine(Stage.Pixel(start + Spot.FromAngle(i * Math.PI / 36) * main.Match.Reach), Stage.Pixel(start + Spot.FromAngle((i + 1) * Math.PI / 36) * main.Match.Reach), main.AtFullStretch ? Red : Paper, 3, true);
        }
        var (from, to) = (Stage.Pixel(main.Now.Scene.RefereeStart), Stage.Pixel(Stage.RefereeAt));
        if (from.DistanceTo(to) > 24)
        {
            DrawDashedLine(from, to, Yellow, 3, 12);
            DrawArc(from, 9, 0, Mathf.Tau, 20, Yellow, 2.5f, true);
        }
        var hint = main.Blocked
            ?? (main.Step == Step.Aim ? "Now click where to look" : main.AtFullStretch ? $"As far as your Legs go: {main.LegsNeeded}" : main.LegsNeeded switch { 0 => "Stand here: free", 1 => "Stand here: 1 Leg", var n => $"Stand here: {n} Legs" });
        if (main.PointedPair < 0) Scrap(hint, to + new Vector2(0, 30), 17, main.Blocked is null ? Yellow : Red, 0.015f);
        if (main.Match.Warned is { } warned) Scrap("Behaving. For now", Stage.Pixel(Stage.HeadOfPair(warned)) + new Vector2(0, 62), 15, Palette.Green);
        if (main.PointedPair >= 0)
        {
            var (word, problem) = (main.Data.Match.Word, main.Match.WhyNotWarn(main.PointedPair));
            Scrap(problem ?? $"Click for a quiet word: {word.Nerve} Nerve, {Ui.Signed(word.Heat)} Heat. They'll behave", Stage.Pixel(Stage.HeadOfPair(main.PointedPair)) + new Vector2(0, 62), 16, problem is null ? Yellow : Red);
        }
        var team = main.Data.Teams.Of(main.Now.Scene.Attackers);
        var free = main.Now.Scene.FreeKick;
        Headline($"{(free is null ? "Corner" : "Free kick")} to {team.Name}", Palette.Kit(main.Now.Scene.Attackers));
        if (free is null) Below(team.Notes[0], 1);
        else Below(free.Minder == WallMinder.Referee ? "You've paced out the wall. Watch it, or run for the box" : "The linesman has the wall. The box is yours", 1);
        if (Stage.LinesmanHead is { } linesman && GetViewportRect().Grow(-10).HasPoint(Stage.Pixel(linesman))) Scrap("linesman", Stage.Pixel(linesman) - new Vector2(0, 22), 13, Palette.Orange);
    }

    private void DrawWatching()
    {
        if (main.Step == Step.Kick) return;
        if (Stage.Again) Headline("Once more, in your head. Slowly", Yellow);
        else if (Stage.Excuse is { } excuse) Headline(excuse, Ink);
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
            at.Y = Mathf.Max(at.Y, main.LinesmanSays is null ? 134 : 170); // Never under the headlines.
            // Two players close together still get a label each.
            var (mine, his) = (Stage.Pixel(head).X, Stage.Pixel(restart == Restart.FoulByAttacker ? Stage.DefenderHead : Stage.AttackerHead).X);
            if (Mathf.Abs(mine - his) < 230) at.X = (mine + his) / 2 + (mine < his || (mine == his && restart == Restart.FoulByAttacker) ? -115 : 115);
            Scrap(player.Name + (notes.Count > 0 ? $" ({string.Join(", ", notes)})" : ""), at, picked ? 22 : 17, picked ? Yellow : Palette.Kit(player.Side), restart == Restart.FoulByAttacker ? -0.04f : 0.04f);
            if (main.Blamed is null)
            {
                // What the bare call would do, so that it is a choice and not a surprise.
                var effect = main.Match.Preview(new(restart), new([])).IfRight;
                Scrap($"Authority {Ui.Signed(effect.Authority)}, Heat {Ui.Signed(effect.Heat)}", at - new Vector2(0, picked ? 36 : 29), 13, effect.Authority > 0 ? Palette.Green : Paper, restart == Restart.FoulByAttacker ? -0.04f : 0.04f);
                if (main.Match.LeanCost(player.Side) != default) Scrap($"{Ordinal(main.Match.Leaning!.Value.Calls + 1)} call in a row against them", at + new Vector2(0, picked ? 34 : 29), 13, Red, 0.02f);
            }
        }
        if (Stage.Runner is { } runner && !Stage.Behind(runner.Head))
        {
            var over = Stage.Pixel(runner.Head) - new Vector2(0, 20);
            if (over.X > Size.X - 270) over.Y = Mathf.Max(over.Y, 226); // Clear of the clock and the Laws.
            Scrap($"{runner.Name} is clear!", over, 14, Yellow);
        }
        var spot = incident.Situation.InBox ? "Penalty" : "Free kick";
        Headline(main.Blamed switch
        {
            Restart.FoulByDefender => $"{spot}. {incident.Defender.Name} is to blame. How bad was it?",
            Restart.FoulByAttacker => $"Free kick the other way. {incident.Attacker.Name} is to blame. How bad was it?",
            Restart.Advantage => $"Advantage. {incident.Defender.Name} is to blame. How bad was it?",
            _ => main.BigCall ? "BIG CALL. Who is to blame?" : "Click whoever is to blame, or play on",
        });
        Below(Words.Place(incident) + (main.Now.Level == SightLevel.Unseen ? ". You didn't see it" : ""), 1, incident.Situation.Attack == Attack.None ? Paper : Yellow);
        if (main.LinesmanSays is { } says) Below($"Linesman, from {main.Match.LinesmanMetres:0} m: \"{Words.Advice(says, incident)}. I think.\"", 2, Palette.Orange);
    }

    private void DrawReaction()
    {
        if (main.Result is not { } result) return;
        var home = main.Now.Incident!.Situation.GoesAgainst(main.Now.Decision.Restart) == Side.Home;
        Headline(main.TooSlow ? "Too slow. Play has gone on without you" : Words.Reaction(result, home, main.Now.Number));
        if (main.Step == Step.Card)
        {
            if (result.Flashpoint)
            {
                var age = (float)Stage.StepClock;
                var size = (int)(92 + 90 * Mathf.Exp(-age * 9));
                DrawSetTransform(new(Size.X / 2 + Mathf.Sin(age * 40) * 4 * Mathf.Exp(-age), Size.Y * 0.8f), -0.07f);
                Written("IT ALL KICKS OFF", new(-WidthOf("IT ALL KICKS OFF", size) / 2, 0), size, Mathf.PosMod(age * 6, 2) < 1 ? Yellow : new("#ff6a4d"), 30);
                DrawSetTransform(Vector2.Zero);
            }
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
        Below($"{(call.Score >= 1 ? "RIGHT" : call.Score > 0 ? "HALF RIGHT" : "WRONG")}. You gave: {Words.Call(call.Decision, call.Incident)}", 1, call.Score >= 1 ? Palette.Green : call.Score > 0 ? Palette.Orange : Red);
        var line = 2;
        Below($"The Laws: {Words.Due(call.Incident)}", line++, Yellow);
        if (!call.Incident.Situation.SetPiece) Below(Words.Place(call.Incident), line++);
        foreach (var why in Words.Why(call.Incident)) Below(why, line++);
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
