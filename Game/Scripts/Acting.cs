namespace BlameTheRef.Game;

/// <summary>What the two players, the ball and the shirt are doing at one instant of an incident.</summary>
internal readonly record struct Moment3D(Pose Attacker, Pose Defender, Vector3 Ball, float Stretch, bool AttackerHolds, bool Holding);

/// <summary>Who does it where. None of it depends on what really happens.</summary>
/// <param name="Go">The way the attack is going.</param>
/// <param name="Speed">How fast they come running, in metres a second. 0 at a corner or free kick.</param>
/// <param name="Style">A number for the small differences: which arm, which side, and how he takes it.</param>
internal readonly record struct Cast(Vector3 Attacker, Vector3 Defender, Vector3 BallFrom, Vector3 Go, float Speed, int Style)
{
    public bool SetPiece => Speed == 0;
}

/// <summary>
/// Poses, and what each truth looks like. The rules decide the truth; this only acts it out. Everything up to a moment
/// before the contact is the same for every truth of a kind, and so is the fuss that is made afterwards.
/// Time 0 is when the referee has arrived, so the run-up is played with negative times.
/// </summary>
internal static class Acting
{
    public const float Length = 3.1f;

    /// <summary>What is acted out when somebody was in the way. It is the same whatever really happened.</summary>
    public const string Unseen = "unseen";

    public static float ContactOf(IncidentKind kind) => kind switch { IncidentKind.Challenge => 1.25f, IncidentKind.Chase => 1.3f, IncidentKind.Handball => 1.1f, _ => 1.4f };

    private static Vector3 V(float x, float y, float z) => new(x, y, z);

    public static Pose Stand(Vector3 at, float yaw, float time = 0, float seed = 0)
    {
        var sway = Mathf.Sin(time * 2.3f + seed * 1.7f) * 0.03f;
        return new(at, yaw, 0.9f + sway * 0.3f, V(0.06f, sway * 2, 0), V(0.1f, 0, sway), V(-0.12f, Mathf.Sin(time * 0.9f + seed) * 0.4f, 0),
            V(0.12f, -0.40f, 0.17f + sway), V(-0.12f, -0.40f, 0.17f - sway), V(0.06f, -0.83f, 0.07f), V(-0.07f, -0.83f, -0.08f));
    }

    public static Pose Run(Vector3 at, float yaw, float phase)
    {
        var (s, c) = (Mathf.Sin(phase), Mathf.Cos(phase));
        Vector3 Foot(float side, float a, float b) => V(side * 0.03f, -0.76f + Mathf.Max(0, b) * 0.33f, a * 0.42f - Mathf.Max(0, b) * 0.1f);
        return new(at, yaw, 0.88f + Mathf.Abs(c) * 0.05f, V(0.18f, s * 0.16f, 0), V(0.12f, -s * 0.35f, 0), V(-0.18f, s * 0.15f, 0),
            V(0.08f, -0.26f + s * 0.05f, 0.12f - s * 0.28f), V(-0.08f, -0.26f - s * 0.05f, 0.12f + s * 0.28f), Foot(1, s, c), Foot(-1, -s, -c));
    }

    public static Pose Crouch(Vector3 at, float yaw) => new(at, yaw, 0.72f, V(0.35f, 0, 0), V(0.25f, 0, 0), V(-0.4f, 0, 0),
        V(0.2f, -0.32f, -0.22f), V(-0.2f, -0.32f, -0.22f), V(0.09f, -0.66f, 0.08f), V(-0.1f, -0.66f, -0.1f));

    public static Pose Leap(Vector3 at, float yaw, float hip) => new(at, yaw, hip, V(-0.1f, 0, 0), V(0.05f, 0, 0), V(-0.3f, 0, 0),
        V(0.3f, 0.12f, 0.28f), V(-0.3f, -0.02f, 0.26f), V(0.07f, -0.72f, -0.18f), V(-0.07f, -0.6f, -0.34f));

    /// <summary>Arms out, palms up: me, ref?</summary>
    public static Pose Protest(Vector3 at, float yaw, float time, float seed, float anger)
    {
        var beat = Mathf.Sin(time * (5 + anger * 4) + seed * 2.1f);
        var up = Mathf.PosMod(seed, 3);
        var stand = Stand(at, yaw, time, seed) with { Pelvis = V(0.14f, 0, 0), Chest = V(0.12f + beat * 0.05f, 0, 0), Head = V(-0.1f, beat * 0.1f, 0) };
        return up switch
        {
            < 1 => stand with { HandL = V(0.28f, 0.40f + beat * 0.05f, 0.12f), HandR = V(-0.28f, 0.40f - beat * 0.05f, 0.12f) },
            < 2 => stand with { HandL = V(0.36f, -0.16f, 0.30f + beat * 0.06f), HandR = V(-0.36f, -0.16f, 0.30f + beat * 0.06f) },
            _ => stand with { HandR = V(-0.05f, 0.06f + beat * 0.06f, 0.5f), HandL = V(0.2f, -0.3f, -0.12f) },
        };
    }

