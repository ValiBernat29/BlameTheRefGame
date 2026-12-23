namespace BlameTheRef.Game;

/// <summary>The bottom of the screen while making a call: the decision, the tools and the whistle.</summary>
internal sealed partial class CallPanel : Control
{
    private readonly GameData _data;
    private readonly Match _match;
    private readonly Hud _hud;
    private readonly IReadOnlyList<Tool> _hand;
    private readonly Dictionary<Restart, Button> _restarts = [];
    private readonly Dictionary<Card, Button> _cards = [];
    private readonly HashSet<int> _played = [];
    private readonly List<(Button Card, Button Keep)> _tools = [];
    private int? _kept;
    private bool _bigCall;
    private bool _watched;
    private Restart? _restart;
    private Card _card;
    private Label _cost = null!;
    private Button _whistle = null!, _big = null!;

    public event Action<Decision, Delivery>? Called;

    // The buttons, for the automatic player.
    internal Button ButtonFor(Restart restart) => _restarts[restart];
    internal Button ButtonFor(Card card) => _cards[card];
    internal Button ToolButton(int index) => _tools[index].Card;
    internal Button KeepButton(int index) => _tools[index].Keep;
    internal Button BigCallButton => _big;
    internal Button Whistle => _whistle;

    public CallPanel(GameData data, Match match, Hud hud) => (_data, _match, _hud, _hand) = (data, match, hud, match.Hand);

    public override void _Ready()
    {
        var incident = _match.Current!;
        Ui.Text("1  THE CALL (always free, always complete)", 13, Palette.Faint).At(this, 0, 0, 470, 20);
        var options = _data.Calls.DecisionsFor(incident.Situation).Select(d => d.Restart).Distinct().ToList();
        for (var i = 0; i < options.Count; i++)
        {
            var restart = options[i];
            var button = Ui.Button(Words.Restart(restart, incident), 15, toggle: true).At(this, i % 2 * 236, 24 + i / 2 * 66, 228, 60);
            button.Pressed += () => Choose(restart);
            _restarts[restart] = button;
        }
        foreach (var card in Enum.GetValues<Card>())
        {
            var button = Ui.Button(card == Card.None ? "No card" : card.ToString(), 15, toggle: true).At(this, (int)card * 157, 160, 150, 44);
            if (card != Card.None)
            {
                var swatch = new ColorRect { Color = card == Card.Yellow ? Palette.Yellow : Palette.RedCard, MouseFilter = MouseFilterEnum.Ignore };
                swatch.At(button, 14, 9, 18, 26);
            }
            button.Pressed += () => Choose(card);
            _cards[card] = button;
        }

        Ui.Text("2  HOW YOU DELIVER IT (tools cost Nerve)", 13, Palette.Faint).At(this, 492, 0, 520, 20);
        var gap = 8f;
        var width = Mathf.Min(172, (532 - gap * (_hand.Count - 1)) / Mathf.Max(1, _hand.Count));
        for (var i = 0; i < _hand.Count; i++)
        {
            var (index, tool) = (i, _hand[i]);
            var card = Ui.Button("", 14, toggle: true).At(this, 492 + i * (width + gap), 24, width, 150);
            var small = width < 120;
            Ui.Text($"{tool.Name}", small ? 12 : 15, Palette.Paper, wrap: small).At(card, 8, 6, width - 40, 44);
            Ui.Text(tool.Nerve.ToString(), 20, Palette.Yellow, align: HorizontalAlignment.Right).At(card, width - 34, 4, 26, 26);
            Ui.Text(Words.Tool(tool.Id), small ? 10 : 13, Palette.Faint, wrap: true).At(card, 8, small ? 44 : 50, width - 16, 96);
            card.Pressed += () => ToggleTool(index);
            var keep = Ui.Button("Keep for next", small ? 10 : 13, toggle: true).At(this, 492 + i * (width + gap), 178, width, 26);
            keep.Pressed += () => ToggleKeep(index);
            _tools.Add((card, keep));
        }

        Ui.Text("3  BLOW", 13, Palette.Faint).At(this, 1044, 0, 200, 20);
        _big = Ui.Button("BIG CALL\nwhole hand, +3 Nerve", 13, toggle: true).At(this, 1044, 24, 204, 50);
        _big.Pressed += ToggleBigCall;
        _cost = Ui.Text("", 14, wrap: true).At(this, 1044, 78, 204, 74);
        _whistle = Ui.Button("BLOW THE WHISTLE", 18, primary: true).At(this, 1044, 156, 204, 48);
        _whistle.Pressed += Blow;
        Refresh();
    }

