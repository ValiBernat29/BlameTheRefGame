using System.Text.Json;

namespace BlameTheRef.Rules;

/// <summary>Part of the box, counted from the side the corner is taken.</summary>
public enum Zone { Near, Middle, Far }

public sealed record OpenPlaySettings
{
    public required double Nearest { get; init; }
    public required double Spread { get; init; }
    /// <summary>Tired referees are further away: this many metres for every Leg spent.</summary>
    public required double PerMissingLeg { get; init; }
    /// <summary>
    /// A referee follows play from the side. This is how many degrees off side-on they can end up:
    /// 90 would leave it to luck.
    /// </summary>
    public required double AngleSpread { get; init; }
    public required int Bystanders { get; init; }
    public required double BystandersFrom { get; init; }
    public required double BystandersTo { get; init; }
}

/// <summary>An attacker and his marker. The angle, in degrees, is the direction from one to the other.</summary>
public sealed record PairPlace
{
    public required double X { get; init; }
    public required double Y { get; init; }
    public required Zone Zone { get; init; }
    public required double Angle { get; init; }
}

public sealed record CornerLayout
{
    public required string Name { get; init; }
    public required IReadOnlyList<PairPlace> Pairs { get; init; }
    public required IReadOnlyList<Spot> Attackers { get; init; }
    /// <summary>The first one is the goalkeeper.</summary>
    public required IReadOnlyList<Spot> Defenders { get; init; }
}

public sealed record CornerSettings
{
    /// <summary>How many pairs show a sign before the kick.</summary>
    public required int Tells { get; init; }
    /// <summary>How many times likelier trouble is at a pair showing a sign.</summary>
    public required double TellWeight { get; init; }
    /// <summary>How many times likelier trouble is where the attacking team likes to aim.</summary>
    public required double HabitWeight { get; init; }
    public required IReadOnlyList<string> TellSigns { get; init; }
    public required Spot StartFrom { get; init; }
    public required Spot StartTo { get; init; }
    public required IReadOnlyList<CornerLayout> Layouts { get; init; }
}

/// <summary>A player on the map, with the sign he shows before a corner, if any.</summary>
public sealed record Body(Player Player, Spot Spot, string? Tell = null);

/// <summary>Who is where when an incident happens.</summary>
/// <param name="CornerFromLeft">Which side a corner is taken from. Means nothing in open play.</param>
public sealed record Scene(Moment Moment, IReadOnlyList<Body> Bodies, Spot RefereeStart, Side Attackers, bool CornerFromLeft)
{
    public IReadOnlyList<Spot> Spots => Bodies.Select(b => b.Spot).ToList();
}

/// <summary>Places everybody for an incident. The numbers live in Data/scenes.json.</summary>
public sealed record SceneTable
{
    /// <summary>The metres between an attacker and his marker.</summary>
    public required double PairGap { get; init; }
    public required OpenPlaySettings OpenPlay { get; init; }
    public required CornerSettings Corner { get; init; }

    public static SceneTable Parse(string json)
    {
        var table = GameData.Parse<SceneTable>(json);
        if (table.Corner.Layouts.Count == 0 || table.Corner.TellSigns.Count == 0)
            throw new JsonException("Corners need at least one layout and one sign.");
        if (table.Corner.Layouts.Any(l => l.Pairs.Count < Math.Max(1, table.Corner.Tells) || l.Defenders.Count == 0))
            throw new JsonException("Every corner layout needs a goalkeeper and enough pairs for the signs.");
        return table;
    }

    /// <summary>
    /// Places the players around an incident. Nothing here reads the truth, so where people stand can't give it away.
    /// </summary>
    public Scene Create(Rng rng, Moment moment, Incident incident, IReadOnlyList<PlayerState> players, Teams teams, int legsSpent) =>
        moment == Moment.Corner
            ? CreateCorner(rng, incident, players, teams)
            : CreateOpenPlay(rng, incident, players, legsSpent);