    private static Pose Prone(Vector3 at, float yaw) => new(at, yaw, 0.15f, V(1.5f, 0, 0), V(-0.12f, 0, 0), V(-0.55f, 0.5f, 0),
        V(0.2f, 0.42f, 0.12f), V(-0.24f, 0.36f, 0.12f), V(0.08f, 0, -0.84f), V(-0.12f, 0.02f, -0.8f));

    private static Pose Supine(Vector3 at, float yaw) => new(at, yaw, 0.15f, V(-1.45f, 0, 0), V(0.15f, 0, 0), V(0.3f, 0, 0),
        V(0.3f, -0.1f, 0.4f), V(-0.12f, -0.42f, 0.25f), V(0.08f, 0, 0.82f), V(-0.02f, 0.38f, 0.45f));

    private static Pose Slide(Vector3 at, float yaw, float hip = 0.2f, float footUp = 0) => new(at, yaw, hip, V(-0.75f, 0, 0.25f), V(-0.1f, 0, 0), V(0.5f, 0, 0),
        V(0.28f, -0.36f, -0.24f), V(-0.35f, 0.05f, 0.25f), V(0.16f, 0.02f, 0.38f), V(-0.02f, footUp, 0.84f));

    public static Pose Keys(float time, params (float At, Pose Pose)[] keys)
    {
        for (var i = 1; i < keys.Length; i++)
            if (time < keys[i].At)
                return keys[i - 1].Pose.To(keys[i].Pose, Mathf.SmoothStep(0, 1, Mathf.Clamp((time - keys[i - 1].At) / (keys[i].At - keys[i - 1].At), 0, 1)));
        return keys[^1].Pose;
    }

    private static Vector3 Loose(Vector3 from, Vector3 speed, float time)
    {
        var p = from + speed * time - new Vector3(0, 4.9f * time * time, 0);
        if (p.Y < 0.11f) p.Y = 0.11f + Mathf.Abs(Mathf.Sin(time * 7)) * 0.15f / (1 + time * 3);
        return p;
    }

    private static Vector3 Flight(Vector3 from, Vector3 to, float t, float height = 3.2f) => from.Lerp(to, t) + Vector3.Up * Mathf.Sin(t * Mathf.Pi) * height;
    private static float YawOf(Vector3 way) => Mathf.Atan2(way.X, way.Z);
    private static Vector3 LeftOf(Vector3 way) => new(way.Z, 0, -way.X);

    /// <summary>The same pose with left and right changed over.</summary>
    private static Pose Mirror(Pose p)
    {
        static Vector3 X(Vector3 v) => new(-v.X, v.Y, v.Z);
        static Vector3 Turn(Vector3 v) => new(v.X, -v.Y, -v.Z);
        return p with { Pelvis = Turn(p.Pelvis), Chest = Turn(p.Chest), Head = Turn(p.Head), HandL = X(p.HandR), HandR = X(p.HandL), FootL = X(p.FootR), FootR = X(p.FootL) };
    }

    /// <summary>Lying down and turned about his own length.</summary>
    private static Pose Rolled(Vector3 at, float yaw, float angle)
    {
        var body = new Basis(Vector3.Right, 1.5f) * new Basis(Vector3.Up, angle);
        return Prone(at, yaw) with { Hip = 0.18f, Pelvis = body.GetEuler(), Head = V(0.1f, 0, 0), HandL = V(-0.1f, 0.02f, 0.2f), HandR = V(0.1f, 0.02f, 0.2f), FootL = V(0.06f, 0.02f, -0.72f), FootR = V(-0.06f, 0.1f, -0.7f) };
    }

    /// <summary>How somebody on the ground takes it. That depends on him, never on what was done to him.</summary>
    private static Pose Fuss(Pose down, float time, int style)
    {
        if (time <= 0) return down;
        var (at, yaw, ease) = (down.Root, down.Yaw, Mathf.SmoothStep(0, 1, Mathf.Clamp(time / 0.4f, 0, 1)));
        var beat = Mathf.Sin(time * 9);
        switch (style % 4 == 0 && down.Pelvis.X < 0 ? 3 : style % 4)
        {
            case 0: // Rolls over, and over.
                var angle = Mathf.Min(time * 5, Mathf.Tau * 1.5f) * (style / 4 % 2 == 0 ? 1 : -1);
                return Rolled(at + LeftOf(V(Mathf.Sin(yaw), 0, Mathf.Cos(yaw))) * angle * -0.15f, yaw, angle);
            case 1: // Sits up and wants to know what you're going to do about it.
                var sit = Supine(at, yaw) with { Pelvis = V(-0.35f, 0, 0), Chest = V(0.25f, 0, 0), Head = V(0, 0.4f, 0), HandL = V(0.36f, 0.2f + beat * 0.06f, 0.2f), HandR = V(-0.36f, 0.2f - beat * 0.06f, 0.2f) };
                return down.To(sit, ease);
            case 2: return down; // Stays where he is.
            default: // Holds his shin.
                return down.To(Supine(at, yaw) with { Pelvis = V(-1.1f, 0, 0), Chest = V(0.5f, 0, 0), FootR = V(-0.05f, 0.25f, 0.35f), HandL = V(-0.1f, -0.25f, 0.42f), HandR = V(0.05f, -0.28f + beat * 0.03f, 0.42f) }, ease);
        }
    }

