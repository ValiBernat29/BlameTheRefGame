namespace BlameTheRef.ArtTest;

/// <summary>What the two players, the ball and the shirt are doing at one instant of an incident.</summary>
internal readonly record struct Moment3D(Pose Attacker, Pose Defender, Vector3 Ball, float Stretch, bool AttackerHolds, bool Holding);

/// <summary>
/// Poses, and what each truth looks like. The rules decide the truth; this only acts it out.
/// An incident is played along the line from the defender to the attacker.
/// </summary>
internal static class Acting
{
    public const float Contact = 1.25f, Length = 2.7f;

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

    /// <summary>A struggle nobody can make out. It is the same whatever really happened.</summary>
    public static Moment3D Unseen(Vector3 attacker, Vector3 defender, Vector3 from, float time)
    {
        var u = (attacker - defender).Normalized();
        var yaw = Mathf.Atan2(u.X, u.Z);
        Pose Act(Vector3 at, float seed) => Keys(time, (0, Stand(at, yaw, time, seed)), (0.9f, Crouch(at, yaw)), (1.35f, Leap(at, yaw, 1.2f)), (1.8f, Crouch(at, yaw)), (2.3f, Stand(at, yaw, time, seed)));
        var middle = (attacker + defender) / 2;
        var ball = time < 1.35f ? Flight(from, middle + V(0, 2.3f, 0), time / 1.35f) : Loose(middle + V(0, 2.3f, 0), -u * 3 + V(0, 1, 0), time - 1.35f);
        return new(Act(attacker, 1), Act(defender, 2), ball, 0, false, false);
    }

    private static Vector3 Flight(Vector3 from, Vector3 to, float t) => from.Lerp(to, t) + Vector3.Up * Mathf.Sin(t * Mathf.Pi) * 3.2f;

    public static Moment3D Act(string id, IncidentKind kind, Vector3 attacker, Vector3 defender, Vector3 from, float time) =>
        kind == IncidentKind.Challenge ? Challenge(id, attacker, defender, from, time) : ShirtPull(id, attacker, defender, from, time);