    private Decision? Decision => _restart is { } restart ? new(restart, _card) : null;

    private Delivery Delivery => new(
        _hand.Where((_, i) => _bigCall || _played.Contains(i)).Select(t => t.Id).ToList(),
        _bigCall || _kept is null ? null : _hand[_kept.Value].Id, _bigCall);

    /// <summary>The incident has been shown, so the whistle can be blown.</summary>
    public void Watched()
    {
        _watched = true;
        Refresh();
    }

    private void Choose(Restart restart)
    {
        _restart = restart;
        if (restart == Restart.PlayOn) _card = Card.None;
        Refresh();
    }

    private void Choose(Card card)
    {
        if (_restart != Restart.PlayOn) _card = card;
        Refresh();
    }

    private void ToggleTool(int index)
    {
        if (!_played.Remove(index)) _played.Add(index);
        if (_kept == index) _kept = null;
        Refresh();
    }

    private void ToggleKeep(int index)
    {
        _kept = _kept == index ? null : index;
        _played.Remove(index);
        Refresh();
    }

    private void ToggleBigCall()
    {
        _bigCall = !_bigCall;
        Refresh();
    }

    /// <summary>Starts again when the linesman's answer changes what is allowed.</summary>
    public void Refresh()
    {
        foreach (var (restart, button) in _restarts) button.SetPressedNoSignal(restart == _restart);
        foreach (var (card, button) in _cards)
        {
            button.SetPressedNoSignal(card == _card);
            button.Disabled = card != Card.None && _restart == Restart.PlayOn;
        }
        for (var i = 0; i < _tools.Count; i++)
        {
            var on = _bigCall || _played.Contains(i);
            _tools[i].Card.SetPressedNoSignal(false);
            _tools[i].Card.AddThemeStyleboxOverride("normal", Ui.Box(on ? new("#5a4a10") : Palette.PanelLight, on ? Palette.Yellow : Palette.Faint, on ? 4 : 1, 8, 6));
            _tools[i].Card.Disabled = _bigCall;
            if (_bigCall) _tools[i].Card.AddThemeStyleboxOverride("disabled", Ui.Box(new("#5a4a10"), Palette.Yellow, 4, 8, 6));
            else _tools[i].Card.AddThemeStyleboxOverride("disabled", Ui.Box(Palette.Panel));
            _tools[i].Keep.SetPressedNoSignal(_kept == i && !_bigCall);
            _tools[i].Keep.Disabled = _bigCall;
        }
        _big.SetPressedNoSignal(_bigCall);
        _big.Disabled = !_match.BigCallLeft;
        if (!_match.BigCallLeft) _big.Text = "BIG CALL\nalready made";

        var problem = Decision is { } decision ? _match.WhyNot(decision, Delivery) : null;
        _whistle.Disabled = Decision is null || problem is not null || !_watched;
        _hud.Considering = null;
        if (Decision is null) SetCost(_watched ? "Make your call." : "Watch...", Palette.Faint);
        else if (problem is not null) SetCost(problem, Palette.Bad);
        else
        {
            var (right, wrong) = _match.Preview(Decision.Value, Delivery);
            var nerve = _match.CostOf(Delivery) is > 0 and var cost ? $"\nNerve \u2212{cost}" : "";
            if (right == wrong)
            {
                _hud.Considering = right;
                SetCost($"Authority {Ui.Signed(right.Authority)}   Heat {Ui.Signed(right.Heat)}{nerve}", Palette.Paper);
            }
            else
                SetCost($"Right: Auth {Ui.Signed(right.Authority)}, Heat {Ui.Signed(right.Heat)}\nWrong: Auth {Ui.Signed(wrong.Authority)}, Heat {Ui.Signed(wrong.Heat)}{nerve}", Palette.Yellow);
        }
    }

    private void SetCost(string text, Color colour)
    {
        _cost.Text = text;
        _cost.AddThemeColorOverride("font_color", colour);
    }

    private void Blow()
    {
        if (!_whistle.Disabled) Called?.Invoke(Decision!.Value, Delivery);
    }
}
