namespace BlameTheRef.Rules;

/// <summary>What somebody did. A challenge is for the ball. A push, a hold or a strike isn't.</summary>
public enum Offence { None, Challenge, Push, Hold, Strike, Handball, Simulation }

/// <summary>Law 12 grades physical offences by these words, and the card follows from them.</summary>
public enum Force { None, Careless, Reckless, Excessive }

/// <summary>What the attack was worth when it was stopped. Anybody can see this, so it is never a hint.</summary>
public enum Attack { None, Promising, ObviousChance }

/// <summary>A reason in the Laws of the Game for a decision.</summary>
public enum Ground
{
    NoOffence, Careless, Reckless, ExcessiveForce, Push, Hold, HoldAtSetPiece, Strike,
    HandBigger, HandDeliberate, Simulation,
    StopsPromisingAttack, PromisingAttackButPenalty, DeniesObviousChance, ObviousChanceButPenalty,
}

/// <summary>What really happened, in the terms the Laws use.</summary>
public sealed record Facts
{
    public required Offence Offence { get; init; }
    public Force Force { get; init; }
    /// <summary>The attacker did it, not the defender.</summary>
    public bool ByAttacker { get; init; }
    /// <summary>For handball: he meant it.</summary>
    public bool Deliberate { get; init; }
}

/// <param name="AfterAdvantage">The card that is still due if play was allowed to go on.</param>
public sealed record Ruling(Restart Restart, Card Card, Card AfterAdvantage, IReadOnlyList<Ground> Grounds);

/// <summary>
/// The Laws of the Game 2026/27, as far as this game needs them. The right call is always worked out here from
/// the facts and never typed in by hand, so the same facts always deserve the same call.
/// </summary>
public static class Law
{
    public static Ruling Judge(Facts facts, Situation situation)
    {
        if (facts.Offence == Offence.None) return new(Restart.PlayOn, Card.None, Card.None, [Ground.NoOffence]);

        var grounds = new List<Ground>();
        var card = Card.None;
        void Because(Ground ground, Card due = Card.None)
        {
            grounds.Add(ground);
            if (due > card) card = due;
        }

        // The offence itself: Law 12.1 (p. 115-116) and the cautions on p. 122.
        switch (facts.Offence)
        {
            case Offence.Push: Because(Ground.Push); break;
            case Offence.Strike: Because(Ground.Strike); break;
            // Guidelines p. 230: a hold at a corner or free kick, with the ball in play, is a foul and a caution.
            case Offence.Hold: Because(situation.SetPiece ? Ground.HoldAtSetPiece : Ground.Hold, situation.SetPiece ? Card.Yellow : Card.None); break;
            case Offence.Handball: Because(facts.Deliberate ? Ground.HandDeliberate : Ground.HandBigger); break;
            case Offence.Simulation: Because(Ground.Simulation, Card.Yellow); break;
        }
        switch (facts.Force)
        {
            case Force.Careless: Because(Ground.Careless); break;
            case Force.Reckless: Because(Ground.Reckless, Card.Yellow); break;
            case Force.Excessive: Because(Ground.ExcessiveForce, Card.Red); break;
        }
        if (facts.ByAttacker) return new(Restart.FoulByAttacker, card, card, grounds);

        // What it stopped: p. 122-124. A penalty gives the chance back, so an honest attempt is let off one step.
        var afterAdvantage = card;
        var letOff = situation.InBox && (facts.Offence == Offence.Challenge || facts is { Offence: Offence.Handball, Deliberate: false });
        switch (situation.Attack)
        {
            case Attack.Promising when letOff: Because(Ground.PromisingAttackButPenalty); break;
            case Attack.Promising: Because(Ground.StopsPromisingAttack, Card.Yellow); break;
            case Attack.ObviousChance:
                Because(letOff ? Ground.ObviousChanceButPenalty : Ground.DeniesObviousChance, letOff ? Card.Yellow : Card.Red);
                // Advantage, p. 120: the chance wasn't denied after all, so a caution is enough.
                if (afterAdvantage < Card.Yellow) afterAdvantage = Card.Yellow;
                break;
        }
        return new(Restart.FoulByDefender, card, afterAdvantage, grounds);
    }
}

/// <summary>When an attack counts as promising or as an obvious chance. Law 12 (p. 124) says what to weigh; these are this game's numbers.</summary>
public sealed record AttackSettings
{
    public required double PromisingWithin { get; init; }
    public required int PromisingCover { get; init; }
    public required double ObviousWithin { get; init; }
    public required int ObviousCover { get; init; }
    /// <summary>How far from the middle of the pitch still counts as heading for goal.</summary>
    public required double ObviousWidth { get; init; }

    /// <param name="covering">Defenders, besides the goalkeeper, between the incident and the goal.</param>
    public Attack Of(Spot where, int covering) =>
        covering <= ObviousCover && where.Length <= ObviousWithin && Math.Abs(where.X) <= ObviousWidth ? Attack.ObviousChance
        : covering <= PromisingCover && where.Length <= PromisingWithin ? Attack.Promising
        : Attack.None;
}