    private static Pose HoldsFace(Pose lying) => lying with { HandL = V(-0.12f, 0.2f, 0.17f), HandR = V(0.12f, 0.2f, 0.17f) };

    public static Moment3D Act(string id, IncidentKind kind, Cast cast, float time) => kind switch
    {
        IncidentKind.Challenge => Challenge(id, cast, time),
        IncidentKind.Chase => Chase(id, cast, time),
        IncidentKind.Aerial => Aerial(id, cast, time),
        IncidentKind.Handball => Handball(id, cast, time),
        _ => ShirtPull(id, cast.Attacker, cast.Defender, cast.BallFrom, time),
    };

    /// <summary>The ball on its way to a player's feet, and then at them.</summary>
    private static Vector3 AtFeet(Cast c, Func<float, Vector3> feet, float time)
    {
        const float arrives = -1.35f, leaves = -2.3f;
        var touch = feet(time) + Vector3.Up * 0.11f;
        if (time >= arrives) return touch;
        return Flight(c.BallFrom with { Y = 0.11f }, feet(arrives) + Vector3.Up * 0.11f, Mathf.Clamp((time - leaves) / (arrives - leaves), 0, 1), 0.5f);
    }

    /// <summary>A tackle. The attacker runs one way and the defender slides in from another.</summary>
    private static Moment3D Challenge(string id, Cast c, float time)
    {
        const float hit = 1.25f, slides = hit - 0.42f;
        var (a, g) = (c.Attacker, c.Go);
        var u = (a - c.Defender).Normalized();
        var (yaw, slideYaw) = (YawOf(g), YawOf(u));
        var side = LeftOf(g) * (c.Style % 2 == 0 ? 1 : -1);
        Vector3 On(float along, float across = 0) => a + g * along + side * across;
        Vector3 Runs(float t) => a + g * c.Speed * (t - hit);

        var turn = Run(a, yaw, hit * 11);
        var prone = Prone(On(1.1f), yaw);
        var flat = Supine(On(0.35f), yaw);
        var (keys, down) = id switch
        {
            // Over the leg that won the ball.
            "clean-tackle" => (new (float, Pose)[] { (hit, turn), (hit + 0.3f, Leap(On(0.55f), yaw, 1.0f) with { Pelvis = V(0.55f, 0, 0) }), (hit + 0.7f, prone with { Root = On(1.35f) }) }, prone with { Root = On(1.35f) }),
            // Over his own feet.
            "stumble" => (new (float, Pose)[] { (hit, turn), (hit + 0.2f, turn with { Root = On(0.35f), Hip = 0.78f, Pelvis = V(0.6f, 0, 0), FootR = V(0.1f, -0.6f, -0.35f), FootL = V(-0.02f, -0.62f, -0.2f), HandL = V(0.3f, -0.3f, 0.2f), HandR = V(-0.3f, -0.25f, 0.2f) }), (hit + 0.65f, prone) }, prone),
            // Nothing... nothing... and he's off, arms first.
            "dive" => (new (float, Pose)[] { (hit, turn), (hit + 0.16f, turn with { Root = On(0.35f), Pelvis = V(-0.25f, 0, 0), Chest = V(-0.35f, 0, 0), Head = V(-0.5f, 0, 0), HandL = V(0.35f, 0.38f, -0.1f), HandR = V(-0.35f, 0.38f, -0.1f) }),
                (hit + 0.5f, prone with { Root = On(1.1f), Hip = 0.75f, Pelvis = V(1.1f, 0, 0), HandL = V(0.12f, 0.5f, 0.1f), HandR = V(-0.12f, 0.5f, 0.1f) }), (hit + 0.85f, prone with { Root = On(1.7f) }) }, prone with { Root = On(1.7f) }),
            // The ball has gone, and then so does he.
            "ball-then-man" => (new (float, Pose)[] { (hit, turn), (hit + 0.1f, turn with { Root = On(0.12f) }), (hit + 0.32f, prone with { Root = On(0.4f), Hip = 0.95f, Pelvis = V(1.35f, 0.3f, 0.6f), FootL = V(0.1f, 0.15f, -0.8f), FootR = V(-0.1f, 0.4f, -0.6f) }), (hit + 0.68f, prone with { Root = On(0.8f) }) }, prone with { Root = On(0.8f) }),
            // Swept off both feet.
            "reckless-tackle" => (new (float, Pose)[] { (hit, turn), (hit + 0.22f, prone with { Root = On(0.3f), Hip = 1.0f, Pelvis = V(1.4f, 0.4f, 0.5f), FootL = V(0.1f, 0.1f, -0.8f), FootR = V(-0.1f, 0.35f, -0.65f) }), (hit + 0.6f, prone with { Root = On(0.85f) }) }, prone with { Root = On(0.85f) }),
            // The knee goes, and he drops where he was.
            "violent-tackle" => (new (float, Pose)[] { (hit, turn), (hit + 0.18f, turn with { Root = On(0.15f), Hip = 0.62f, Pelvis = V(-0.5f, 0.3f, 0.3f), HandL = V(0.4f, 0.25f, 0), HandR = V(-0.4f, 0.2f, 0), FootR = V(-0.1f, -0.2f, 0.7f) }), (hit + 0.5f, flat) }, flat),
            // Tripped at the ankle.
            _ => (new (float, Pose)[] { (hit, turn), (hit + 0.25f, turn with { Root = On(0.4f), Hip = 0.68f, Pelvis = V(0.95f, 0, 0), HandL = V(0.2f, 0.2f, 0.4f), HandR = V(-0.2f, 0.2f, 0.4f), FootR = V(-0.05f, -0.45f, -0.6f), FootL = V(0.05f, -0.55f, -0.3f) }), (hit + 0.65f, prone) }, prone),
        };
        var attacker = time < hit ? Run(Runs(time), yaw, time * 11) : time < hit + 1 ? Keys(time, keys) : Fuss(down, time - hit - 1, c.Style / 2);

        var atBall = On(0.55f, 0.24f);
        var (tackle, after) = id switch
        {
            "clean-tackle" => (Slide(atBall - u * 0.86f, slideYaw), Slide(atBall - u * 0.5f, slideYaw)),
            "ball-then-man" => (Slide(atBall - u * 0.86f, slideYaw), Slide(On(0.2f) - u * 0.15f, slideYaw, 0.2f, 0.2f) with { FootL = V(0.3f, 0.12f, 0.6f) }),
            "reckless-tackle" => (Slide(a - u * 0.8f, slideYaw, 0.3f, 0.08f), Slide(a + u * 0.35f, slideYaw)),
            "violent-tackle" => (Slide(a - u * 0.85f, slideYaw, 0.6f, -0.04f) with { Pelvis = V(-0.4f, 0, 0), FootL = V(0.12f, -0.12f, 0.6f) }, Slide(a - u * 0.35f, slideYaw)),
            "stumble" => (Slide(a - u * 1.36f, slideYaw), Slide(a - u * 1.3f, slideYaw)),
            "dive" => (Slide(a - u * 1.2f, slideYaw), Slide(a - u * 1.2f, slideYaw)),
            _ => (Slide(a - u * 0.88f, slideYaw), Slide(a - u * 0.7f, slideYaw)),
        };
        var chasing = Run(a - u * (2.3f + 3.4f * Mathf.Min(1, c.Speed / 2) * (slides - Mathf.Min(time, slides))), slideYaw, time * 12);
        var innocent = after with { HandL = V(0.3f, 0.36f, 0.15f), HandR = V(-0.3f, 0.36f, 0.15f), FootR = V(-0.05f, -0.05f, 0.62f) };
        var defender = time < slides ? chasing : Keys(time, (slides, chasing), (hit, tackle), (hit + 0.35f, after), (hit + 0.9f, after), (hit + 1.2f, innocent));

        // A touch, a stride, a touch.
        Vector3 Feet(float t) => Runs(t) + g * (0.5f + 0.25f * Mathf.Abs(Mathf.Sin(t * 5.5f))) + side * 0.12f;
        var from = On(0.55f, 0.2f) + Vector3.Up * 0.11f;
        var ball = time < hit ? AtFeet(c, Feet, time).Lerp(from, Mathf.SmoothStep(hit - 0.25f, hit, time))
            : id is "clean-tackle" or "ball-then-man" ? Loose(from, u * 4.6f + side * 0.8f + V(0, 1.5f, 0), time - hit)
            : Loose(from, g * 2.4f + side * 0.7f + V(0, 0.8f, 0), time - hit);
        return new(attacker, defender, ball, 0, false, false);
    }

