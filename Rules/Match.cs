namespace BlameTheRef.Rules;

public sealed record Flashpoint
{
    public required int AtHeat { get; init; }
    public required int Authority { get; init; }
    public required int HeatAfter { get; init; }
}

public sealed record NerveSettings
{
    public required int Start { get; init; }
    public required int Max { get; init; }
    public required int PerIncident { get; init; }
    public required int WithoutTools { get; init; }
}

public sealed record BigCallSettings
{
    public required int ExtraNerve { get; init; }
    public required int PerMatch { get; init; }
    public required Effect Right { get; init; }
    /// <summary>After a right Big Call, this many calls cost no Authority.</summary>
    public required int QuietCallsWhenRight { get; init; }
    public required Effect Wrong { get; init; }
}

/// <summary>How a match is set up. The numbers live in Data/match.json.</summary>
public sealed record MatchSettings
{
    public required int StartingHeat { get; init; }
    public required int HandSize { get; init; }
    public required Flashpoint Flashpoint { get; init; }
    public required NerveSettings Nerve { get; init; }
    /// <summary>The extra cost of a call against a team that is owed a favour.</summary>
    public required Effect Favour { get; init; }
    public required BigCallSettings BigCall { get; init; }
    /// <summary>How many times likelier a wound-up player is to be at fault.</summary>
    public required double WindUpFactor { get; init; }
    public required IReadOnlyList<Moment> Moments { get; init; }
}

/// <summary>How a decision is delivered: tools by id, one unused tool to keep, and whether it is a Big Call.</summary>
public sealed record Delivery(IReadOnlyList<string> Tools, string? Keep = null, bool BigCall = false)
{
    public static readonly Delivery Plain = new([]);
}

/// <summary>Everything the player learns straight after a call.</summary>
/// <param name="Replay">Whether the call was right, only if a tool or a Big Call played the replay.</param>
public sealed record CallResult(
    Effect Effect, bool Flashpoint, int Authority, int Heat, int Nerve, bool Abandoned, Player? SentOff, bool? Replay);

/// <summary>One match: a run of incidents, each answered with a decision and the tools that deliver it.</summary>
public sealed class Match
{
    private readonly GameData _data;
    private readonly Func<IncidentRequest, Incident> _nextIncident;
    private readonly Hand _hand;
    private readonly List<PlayerState> _players;
    private readonly List<double> _scores = [];
    private readonly Dictionary<Side, int> _favoursOwed = new() { [Side.Home] = 0, [Side.Away] = 0 };
    private readonly Dictionary<Player, int> _nerveOnNextCard = [];
    private int _bigCallsMade;
    private int _quietCalls;
    private int _cardsWithoutHeat; // Below 0: cards add double Heat.

    /// <summary>The same seed and the same choices always replay the same match.</summary>
    /// <param name="tools">The tools to play with, or null for the referee's starting set.</param>
    /// <param name="nextIncident">Chosen incidents for testing, or null to create them from the seed.</param>
    public Match(
        GameData data, ulong seed, IReadOnlyList<string>? tools = null, Func<IncidentRequest, Incident>? nextIncident = null)
    {
        var rng = new Rng(seed);
        _data = data;
        _nextIncident = nextIncident ?? (request => data.Incidents.Create(rng, request, data.Match.WindUpFactor));
        _players = data.Teams.AtKickOff().ToList();
        _hand = new Hand((tools ?? data.Referee.StartingTools).Select(id => data.Tools[id]), data.Match.HandSize, rng);
        Authority = data.Referee.Authority;
        Heat = data.Match.StartingHeat;
        Nerve = data.Match.Nerve.Start;
        Advance();
    }

    public int Authority { get; private set; }
    public int Heat { get; private set; }
    public int Nerve { get; private set; }
    public int CardsShown { get; private set; }
    public IReadOnlyList<Tool> Hand => _hand.Tools;
    public IReadOnlyList<PlayerState> Players => _players.ToList();

    /// <summary>The incident waiting for a call, or null once the match is over.</summary>
    public Incident? Current { get; private set; }

    public bool Abandoned => Authority == 0;
    public bool IsOver => Current is null;
    public bool BigCallLeft => _bigCallsMade < _data.Match.BigCall.PerMatch;

