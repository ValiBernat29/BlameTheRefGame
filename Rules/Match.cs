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

/// <summary>What Authority is good for: whether the players listen.</summary>
public sealed record RespectSettings
{
    /// <summary>With at least this much, every call adds less Heat.</summary>
    public required int From { get; init; }
    public required int SavesHeat { get; init; }
    /// <summary>With less than this, every tool costs more Nerve and nobody takes a warning.</summary>
    public required int IgnoredBelow { get; init; }
    public required int ExtraNerve { get; init; }
}

/// <summary>The time to decide once Heat has reached some level.</summary>
public sealed record ClockSetting
{
    public required int FromHeat { get; init; }
    public required int Seconds { get; init; }
}

/// <summary>A word with two players before the kick.</summary>
public sealed record WordSettings
{
    public required int Nerve { get; init; }
    public required int Heat { get; init; }
}

/// <summary>What it is worth to mind the wall yourself.</summary>
public sealed record WallSettings
{
    public required int Heat { get; init; }
    /// <summary>How often trouble in the wall is put off by the referee standing there.</summary>
    public required double BehavesPercent { get; init; }
}

/// <summary>The further away it was, the less the linesman's opinion is worth.</summary>
public sealed record LinesmanSettings
{
    /// <summary>How often he is right about something within NearMetres.</summary>
    public required double NearPercent { get; init; }
    public required double NearMetres { get; init; }
    public required double PercentLostPerMetre { get; init; }
    /// <summary>He is never worse than this.</summary>
    public required double FarPercent { get; init; }
    /// <summary>Beyond this he can say who fouled whom, but not how bad it was.</summary>
    public required double CardWithin { get; init; }
    public required int Heat { get; init; }

    public double RightPercentAt(double metres) =>
        Math.Clamp(NearPercent - PercentLostPerMetre * (metres - NearMetres), FarPercent, NearPercent);
}

/// <summary>What the linesman thinks he saw.</summary>
/// <param name="Card">Null if he was too far away to say.</param>
public readonly record struct Advice(Restart Restart, Card? Card);

/// <summary>Calls in a row against the same side. After a while everybody notices, whoever is right.</summary>
public sealed record LeanSettings
{
    /// <summary>The first call in a row that costs extra.</summary>
    public required int From { get; init; }
    /// <summary>The extra cost of that call, and again for each one after it.</summary>
    public required Effect Each { get; init; }
    public required int AtMost { get; init; }
}

/// <summary>One way to spend half-time, and what it gives.</summary>
public sealed record HalfTimeTalk
{
    public required string Id { get; init; }
    public required string Name { get; init; }
    public int Authority { get; init; }
    public int Heat { get; init; }
    public int Nerve { get; init; }
    public int Legs { get; init; }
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
    public required LeanSettings Lean { get; init; }
    public required RespectSettings Respect { get; init; }
    /// <summary>From cool to hot. Below the first there is no clock.</summary>
    public required IReadOnlyList<ClockSetting> Clock { get; init; }
    /// <summary>The extra cost of not deciding in time, on top of playing on.</summary>
    public required Effect TooSlow { get; init; }
    public required int LookAgainNerve { get; init; }
    public required WordSettings Word { get; init; }
    public required WallSettings Wall { get; init; }
    /// <summary>The choices at half-time. With none, the second half starts straight away.</summary>
    public required IReadOnlyList<HalfTimeTalk> HalfTime { get; init; }
    public required Ratings Ratings { get; init; }
    /// <summary>How many times likelier a wound-up player is to be at fault.</summary>
    public required double WindUpFactor { get; init; }
    /// <summary>A free kick given further from goal than this is just passed sideways.</summary>
    public required double FreeKickWithin { get; init; }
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
    /// <summary>A corner or free kick is about to be taken: choose where to stand.</summary>
    Positioning,
    /// <summary>Something happened: make a call.</summary>
    Deciding,
    /// <summary>Half-time: choose how to spend it.</summary>
    HalfTime,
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
    private bool _askedLinesman, _hadHalfTime;
    private (Incident Incident, Decision Decision)? _last;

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
    public Advice? LinesmanSays { get; private set; }

