using System.Text.Json;

namespace BlameTheRef.Rules;

/// <summary>When an incident happens. Small incidents come from open play, big moments are corners and free kicks.</summary>
public enum Moment { OpenPlay, Corner, FreeKick }

/// <summary>What really happened, and the call it deserved. Hidden from the player until full time.</summary>
/// <param name="AfterAdvantage">The card still due once advantage has been played, if that is different.</param>
public sealed record Truth(string Id, IncidentKind Kind, Restart Restart, Card Card, Card? AfterAdvantage = null, Facts? Facts = null);

/// <param name="Attacker">The player who went down, was held, or played the ball at an arm.</param>
/// <param name="Defender">The player who challenged him, held him, or was hit by the ball.</param>
public sealed record Incident(Situation Situation, Truth Truth, Player Attacker, Player Defender)
{
    /// <summary>The player a call goes against.</summary>
    public Player PlayerAgainst(Restart restart) =>
        Situation.GoesAgainst(restart) == Attacker.Side ? Attacker : Defender;

    /// <summary>The reasons in the Laws for the call this deserved.</summary>
    public IReadOnlyList<Ground> Grounds => Truth.Facts is { } facts ? Law.Judge(facts, Situation).Grounds : [];
}

/// <summary>What the next incident depends on. All of it is public.</summary>
/// <param name="Attackers">The side with the ball, if the last call decided it.</param>
public sealed record IncidentRequest(Moment Moment, int Heat, IReadOnlyList<PlayerState> Players, Side? Attackers = null);

/// <summary>Part of the pitch where something can happen, counted from the goal under attack at 0,0.</summary>
public sealed record PlaceOdds
{
    public required string Name { get; init; }
    public required double Weight { get; init; }
    public required Spot From { get; init; }
    public required Spot To { get; init; }
    /// <summary>The fewest and the most defenders between it and the goal, besides the goalkeeper.</summary>
    public required int CoverFrom { get; init; }
    public required int CoverTo { get; init; }
    /// <summary>What tends to happen here, as shares.</summary>
    public required IReadOnlyDictionary<IncidentKind, double> Kinds { get; init; }
}

/// <summary>What each kind of moment can throw up. These odds are public facts, so they never depend on the truth.</summary>
public sealed record MomentOdds
{
    public required Moment Moment { get; init; }
    public required double AdvantagePercent { get; init; }
    public required double HomeAttacksPercent { get; init; }
    public required IReadOnlyList<PlaceOdds> Places { get; init; }
}

/// <summary>One possible truth, with its share of similar-looking incidents at Heat 0 and at Heat 100.</summary>
public sealed record TruthOdds
{
    public required string Id { get; init; }
    public required IncidentKind Kind { get; init; }
    public required Facts Facts { get; init; }
    public required double CalmPercent { get; init; }
    public required double BoilingPercent { get; init; }

    /// <summary>This, if it happened here: the Laws say what it deserves.</summary>
    public Truth In(Situation situation)
    {
        var ruling = Law.Judge(Facts, situation);
        return new(Id, Kind, ruling.Restart, ruling.Card, ruling.AfterAdvantage, Facts);
    }

    public double PercentAt(int heat) => CalmPercent + (BoilingPercent - CalmPercent) * heat / 100.0;
}

/// <summary>Creates incidents. The numbers live in Data/incidents.json.</summary>
public sealed record IncidentTable
{
    /// <summary>The penalty area reaches this far from the middle and from the goal line.</summary>
    public const double BoxWidth = 20.15, BoxDepth = 16.5;

    public required AttackSettings Attack { get; init; }
    public required IReadOnlyList<MomentOdds> Moments { get; init; }
    public required IReadOnlyList<TruthOdds> Truths { get; init; }

