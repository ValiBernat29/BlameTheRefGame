using System.Text.Json;

namespace BlameTheRef.Rules;

/// <summary>Part of the box, counted from the side the ball comes from, or the wall at a free kick.</summary>
public enum Zone { Near, Middle, Far, Wall }

/// <summary>Who looks after the wall at a free kick.</summary>
public enum WallMinder { Referee, Linesman }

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

public sealed record FreeKickSettings
{
    /// <summary>How many pairs show a sign before the kick.</summary>
    public required int Tells { get; init; }
    /// <summary>How many times likelier trouble is in the wall than at a pair in the box.</summary>
    public required double WallWeight { get; init; }
    public required Spot BallFrom { get; init; }
    public required Spot BallTo { get; init; }
    /// <summary>How far the wall stands from the ball when the referee paces it out.</summary>
    public required double WallAt { get; init; }
    /// <summary>How close it creeps when the linesman is in charge of it.</summary>
    public required double WallCreepsTo { get; init; }
    /// <summary>Defenders in the wall, besides the one with an attacker next to him.</summary>
    public required int WallMen { get; init; }
    public required double WallGap { get; init; }
    /// <summary>How far from the end of the wall its minder stands.</summary>
    public required double StartByWall { get; init; }
    /// <summary>Where the referee starts if the linesman minds the wall, on the far side of the box from the ball.</summary>
    public required Spot StartByBox { get; init; }
    public required IReadOnlyList<CornerLayout> Layouts { get; init; }
}

/// <summary>A player on the map, with the sign he shows before the kick, if any.</summary>
public sealed record Body(Player Player, Spot Spot, string? Tell = null);

/// <summary>An attacker and his marker, as places in the scene's list of bodies.</summary>
public sealed record Pair(int Attacker, int Defender, Zone Zone);

/// <param name="Wall">The bodies in the wall, in order, ending with the attacker who has joined it.</param>
/// <param name="ByWall">Where whoever minds the wall stands.</param>
public sealed record FreeKick(Spot Ball, IReadOnlyList<int> Wall, WallMinder Minder, Spot ByWall);

/// <summary>Who is where when an incident happens.</summary>
/// <param name="CornerFromLeft">Which side a corner or free kick is taken from. Means nothing in open play.</param>
public sealed record Scene(Moment Moment, IReadOnlyList<Body> Bodies, Spot RefereeStart, Side Attackers, bool CornerFromLeft)
{
    /// <summary>The marked attackers at a corner or free kick. Any of them could be the next problem.</summary>
    public IReadOnlyList<Pair> Pairs { get; init; } = [];

    /// <summary>Only at a free kick.</summary>
    public FreeKick? FreeKick { get; init; }

    public bool IsSetPiece => Moment != Moment.OpenPlay;

    /// <summary>The pair a player belongs to, or -1.</summary>
    public int PairOf(Player player) =>
        Pairs.ToList().FindIndex(p => Bodies[p.Attacker].Player == player || Bodies[p.Defender].Player == player);

    public IReadOnlyList<Spot> Spots => Bodies.Select(b => b.Spot).ToList();
}

/// <summary>Places everybody for an incident. The numbers live in Data/scenes.json.</summary>
public sealed record SceneTable
{
    /// <summary>The metres between an attacker and his marker.</summary>
    public required double PairGap { get; init; }
    public required OpenPlaySettings OpenPlay { get; init; }
    public required CornerSettings Corner { get; init; }
    public required FreeKickSettings FreeKick { get; init; }