    /// <summary>How far the linesman was from it, in metres. Everybody can see that.</summary>
    public double LinesmanMetres => Scene.PairOf(_incident!.Attacker) is >= 0 and var pair
        ? MetresToLinesman(Scene.Pairs[pair].Attacker, Scene.Pairs[pair].Defender)
        : MetresToLinesman(Scene.Bodies.ToList().FindIndex(b => b.Player == _incident.Attacker), Scene.Bodies.ToList().FindIndex(b => b.Player == _incident.Defender));

    private double MetresToLinesman(int first, int second) => Scene.Linesman.DistanceTo((Scene.Spots[first] + Scene.Spots[second]) * 0.5);

    /// <summary>How often he is right from there.</summary>
    public double LinesmanPercent => _data.Match.Linesman.RightPercentAt(LinesmanMetres);

    /// <summary>The side the last calls all went against, and how many of them there were.</summary>
    public (Side Side, int Calls)? Leaning { get; private set; }

    /// <summary>What a call against this side costs extra, because of the ones before it.</summary>
    public Effect LeanCost(Side against)
    {
        var lean = _data.Match.Lean;
        var steps = Leaning is { } l && l.Side == against ? Math.Clamp(l.Calls + 2 - lean.From, 0, lean.AtMost) : 0;
        return new(lean.Each.Authority * steps, lean.Each.Heat * steps);
    }

    /// <summary>The pair that has been spoken to before this kick, or null.</summary>
    public int? Warned { get; private set; }

    /// <summary>Whether the referee has gone over this incident again.</summary>
    public bool LookedAgain { get; private set; }

    /// <summary>With high Authority, calls add less Heat.</summary>
    public bool Respected => Authority >= _data.Match.Respect.From;

    /// <summary>With low Authority, tools cost more and nobody takes a warning.</summary>
    public bool Ignored => Authority < _data.Match.Respect.IgnoredBelow;

    /// <summary>The time there is to decide, or null if nobody is in a hurry. Hotter matches give less.</summary>
    public int? SecondsToDecide => SecondsAt(Heat);

    public int? SecondsAt(int heat) => _data.Match.Clock.LastOrDefault(c => heat >= c.FromHeat)?.Seconds;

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

    /// <summary>How far the referee can still go before a kick, in metres.</summary>
    public double Reach
    {
        get
        {
            // Beyond some distance the last Leg goes on the extra cost.
            var (perLeg, extraBeyond) = (_data.Match.Legs.MetresPerLeg, _data.Referee.ExtraLegBeyond);
            return Math.Max(Math.Min(extraBeyond, perLeg * (Legs + 1)), perLeg * Legs);
        }
    }

    /// <summary>Why the referee can't stand somewhere, or null if they can.</summary>
    public string? WhyNotStandAt(Spot spot)
    {
        if (Phase != Phase.Positioning) return "This isn't the time to move.";
        if (Math.Abs(spot.X) > 34 || spot.Y is < 0 or > 40) return "That's off the pitch.";
        if (Scene.Bodies.Any(b => b.Spot.DistanceTo(spot) < 2 * _data.Sight.BodyRadius)) return "Somebody is already standing there.";
        return LegsTo(spot) > Legs ? "You don't have the Legs." : null;
    }

    /// <summary>Puts the referee or the linesman in charge of the wall. Can be changed until the referee takes up a position.</summary>
    public void MindWall(WallMinder minder)
    {
        if (Phase != Phase.Positioning || Scene.FreeKick is null) throw new InvalidOperationException("There is no wall to mind.");
        Scene = _data.Scenes.MindWall(Scene, minder);
    }

    /// <summary>Why a pair can't be warned, or null if they can.</summary>
    public string? WhyNotWarn(int pair)
    {
        if (Phase != Phase.Positioning || pair < 0 || pair >= Scene.Pairs.Count) return "There is nobody to talk to.";
        if (Warned is not null) return "One word before each kick is plenty.";
        if (Ignored) return "Nobody is listening to you any more.";
        return _data.Match.Word.Nerve > Nerve ? "You don't have the Nerve." : null;
    }

