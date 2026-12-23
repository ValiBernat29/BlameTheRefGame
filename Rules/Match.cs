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

public sealed record LegsSettings
{
    public required int Start { get; init; }
    public required int AtHalfTime { get; init; }
    public required double MetresPerLeg { get; init; }
}

public sealed record LinesmanSettings
{
    public required double RightPercent { get; init; }
    public required int Heat { get; init; }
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
    public required LegsSettings Legs { get; init; }
    public required LinesmanSettings Linesman { get; init; }
    public required Ratings Ratings { get; init; }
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

public enum Phase
{
    /// <summary>A corner is about to be taken: choose where to stand.</summary>
    Positioning,
    /// <summary>Something happened: make a call.</summary>
    Deciding,
    Over,
}

/// <summary>One match: a run of incidents, each answered with a decision and the tools that deliver it.</summary>
public sealed class Match
{
    private readonly GameData _data;
    private readonly Func<IncidentRequest, Incident> _nextIncident;
    private readonly Hand _hand;
    private readonly List<PlayerState> _players;
    private readonly List<ReviewedCall> _calls = [];
    private readonly Rng _rng;
    private Incident? _incident;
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
        _rng = new Rng(seed);
        _data = data;
        Sight = new Sight(data.Sight);
        _nextIncident = nextIncident ?? (request => data.Incidents.Create(_rng, request, data.Match.WindUpFactor));
        _players = data.Teams.AtKickOff().ToList();
        _hand = new Hand((tools ?? data.Referee.StartingTools).Select(id => data.Tools[id]), data.Match.HandSize, _rng);
        Authority = data.Referee.Authority;
        Heat = data.Match.StartingHeat;
        Nerve = data.Match.Nerve.Start;
        Legs = data.Match.Legs.Start;
        Advance();
    }

    public int Authority { get; private set; }
    public int Heat { get; private set; }
    public int Nerve { get; private set; }
    public int CardsShown { get; private set; }
    public IReadOnlyList<Tool> Hand => _hand.Tools;
    public IReadOnlyList<PlayerState> Players => _players.ToList();

    public int Legs { get; private set; }
    public int CallsMade => _calls.Count;
    public Sight Sight { get; }

    public Phase Phase { get; private set; }

    /// <summary>Who is where. Stays as it was once the match is over.</summary>
    public Scene Scene { get; private set; } = null!;

    /// <summary>Where the referee stood for the incident, or null while still choosing.</summary>
    public Stance? Stance { get; private set; }

    /// <summary>How well the incident was seen.</summary>
    public SightLevel SightLevel { get; private set; }

    /// <summary>What the linesman thinks, once asked. He may be wrong.</summary>
    public Decision? LinesmanSays { get; private set; }

    /// <summary>The incident waiting for a call. Null while choosing where to stand, and once the match is over.</summary>
    public Incident? Current => Phase == Phase.Deciding ? _incident : null;

    public bool Abandoned => Authority == 0;
    public bool IsOver => Phase == Phase.Over;
    public bool BigCallLeft => _bigCallsMade < _data.Match.BigCall.PerMatch;

    /// <summary>The share of correct decisions, from 0 to 1. Stays hidden until the match is over.</summary>
    public double Accuracy => IsOver
        ? _calls.Average(c => c.Score)
        : throw new InvalidOperationException("Accuracy is hidden until full time.");

    /// <summary>Every call and what it deserved. Stays hidden until the match is over.</summary>
    public FullTimeReport Report =>
        new(FullTimeReport.VerdictFor(Authority, Accuracy, _data.Match.Ratings), Accuracy, Authority, _calls.ToList());

    /// <summary>The Legs it takes to get to a spot from where the referee is now.</summary>
    public int LegsTo(Spot spot)
    {
        var metres = Scene.RefereeStart.DistanceTo(spot);
        return (int)(metres / _data.Match.Legs.MetresPerLeg) + (metres > _data.Referee.ExtraLegBeyond ? 1 : 0);
    }