    /// <summary>The share of correct decisions, from 0 to 1. Stays hidden until the match is over.</summary>
    public double Accuracy => IsOver
        ? _scores.Average()
        : throw new InvalidOperationException("Accuracy is hidden until full time.");

    /// <summary>The Nerve a delivery costs.</summary>
    public int CostOf(Delivery delivery) =>
        delivery.Tools.Sum(id => _data.Tools[id].Nerve) + (delivery.BigCall ? _data.Match.BigCall.ExtraNerve : 0);

    /// <summary>Why a call can't be delivered this way, or null if it can. The decision itself is never the problem.</summary>
    public string? WhyNot(Decision decision, Delivery delivery)
    {
        var unused = _hand.Tools.ToList();
        foreach (var id in delivery.Tools)
        {
            var index = unused.FindIndex(t => t.Id == id);
            if (index < 0) return $"{id} is not in your hand.";
            if (!unused[index].CanBePlayedWith(decision.Card)) return $"{unused[index].Name} doesn't go with this call.";
            unused.RemoveAt(index);
        }
        if (delivery.Keep is not null && unused.All(t => t.Id != delivery.Keep))
            return $"{delivery.Keep} is not left over to keep.";
        if (delivery.BigCall)
        {
            if (!BigCallLeft) return "You have already made your Big Call.";
            if (unused.Count > 0) return "A Big Call uses your entire hand.";
            if (delivery.Tools.Count < _data.Match.HandSize) return "A Big Call needs a full hand.";
        }
        return CostOf(delivery) > Nerve ? "You don't have the Nerve." : null;
    }

    public CallResult Decide(Decision decision, Delivery? delivery = null)
    {
        delivery ??= Delivery.Plain;
        var incident = Current ?? throw new InvalidOperationException("The match is over.");
        if (WhyNot(decision, delivery) is { } reason) throw new ArgumentException(reason, nameof(delivery));

        var baseCost = _data.Calls.EffectOf(incident.Situation, decision, Heat);
        var against = incident.Situation.GoesAgainst(decision.Restart);
        var offender = incident.PlayerAgainst(decision.Restart);
        var score = Scoring.Score(incident, decision);
        var right = score == 1;
        var cardShown = decision.Card != Card.None;
        var tools = delivery.Tools.Select(id => _data.Tools[id]).ToList();
        if (cardShown) CardsShown++;

        int Total(ToolEffectKind kind) => tools.SelectMany(t => t.Effects).Where(e => e.Kind == kind).Sum(AmountOf);
        int AmountOf(ToolEffect e)
        {
            var amount = !delivery.BigCall ? e.Normal : right ? e.BigRight : e.BigWrong;
            return e.Kind switch
            {
                ToolEffectKind.HeatPerCardShown => amount * Math.Min(CardsShown, e.CardLimit!.Value),
                ToolEffectKind.HeatByReplay => right ? amount : -amount,
                _ => amount,
            };
        }

        // What the call itself costs.
        var callAuthority = baseCost.Authority;
        var callHeat = baseCost.Heat;
        if (cardShown)
        {
            var cardHeat = _data.Calls.CardEffect(decision.Card, against).Heat + _data.Referee.HeatPerCard;
            callHeat += _data.Referee.HeatPerCard;
            if (_cardsWithoutHeat > 0) callHeat -= cardHeat;
            if (_cardsWithoutHeat < 0) callHeat += cardHeat;
        }
        if (_favoursOwed[against] > 0)
        {
            _favoursOwed[against]--;
            callAuthority += _data.Match.Favour.Authority;
            callHeat += _data.Match.Favour.Heat;
        }
        if (_quietCalls > 0) callAuthority = Math.Max(0, callAuthority);
        callAuthority = -Cut(-callAuthority, Total(ToolEffectKind.CutCallAuthority));
        callHeat = Cut(callHeat, Total(ToolEffectKind.CutCallHeat));

        // What the delivery adds.
        var effect = new Effect(callAuthority, callHeat
            + Total(ToolEffectKind.Heat) + Total(ToolEffectKind.HeatPerCardShown) + Total(ToolEffectKind.HeatByReplay));
        if (delivery.BigCall) effect += right ? _data.Match.BigCall.Right : _data.Match.BigCall.Wrong;

        var boiledOver = ChangeAuthorityAndHeat(effect);
        var sentOff = cardShown && ShowCard(offender, decision.Card);
        ChangeNerve(offender, cardShown, CostOf(delivery), playedTools: tools.Count > 0);

        // What lasts beyond this call.
        ChangeMood(offender, Total(ToolEffectKind.CalmPlayers));
        _favoursOwed[against] += Total(ToolEffectKind.OweFavour);
        if (Total(ToolEffectKind.NerveOnNextCard) is not 0 and var bonus) _nerveOnNextCard[offender] = bonus;
        _cardsWithoutHeat -= Math.Sign(_cardsWithoutHeat);
        if (Total(ToolEffectKind.CardsWithoutHeat) is not 0 and var incidents) _cardsWithoutHeat = incidents;
        _quietCalls = Math.Max(0, _quietCalls - 1);
        if (delivery.BigCall)
        {
            _bigCallsMade++;
            if (right) _quietCalls = _data.Match.BigCall.QuietCallsWhenRight;
        }

        _scores.Add(score);
        _hand.Refill(delivery.Keep is null ? null : _data.Tools[delivery.Keep], Total(ToolEffectKind.DrawTools));
        Advance();
        var replay = delivery.BigCall || tools.Any(t => t.PlaysReplay);
        return new(effect, boiledOver, Authority, Heat, Nerve, Abandoned, sentOff ? offender : null, replay ? right : null);
    }

