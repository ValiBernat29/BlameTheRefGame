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
    /// <summary>How far away the ball is struck from, when it may hit an arm.</summary>
    public required double HandballGap { get; init; }
    /// <summary>Everybody else who is near enough to draw, the covering defenders included.</summary>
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

/// <summary>Who is where when an incident happens. The goal under attack is at 0,0 and Y grows up the pitch.</summary>
/// <param name="CornerFromLeft">Which side a corner or free kick is taken from, or an open-play incident is on.</param>
public sealed record Scene(Moment Moment, IReadOnlyList<Body> Bodies, Spot RefereeStart, Side Attackers, bool CornerFromLeft)
{
    /// <summary>Where the nearer linesman stands.</summary>
    public Spot Linesman { get; init; }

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
    /// <summary>How far from the middle of the pitch the linesmen run. Each has a touchline and half the pitch.</summary>
    public required double LinesmanAt { get; init; }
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
    public Scene Create(Rng rng, Moment moment, Incident incident, IReadOnlyList<PlayerState> players, Teams teams, int legsSpent, Spot? foulAt = null) =>
        moment switch
        {
            Moment.Corner => CreateCorner(rng, incident, players, teams),
            Moment.FreeKick => CreateFreeKick(rng, incident, players, foulAt),
            _ => CreateOpenPlay(rng, incident, players, legsSpent),
        };

    /// <summary>How likely trouble is at a pair, compared with the others. Everything it depends on is in plain sight.</summary>
    public double WeightOf(Zone zone, bool sign, Zone? habit, IncidentKind kind) =>
        (sign ? Corner.TellWeight : 1) * (zone == habit ? Corner.HabitWeight : 1)
        * (zone != Zone.Wall ? 1 : kind is IncidentKind.ShirtPull or IncidentKind.Handball ? FreeKick.WallWeight : 0); // Nobody goes up for a header in a wall.