    /// <summary>Two of them after the same ball, side by side.</summary>
    private static Moment3D Chase(string id, Cast c, float time)
    {
        const float hit = 1.3f;
        var g = c.Go;
        var u = (c.Attacker - c.Defender).Normalized();
        var (left, yaw) = (LeftOf(g), YawOf(g));
        var lean = u.Dot(left) > 0 ? -1f : 1f; // Which way the defender leans to reach him.
        // They run on for a bit afterwards.
        float Gone(float t) => t < hit ? c.Speed * (t - hit) : Mathf.Min(c.Speed, 3.2f) * (1 - Mathf.Exp(-(t - hit) * 1.5f)) / 1.5f;
        var closing = Mathf.SmoothStep(-0.6f, hit - 0.35f, time) * 0.26f + (id is "running-dive" or "clipped-heels" ? 0 : Mathf.SmoothStep(hit - 0.35f, hit, time) * 0.24f);
        var (a, d) = (c.Attacker + g * Gone(time), c.Defender + u * closing + g * Gone(time));
        var (ra, rd) = (Run(a, yaw, time * 12), Run(d, yaw, time * 12 + 0.9f));
        var fell = c.Attacker + g * 1.5f;
        var prone = Prone(fell, yaw);
        // In his own frame, where the other man is.
        Vector3 In(Vector3 way) => V(way.Dot(left), 0, way.Dot(g));

        Pose Fall(Pose first, Pose down, float after = 0.62f) =>
            time < hit + 1 ? Keys(time, (hit - 0.12f, ra), (hit + 0.16f, first), (hit + after, down)) : Fuss(down, time - hit - 1, c.Style / 2);
        var attacker = ra;
        var defender = rd;
        var (holding, stretch) = (false, 0f);
        var bump = Mathf.Clamp(1 - Mathf.Abs(time - hit) / 0.28f, 0, 1);
        switch (id)
        {
            case "shoulder":
                attacker = Fall(ra with { Pelvis = V(0.35f, 0, lean * 0.45f), HandL = V(0.3f, -0.2f, 0.25f), HandR = V(-0.3f, -0.2f, 0.25f) }, prone with { Root = fell + u * 0.5f });
                defender = rd with { Pelvis = rd.Pelvis.Lerp(V(0.2f, 0, lean * 0.32f), bump), HandL = rd.HandL.Lerp(V(0.03f, -0.36f, 0.12f), bump), HandR = rd.HandR.Lerp(V(-0.03f, -0.36f, 0.12f), bump) };
                break;
            case "push":
                attacker = Fall(ra with { Pelvis = V(0.1f, 0, 0), Chest = V(-0.35f, 0, 0), Head = V(-0.4f, 0, 0), HandL = V(0.4f, 0.1f, 0.05f), HandR = V(-0.4f, 0.1f, 0.05f) }, prone);
                var reach = In(u).Normalized() * 0.5f;
                defender = rd with { HandL = rd.HandL.Lerp(reach + V(0.06f, 0.0f, 0), bump), HandR = rd.HandR.Lerp(reach + V(-0.06f, 0.0f, 0), bump) };
                break;
            case "clipped-heels":
                attacker = Fall(ra with { Hip = 0.74f, Pelvis = V(0.75f, 0, 0), FootL = V(-0.12f, -0.5f, -0.5f), FootR = V(-0.02f, -0.62f, -0.12f), HandL = V(0.22f, 0.1f, 0.4f), HandR = V(-0.22f, 0.1f, 0.4f) }, prone);
                var toe = In(u) * 0.55f + V(0, -0.7f, 0);
                defender = rd with { FootL = rd.FootL.Lerp(lean < 0 ? toe : rd.FootL, bump), FootR = rd.FootR.Lerp(lean > 0 ? toe : rd.FootR, bump) };
                break;
            case "pull-back":
                attacker = Fall(ra with { Pelvis = V(-0.42f, 0, 0), Chest = V(-0.2f, 0, 0), HandL = V(0.36f, 0.25f, 0.15f), HandR = V(-0.36f, 0.25f, 0.15f), FootL = V(0.08f, -0.6f, 0.4f) }, Supine(fell - g * 0.7f, yaw));
                (holding, stretch) = (time is > hit - 0.4f and < hit + 0.35f, 0.32f * Mathf.SmoothStep(hit - 0.4f, hit, time));
                break;
            case "hand-off":
                var face = In(-u).Normalized() * 0.5f + V(0, 0.16f, 0);
                attacker = ra with { HandL = lean > 0 ? ra.HandL.Lerp(face, bump) : ra.HandL, HandR = lean < 0 ? ra.HandR.Lerp(face, bump) : ra.HandR };
                var down = HoldsFace(Supine(c.Defender + u * 0.3f + g * 1.0f, yaw));
                defender = time < hit ? rd : Keys(time, (hit, rd), (hit + 0.16f, HoldsFace(rd with { Pelvis = V(-0.4f, 0, 0), Head = V(-0.6f, 0, 0) })), (hit + 0.6f, down));
                if (time > hit + 1) defender = c.Style / 2 % 4 == 2 ? down : HoldsFace(Fuss(down, time - hit - 1, 3));
                break;
            case "running-dive":
                attacker = Fall(ra with { Pelvis = V(-0.2f, 0, 0), Chest = V(-0.3f, 0, 0), Head = V(-0.45f, 0, 0), HandL = V(0.33f, 0.4f, 0), HandR = V(-0.33f, 0.4f, 0) }, prone with { Root = fell + g * 0.7f }, 0.8f);
                break;
            default:
                attacker = Fall(ra with { Hip = 0.75f, Pelvis = V(0.7f, 0, 0) }, prone);
                break;
        }
        if (id != "hand-off" && time > hit + 0.9f) // "Never touched him." He always says that.
            defender = defender.To(Protest(d, YawOf(fell - d), time, 0, 0.2f), Mathf.SmoothStep(hit + 0.9f, hit + 1.25f, time));

        Vector3 Feet(float t) => c.Attacker + g * (Gone(t) + 1.0f + 0.35f * Mathf.Sin(t * 5)) + left * 0.1f;
        var ball = time < hit ? AtFeet(c, Feet, time) : Loose(Feet(hit) + Vector3.Up * 0.11f, g * 2.6f, time - hit);
        return new(attacker, defender, ball, stretch, false, holding);
    }