    private static Moment3D Challenge(string id, Vector3 a, Vector3 d, Vector3 from, float time)
    {
        var u = (a - d).Normalized();
        var side = new Vector3(u.Z, 0, -u.X);
        var yaw = Mathf.Atan2(u.X, u.Z);
        const float control = 0.65f;
        var clean = id == "clean-tackle";
        Vector3 On(float along, float across = 0, float up = 0) => a + u * along + side * across + Vector3.Up * up;

        var shield = Stand(a, yaw, time) with { Hip = 0.84f, Pelvis = V(0.25f, 0.2f, 0), HandL = V(0.32f, -0.2f, -0.1f), HandR = V(-0.3f, -0.18f, -0.12f), FootR = V(-0.05f, -0.74f, 0.25f) };
        var turn = shield with { FootR = V(-0.08f, -0.68f, 0.34f), FootL = V(0.06f, -0.78f, -0.22f) };
        var prone = Prone(On(0.75f), yaw);
        var attackerPose = id switch
        {
            // Nudged off balance over the tackle, once the ball has gone.
            "clean-tackle" => Keys(time, (0, shield), (Contact, turn), (Contact + 0.35f, Leap(On(0.3f), yaw, 1.02f) with { Pelvis = V(0.5f, 0, 0) }), (Contact + 0.8f, prone with { Root = On(1.0f) })),
            // Tripped at the ankle.
            "careless-tackle" => Keys(time, (0, shield), (Contact, turn), (Contact + 0.3f, turn with { Root = On(0.25f), Hip = 0.66f, Pelvis = V(0.95f, 0, 0), HandL = V(0.2f, 0.2f, 0.4f), HandR = V(-0.2f, 0.2f, 0.4f), FootR = V(-0.05f, -0.45f, -0.6f), FootL = V(0.05f, -0.55f, -0.3f) }), (Contact + 0.65f, prone)),
            // Swept off both feet.
            "reckless-tackle" => Keys(time, (0, shield), (Contact, turn), (Contact + 0.25f, prone with { Root = On(0.2f), Hip = 0.95f, Pelvis = V(1.4f, 0.4f, 0.5f), FootL = V(0.1f, 0.1f, -0.8f), FootR = V(-0.1f, 0.35f, -0.65f) }), (Contact + 0.6f, prone with { Root = On(0.55f) })),
            // The knee goes, and he drops where he stood.
            "violent-tackle" => Keys(time, (0, shield), (Contact, turn), (Contact + 0.2f, turn with { Hip = 0.62f, Pelvis = V(-0.5f, 0.3f, 0.3f), HandL = V(0.4f, 0.25f, 0), HandR = V(-0.4f, 0.2f, 0), FootR = V(-0.1f, -0.2f, 0.7f) }), (Contact + 0.55f, Supine(On(0.1f), yaw))),
            // Nothing... nothing... and he's off, arms first.
            "dive" => Keys(time, (0, shield), (Contact, turn), (Contact + 0.14f, turn with { Pelvis = V(-0.25f, 0, 0), Chest = V(-0.35f, 0, 0), Head = V(-0.5f, 0, 0), HandL = V(0.35f, 0.38f, -0.1f), HandR = V(-0.35f, 0.38f, -0.1f) }),
                (Contact + 0.5f, prone with { Root = On(0.7f), Hip = 0.75f, Pelvis = V(1.1f, 0, 0), HandL = V(0.12f, 0.5f, 0.1f), HandR = V(-0.12f, 0.5f, 0.1f) }), (Contact + 0.85f, prone with { Root = On(1.35f) })),
            _ => shield,
        };

        var watch = Stand(d, yaw, time, 3) with { Hip = 0.82f, Pelvis = V(0.25f, 0, 0) };
        var (tackle, after) = id switch
        {
            "clean-tackle" => (Slide(On(-0.35f, -0.42f), yaw), Slide(On(-0.1f, -0.42f), yaw)),
            "careless-tackle" => (Slide(On(-0.86f, -0.02f), yaw), Slide(On(-0.65f, -0.05f), yaw)),
            "reckless-tackle" => (Slide(On(-0.82f, 0), yaw, 0.3f, 0.06f), Slide(On(-0.1f, -0.1f), yaw, 0.2f)),
            "violent-tackle" => (Slide(On(-0.85f, 0), yaw, 0.62f, -0.04f) with { Pelvis = V(-0.4f, 0, 0), FootL = V(0.12f, -0.12f, 0.6f) }, Slide(On(-0.35f, -0.2f), yaw)),
            _ => (Slide(On(-1.28f, -0.05f), yaw), Slide(On(-1.3f, -0.05f), yaw) with { HandL = V(0.3f, 0.36f, 0.15f), HandR = V(-0.3f, 0.36f, 0.15f), FootR = V(-0.05f, -0.05f, 0.62f) }),
        };
        var defenderPose = Keys(time, (0, watch), (0.75f, watch with { Hip = 0.76f, HandL = V(0.3f, -0.25f, 0) }), (Contact, tackle), (Contact + 0.4f, after));

        var feet = On(0.42f, -0.2f, 0.11f);
        var ball = time < control ? Flight(from, feet, time / control)
            : clean ? (time < Contact ? feet : Loose(feet, u * 3.2f - side * 1.2f + V(0, 1.8f, 0), time - Contact))
            : time < Contact - 0.15f ? feet : Loose(feet, u * 1.7f + side * 1.6f + V(0, 1.2f, 0), time - Contact + 0.15f);
        return new(attackerPose, defenderPose, ball, 0, false, false);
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
        var held = id switch { "held-shirt" => 0.2f, "blatant-hold" => 0.36f, "attacker-pulls" => 0.22f, _ => 0f };
        var stretch = held * Mathf.SmoothStep(0.5f, 1.0f, time) * (1 - Mathf.SmoothStep(1.65f, 1.8f, time));
        var top = a + V(0, 2.3f, 0) + u * 0.2f;
        var ball = time < leap ? Flight(from, top, time / leap) : Loose(top, (id == "attacker-pulls" ? u : -u) * 3 + V(0, 1, 0), time - leap);
        return new(attackerPose, defenderPose, ball, stretch, id == "attacker-pulls", time is > 0.35f and < 1.75f);
    }
}