    public static SceneTable Parse(string json)
    {
        var table = GameData.Parse<SceneTable>(json);
        if (table.Corner.Layouts.Count == 0 || table.Corner.TellSigns.Count == 0)
            throw new JsonException("Corners need at least one layout and one sign.");
        if (table.Corner.Layouts.Any(l => l.Pairs.Count < Math.Max(1, table.Corner.Tells) || l.Defenders.Count == 0))
            throw new JsonException("Every corner layout needs a goalkeeper and enough pairs for the signs.");
        if (table.FreeKick.Layouts.Count == 0
            || table.FreeKick.Layouts.Any(l => l.Pairs.Count + 1 < table.FreeKick.Tells || l.Defenders.Count == 0))
            throw new JsonException("Every free kick layout needs a goalkeeper and enough pairs for the signs.");
        return table;
    }

    /// <summary>
    /// Places the players around an incident. Nothing here reads the truth, so where people stand can't give it away.
    /// </summary>
    public Scene Create(Rng rng, Moment moment, Incident incident, IReadOnlyList<PlayerState> players, Teams teams, int legsSpent) =>
        moment switch
        {
            Moment.Corner => CreateCorner(rng, incident, players, teams),
            Moment.FreeKick => CreateFreeKick(rng, incident, players),
            _ => CreateOpenPlay(rng, incident, players, legsSpent),
        };

    /// <summary>How likely trouble is at a pair, compared with the others. Everything it depends on is in plain sight.</summary>
    public double WeightOf(Zone zone, bool sign, Zone? habit, IncidentKind kind) =>
        (sign ? Corner.TellWeight : 1) * (zone == habit ? Corner.HabitWeight : 1)
        * (zone != Zone.Wall ? 1 : kind == IncidentKind.ShirtPull ? FreeKick.WallWeight : 0); // Nobody slides into a wall.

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
        var signs = Signs(rng, layout.Pairs.Count, Corner.Tells);
        var habit = teams.Of(attackers).CornerHabit;
        var trouble = rng.Pick(Enumerable.Range(0, signs.Length), p =>
            WeightOf(layout.Pairs[p].Zone, signs[p] is not null, habit, incident.Situation.Kind));

        var others = new Others(rng, incident, players);
        var bodies = new List<Body>();
        var pairs = new List<Pair>();
        for (var i = 0; i < layout.Pairs.Count; i++)
        {
            var place = layout.Pairs[i];
            var angle = (place.Angle + rng.Between(-40, 40)) * Math.PI / 180;
            var offset = Spot.FromAngle(angle) * (PairGap / 2);
            var centre = new Spot(place.X, place.Y);
            var attacker = i == trouble ? incident.Attacker : others.Next(attackers);
            var defender = i == trouble ? incident.Defender : others.Next(defenders);
            if (attacker is not null && defender is not null) pairs.Add(new(bodies.Count, bodies.Count + 1, place.Zone));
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
        return new(Moment.Corner, bodies, start, attackers, fromLeft) { Pairs = pairs };
    }

    private string?[] Signs(Rng rng, int pairs, int count)
    {
        var signs = new string?[pairs];
        for (var i = 0; i < count; i++)
        {
            var pair = rng.Pick(Enumerable.Range(0, pairs), p => signs[p] is null ? 1 : 0);
            signs[pair] = rng.Pick(Corner.TellSigns, s => signs.Contains(s) ? 0 : 1);
        }
        return signs;
    }

