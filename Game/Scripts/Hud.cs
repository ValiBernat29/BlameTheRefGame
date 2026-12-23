namespace BlameTheRef.Game;

/// <summary>The strip along the top: Authority, Heat, Nerve, Legs and how far into the match we are.</summary>
internal sealed partial class Hud : Control
{
    public readonly record struct Numbers(int Authority, int Heat, int Nerve, int Legs, int Incident)
    {
        public static Numbers Of(Match match) => new(match.Authority, match.Heat, match.Nerve, match.Legs, match.CallsMade);
    }

    private readonly GameData _data;
    private readonly Numbers _to;
    private Numbers _from;
    private float _progress;

    /// <summary>Shows the new numbers, sliding from the old ones.</summary>
    public Hud(GameData data, Numbers from, Numbers to) => (_data, _from, _to) = (data, from, to);

    /// <summary>What the call being considered would do, drawn as ghosts on the bars.</summary>
    public Effect? Considering { get; set; }

    public override void _Process(double delta)
    {
        _progress = Mathf.Min(1, _progress + (float)delta * 1.1f);
        QueueRedraw();
    }

    public override void _Draw()
    {
        DrawRect(new(Vector2.Zero, Size), Palette.Ink);
        var t = Mathf.SmoothStep(0, 1, _progress);
        var authority = Mathf.Lerp(_from.Authority, _to.Authority, t);
        var heat = Mathf.Lerp(_from.Heat, _to.Heat, t);
        DrawBar("AUTHORITY", 16, 300, authority, _data.Referee.Authority, Palette.Paper, Considering?.Authority, _to.Authority);
        DrawBar("HEAT", 336, 300, heat, 100, Palette.Seen(Mathf.RoundToInt(heat)).Lightened(0.15f), Considering?.Heat, _to.Heat);
        DrawPips("NERVE", 660, _to.Nerve, _data.Match.Nerve.Max, Palette.Yellow);
        DrawPips("LEGS", 860, _to.Legs, _data.Match.Legs.Start, Palette.Paper);

        var total = _data.Match.Moments.Count;
        var number = Mathf.Min(_to.Incident + 1, total);
        var text = $"{(number <= total / 2 ? "First half" : "Second half")}  {Minute(number, total)}'";
        DrawText(text, new(1064, 26), 18, Palette.Paper);
        for (var i = 0; i < total; i++)
            DrawRect(new(1064 + i * 25, 38, 20, 8), i < _to.Incident ? Palette.Yellow : Palette.PanelLight);
    }

    public static int Minute(int number, int total) => (number * 90 - 40) / total;

    private void DrawBar(string name, float x, float width, float value, int max, Color colour, int? change, int settled)
    {
        DrawText(name, new(x, 22), 14, Palette.Faint);
        DrawText(Mathf.RoundToInt(value).ToString(), new(x + width - 30, 23), 18, Palette.Paper);
        var bar = new Rect2(x, 32, width, 16);
        DrawRect(bar, Palette.PanelLight);
        DrawRect(new(bar.Position, new(width * Mathf.Clamp(value / max, 0, 1), 16)), colour);
        if (change is not (null or 0))
        {
            var (a, b) = (Mathf.Clamp(settled, 0, max), Mathf.Clamp(settled + change.Value, 0, max));
            var (low, high) = (Mathf.Min(a, b), Mathf.Max(a, b));
            var bad = name == "HEAT" ? change > 0 : change < 0;
            var blink = 0.55f + 0.35f * Mathf.Sin(Time.GetTicksMsec() / 180f);
            DrawRect(new(x + width * low / max, 32, width * (high - low) / max, 16), (bad ? Palette.Bad : Palette.Good) with { A = blink });
        }
        DrawRect(bar, Palette.Faint, false, 1);
    }

    private void DrawPips(string name, float x, int value, int max, Color colour)
    {
        DrawText($"{name}  {value}", new(x, 22), 14, Palette.Faint);
        for (var i = 0; i < max; i++)
            DrawRect(new(x + i * 17, 32, 13, 16), i < value ? colour : Palette.PanelLight);
    }

    private void DrawText(string text, Vector2 at, int size, Color colour) =>
        DrawString(ThemeDB.FallbackFont, at, text, HorizontalAlignment.Left, -1, size, colour);
}