    /// <summary>Two of them under a high ball.</summary>
    private static Moment3D Aerial(string id, Cast c, float time)
    {
        const float hit = 1.4f, plants = 0.9f;
        var u = (c.Attacker - c.Defender).Normalized();
        var yaw = YawOf(u);
        var jog = c.Go * Mathf.Min(c.Speed, 2.4f) * Mathf.Min(0, time - plants);
        var (a, d) = (c.Attacker - u * 0.2f, c.Defender + u * 0.25f);
        Pose Waits(Vector3 at, float seed) => c.SetPiece ? Stand(at, yaw, time, seed) : Run(at + jog, yaw, time * 9 + seed);
        var gather = 0.28f;
        var arms = V(0.3f, 0.02f, 0.16f);
        var (up, over) = (Leap(a, yaw, 1.3f) with { HandL = arms, HandR = arms with { X = -0.3f } }, Leap(d, yaw, 1.3f) with { HandL = arms, HandR = arms with { X = -0.3f } });
        var fist = V(-0.03f, 0.2f, 0.5f);
        var (attackerUp, defenderUp) = id switch
        {
            // On his shoulders.
            "climbing" => (Crouch(a, yaw) with { Hip = 0.86f, Pelvis = V(0.55f, 0, 0) }, Leap(d + u * 0.12f, yaw, 1.58f) with { Pelvis = V(0.25f, 0, 0), HandL = V(0.03f, -0.34f, 0.4f), HandR = V(-0.03f, -0.34f, 0.4f) }),
            // An arm for balance, and it finds a face.
            "loose-elbow" => (up with { Head = V(-0.35f, 0.7f, 0) }, over with { HandL = fist }),
            "swung-elbow" => (up with { Head = V(-0.2f, 1.0f, 0.5f), Pelvis = V(0.1f, 0.3f, 0.5f) }, over with { HandL = fist with { X = -0.28f }, Chest = V(0.1f, -0.6f, 0) }),
            // He never jumps: he makes a table for the other man to fall over.
            "backs-in" => (Crouch(a - u * 0.25f, yaw) with { Hip = 0.66f, Pelvis = V(0.6f, 0, 0) }, Leap(d + u * 0.1f, yaw, 1.45f) with { Pelvis = V(0.95f, 0, 0), HandL = V(0.3f, 0.1f, 0.4f), HandR = V(-0.3f, 0.1f, 0.4f) }),
            _ => (up, over),
        };
        var windUp = id == "swung-elbow" ? over with { Hip = 1.12f, HandL = V(0.42f, 0.26f, -0.3f), Chest = V(0, 0.6f, 0) } : over with { Hip = 1.12f };
        var falls = id != "backs-in" && (id is not ("fair-header" or Unseen) || c.Style / 2 % 4 != 2);
        var lands = HoldsFace(Prone(a + u * 0.7f, yaw));
        var drops = HoldsFace(Supine(a + u * 0.5f, yaw));
        var down = id is "swung-elbow" or "loose-elbow" ? drops : c.Style % 2 == 0 ? drops : lands;
        var tumbles = Prone(a + u * 0.9f, yaw);

        var attacker = time < gather ? Waits(a, 0) : Keys(time, (gather, Waits(a, 0)), (plants + 0.1f, Crouch(a, yaw)), (hit, attackerUp), (hit + 0.45f, falls ? down with { Hip = 0.3f } : Crouch(a, yaw)), (hit + 0.65f, falls ? down : Stand(a, yaw, time)));
        var defender = time < gather ? Waits(d, 2) : Keys(time, (gather, Waits(d, 2)), (plants + 0.1f, Crouch(d, yaw)), (hit - 0.18f, windUp), (hit, defenderUp), (hit + 0.45f, id == "backs-in" ? tumbles with { Hip = 0.5f } : Crouch(d - u * 0.1f, yaw)),
            (hit + 0.65f, id == "backs-in" ? tumbles : Stand(d - u * 0.2f, yaw, time, 2)));
        if (time > hit + 1)
        {
            var fuss = time - hit - 1;
            var ease = Mathf.SmoothStep(0, 0.3f, fuss);
            if (falls) attacker = c.Style / 2 % 4 == 1 ? Fuss(down, fuss, 1) : attacker; // Otherwise he keeps his hands on his face.
            else attacker = attacker.To(Protest(a, yaw, time, 0, 0.2f), ease);
            defender = id == "backs-in" ? Fuss(tumbles, fuss, c.Style / 2) : defender.To(Protest(d - u * 0.2f, yaw, time, 0, 0.2f), ease);
        }
        var top = (a + d) / 2 + V(0, 2.35f, 0);
        var sent = c.SetPiece ? 0 : -1.1f;
        var ball = time < hit ? Flight(c.BallFrom with { Y = c.SetPiece ? c.BallFrom.Y : 0.11f }, top, Mathf.Clamp((time - sent) / (hit - sent), 0, 1), c.SetPiece ? 1.5f : 6) : Loose(top, (id is "climbing" or "backs-in" ? u : -u) * 3 + V(0, 1, 0), time - hit);
        return new(attacker, defender, ball, 0, false, false);
    }