    /// <summary>Has a word with two players before the kick. If they were going to be trouble, it will be somebody else.</summary>
    public void Warn(int pair)
    {
        if (WhyNotWarn(pair) is { } reason) throw new ArgumentException(reason, nameof(pair));
        Warned = pair;
        Nerve -= _data.Match.Word.Nerve;
        Heat = Math.Max(0, Heat + _data.Match.Word.Heat);
    }

    /// <summary>Why the referee can't go over the incident again, or null if they can.</summary>
    public string? WhyNotLookAgain()
    {
        if (Phase != Phase.Deciding || LookedAgain || SightLevel == SightLevel.Unseen) return "There is nothing more to see.";
        return _data.Match.LookAgainNerve > Nerve ? "You don't have the Nerve." : null;
    }

    /// <summary>Goes over an incident that was seen once more, slowly.</summary>
    public void LookAgain()
    {
        if (WhyNotLookAgain() is { } reason) throw new InvalidOperationException(reason);
        Nerve -= _data.Match.LookAgainNerve;
        LookedAgain = true;
    }

    /// <summary>Takes up a position for a corner or free kick. It is then taken and something happens.</summary>
    public SightLevel StandAt(Stance stance)
    {
        if (WhyNotStandAt(stance.Position) is { } reason) throw new ArgumentException(reason, nameof(stance));
        Legs -= LegsTo(stance.Position);
        var minding = Scene.FreeKick?.Minder;
        if (minding == WallMinder.Referee) Heat = Math.Max(0, Heat + _data.Match.Wall.Heat);
        MoveTrouble();
        WatchFrom(stance);
        // The linesman was standing right there, so he has an opinion without being asked.
        if (minding == WallMinder.Linesman && TroubleIn == Zone.Wall) LinesmanSays = OpinionOfLinesman();
        return SightLevel;
    }

    private Zone? TroubleIn => Scene.PairOf(_incident!.Attacker) is >= 0 and var pair ? Scene.Pairs[pair].Zone : null;

    /// <summary>A word, or the referee's presence at the wall, makes trouble happen somewhere else.</summary>
    private void MoveTrouble()
    {
        var before = Scene.PairOf(_incident!.Attacker);
        var watched = Scene.FreeKick?.Minder == WallMinder.Referee && _rng.NextDouble() * 100 < _data.Match.Wall.BehavesPercent;
        bool Behaves(int p) => p == Warned || (watched && Scene.Pairs[p].Zone == Zone.Wall);
        var after = before;
        if (before >= 0 && Behaves(before))
        {
            var habit = Scene.Moment == Moment.Corner ? _data.Teams.Of(Scene.Attackers).CornerHabit : (Zone?)null;
            var others = Enumerable.Range(0, Scene.Pairs.Count).Where(p => p != before && !Behaves(p))
                .Select(p => (Pair: p, Weight: _data.Scenes.WeightOf(Scene.Pairs[p].Zone, Scene.Bodies[Scene.Pairs[p].Attacker].Tell is not null, habit, _incident.Situation.Kind)))
                .Where(p => p.Weight > 0).ToList();
            if (others.Count > 0) after = _rng.Pick(others, p => p.Weight).Pair;
        }
        if (after != before)
        {
            var (attacker, defender) = (Scene.Bodies[Scene.Pairs[after].Attacker].Player, Scene.Bodies[Scene.Pairs[after].Defender].Player);
            var truth = _data.Incidents.PickTruth(_rng, _incident.Situation, Heat,
                _players[IndexOf(attacker)].Mood, _players[IndexOf(defender)].Mood, _data.Match.WindUpFactor);
            _incident = _incident with { Attacker = attacker, Defender = defender, Truth = truth };
        }
        if (TroubleIn is { } zone && Scene.FreeKick is not null)
        {
            // Now it is known where it happens, the Laws may see it differently.
            var situation = _incident.Situation with { InBox = zone != Zone.Wall };
            var truth = _data.Incidents.Truths.FirstOrDefault(t => t.Id == _incident.Truth.Id)?.In(situation) ?? _incident.Truth;
            _incident = _incident with { Situation = situation, Truth = truth };
        }
    }

