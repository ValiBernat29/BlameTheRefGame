using BlameTheRef.Rules;

namespace BlameTheRef.Rules.Tests;

/// <summary>Sets up matches with chosen incidents and a chosen hand.</summary>
internal static class TestMatch
{
    public static readonly GameData Data = GameData.LoadDefault();

    public static readonly Player Sugden = new("Sugden", Side.Home);
    public static readonly Player Kettle = new("Kettle", Side.Away);

    public static readonly Decision Foul = new(Restart.FoulByDefender);
    public static readonly Decision Book = new(Restart.FoulByDefender, Card.Yellow);
    public static readonly Decision SendOff = new(Restart.FoulByDefender, Card.Red);

    /// <summary>Sugden (home) tackles Kettle (away) in open play.</summary>
    public static Incident HomeTackle(Card deserved) => new(
        new(IncidentKind.Challenge, AttackingSide: Side.Away, InBox: false),
        new("test", IncidentType.Tackle, Restart.FoulByDefender, deserved), Kettle, Sugden);

    /// <summary>Kettle (away) tackles Sugden (home) in open play.</summary>
    public static Incident AwayTackle(Card deserved) => new(
        new(IncidentKind.Challenge, AttackingSide: Side.Home, InBox: false),
        new("test", IncidentType.Tackle, Restart.FoulByDefender, deserved), Sugden, Kettle);

    /// <summary>A match where the same incident keeps happening. Exactly the given tools make up the set.</summary>
    public static Match Repeating(Incident incident, string[] tools, int authority = 90, int heat = 20, int nerve = 10) =>
        new(With(authority, heat, nerve), seed: 1, tools, _ => incident);

    /// <summary>
    /// Open play only. A sharp view and high or low Authority change nothing, so a call always costs the same.
    /// StakesTests covers those.
    /// </summary>
    public static GameData With(int authority = 90, int heat = 40, int nerve = 5) => Data with
    {
        Referee = Data.Referee with { Authority = authority },
        Match = Data.Match with
        {
            StartingHeat = heat,
            Nerve = Data.Match.Nerve with { Start = nerve },
            Respect = Data.Match.Respect with { SavesHeat = 0, ExtraNerve = 0 },
            Moments = Enumerable.Repeat(Moment.OpenPlay, 8).ToList(),
        },
        Sight = Data.Sight with { SharpSavesAuthority = 0 },
    };

    public static Delivery Play(params string[] tools) => new(tools);
    public static Delivery BigCall(params string[] tools) => new(tools, BigCall: true);
}