    /// <summary>A ball hit at somebody from close by, and an arm that may be where it shouldn't.</summary>
    private static Moment3D Handball(string id, Cast c, float time)
    {
        const float strikes = 0.78f, hit = 1.1f;
        var (a, d) = (c.Attacker, c.Defender);
        var way = (d - a).Normalized();
        var (yaw, back) = (YawOf(way), YawOf(-way));
        var mirrored = c.Style % 2 == 1;
        var arm = mirrored ? -1f : 1f; // His left arm, or his right.
        var out_ = LeftOf(-way) * arm;
        Pose Sided(Pose p) => mirrored ? Mirror(p) : p;

        var jog = way * Mathf.Min(c.Speed, 2.6f) * Mathf.Min(0, time - 0.55f);
        // Until the ball is on its way he looks the same whatever comes next.
        var ready = Stand(d, back, time, 2) with { Hip = 0.82f, Pelvis = V(0.18f, 0, 0), HandL = V(0.3f, -0.26f, 0.08f), HandR = V(-0.3f, -0.26f, 0.08f), FootL = V(0.2f, -0.76f, 0.05f), FootR = V(-0.18f, -0.76f, -0.05f) };
        var wide = Sided(ready with { HandL = V(0.44f, -0.12f, -0.12f), HandR = V(-0.42f, -0.16f, -0.12f), Chest = V(-0.15f, 0, 0) });
        var (block, at) = id switch
        {
            "arm-tucked" => (Sided(ready with { Yaw = 0, Chest = V(0.1f, -0.7f, 0), HandL = V(-0.08f, -0.34f, 0.18f), HandR = V(0.02f, -0.4f, -0.16f) }) with { Yaw = back }, d - way * 0.24f + out_ * 0.12f + V(0, 1.12f, 0)),
            "arm-out" => (Sided(ready with { HandL = V(0.52f, 0.06f, 0.08f), HandR = V(-0.36f, -0.22f, 0) }), d - way * 0.12f + out_ * 0.7f + V(0, 1.36f, 0)),
            "hand-to-ball" => (Sided(ready with { Hip = 0.86f, HandL = V(0.18f, 0.48f, 0.2f), HandR = V(-0.32f, -0.26f, 0) }), d - way * 0.3f + out_ * 0.36f + V(0, 1.88f, 0)),
            _ => (wide, d - way * 0.24f + V(0, 1.2f, 0)),
        };
        var after = id == "hand-to-ball" ? block with { HandL = mirrored ? block.HandL : V(0.24f, 0.0f, 0.45f), HandR = mirrored ? V(-0.24f, 0.0f, 0.45f) : block.HandR } : block;
        var defender = time < 0.55f ? c.SetPiece ? ready : Run(d - way * -0.6f * Mathf.Min(1, 0.55f - time) , back, time * 7).To(ready, Mathf.SmoothStep(0.1f, 0.5f, time))
            : Keys(time, (0.55f, ready), (strikes + 0.06f, ready), (hit, block), (hit + 0.16f, after), (hit + 0.7f, after), (hit + 1.05f, Protest(d, back, time, 0, 0.3f)));

        // A shot in open play, a header at a corner.
        var kick = Stand(a, yaw, time) with { Pelvis = V(-0.15f, 0.2f, 0), HandL = V(0.4f, -0.05f, 0.15f), HandR = V(-0.35f, -0.1f, -0.2f), FootR = V(-0.03f, -0.52f, 0.62f), FootL = V(0.07f, -0.8f, -0.05f) };
        var swing = kick with { FootR = V(-0.08f, -0.5f, -0.55f), Pelvis = V(0.12f, -0.2f, 0) };
        var nod = Leap(a, yaw, 1.24f) with { Head = V(0.35f, 0, 0) };
        var handles = id == "attacker-handles";
        var elbow = a + way * 0.42f + LeftOf(way) * -0.2f + V(0, 1.2f, 0);
        var controls = Stand(a, yaw, time) with { Hip = 0.84f, HandR = V(-0.05f, -0.16f, 0.42f), HandL = V(0.3f, -0.2f, -0.05f), Chest = V(-0.1f, 0, 0) };
        var appeal = Protest(a, yaw, time, 0, 0.8f) with { HandR = V(-0.12f, 0.5f, 0.2f) }; // The whole street wants handball, every time.
        var attacker = time < 0.5f ? c.SetPiece ? Stand(a, yaw, time) : Run(a + jog, yaw, time * 10)
            : Keys(time, (0.5f, c.SetPiece ? Crouch(a, yaw) : Run(a, yaw, 5)), (strikes - 0.1f, c.SetPiece ? nod with { Head = V(-0.4f, 0, 0) } : swing), (strikes, c.SetPiece ? nod : kick), (hit + 0.12f, Stand(a, yaw, time)),
                (hit + 0.4f, handles ? controls : Stand(a, yaw, time)), (hit + 0.75f, handles ? controls with { HandR = V(-0.2f, -0.35f, 0.2f) } : Stand(a, yaw, time)), (hit + 1.05f, appeal));

        var foot = a + way * 0.62f + LeftOf(way) * -0.12f + Vector3.Up * 0.12f;
        var strike = c.SetPiece ? a + way * 0.2f + V(0, 2.02f, 0) : foot;
        Vector3 Feet(float t) => a + way * (Mathf.Min(c.Speed, 2.6f) * Mathf.Min(0, t - 0.55f) + 0.6f + 0.15f * Mathf.Abs(Mathf.Sin(t * 5))) + LeftOf(way) * -0.1f;
        var ball = time < strikes ? c.SetPiece ? Flight(c.BallFrom, strike, Mathf.Clamp(time / strikes, 0, 1), 1.5f) : AtFeet(c, Feet, time).Lerp(foot, Mathf.SmoothStep(0.4f, strikes, time))
            : time < hit ? strike.Lerp(at, (time - strikes) / (hit - strikes))
            : id switch
            {
                "attacker-handles" => time < hit + 0.4f ? Flight(at, elbow, (time - hit) / 0.4f, 0.35f) : Loose(elbow, way * 0.8f, time - hit - 0.4f),
                "hand-to-ball" => Loose(at, -way * 1.2f + out_ * 1.6f + V(0, -2, 0), time - hit),
                "arm-out" or "arm-tucked" => Loose(at, -way * 0.8f + out_ * 2.6f + V(0, 1.2f, 0), time - hit),
                _ => Loose(at, -way * 1.4f + out_ * 0.6f + V(0, 1.4f, 0), time - hit),
            };
        return new(attacker, defender, ball, 0, false, false);
    }