    /// <summary>Takes an amount off a cost without turning it into a gain.</summary>
    private static int Cut(int cost, int cut) => cost - Math.Min(cut, Math.Max(0, cost));

    private bool ChangeAuthorityAndHeat(Effect effect)
    {
        var flashpoint = _data.Match.Flashpoint;
        var authority = Authority + effect.Authority;
        var heat = Math.Max(0, Heat + effect.Heat);
        var boiledOver = heat >= flashpoint.AtHeat;
        if (boiledOver)
        {
            authority += flashpoint.Authority;
            heat = flashpoint.HeatAfter;
        }
        Authority = Math.Clamp(authority, 0, _data.Referee.Authority);
        Heat = heat;
        return boiledOver;
    }

    private void ChangeNerve(Player offender, bool cardShown, int cost, bool playedTools)
    {
        var settings = _data.Match.Nerve;
        var change = (playedTools ? settings.PerIncident : settings.WithoutTools) - cost;
        if (cardShown)
        {
            change += _data.Referee.NervePerCard;
            if (_nerveOnNextCard.Remove(offender, out var bonus)) change += bonus;
        }
        Nerve = Math.Clamp(Nerve + change, 0, settings.Max);
    }

    /// <summary>Books a player or sends him off. A second yellow is a sending-off.</summary>
    private bool ShowCard(Player player, Card card)
    {
        var index = IndexOf(player);
        var sentOff = card == Card.Red || _players[index].Booked;
        _players[index] = _players[index] with { Booked = true, SentOff = sentOff };
        return sentOff;
    }

    private void ChangeMood(Player player, int amount)
    {
        if (amount == 0) return;
        if (amount > 0) SetMood(player, Mood.Behaving);
        // A lectured player behaves for the rest of the match, so nothing winds him up again.
        else if (_players[IndexOf(player)].Mood != Mood.Behaving) SetMood(player, Mood.WoundUp);
        for (var more = amount - 1; more > 0; more--)
        {
            var next = _players.Where(p => p.Player.Side == player.Side && !p.SentOff && p.Mood != Mood.Behaving && p.Trouble > 0)
                .MaxBy(p => p.Trouble);
            if (next is not null) SetMood(next.Player, Mood.Behaving);
        }
    }

    private void SetMood(Player player, Mood mood)
    {
        var index = IndexOf(player);
        _players[index] = _players[index] with { Mood = mood };
    }

    private int IndexOf(Player player) => _players.FindIndex(p => p.Player == player);

    private void Advance()
    {
        var played = _scores.Count;
        Current = Abandoned || played == _data.Match.Moments.Count
            ? null
            : _nextIncident(new(_data.Match.Moments[played], Heat, Players));
    }
}