    /// <summary>Spends half-time one way, and starts the second half.</summary>
    public void SpendHalfTime(string id)
    {
        if (Phase != Phase.HalfTime) throw new InvalidOperationException("It isn't half-time.");
        var talk = _data.Match.HalfTime.FirstOrDefault(t => t.Id == id) ?? throw new ArgumentException($"There is no half-time talk called '{id}'.", nameof(id));
        Authority = Math.Clamp(Authority + talk.Authority, 1, _data.Referee.MaxAuthority);
        Heat = Math.Max(0, Heat + talk.Heat);
        Nerve = Math.Clamp(Nerve + talk.Nerve, 0, _data.Match.Nerve.Max);
        Legs = Math.Clamp(Legs + talk.Legs, 0, _data.Match.Legs.Start);
        _hadHalfTime = true;
        Advance();
    }

    /// <summary>Why the linesman can't be asked, or null if he can.</summary>
    public string? WhyNotAskLinesman()
    {
        if (Current is null) return "There is nothing to ask about.";
        return Scene.FreeKick?.Minder == WallMinder.Linesman && LinesmanSays is null ? "He was watching the wall." : null;
    }

    /// <summary>
    /// Asks the linesman what he saw. The further away he was, the more often he is wrong. The crowd doesn't like the delay.
    /// </summary>
    public Advice AskLinesman()
    {
        if (WhyNotAskLinesman() is { } reason) throw new InvalidOperationException(reason);
        if (LinesmanSays is { } already) return already;
        _askedLinesman = true;
        LinesmanSays = OpinionOfLinesman();
        return LinesmanSays.Value;
    }

    private Advice OpinionOfLinesman()
    {
        var incident = _incident!;
        var isRight = _rng.NextDouble() * 100 < LinesmanPercent;
        var seesCard = LinesmanMetres <= _data.Match.Linesman.CardWithin;
        Advice About(Truth truth) => new(truth.Restart, seesCard ? truth.Card : null);
        var correct = About(incident.Truth);
        var mistake = _rng.Pick(_data.Incidents.TruthsFor(incident.Situation.Kind).Select(t => About(t.In(incident.Situation))), a => a == correct ? 0 : 1);
        return isRight ? correct : mistake;
    }

    /// <summary>The Nerve a delivery costs.</summary>
    public int CostOf(Delivery delivery) =>
        delivery.Tools.Sum(id => CostOf(_data.Tools[id])) + (delivery.BigCall ? _data.Match.BigCall.ExtraNerve : 0);

    /// <summary>The Nerve one tool costs now.</summary>
    public int CostOf(Tool tool) => tool.Nerve + (Ignored ? _data.Match.Respect.ExtraNerve : 0);