    /// <summary>Why the referee can't stand somewhere, or null if they can.</summary>
    public string? WhyNotStandAt(Spot spot)
    {
        if (Phase != Phase.Positioning) return "This isn't the time to move.";
        if (Math.Abs(spot.X) > 34 || spot.Y is < 0 or > 40) return "That's off the pitch.";
        if (Scene.Bodies.Any(b => b.Spot.DistanceTo(spot) < 2 * _data.Sight.BodyRadius)) return "Somebody is already standing there.";
        return LegsTo(spot) > Legs ? "You don't have the Legs." : null;
    }

    /// <summary>Takes up a position for a corner. The corner is then taken and something happens.</summary>
    public SightLevel StandAt(Stance stance)
    {
        if (WhyNotStandAt(stance.Position) is { } reason) throw new ArgumentException(reason, nameof(stance));
        Legs -= LegsTo(stance.Position);
        WatchFrom(stance);
        return SightLevel;
    }

    /// <summary>
    /// Asks the linesman what he saw. It is free, he is sometimes wrong, and the crowd doesn't like the delay.
    /// </summary>
    public Decision AskLinesman()
    {
        var incident = Current ?? throw new InvalidOperationException("There is nothing to ask about.");
        if (LinesmanSays is { } already) return already;
        var isRight = _rng.NextDouble() * 100 < _data.Match.Linesman.RightPercent;
        var mistake = _rng.Pick(_data.Incidents.TruthsFor(incident.Situation.Kind), 
            t => t.Restart == incident.Truth.Restart && t.Card == incident.Truth.Card ? 0 : 1).Truth;
        var opinion = isRight ? incident.Truth : mistake;
        LinesmanSays = new(opinion.Restart, opinion.Card);
        return LinesmanSays.Value;
    }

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
            if (LinesmanSays is not null && unused[index].RulesOutLinesman) return "You have already asked the linesman.";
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

    /// <summary>
    /// What a call would do to Authority and Heat, if it turns out right and if it turns out wrong.
    /// The two only differ when the replay is played. Neither says which one it is.
    /// </summary>
    public (Effect IfRight, Effect IfWrong) Preview(Decision decision, Delivery delivery) =>
        (EffectOf(decision, delivery, right: true), EffectOf(decision, delivery, right: false));

    public CallResult Decide(Decision decision, Delivery? delivery = null)
    {
        delivery ??= Delivery.Plain;
        var incident = Current ?? throw new InvalidOperationException("There is nothing to decide.");
        if (WhyNot(decision, delivery) is { } reason) throw new ArgumentException(reason, nameof(delivery));

        var against = incident.Situation.GoesAgainst(decision.Restart);
        var offender = incident.PlayerAgainst(decision.Restart);
        var score = Scoring.Score(incident, decision);
        var right = score == 1;
        var cardShown = decision.Card != Card.None;
        int Total(ToolEffectKind kind) => TotalOf(kind, decision, delivery, right);

        var effect = EffectOf(decision, delivery, right);
        if (cardShown) CardsShown++;
        if (_favoursOwed[against] > 0) _favoursOwed[against]--;
        var boiledOver = ChangeAuthorityAndHeat(effect);
        var sentOff = cardShown && ShowCard(offender, decision.Card);
        ChangeNerve(offender, cardShown, CostOf(delivery), playedTools: delivery.Tools.Count > 0);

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

        _calls.Add(new(Scene.Moment, incident, SightLevel, decision, score));
        _hand.Refill(delivery.Keep is null ? null : _data.Tools[delivery.Keep], Total(ToolEffectKind.DrawTools));
        Advance();
        var replay = delivery.BigCall || delivery.Tools.Any(id => _data.Tools[id].PlaysReplay);
        return new(effect, boiledOver, Authority, Heat, Nerve, Abandoned, sentOff ? offender : null, replay ? right : null);
    }