    private Scene CreateOpenPlay(Rng rng, Incident incident, IReadOnlyList<PlayerState> players, int legsSpent)
    {
        var angle = rng.Between(0, 2 * Math.PI);
        var bodies = new List<Body>
        {
            new(incident.Attacker, Spot.FromAngle(angle) * (PairGap / 2)),
            new(incident.Defender, Spot.FromAngle(angle) * (-PairGap / 2)),
        };
        var others = new Others(rng, incident, players);
        for (var i = 0; i < OpenPlay.Bystanders; i++)
        {
            var place = Spot.FromAngle(rng.Between(0, 2 * Math.PI)) * rng.Between(OpenPlay.BystandersFrom, OpenPlay.BystandersTo);
            if (others.Next(i % 2 == 0 ? Side.Home : Side.Away) is { } player) bodies.Add(new(player, place));
        }
        var distance = OpenPlay.Nearest + rng.Between(0, OpenPlay.Spread) + OpenPlay.PerMissingLeg * legsSpent;
        var offSide = rng.Between(-OpenPlay.AngleSpread, OpenPlay.AngleSpread) * Math.PI / 180;
        var whichSide = rng.Next(2) == 0 ? 1 : -1;
        var start = Spot.FromAngle(angle + offSide + whichSide * Math.PI / 2) * distance;
        return new(Moment.OpenPlay, bodies, start, incident.Situation.AttackingSide, false);
    }

    private Scene CreateCorner(Rng rng, Incident incident, IReadOnlyList<PlayerState> players, Teams teams)
    {
        var attackers = incident.Situation.AttackingSide;
        var defenders = attackers == Side.Home ? Side.Away : Side.Home;
        var layout = Corner.Layouts[rng.Next(Corner.Layouts.Count)];
        var fromLeft = rng.Next(2) == 0;
        Spot Mirror(Spot spot) => fromLeft ? spot : new(-spot.X, spot.Y);

        // Signs first, then where the trouble really is: a sign is a hint, not a promise.
        var signs = new string?[layout.Pairs.Count];
        for (var i = 0; i < Corner.Tells; i++)
        {
            var pair = rng.Pick(Enumerable.Range(0, signs.Length), p => signs[p] is null ? 1 : 0);
            signs[pair] = rng.Pick(Corner.TellSigns, s => signs.Contains(s) ? 0 : 1);
        }
        var habit = teams.Of(attackers).CornerHabit;
        var trouble = rng.Pick(Enumerable.Range(0, signs.Length), p =>
            (signs[p] is null ? 1 : Corner.TellWeight) * (layout.Pairs[p].Zone == habit ? Corner.HabitWeight : 1));

        var others = new Others(rng, incident, players);
        var bodies = new List<Body>();
        for (var i = 0; i < layout.Pairs.Count; i++)
        {
            var place = layout.Pairs[i];
            var angle = (place.Angle + rng.Between(-40, 40)) * Math.PI / 180;
            var offset = Spot.FromAngle(angle) * (PairGap / 2);
            var centre = new Spot(place.X, place.Y);
            var attacker = i == trouble ? incident.Attacker : others.Next(attackers);
            var defender = i == trouble ? incident.Defender : others.Next(defenders);
            if (attacker is not null) bodies.Add(new(attacker, Mirror(centre + offset), signs[i]));
            if (defender is not null) bodies.Add(new(defender, Mirror(centre - offset)));
        }
        foreach (var spot in layout.Attackers)
            if (others.Next(attackers) is { } player) bodies.Add(new(player, Mirror(spot)));
        for (var i = 0; i < layout.Defenders.Count; i++)
        {
            var player = i == 0 ? others.Goalkeeper(defenders) : others.Next(defenders);
            if (player is not null) bodies.Add(new(player, Mirror(layout.Defenders[i])));
        }
        var start = new Spot(rng.Between(Corner.StartFrom.X, Corner.StartTo.X), rng.Between(Corner.StartFrom.Y, Corner.StartTo.Y));
        return new(Moment.Corner, bodies, start, attackers, fromLeft);
    }

    /// <summary>Deals out the players who aren't part of the incident, one at a time.</summary>
    private sealed class Others(Rng rng, Incident incident, IReadOnlyList<PlayerState> players)
    {
        private readonly List<Player> _left = players
            .Where(p => !p.SentOff && p.Trouble > 0 && p.Player != incident.Attacker && p.Player != incident.Defender)
            .Select(p => p.Player).ToList();

        public Player? Next(Side side)
        {
            if (_left.All(p => p.Side != side)) return null;
            var player = rng.Pick(_left, p => p.Side == side ? 1 : 0);
            _left.Remove(player);
            return player;
        }

        /// <summary>The first name on the team sheet.</summary>
        public Player Goalkeeper(Side side) => players.First(p => p.Player.Side == side).Player;
    }
}