    private Scene CreateFreeKick(Rng rng, Incident incident, IReadOnlyList<PlayerState> players)
    {
        var attackers = incident.Situation.AttackingSide;
        var defenders = attackers == Side.Home ? Side.Away : Side.Home;
        var layout = FreeKick.Layouts[rng.Next(FreeKick.Layouts.Count)];
        var fromLeft = rng.Next(2) == 0;
        Spot Mirror(Spot spot) => fromLeft ? spot : new(-spot.X, spot.Y);
        var ball = Mirror(new(-rng.Between(FreeKick.BallFrom.X, FreeKick.BallTo.X), rng.Between(FreeKick.BallFrom.Y, FreeKick.BallTo.Y)));

        // The last pair is the attacker who joins the wall and the man next to him.
        var zones = layout.Pairs.Select(p => p.Zone).Append(Zone.Wall).ToList();
        var signs = Signs(rng, zones.Count, FreeKick.Tells);
        var trouble = rng.Pick(Enumerable.Range(0, zones.Count), p => WeightOf(zones[p], signs[p] is not null, null, incident.Situation.Kind));

        var others = new Others(rng, incident, players);
        var firstInWall = others.Next(defenders); // Before anybody else, because a team with men sent off can run out.
        var bodies = new List<Body>();
        var pairs = new List<Pair>();
        for (var i = 0; i < zones.Count; i++)
        {
            var attacker = i == trouble ? incident.Attacker : others.Next(attackers);
            var defender = i == trouble ? incident.Defender : others.Next(defenders);
            var (at, offset) = (new Spot(0, 0), new Spot(0, 0));
            if (zones[i] != Zone.Wall)
            {
                at = new(layout.Pairs[i].X, layout.Pairs[i].Y);
                offset = Spot.FromAngle((layout.Pairs[i].Angle + rng.Between(-40, 40)) * Math.PI / 180) * (PairGap / 2);
            }
            if (attacker is not null && defender is not null) pairs.Add(new(bodies.Count, bodies.Count + 1, zones[i]));
            if (attacker is not null) bodies.Add(new(attacker, Mirror(at + offset), signs[i]));
            if (defender is not null) bodies.Add(new(defender, Mirror(at - offset)));
        }
        for (var i = 0; i < layout.Defenders.Count; i++)
        {
            var player = i == 0 ? others.Goalkeeper(defenders) : others.Next(defenders);
            if (player is not null) bodies.Add(new(player, Mirror(layout.Defenders[i])));
        }
        var wall = new List<int>();
        for (var i = 0; i < FreeKick.WallMen; i++)
        {
            if ((i == 0 ? firstInWall : others.Next(defenders)) is not { } player) continue;
            wall.Add(bodies.Count);
            bodies.Add(new(player, new(0, 0)));
        }
        if (pairs.Find(p => p.Zone == Zone.Wall) is { } joined) wall.AddRange([joined.Defender, joined.Attacker]);
        var scene = new Scene(Moment.FreeKick, bodies, new(0, 0), attackers, fromLeft) { Pairs = pairs, FreeKick = new(ball, wall, default, default) };
        return MindWall(scene, WallMinder.Referee);
    }

    /// <summary>
    /// Puts somebody in charge of the wall. The referee paces it out properly but starts there, a long way from the box.
    /// With the linesman the wall creeps forward, and the referee starts by the box.
    /// </summary>
    public Scene MindWall(Scene scene, WallMinder minder)
    {
        var kick = scene.FreeKick ?? throw new ArgumentException("There is only a wall at a free kick.", nameof(scene));
        var towards = kick.Ball * (-1 / kick.Ball.Length); // The goal is at 0,0.
        var across = new Spot(-towards.Y, towards.X) * (scene.CornerFromLeft ? 1 : -1);
        var middle = kick.Ball + towards * (minder == WallMinder.Referee ? FreeKick.WallAt : FreeKick.WallCreepsTo);
        var bodies = scene.Bodies.ToList();
        var along = -FreeKick.WallGap * (kick.Wall.Count - 2);
        for (var i = 0; i < kick.Wall.Count; i++)
        {
            bodies[kick.Wall[i]] = bodies[kick.Wall[i]] with { Spot = middle + across * along };
            along += i == kick.Wall.Count - 2 ? PairGap : FreeKick.WallGap;
        }
        var byWall = middle + across * (PairGap + FreeKick.StartByWall);
        var start = minder == WallMinder.Referee ? byWall
            : new Spot(FreeKick.StartByBox.X * (scene.CornerFromLeft ? 1 : -1), FreeKick.StartByBox.Y);
        return scene with { Bodies = bodies, RefereeStart = start, FreeKick = kick with { Minder = minder, ByWall = byWall } };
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
