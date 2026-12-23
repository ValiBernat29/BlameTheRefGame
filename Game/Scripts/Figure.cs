namespace BlameTheRef.Game;

/// <summary>
/// A pose in metres and degrees. Limb angles are measured from straight down, positive the way the player
/// faces. The torso is measured from straight up.
/// </summary>
internal readonly record struct Pose(
    float X, float Hip, float Torso, float ArmA1, float ArmA2, float ArmB1, float ArmB2, float LegA1, float LegA2, float LegB1, float LegB2)
{
    public static Pose Stand(float x) => new(x, 0.92f, 2, -8, 10, 10, 22, 7, 3, -7, -9);
    public static Pose Crouch(float x) => new(x, 0.72f, 18, -40, 10, -30, 20, 45, -25, 30, -35);
    public static Pose Leap(float x, float hip) => new(x, hip, 4, 60, 100, -50, -20, 20, -40, -8, -60);
    public static Pose Appeal(float x) => new(x, 0.92f, -4, 140, 165, -140, -165, 10, 5, -10, -12);

    public static Pose Run(float x, float phase)
    {
        var s = Mathf.Sin(phase);
        return new(x, 0.9f + 0.04f * Mathf.Abs(Mathf.Cos(phase)), 13, -45 * s, -45 * s + 70, 45 * s, 45 * s + 70,
            38 * s, 38 * s - 28 + 24 * s, -38 * s, -38 * s - 28 - 24 * s);
    }

    public Pose Towards(Pose b, float t)
    {
        t = Mathf.SmoothStep(0, 1, t);
        return new(L(X, b.X), L(Hip, b.Hip), L(Torso, b.Torso), L(ArmA1, b.ArmA1), L(ArmA2, b.ArmA2), L(ArmB1, b.ArmB1), L(ArmB2, b.ArmB2),
            L(LegA1, b.LegA1), L(LegA2, b.LegA2), L(LegB1, b.LegB1), L(LegB2, b.LegB2));
        float L(float from, float to) => Mathf.Lerp(from, to, t);
    }
}

/// <summary>Draws a footballer from plain thick lines.</summary>
internal sealed class Figure(Color shirt, Color shorts, Color skin, Color hair, float facing)
{
    private const float Torso = 0.56f, UpperArm = 0.29f, Forearm = 0.27f, Thigh = 0.44f, Shin = 0.44f;

    public static Vector2 Limb(float degrees, float length, float facing) =>
        new(Mathf.Sin(Mathf.DegToRad(degrees)) * length * facing, -Mathf.Cos(Mathf.DegToRad(degrees)) * length);

    public Vector2 HipOf(Pose p) => new(p.X, p.Hip);
    public Vector2 NeckOf(Pose p) => HipOf(p) - Limb(p.Torso, Torso, -facing);
    public Vector2 FootA(Pose p) => HipOf(p) + Limb(p.LegA1, Thigh, facing) + Limb(p.LegA2, Shin, facing);
    public Vector2 KneeA(Pose p) => HipOf(p) + Limb(p.LegA1, Thigh, facing);
    public Vector2 ChestOf(Pose p) => HipOf(p).Lerp(NeckOf(p), 0.7f);
    /// <summary>The back of the shirt, where hands tend to end up.</summary>
    public Vector2 BackOf(Pose p) => ChestOf(p) + new Vector2(-0.13f * facing, 0);
    public Vector2 FrontOf(Pose p) => ChestOf(p) + new Vector2(0.13f * facing, 0);

