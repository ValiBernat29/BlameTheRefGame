using System.Text.Json;

namespace BlameTheRef.Rules;

/// <summary>When an incident happens. Small incidents come from open play, big moments are corners and free kicks.</summary>
public enum Moment { OpenPlay, Corner, FreeKick }

public enum IncidentType { Tackle, Dive, ShirtPull }

/// <summary>What really happened, and the call it deserved. Hidden from the player until full time.</summary>
public sealed record Truth(string Id, IncidentType Type, Restart Restart, Card Card)
{
    /// <summary>What it looks like: a dive passes for a tackle.</summary>
    public IncidentKind LooksLike => Type == IncidentType.ShirtPull ? IncidentKind.ShirtPull : IncidentKind.Challenge;
}

/// <param name="Attacker">The player who went down or was held.</param>
/// <param name="Defender">The player who challenged or held him.</param>
public sealed record Incident(Situation Situation, Truth Truth, Player Attacker, Player Defender)
{
    /// <summary>The player a call goes against.</summary>
    public Player PlayerAgainst(Restart restart) =>
        Situation.GoesAgainst(restart) == Attacker.Side ? Attacker : Defender;
}

/// <summary>What the next incident depends on. All of it is public.</summary>
/// <param name="Attackers">The side with the ball, if the last call decided it.</param>
public sealed record IncidentRequest(Moment Moment, int Heat, IReadOnlyList<PlayerState> Players, Side? Attackers = null);

/// <summary>What each kind of moment can throw up. These odds are public facts, so they never depend on the truth.</summary>
public sealed record MomentOdds
{
    public required Moment Moment { get; init; }
    public required double ShirtPullPercent { get; init; }
    public required double InBoxPercent { get; init; }
    public required double AdvantagePercent { get; init; }
    public required double HomeAttacksPercent { get; init; }
}

/// <summary>One possible truth, with its share of similar-looking incidents at Heat 0 and at Heat 100.</summary>
public sealed record TruthOdds
{
    public required string Id { get; init; }
    public required IncidentType Type { get; init; }
    public required Restart Restart { get; init; }
    public required Card Card { get; init; }
    public required double CalmPercent { get; init; }
    public required double BoilingPercent { get; init; }

    public Truth Truth => new(Id, Type, Restart, Card);

    public double PercentAt(int heat) => CalmPercent + (BoilingPercent - CalmPercent) * heat / 100.0;
}

/// <summary>Creates incidents. The numbers live in Data/incidents.json.</summary>
public sealed record IncidentTable
{
    public required IReadOnlyList<MomentOdds> Moments { get; init; }
    public required IReadOnlyList<TruthOdds> Truths { get; init; }

    public static IncidentTable Parse(string json)
    {
        var table = GameData.Parse<IncidentTable>(json);

        foreach (var moment in Enum.GetValues<Moment>())
            if (table.Moments.Count(m => m.Moment == moment) != 1)
                throw new JsonException($"There must be exactly one set of odds for {moment}.");
        if (table.Moments.Any(m => new[] { m.ShirtPullPercent, m.InBoxPercent, m.AdvantagePercent, m.HomeAttacksPercent }
                .Any(p => p is < 0 or > 100)))
            throw new JsonException("Moment odds must be between 0 and 100.");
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

    public IEnumerable<TruthOdds> TruthsFor(IncidentKind kind) => Truths.Where(t => t.Truth.LooksLike == kind);

    /// <summary>
    /// Picks the players, decides the truth, then rolls the other public facts. Always takes the same
    /// seven numbers from the generator, so neither these facts nor the next incident can hint at what was rolled.
    /// </summary>
    public Incident Create(Rng rng, IncidentRequest request, double windUpFactor)
    {
        var odds = Moments.Single(m => m.Moment == request.Moment);
        bool Chance(double percent) => rng.NextDouble() * 100 < percent;

        var kind = Chance(odds.ShirtPullPercent) ? IncidentKind.ShirtPull : IncidentKind.Challenge;
        var rolled = Chance(odds.HomeAttacksPercent) ? Side.Home : Side.Away;
        var attackers = request.Attackers ?? rolled;
        var attacker = PickPlayer(p => p.Player.Side == attackers);
        var defender = PickPlayer(p => p.Player.Side != attackers);
        var truth = PickTruth(rng, kind, request.Heat, attacker.Mood, defender.Mood, windUpFactor);
        var inBox = Chance(odds.InBoxPercent);
        var advantageOn = Chance(odds.AdvantagePercent);
        return new(new(kind, attackers, inBox, advantageOn), truth, attacker.Player, defender.Player);

        PlayerState PickPlayer(Func<PlayerState, bool> onThisSide) =>
            rng.Pick(request.Players.Where(onThisSide), p => p.SentOff ? 0 : p.Trouble);
    }

    /// <summary>Decides what really happened between two players.</summary>
    public Truth PickTruth(Rng rng, IncidentKind kind, int heat, Mood attacker, Mood defender, double windUpFactor)
    {
        return rng.Pick(TruthsFor(kind), t => t.PercentAt(heat) * (t.Restart switch
        {
            Restart.FoulByDefender => Weight(defender),
            Restart.FoulByAttacker => Weight(attacker),
            _ => 1,
        })).Truth;

        double Weight(Mood mood) => mood switch { Mood.Behaving => 0, Mood.WoundUp => windUpFactor, _ => 1 };
    }
}