    private Scene CreateOpenPlay(Rng rng, Incident incident, IReadOnlyList<PlayerState> players, int legsSpent)
    {
        var where = incident.Situation.Where;
        // The nearer linesman, and which way he is. A referee keeps play between the two of them, so starts on the other side.
        var linesmanX = where.Y <= 52.5 ? LinesmanAt : -LinesmanAt;
        var wide = Math.Sign(-linesmanX);

        // Two players running for goal are side by side, and a shot is hit at goal. Anybody else can face any way at all.
        var gap = incident.Situation.Kind == IncidentKind.Handball ? OpenPlay.HandballGap : PairGap;
        var goalwards = Math.Atan2(-where.Y, -where.X);
        var line = incident.Situation.Kind == IncidentKind.Chase
            ? goalwards + (rng.Next(2) == 0 ? 1 : -1) * rng.Between(95, 135) * Math.PI / 180 // The defender is a stride behind.
            : incident.Situation.Kind == IncidentKind.Handball ? goalwards + rng.Between(-40, 40) * Math.PI / 180
            : rng.Between(0, 2 * Math.PI);
        var bodies = new List<Body>
        {
            new(incident.Attacker, where - Spot.FromAngle(line) * (gap / 2)),
            new(incident.Defender, where + Spot.FromAngle(line) * (gap / 2)),
        };

        // The referee sees two players best from side on, and is up to AngleSpread off that.
        var distance = OpenPlay.Nearest + rng.Between(0, OpenPlay.Spread) + OpenPlay.PerMissingLeg * legsSpent;
        var off = rng.Between(-OpenPlay.AngleSpread, OpenPlay.AngleSpread) * Math.PI / 180;
        var sides = new[] { line + off + Math.PI / 2, line + off - Math.PI / 2 }.Select(a => where + Spot.FromAngle(a) * distance).ToList();
        // Trailing play on the far side from the linesman is best. Running off the pitch isn't an option.
        double Suits(Spot s) => (Math.Abs(s.X) > 33 || s.Y is < 1 or > 104 ? -100 : 0) + (s.X - where.X) * wide + (s.Y - where.Y) * 1.5;
        var start = sides.MaxBy(Suits);
        start = new(Math.Clamp(start.X, -33, 33), Math.Clamp(start.Y, 1, 104));

        // The covering defenders are between here and the goal, and nobody else on their side is.
        var others = new Others(rng, incident, players);
        var (attackers, defenders) = (incident.Attacker.Side, incident.Defender.Side);
        var ahead = Spot.FromAngle(goalwards);
        var across = new Spot(-ahead.Y, ahead.X);
        for (var i = 0; i < OpenPlay.Bystanders; i++)
        {
            var covers = i < incident.Situation.Covering;
            if (others.Next(covers || i % 2 == 0 ? defenders : attackers) is not { } player) continue;
            var spot = where;
            var fits = false;
            for (var tries = 0; tries < 40 && !fits; tries++)
            {
                var away = rng.Between(OpenPlay.BystandersFrom, OpenPlay.BystandersTo);
                var turn = rng.Between(-70, 70) * Math.PI / 180;
                var forward = covers || (player.Side == attackers && rng.Next(3) == 0) ? Math.Min(away, where.Length - 2) : -away;
                spot = where + ahead * (forward * Math.Cos(turn)) + across * (away * Math.Sin(turn));
                spot = new(Math.Clamp(spot.X, -33, 33), Math.Clamp(spot.Y, 1.5, 103));
                // Near the edge of the pitch he may have ended up on the wrong side of the ball, and the Laws count him.
                var past = (spot - where).X * ahead.X + (spot - where).Y * ahead.Y;
                fits = bodies.All(b => b.Spot.DistanceTo(spot) > 1.4) && start.DistanceTo(spot) > 2 && (player.Side == attackers || (covers ? past > 1 : past < 0));
            }
            if (fits) bodies.Add(new(player, spot));
            else if (covers) bodies.Add(new(player, where + ahead * Math.Min(1.5 + i, where.Length - 1)));
        }

        // In his own half he keeps level with the second-last defender. Otherwise he waits, further up.
        var lastMan = bodies.Where(b => b.Player.Side == defenders).Select(b => b.Spot.Y).Append(where.Y).Min();
        var linesman = new Spot(linesmanX, where.Y <= 52.5 ? lastMan : 52.5 + (where.Y - 52.5) / 2);
        return new(Moment.OpenPlay, bodies, start, incident.Situation.AttackingSide, where.X < 0) { Linesman = linesman };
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
        return new(Moment.Corner, bodies, start, attackers, fromLeft) { Pairs = pairs, Linesman = new(LinesmanAt, 0.3) }; // By the flag, in line with the goal line.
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

    private Scene CreateFreeKick(Rng rng, Incident incident, IReadOnlyList<PlayerState> players, Spot? foulAt)
    {
        var attackers = incident.Situation.AttackingSide;
        var defenders = attackers == Side.Home ? Side.Away : Side.Home;
        var layout = FreeKick.Layouts[rng.Next(FreeKick.Layouts.Count)];
        // It is taken where the foul was, or as near as leaves room for a wall outside the box.
        var ball = new Spot(rng.Between(FreeKick.BallFrom.X, FreeKick.BallTo.X) * (rng.Next(2) == 0 ? -1 : 1), rng.Between(FreeKick.BallFrom.Y, FreeKick.BallTo.Y));
        if (foulAt is { } foul) ball = new(Math.Clamp(foul.X, -FreeKick.BallTo.X, FreeKick.BallTo.X), Math.Clamp(foul.Y, FreeKick.BallFrom.Y, FreeKick.BallTo.Y));
        var fromLeft = ball.X < 0;
        Spot Mirror(Spot spot) => fromLeft ? spot : new(-spot.X, spot.Y);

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
        var lastMan = scene.Pairs.Where(p => p.Zone != Zone.Wall).Select(p => scene.Bodies[p.Defender].Spot.Y).DefaultIfEmpty(11).Min();
        return scene with
        {
            Bodies = bodies, RefereeStart = start, FreeKick = kick with { Minder = minder, ByWall = byWall },
            Linesman = minder == WallMinder.Linesman ? byWall : new(LinesmanAt, lastMan),
        };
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
