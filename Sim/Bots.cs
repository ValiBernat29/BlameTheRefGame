using BlameTheRef.Rules;

namespace BlameTheRef.Sim;

/// <summary>A pretend player. How often it reads an incident correctly depends on how well it saw it.</summary>
public abstract class Bot(string name)
{
    // Guesses about real players, to be replaced once people have played.
    private const double RightWhenSharp = 0.80, RightWhenSeen = 0.62, LookingAgainAdds = 0.12;

    public string Name => name;

    /// <summary>Parts of the game this bot leaves alone, to find out what they are worth.</summary>
    public bool LooksAgain { get; init; } = true;
    public bool HasWords { get; init; } = true;
    public bool Moves { get; init; } = true;
    public bool UsesTools { get; init; } = true;
    public WallMinder? AlwaysMinds { get; init; }

    public CallResult PlayIncident(Match match, GameData data, Rng rng)
    {
        if (match.Phase == Phase.HalfTime) match.SpendHalfTime(HalfTime(match, rng));
        if (match.Phase == Phase.Positioning) Prepare(match, rng);
        var incident = match.Current!;
        if (LooksAgain && match.WhyNotLookAgain() is null) match.LookAgain();
        var decisions = data.Calls.DecisionsFor(incident.Situation).ToList();
        var (belief, sure) = Read(match, incident, data, rng);
        var decision = Decide(match, belief, decisions, rng);
        return match.Decide(decision, UsesTools ? Deliver(match, data, decision, sure) : Delivery.Plain);
    }

    /// <summary>Always the same half-time talk, or null for whatever is needed most.</summary>
    public string? Talk { get; init; }

    protected virtual string HalfTime(Match match, Rng rng) => Talk ?? (match.Heat >= 60 ? "captains" : match.Authority < 60 ? "tunnel" : "tea");

    private void Prepare(Match match, Rng rng)
    {
        if (match.Scene.FreeKick is not null) match.MindWall(AlwaysMinds ?? (match.Heat >= 60 ? WallMinder.Referee : WallMinder.Linesman));
        var stance = Moves ? ChooseStance(match, rng) : new(match.Scene.RefereeStart, new(0, 7));
        // A word with whoever looks like trouble and is hardest to see.
        var pairs = match.Scene.Pairs;
        var suspect = Enumerable.Range(0, pairs.Count).Where(p => match.Scene.Bodies[pairs[p].Attacker].Tell is not null || pairs[p].Zone == Zone.Wall)
            .OrderBy(p => match.Sight.LevelOf(stance, match.Scene.Spots, pairs[p].Attacker, pairs[p].Defender)).FirstOrDefault(-1);
        if (HasWords && match.Nerve >= 4 && match.WhyNotWarn(suspect) is null) match.Warn(suspect);
        match.StandAt(stance);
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
            foreach (var pair in scene.Pairs)
            {
                var level = match.Sight.LevelOf(stance, scene.Spots, pair.Attacker, pair.Defender);
                score += (int)level * (scene.Bodies[pair.Attacker].Tell is null ? 1 : 2);
            }
            if (score > bestScore) (best, bestScore) = (stance, score);
        }
        return best;
    }

    private static (Decision Belief, bool Sure) Read(Match match, Incident incident, GameData data, Rng rng)
    {
        if (match.SightLevel == SightLevel.Unseen && match.WhyNotAskLinesman() is null && match.AskLinesman() is var says) return (new(says.Restart, says.Card ?? Card.None), false);
        var options = data.Incidents.TruthsFor(incident.Situation.Kind).Count();
        var again = match.LookedAgain ? LookingAgainAdds : 0;
        var isRight = rng.NextDouble() < match.SightLevel switch
        {
            SightLevel.Sharp => RightWhenSharp + again,
            SightLevel.Seen => RightWhenSeen + again,
            _ => 1.0 / options,
        };
        var truth = isRight ? incident.Truth
            : rng.Pick(data.Incidents.TruthsFor(incident.Situation.Kind), t => t.Id == incident.Truth.Id ? 0 : 1).In(incident.Situation);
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
        var delivery = Delivery.Plain;
        foreach (var tool in match.Hand.OrderBy(t => t.Nerve))
        {
            var helps = tool.Id switch
            {
                "whistle-blast" => match.Authority <= 90,
                "quick-restart" => match.Heat + heat >= 45,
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
public sealed class Careful(string name = "Careful") : Bot(name)
{
    protected override Decision Decide(Match match, Decision belief, IReadOnlyList<Decision> options, Rng rng) => belief;

    protected override Delivery Deliver(Match match, GameData data, Decision decision, bool sure) =>
        (sure && match.Heat >= 60 ? BigCall(match, decision) : null) ?? base.Deliver(match, data, decision, sure);
}

/// <summary>Calls what it believes, but bends when things get out of hand and it isn't sure.</summary>
public sealed class Canny() : Bot("Canny")
{
    protected override Decision Decide(Match match, Decision belief, IReadOnlyList<Decision> options, Rng rng) =>
        match.SightLevel != SightLevel.Sharp && (match.Authority < 40 || match.Heat >= 75) ? CrowdPleaser.Favourite(match, options) : belief;
}

/// <summary>Gives whatever goes down best, and never mind what happened.</summary>
public sealed class CrowdPleaser() : Bot("Pleaser")
{
    protected override Decision Decide(Match match, Decision belief, IReadOnlyList<Decision> options, Rng rng) => Favourite(match, options);

    public static Decision Favourite(Match match, IReadOnlyList<Decision> options) => options.MaxBy(d =>
    {
        var effect = match.Preview(d, Delivery.Plain).IfRight;
        return effect.Authority - effect.Heat * (match.Heat >= 60 ? 1.5 : 0.7);
    });
}

/// <summary>Somebody new: always right about what happened, but leaves tools, words and positions alone.</summary>
public sealed class Newcomer : Bot
{
    public Newcomer() : base("Newcomer") => (UsesTools, HasWords, Moves, LooksAgain) = (false, false, false, false);

    protected override Decision Decide(Match match, Decision belief, IReadOnlyList<Decision> options, Rng rng) =>
        new(match.Current!.Truth.Restart, match.Current.Truth.Card);
}

/// <summary>Shows a harder or softer card than it believes in.</summary>
public sealed class Leaning(string name, int step) : Bot(name)
{
    protected override Decision Decide(Match match, Decision belief, IReadOnlyList<Decision> options, Rng rng) =>
        belief.Restart == Restart.PlayOn ? belief : belief with { Card = (Card)Math.Clamp((int)belief.Card + step, 0, 2) };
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
    protected override string HalfTime(Match match, Rng rng) => rng.Pick<string>(["captains", "tunnel", "tea"], _ => 1);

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