    private static Moment3D ShirtPull(string id, Vector3 a, Vector3 d, Vector3 from, float time)
    {
        var u = (a - d).Normalized();
        var yaw = Mathf.Atan2(u.X, u.Z);
        const float leap = 1.4f;
        var jostle = u * Mathf.Sin(time * 8) * 0.03f;
        d += u * 0.32f;
        var lean = V(-0.3f, 0, 0);
        var (attackerLeap, defenderLeap) = id switch
        {
            "held-shirt" => (Leap(a, yaw, 1.0f) with { Pelvis = lean }, Leap(d - u * 0.12f, yaw, 1.06f)),
            "blatant-hold" => (Crouch(a, yaw) with { Hip = 0.76f, Pelvis = V(-0.6f, 0, 0), Chest = V(-0.2f, 0, 0), HandL = V(0.35f, 0.32f, 0.2f), HandR = V(-0.35f, 0.32f, 0.2f), FootL = V(0.08f, -0.55f, 0.45f), FootR = V(-0.1f, -0.6f, 0.35f) },
                Stand(d - u * 0.3f, yaw) with { Pelvis = lean, FootL = V(0.1f, -0.72f, 0.35f) }),
            "attacker-pulls" => (Leap(a, yaw, 1.36f), Crouch(d, yaw) with { Hip = 0.6f, Pelvis = V(0.7f, 0, 0) }),
            _ => (Leap(a, yaw, 1.3f), Leap(d, yaw, 1.28f)),
        };
        var appeal = Protest(a, yaw, time, 0, 0.3f);
        var attackerPose = id == "blatant-hold"
            ? Keys(time, (0, Stand(a + jostle, yaw, time)), (0.9f, Crouch(a, yaw)), (leap, attackerLeap), (leap + 0.45f, Supine(a - u * 0.1f, yaw)))
            : Keys(time, (0, Stand(a + jostle, yaw, time)), (0.9f, Crouch(a, yaw)), (leap, attackerLeap), (1.9f, Crouch(a, yaw)), (2.3f, appeal));
        var defenderPose = id == "attacker-pulls"
            ? Keys(time, (0, Stand(d + jostle, yaw, time, 2)), (0.9f, Crouch(d, yaw)), (leap, defenderLeap), (1.9f, defenderLeap with { Hip = 0.5f }), (2.35f, Protest(d, yaw, time, 0, 0.3f)))
            : Keys(time, (0, Stand(d + jostle, yaw, time, 2)), (0.9f, Crouch(d, yaw)), (leap, defenderLeap), (1.9f, Crouch(d - u * 0.1f, yaw)), (2.3f, Stand(d - u * 0.15f, yaw, time, 2)));
        var held = id switch { "held-shirt" => 0.2f, "blatant-hold" => 0.36f, "attacker-pulls" => 0.22f, "hand-on-shirt" => 0.02f, _ => 0f };
        var stretch = held * Mathf.SmoothStep(0.5f, 1.0f, time) * (1 - Mathf.SmoothStep(1.65f, 1.8f, time));
        var top = a + V(0, 2.3f, 0) + u * 0.2f;
        var ball = time < leap ? Flight(from, top, time / leap) : Loose(top, (id == "attacker-pulls" ? u : -u) * 3 + V(0, 1, 0), time - leap);
        // A hand on the shirt is not a hold until it holds him back. Look at the shirt, not at the hand.
        return new(attackerPose, defenderPose, ball, stretch, id == "attacker-pulls", id != Unseen && time is > 0.35f and < 1.75f);
    }
}
