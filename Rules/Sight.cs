namespace BlameTheRef.Rules;

/// <summary>A place on the pitch, in metres. At a corner the goal is at 0,0 and Y grows up the pitch.</summary>
public readonly record struct Spot(double X, double Y)
{
    public static Spot operator +(Spot a, Spot b) => new(a.X + b.X, a.Y + b.Y);
    public static Spot operator -(Spot a, Spot b) => new(a.X - b.X, a.Y - b.Y);
    public static Spot operator *(Spot a, double k) => new(a.X * k, a.Y * k);
    public double Length => Math.Sqrt(X * X + Y * Y);
    public double DistanceTo(Spot other) => (other - this).Length;
    public static Spot FromAngle(double radians) => new(Math.Cos(radians), Math.Sin(radians));
}

/// <summary>The numbers live in Data/sight.json.</summary>
public sealed record SightSettings
{
    public required double ConeDegrees { get; init; }
    public required double Reach { get; init; }
    public required double SharpWithin { get; init; }
    public required double BodyRadius { get; init; }
    /// <summary>How much of a player must be in view for him to count as seen.</summary>
    public required double SeenShare { get; init; }
    /// <summary>How much less Authority a call costs when the incident was seen sharply.</summary>
    public required int SharpSavesAuthority { get; init; }
}

public enum SightLevel { Unseen, Seen, Sharp }

/// <summary>Where the referee stands and which way they look.</summary>
public sealed record Stance(Spot Position, Spot LookAt);

/// <summary>What the referee can see, worked out as flat geometry. The game draws this and never works out its own.</summary>
public sealed class Sight(SightSettings settings)
{
    private const int SamplesAcrossBody = 21;

    /// <summary>For each body, whether it counts as seen. A body is wholly seen or wholly unseen.</summary>
    public IReadOnlyList<bool> BodiesSeen(Stance stance, IReadOnlyList<Spot> bodies) =>
        Enumerable.Range(0, bodies.Count).Select(i => ShareInView(stance, bodies, i) >= settings.SeenShare).ToList();

    /// <summary>How well an incident between two of the bodies is seen: both of them and the contact between them.</summary>
    public SightLevel LevelOf(Stance stance, IReadOnlyList<Spot> bodies, int first, int second)
    {
        var contact = (bodies[first] + bodies[second]) * 0.5;
        var seen = ShareInView(stance, bodies, first) >= settings.SeenShare
            && ShareInView(stance, bodies, second) >= settings.SeenShare
            && CanSee(stance, contact, bodies, ignore: -1);
        if (!seen) return SightLevel.Unseen;
        return stance.Position.DistanceTo(contact) <= settings.SharpWithin ? SightLevel.Sharp : SightLevel.Seen;
    }

    /// <summary>The outline of everything in view: the referee's position, then the far end of each line of sight.</summary>
    public IReadOnlyList<Spot> AreaInView(Stance stance, IReadOnlyList<Spot> bodies, int rays = 360)
    {
        var middle = AngleOf(stance.LookAt - stance.Position);
        var half = settings.ConeDegrees * Math.PI / 360;
        var outline = new List<Spot> { stance.Position };
        for (var i = 0; i <= rays; i++)
        {
            var direction = Spot.FromAngle(middle - half + 2 * half * i / rays);
            var distance = settings.Reach;
            foreach (var body in bodies)
                if (DistanceToBody(stance.Position, direction, body) is { } hit && hit < distance) distance = hit;
            outline.Add(stance.Position + direction * distance);
        }
        return outline;
    }

    private double ShareInView(Stance stance, IReadOnlyList<Spot> bodies, int index)
    {
        var body = bodies[index];
        var towards = body - stance.Position;
        if (towards.Length < 0.001) return 0;
        var across = new Spot(-towards.Y, towards.X) * (settings.BodyRadius / towards.Length);
        var inView = 0;
        for (var i = 0; i < SamplesAcrossBody; i++)
        {
            var offset = 2.0 * i / (SamplesAcrossBody - 1) - 1;
            if (CanSee(stance, body + across * offset, bodies, ignore: index)) inView++;
        }
        return (double)inView / SamplesAcrossBody;
    }

    private bool CanSee(Stance stance, Spot target, IReadOnlyList<Spot> bodies, int ignore)
    {
        var line = target - stance.Position;
        var distance = line.Length;
        if (distance > settings.Reach) return false;
        var offCentre = Math.Abs(Math.IEEERemainder(AngleOf(line) - AngleOf(stance.LookAt - stance.Position), 2 * Math.PI));
        if (offCentre > settings.ConeDegrees * Math.PI / 360) return false;
        var direction = line * (1 / distance);
        for (var i = 0; i < bodies.Count; i++)
            if (i != ignore && DistanceToBody(stance.Position, direction, bodies[i]) is { } hit && hit < distance) return false;
        return true;
    }

    /// <summary>How far a line of sight travels before it meets a body, or null if it misses.</summary>
    private double? DistanceToBody(Spot from, Spot direction, Spot body)
    {
        var towards = body - from;
        var along = towards.X * direction.X + towards.Y * direction.Y;
        var missSquared = towards.X * towards.X + towards.Y * towards.Y - along * along;
        var radiusSquared = settings.BodyRadius * settings.BodyRadius;
        if (along <= 0 || missSquared >= radiusSquared) return null;
        return along - Math.Sqrt(radiusSquared - missSquared);
    }

    private static double AngleOf(Spot direction) => Math.Atan2(direction.Y, direction.X);
}