    public static IncidentTable Parse(string json)
    {
        var table = GameData.Parse<IncidentTable>(json);

        foreach (var moment in Enum.GetValues<Moment>())
            if (table.Moments.Count(m => m.Moment == moment) != 1)
                throw new JsonException($"There must be exactly one set of odds for {moment}.");
        if (table.Moments.Any(m => new[] { m.AdvantagePercent, m.HomeAttacksPercent }.Any(p => p is < 0 or > 100)))
            throw new JsonException("Moment odds must be between 0 and 100.");
        foreach (var place in table.Moments.SelectMany(m => m.Places))
            if (place.Weight <= 0 || place.CoverFrom < 0 || place.CoverTo < place.CoverFrom || place.Kinds.Values.All(w => w <= 0)
                || place.Kinds.Values.Any(w => w < 0) || place.From.X < 0 || place.To.X is < 0 or > 33 || place.From.Y < 1 || place.To.Y > 104)
                throw new JsonException($"The place called {place.Name} doesn't work.");
        if (table.Moments.Any(m => m.Places.Count == 0)) throw new JsonException("Every moment needs somewhere to happen.");
        if (table.Truths.Select(t => t.Id).Distinct().Count() != table.Truths.Count)
            throw new JsonException("Two truths share an id.");
        if (table.Truths.Any(t => t.CalmPercent < 0 || t.BoilingPercent < 0))
            throw new JsonException("Truth odds can't be negative.");
        foreach (var kind in Enum.GetValues<IncidentKind>())
        {
            var truths = table.TruthsFor(kind).ToList();
            if (Math.Abs(truths.Sum(t => t.CalmPercent) - 100) > 0.001 || Math.Abs(truths.Sum(t => t.BoilingPercent) - 100) > 0.001)
                throw new JsonException($"The odds for {kind} must add up to 100, both calm and boiling.");
        }
        return table;
    }

    public IEnumerable<TruthOdds> TruthsFor(IncidentKind kind) => Truths.Where(t => t.Kind == kind);

    /// <summary>
    /// Decides where and between whom, then what really happened. Always takes the same eleven numbers from the
    /// generator, so neither these facts nor the next incident can hint at what was rolled.
    /// </summary>
    public Incident Create(Rng rng, IncidentRequest request, double windUpFactor)
    {
        var odds = Moments.Single(m => m.Moment == request.Moment);
        bool Chance(double percent) => rng.NextDouble() * 100 < percent;

        var place = rng.Pick(odds.Places, p => p.Weight);
        var kind = rng.Pick(place.Kinds, k => k.Value).Key;
        var rolled = Chance(odds.HomeAttacksPercent) ? Side.Home : Side.Away;
        var attackers = request.Attackers ?? rolled;
        var attacker = PickPlayer(p => p.Player.Side == attackers);
        var defender = PickPlayer(p => p.Player.Side != attackers);
        var advantageOn = Chance(odds.AdvantagePercent);
        var x = rng.Between(place.From.X, place.To.X);
        var where = new Spot(Chance(50) ? x : -x, rng.Between(place.From.Y, place.To.Y));
        var cover = place.CoverFrom + rng.Next(place.CoverTo - place.CoverFrom + 1);

        Situation situation;
        if (request.Moment != Moment.OpenPlay)
            situation = new(kind, attackers, InBox: true, advantageOn) { SetPiece = true }; // The scene decides exactly where.
        else
        {
            // A team that has lost players may not have that many left to cover.
            cover = Math.Min(cover, request.Players.Count(p => p.Player.Side != attackers && !p.SentOff && p.Trouble > 0) - 1);
            situation = new(kind, attackers, Math.Abs(where.X) < BoxWidth && where.Y < BoxDepth, advantageOn)
            {
                Where = where, Covering = cover,
                // Nobody has the ball while it is in the air, so there is no attack to stop yet.
                Attack = kind == IncidentKind.Aerial ? Rules.Attack.None : Attack.Of(where, cover),
            };
        }
        return new(situation, PickTruth(rng, situation, request.Heat, attacker.Mood, defender.Mood, windUpFactor), attacker.Player, defender.Player);

        PlayerState PickPlayer(Func<PlayerState, bool> onThisSide) =>
            rng.Pick(request.Players.Where(onThisSide), p => p.SentOff ? 0 : p.Trouble);
    }

    /// <summary>Decides what really happened between two players.</summary>
    public Truth PickTruth(Rng rng, Situation situation, int heat, Mood attacker, Mood defender, double windUpFactor)
    {
        return rng.Pick(TruthsFor(situation.Kind), t => t.PercentAt(heat) * (t.Facts switch
        {
            { Offence: Offence.None } => 1,
            { ByAttacker: true } => Weight(attacker),
            _ => Weight(defender),
        })).In(situation);

        double Weight(Mood mood) => mood switch { Mood.Behaving => 0, Mood.WoundUp => windUpFactor, _ => 1 };
    }
}