    /// <param name="reach">Where arm A's hand goes, if it is holding on to something.</param>
    /// <param name="at">Turns metres into pixels.</param>
    public void Draw(CanvasItem on, Pose p, Func<Vector2, Vector2> at, float scale, bool dotted = false, Vector2? reach = null)
    {
        var hip = HipOf(p);
        var neck = NeckOf(p);
        var shoulder = hip.Lerp(neck, 0.92f);
        var head = neck + (neck - hip).Normalized() * 0.19f;
        var (kneeA, kneeB) = (KneeA(p), hip + Limb(p.LegB1, Thigh, facing));
        var (footA, footB) = (FootA(p), kneeB + Limb(p.LegB2, Shin, facing));
        var elbowB = shoulder + Limb(p.ArmB1, UpperArm, facing);
        var handB = elbowB + Limb(p.ArmB2, Forearm, facing);
        var elbowA = shoulder + Limb(p.ArmA1, UpperArm, facing);
        var handA = elbowA + Limb(p.ArmA2, Forearm, facing);
        if (reach is { } target)
        {
            var full = target - shoulder;
            if (full.Length() > (UpperArm + Forearm) * 0.98f) full = full.Normalized() * (UpperArm + Forearm) * 0.98f;
            handA = shoulder + full;
            var bend = Mathf.Sqrt(Mathf.Max(0, UpperArm * UpperArm - full.LengthSquared() / 4));
            elbowA = shoulder + full / 2 + new Vector2(0, -bend);
        }
        Vector2 Toe(Vector2 knee, Vector2 foot)
        {
            var shin = (foot - knee).Normalized();
            return foot + new Vector2(-shin.Y, shin.X) * 0.15f * facing;
        }

        (Vector2 From, Vector2 To, float Width, Color Colour)[] parts =
        [
            (shoulder, elbowB, 0.12f, shirt.Darkened(0.18f)), (elbowB, handB, 0.085f, skin.Darkened(0.12f)),
            (kneeB, footB, 0.11f, shirt.Darkened(0.18f)), (footB, Toe(kneeB, footB), 0.09f, Palette.Ink), (hip, kneeB, 0.17f, shorts.Darkened(0.15f)),
            (kneeA, footA, 0.11f, shirt), (footA, Toe(kneeA, footA), 0.09f, Palette.Ink), (hip, kneeA, 0.17f, shorts),
            (hip, shoulder, 0.27f, shirt), (neck, head, 0.09f, skin),
            (shoulder, elbowA, 0.12f, shirt), (elbowA, handA, 0.085f, skin),
        ];

        if (dotted)
        {
            foreach (var part in parts)
            {
                var steps = Mathf.Max(1, (int)(part.From.DistanceTo(part.To) / 0.075f));
                for (var i = 0; i <= steps; i++)
                    on.DrawDisc(at(part.From.Lerp(part.To, (float)i / steps)), 0.022f * scale, Palette.Paper with { A = 0.6f });
            }
            for (var i = 0; i < 9; i++)
                on.DrawDisc(at(head + Vector2.FromAngle(i * Mathf.Tau / 9) * 0.12f), 0.022f * scale, Palette.Paper with { A = 0.6f });
            return;
        }

        void Line(Vector2 from, Vector2 to, float width, Color colour)
        {
            on.DrawLine(at(from), at(to), colour, width * scale, true);
            on.DrawDisc(at(from), width * scale / 2, colour);
            on.DrawDisc(at(to), width * scale / 2, colour);
        }
        // A pale cut-out edge, then ink, then flat colour.
        foreach (var part in parts) Line(part.From, part.To, part.Width + 0.1f, Palette.Paper);
        on.DrawDisc(at(head), 0.185f * scale, Palette.Paper);
        foreach (var part in parts) Line(part.From, part.To, part.Width + 0.045f, Palette.Ink);
        foreach (var part in parts) Line(part.From, part.To, part.Width, part.Colour);
        on.DrawDisc(at(head), 0.155f * scale, Palette.Ink);
        on.DrawDisc(at(head), 0.13f * scale, skin);
        // Hair on the back and top of the head.
        var up = (neck - hip).Normalized();
        on.DrawDisc(at(head + up * 0.05f - new Vector2(facing, 0) * 0.03f), 0.105f * scale, hair);
        on.DrawDisc(at(head - up * 0.03f + new Vector2(facing, 0) * 0.035f), 0.095f * scale, skin);
    }
}