    /// <summary>Why a call can't be delivered this way, or null if it can. The decision itself is never the problem.</summary>
    public string? WhyNot(Decision decision, Delivery delivery)
    {
        var unused = _hand.Tools.ToList();
        foreach (var id in delivery.Tools)
        {
            var index = unused.FindIndex(t => t.Id == id);
            if (index < 0) return $"{id} is not in your hand.";
            if (_askedLinesman && unused[index].RulesOutLinesman) return "You have already asked the linesman.";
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

    public CallResult Decide(Decision decision, Delivery? delivery = null) => Decide(decision, delivery ?? Delivery.Plain, tooSlow: false);

    /// <summary>The clock has run out: play goes on without a decision, and everybody noticed.</summary>
    public CallResult RunOutOfTime() => Decide(new(Restart.PlayOn), Delivery.Plain, tooSlow: true);

    private CallResult Decide(Decision decision, Delivery delivery, bool tooSlow)
    {
        var incident = Current ?? throw new InvalidOperationException("There is nothing to decide.");
        if (WhyNot(decision, delivery) is { } reason) throw new ArgumentException(reason, nameof(delivery));

        var against = incident.Situation.GoesAgainst(decision.Restart);
        var offender = incident.PlayerAgainst(decision.Restart);
        var score = Scoring.Score(incident, decision);
        var right = score == 1;
        var cardShown = decision.Card != Card.None;
        int Total(ToolEffectKind kind) => TotalOf(kind, decision, delivery, right);

        var effect = EffectOf(decision, delivery, right) + (tooSlow ? _data.Match.TooSlow : default);
        var cost = CostOf(delivery); // Before Authority changes, because that can change the price.
        if (cardShown) CardsShown++;
        if (_favoursOwed[against] > 0) _favoursOwed[against]--;
        var boiledOver = ChangeAuthorityAndHeat(effect);
        var sentOff = cardShown && ShowCard(offender, decision.Card);
        ChangeNerve(offender, cardShown, cost, playedTools: delivery.Tools.Count > 0);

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

        Leaning = (against, Leaning is { } before && before.Side == against ? before.Calls + 1 : 1);
        _calls.Add(new(Scene.Moment, incident, SightLevel, decision, score, tooSlow));
        _last = (incident, decision);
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
        var lean = LeanCost(against);
        callAuthority += lean.Authority;
        callHeat += lean.Heat;
        if (_quietCalls > 0) callAuthority = Math.Max(0, callAuthority);
        if (Respected) callHeat = Cut(callHeat, _data.Match.Respect.SavesHeat);

        // What the view and the delivery add.
        var effect = new Effect(callAuthority + (SightLevel == SightLevel.Sharp ? _data.Sight.SharpAuthority : 0) + Total(ToolEffectKind.Authority), callHeat
            + Total(ToolEffectKind.Heat) + Total(ToolEffectKind.HeatPerCardShown) + Total(ToolEffectKind.HeatByReplay));
        if (_askedLinesman) effect += new Effect(0, _data.Match.Linesman.Heat);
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
        Authority = Math.Clamp(authority, 0, _data.Referee.MaxAuthority);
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
        SightLevel = LevelFrom(stance);
        Phase = Phase.Deciding;
    }

    private SightLevel LevelFrom(Stance stance)
    {
        var players = Scene.Bodies.Select(b => b.Player).ToList();
        return Sight.LevelOf(stance, Scene.Spots, players.IndexOf(_incident!.Attacker), players.IndexOf(_incident.Defender));
    }

    /// <summary>
    /// A free kick just given in open play, near enough to put into the box: who takes it, and where from, counted from
    /// the goal they attack. It is taken next, in place of a corner.
    /// </summary>
    private (Side Side, Spot At)? FreeKickNext
    {
        get
        {
            if (_last is not ({ Situation: { InBox: false } situation }, { Restart: Restart.FoulByAttacker or Restart.FoulByDefender } decision)
                || _calls[^1].Moment != Moment.OpenPlay) return null;
            // A free kick to the defenders is counted from the other goal.
            var at = decision.Restart == Restart.FoulByDefender ? situation.Where : new Spot(-situation.Where.X, 105 - situation.Where.Y);
            var side = situation.GoesAgainst(decision.Restart) == Side.Home ? Side.Away : Side.Home;
            return at.Length <= _data.Match.FreeKickWithin ? (side, at) : null;
        }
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
        {
            if (!_hadHalfTime) Legs = Math.Min(_data.Match.Legs.Start, Legs + _data.Match.Legs.AtHalfTime);
            if (!_hadHalfTime && _data.Match.HalfTime.Count > 0)
            {
                Phase = Phase.HalfTime;
                return;
            }
        }

        var moment = moments[CallsMade];
        var freeKick = moment == Moment.Corner ? FreeKickNext : null;
        if (freeKick is not null) moment = Moment.FreeKick;
        (LinesmanSays, _askedLinesman, Stance, Warned, LookedAgain) = (null, false, null, null, false);
        _incident = _nextIncident(new(moment, Heat, Players, freeKick?.Side));
        Scene = _data.Scenes.Create(_rng, moment, _incident, _players, _data.Teams, _data.Match.Legs.Start - Legs, freeKick?.At);
        if (Scene.IsSetPiece) Phase = Phase.Positioning;
        else WatchFrom(new(Scene.RefereeStart, _incident.Situation.Where)); // Open play is seen from wherever the referee ended up.
    }
}
