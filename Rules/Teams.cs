using System.Text.Json;

namespace BlameTheRef.Rules;

public sealed record Player(string Name, Side Side);

/// <summary>How a player is behaving in this match.</summary>
public enum Mood { Normal, Behaving, WoundUp }

/// <summary>A player as this match has left him. All of it is public.</summary>
/// <param name="Trouble">How often he is involved, compared with the rest of his team.</param>
public sealed record PlayerState(
    Player Player, double Trouble, Mood Mood = Mood.Normal, bool Booked = false, bool SentOff = false);

public sealed record SquadPlayer
{
    public required string Name { get; init; }
    public required double Trouble { get; init; }
}

public sealed record Team
{
    public required string Name { get; init; }
    /// <summary>Where the team likes to aim its corners. A tendency, not a promise.</summary>
    public required Zone CornerHabit { get; init; }
    /// <summary>Scouting notes, shown before the match.</summary>
    public required IReadOnlyList<string> Notes { get; init; }
    public required IReadOnlyList<SquadPlayer> Players { get; init; }
}

/// <summary>The two sides of a fixture. The teams live in Data/teams.json.</summary>
public sealed record Teams
{
    public required Team Home { get; init; }
    public required Team Away { get; init; }

    public Team Of(Side side) => side == Side.Home ? Home : Away;

    public IEnumerable<PlayerState> AtKickOff() =>
        Home.Players.Select(p => new PlayerState(new(p.Name, Side.Home), p.Trouble))
            .Concat(Away.Players.Select(p => new PlayerState(new(p.Name, Side.Away), p.Trouble)));

    public static Teams Parse(string json)
    {
        var teams = GameData.Parse<Teams>(json);
        foreach (var team in new[] { teams.Home, teams.Away })
        {
            if (team.Players.Count != 11 || team.Players.Select(p => p.Name).Distinct().Count() != 11)
                throw new JsonException($"{team.Name} needs 11 players with different names.");
            if (team.Players.Any(p => p.Trouble < 0) || team.Players.All(p => p.Trouble == 0))
                throw new JsonException($"{team.Name} needs players who can be involved in incidents.");
        }
        return teams;
    }
}
