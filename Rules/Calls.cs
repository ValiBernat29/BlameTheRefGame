using System.Text.Json.Serialization;

namespace BlameTheRef.Rules;

public enum Side { Home, Away }

/// <summary>
/// What an incident looks like. Tackles and dives are both a Challenge:
/// anything that told them apart here would give the answer away.
/// </summary>
public enum IncidentKind { Challenge, ShirtPull }

public enum Restart
{
    PlayOn,
    Advantage,
    /// <summary>A free kick, or a penalty when the incident is in the box.</summary>
    FoulByDefender,
    /// <summary>A free kick the other way, for example for a dive.</summary>
    FoulByAttacker,
}

public enum Card { None, Yellow, Red }

public readonly record struct Decision(Restart Restart, Card Card = Card.None);

/// <summary>The public facts of an incident, known before the call. Never holds the truth.</summary>
/// <param name="AttackingSide">The side of the player who went down or was held.</param>
/// <param name="AdvantageOn">A team-mate is clear with the ball, for anyone to see.</param>
public sealed record Situation(IncidentKind Kind, Side AttackingSide, bool InBox, bool AdvantageOn = false)
{
    /// <summary>The side that loses out from a call.</summary>
    public Side GoesAgainst(Restart restart) => restart switch
    {
        Restart.PlayOn or Restart.FoulByAttacker => AttackingSide,
        Restart.Advantage or Restart.FoulByDefender => AttackingSide == Side.Home ? Side.Away : Side.Home,
        _ => throw new ArgumentOutOfRangeException(nameof(restart)),
    };
}

/// <summary>A change to Authority and Heat.</summary>
public readonly record struct Effect(
    [property: JsonRequired] int Authority,
    [property: JsonRequired] int Heat)
{
    public static Effect operator +(Effect a, Effect b) => new(a.Authority + b.Authority, a.Heat + b.Heat);
}