    /// <summary>The change to Authority and Heat from a call and everything played with it. Changes nothing itself.</summary>
    private Effect EffectOf(Decision decision, Delivery delivery, bool right)
    {
        var situation = Current?.Situation ?? throw new InvalidOperationException("There is nothing to decide.");
        var against = situation.GoesAgainst(decision.Restart);
        int Total(ToolEffectKind kind) => TotalOf(kind, decision, delivery, right);

        // What the call itself costs.
        var (callAuthority, callHeat) = _data.Calls.EffectOf(situation, decision, Heat);
        if (decision.Card != Card.None)
        {
            var cardHeat = _data.Calls.CardEffect(decision.Card, against).Heat + _data.Referee.HeatPerCard;
            callHeat += _data.Referee.HeatPerCard;
            if (_cardsWithoutHeat > 0) callHeat -= cardHeat;
            if (_cardsWithoutHeat < 0) callHeat += cardHeat;
        }
        if (_favoursOwed[against] > 0)
        {
            callAuthority += _data.Match.Favour.Authority;
            callHeat += _data.Match.Favour.Heat;
        }
        if (_quietCalls > 0) callAuthority = Math.Max(0, callAuthority);
        callAuthority = -Cut(-callAuthority,
            Total(ToolEffectKind.CutCallAuthority) + (SightLevel == SightLevel.Sharp ? _data.Sight.SharpSavesAuthority : 0));
        callHeat = Cut(callHeat, Total(ToolEffectKind.CutCallHeat));

        // What the delivery adds.
        var effect = new Effect(callAuthority, callHeat
            + Total(ToolEffectKind.Heat) + Total(ToolEffectKind.HeatPerCardShown) + Total(ToolEffectKind.HeatByReplay));
        if (LinesmanSays is not null) effect += new Effect(0, _data.Match.Linesman.Heat);
        if (delivery.BigCall) effect += right ? _data.Match.BigCall.Right : _data.Match.BigCall.Wrong;
        return effect;
    }

    /// <summary>Adds up one kind of effect over all the tools played.</summary>
    private int TotalOf(ToolEffectKind kind, Decision decision, Delivery delivery, bool right)
    {
        var cardsShown = CardsShown + (decision.Card != Card.None ? 1 : 0); // This call's card counts.
        return delivery.Tools.SelectMany(id => _data.Tools[id].Effects).Where(e => e.Kind == kind).Sum(e =>
        {
            var amount = !delivery.BigCall ? e.Normal : right ? e.BigRight : e.BigWrong;
            return kind switch
            {
                ToolEffectKind.HeatPerCardShown => amount * Math.Min(cardsShown, e.CardLimit!.Value),
                ToolEffectKind.HeatByReplay => right ? amount : -amount,
                _ => amount,
            };
        });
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

    private void WatchFrom(Stance stance)
    {
        Stance = stance;
        var players = Scene.Bodies.Select(b => b.Player).ToList();
        SightLevel = Sight.LevelOf(stance, Scene.Spots, players.IndexOf(_incident!.Attacker), players.IndexOf(_incident.Defender));
        Phase = Phase.Deciding;
    }

    private void Advance()
    {
        var moments = _data.Match.Moments;
        if (Abandoned || CallsMade == moments.Count)
        {
            Phase = Phase.Over;
            return;
        }
        if (CallsMade > 0 && CallsMade == moments.Count / 2)
            Legs = Math.Min(_data.Match.Legs.Start, Legs + _data.Match.Legs.AtHalfTime);

        var moment = moments[CallsMade];
        LinesmanSays = null;
        Stance = null;
        _incident = _nextIncident(new(moment, Heat, Players));
        Scene = _data.Scenes.Create(_rng, moment, _incident, _players, _data.Teams, _data.Match.Legs.Start - Legs);
        if (moment == Moment.Corner) Phase = Phase.Positioning;
        else WatchFrom(new(Scene.RefereeStart, new(0, 0))); // Open play is seen from wherever the referee ended up.
    }
}
