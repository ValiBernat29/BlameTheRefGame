using BlameTheRef.Rules;

namespace BlameTheRef.Sim;

/// <summary>A pretend player. How often it reads an incident correctly depends on how well it saw it.</summary>
public abstract class Bot(string name)
{
    // Guesses about real players, to be replaced once people have played.
    private const double RightWhenSharp = 0.90, RightWhenSeen = 0.72;

    public string Name => name;

    public CallResult PlayIncident(Match match, GameData data, Rng rng)
    {
        if (match.Phase == Phase.Positioning) match.StandAt(ChooseStance(match, rng));
        var incident = match.Current!;
        var decisions = data.Calls.DecisionsFor(incident.Situation).ToList();
        var (belief, sure) = Read(match, incident, data, rng);
        var decision = Decide(match, belief, decisions, rng);
        return match.Decide(decision, Deliver(match, data, decision, sure));
    }

    /// <summary>Tries some spots and takes the one that shows the most, counting signs double.</summary>
    protected virtual Stance ChooseStance(Match match, Rng rng)
    {
        var scene = match.Scene;
        var spareLegs = match.Legs - (match.CallsMade is 1 or 5 ? 3 : 0); // Keeps some for the other corner of the half.
        var best = new Stance(scene.RefereeStart, new(0, 7));
        var bestScore = -1.0;
        for (var i = 0; i < 25; i++)
        {
            var spot = i == 0 ? scene.RefereeStart : new Spot(rng.Between(-16, 16), rng.Between(3, 24));
            if (match.WhyNotStandAt(spot) is not null || match.LegsTo(spot) > Math.Max(0, spareLegs)) continue;
            var stance = new Stance(spot, new(0, 7));
            var score = 0.0;
            for (var b = 0; b + 1 < scene.Bodies.Count; b++)
            {
                if (scene.Bodies[b].Spot.DistanceTo(scene.Bodies[b + 1].Spot) > 1.2) continue;
                var level = match.Sight.LevelOf(stance, scene.Spots, b, b + 1);
                score += (int)level * (scene.Bodies[b].Tell is null ? 1 : 2);
            }
            if (score > bestScore) (best, bestScore) = (stance, score);
        }
        return best;
    }

    private static (Decision Belief, bool Sure) Read(Match match, Incident incident, GameData data, Rng rng)
    {
        if (match.SightLevel == SightLevel.Unseen) return (match.AskLinesman(), false);
        var isRight = rng.NextDouble() < (match.SightLevel == SightLevel.Sharp ? RightWhenSharp : RightWhenSeen);
        var truth = isRight ? incident.Truth
            : rng.Pick(data.Incidents.TruthsFor(incident.Situation.Kind), t => t.Id == incident.Truth.Id ? 0 : 1).Truth;
        return (new(truth.Restart, truth.Card), match.SightLevel == SightLevel.Sharp);
    }

    protected abstract Decision Decide(Match match, Decision belief, IReadOnlyList<Decision> options, Rng rng);

    protected virtual Delivery Deliver(Match match, GameData data, Decision decision, bool sure) =>
        SensibleTools(match, data, decision, sure);

    /// <summary>Plays the cheapest tools that clearly help, and keeps the first one left over.</summary>
    protected static Delivery SensibleTools(Match match, GameData data, Decision decision, bool sure)
    {
        var cost = data.Calls.EffectOf(match.Current!.Situation, decision, match.Heat);
        var heat = cost.Heat + (decision.Card == Card.None ? 0 : data.Referee.HeatPerCard);
        var authority = -cost.Authority - (match.SightLevel == SightLevel.Sharp ? data.Sight.SharpSavesAuthority : 0);
        var delivery = Delivery.Plain;
        foreach (var tool in match.Hand.OrderBy(t => t.Nerve))
        {
            var helps = tool.Id switch
            {
                "whistle-blast" => authority >= 3,
                "quick-restart" => heat >= 9,
                "captains-word" => match.Heat + heat >= 60,
                "make-an-example" => sure,
                "take-the-register" => true,
                "whole-class" => match.CardsShown >= 3 && match.Heat >= 50,
                "zero-tolerance" => match.CardsShown >= 1,
                _ => false,
            };
            var more = delivery with { Tools = [.. delivery.Tools, tool.Id] };
            if (!helps || match.WhyNot(decision, more) is not null) continue;
            delivery = more;
            if (tool.Id == "whistle-blast") authority -= 5;
        }
        var spare = match.Hand.Select(t => t.Id).ToList();
        foreach (var used in delivery.Tools) spare.Remove(used);
        return delivery with { Keep = spare.FirstOrDefault() };
    }

    protected static Delivery? BigCall(Match match, Decision decision)
    {
        var delivery = new Delivery(match.Hand.Select(t => t.Id).ToList(), BigCall: true);
        return match.WhyNot(decision, delivery) is null ? delivery : null;
    }
}

/// <summary>Calls what it believes. Makes a Big Call only when it saw clearly and Heat is high.</summary>
public sealed class Careful() : Bot("Careful")
{
    protected override Decision Decide(Match match, Decision belief, IReadOnlyList<Decision> options, Rng rng) => belief;

    protected override Delivery Deliver(Match match, GameData data, Decision decision, bool sure) =>
        (sure && match.Heat >= 60 ? BigCall(match, decision) : null) ?? base.Deliver(match, data, decision, sure);
}

/// <summary>Finds somebody to book at every incident.</summary>
public sealed class CardHappy() : Bot("Card-happy")
{
    protected override Decision Decide(Match match, Decision belief, IReadOnlyList<Decision> options, Rng rng) =>
        new(belief.Restart == Restart.PlayOn ? Restart.FoulByDefender : belief.Restart,
            belief.Card == Card.None ? Card.Yellow : belief.Card);
}

/// <summary>Saves its Nerve and makes its Big Call at the first chance.</summary>
public sealed class AllIn() : Bot("All-in")
{
    protected override Decision Decide(Match match, Decision belief, IReadOnlyList<Decision> options, Rng rng) => belief;

    protected override Delivery Deliver(Match match, GameData data, Decision decision, bool sure) =>
        !match.BigCallLeft ? base.Deliver(match, data, decision, sure) : BigCall(match, decision) ?? Delivery.Plain;
}

public sealed class RandomBot() : Bot("Random")
{
    protected override Stance ChooseStance(Match match, Rng rng) => new(match.Scene.RefereeStart, new(0, 7));

    protected override Decision Decide(Match match, Decision belief, IReadOnlyList<Decision> options, Rng rng) =>
        options[rng.Next(options.Count)];

    protected override Delivery Deliver(Match match, GameData data, Decision decision, bool sure)
    {
        var delivery = Delivery.Plain;
        foreach (var tool in match.Hand)
        {
            var more = delivery with { Tools = [.. delivery.Tools, tool.Id] };
            if (match.WhyNot(decision, more) is null) delivery = more;
        }
        return delivery;
    }
}
