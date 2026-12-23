namespace BlameTheRef.Game;

/// <summary>
/// A body position. Forward is +Z and left is +X. Hands are measured from the shoulders in the chest's
/// frame, feet from the hips in the player's own frame. Knees and elbows work themselves out.
/// </summary>
internal readonly record struct Pose(
    Vector3 Root, float Yaw, float Hip, Vector3 Pelvis, Vector3 Chest, Vector3 Head,
    Vector3 HandL, Vector3 HandR, Vector3 FootL, Vector3 FootR)
{
    public Pose To(Pose b, float t) => new(Root.Lerp(b.Root, t), Mathf.LerpAngle(Yaw, b.Yaw, t), Mathf.Lerp(Hip, b.Hip, t),
        Pelvis.Lerp(b.Pelvis, t), Chest.Lerp(b.Chest, t), Head.Lerp(b.Head, t),
        HandL.Lerp(b.HandL, t), HandR.Lerp(b.HandR, t), FootL.Lerp(b.FootL, t), FootR.Lerp(b.FootR, t));
}

internal enum Drawn { Seen = 1, Unseen = 2, Ghost = 4 }

/// <summary>Kits, skin and hair, as numbers into the palette that ink.gdshader is given.</summary>
internal readonly record struct Looks(int Shirt, int Shorts, int Socks, int Skin, int Hair, int Style);

/// <summary>A simple 3D person made of smooth pieces, with natural proportions.</summary>
internal sealed class Rig
{
    private const float Thigh = 0.43f, Shin = 0.43f, UpperArm = 0.29f, Forearm = 0.26f;
    private static readonly Vector3 Light = new(-0.55f, 0.75f, 0.45f);
    private static Shader? _data;
    private static Shader Data => _data ??= GD.Load<Shader>("res://Shaders/data.gdshader");
    private static readonly Dictionary<string, ArrayMesh> Meshes = [];

    private sealed record Piece(MeshInstance3D Mesh, MeshInstance3D? Shadow, string Bone, Transform3D Local);
    private readonly List<Piece> _pieces = [];
    private readonly List<ShaderMaterial> _materials = [];
    private readonly Dictionary<string, Transform3D> _bones = [];
    private readonly Node3D _node = new();
    private readonly int _index;

    /// <summary>Limbs run from 0 to 12. Two may share a number if their colours differ: a line is drawn between them anyway.</summary>
    public static int Part(int index, int limb) => index * 13 + limb;

    public Vector3 Middle => _bones["chest"].Origin;
    public Vector3 HeadTop => _bones["head"].Origin + Vector3.Up * 0.32f;
    public Vector3 Back => _bones["chest"] * new Vector3(0, 0.22f, -0.13f);
    public Vector3 Front => _bones["chest"] * new Vector3(0, 0.22f, 0.13f);
    public Vector3 FootTip => _bones["bootR"] * new Vector3(0, -0.03f, 0.2f);
    public Vector3 RightHand => _bones["handR"] * new Vector3(0, -0.1f, 0);

    public Rig(Node parent, int index, Looks looks, bool shadow = true)
    {
        _index = index;
        parent.AddChild(_node);
        void Add(string bone, string mesh, int colour, int limb, Transform3D? local = null, bool casts = true)
        {
            var material = new ShaderMaterial { Shader = Data };
            material.SetShaderParameter("colour_number", (float)colour);
            material.SetShaderParameter("part", (float)Part(index, limb));
            _materials.Add(material);
            var piece = new MeshInstance3D { Mesh = MeshFor(mesh), MaterialOverride = material };
            _node.AddChild(piece);
            MeshInstance3D? flat = null;
            if (shadow && casts)
            {
                flat = new() { Mesh = piece.Mesh, MaterialOverride = ShadowFor(index), CustomAabb = new(new(-3, -3, -3), new(6, 6, 6)) };
                _node.AddChild(flat);
            }
            _pieces.Add(new(piece, flat, bone, local ?? Transform3D.Identity));
        }
        static Transform3D Place(float x, float y, float z, float sx = 1, float sy = 1, float sz = 1, float roll = 0) =>
            new(new Basis(Vector3.Back, roll) * Basis.FromScale(new(sx, sy, sz)), new(x, y, z));

        const int ink = 1;
        Add("pelvis", "pelvis", looks.Shorts, 1);
        Add("chest", "torso", looks.Shirt, 2);
        Add("chest", "neck", looks.Skin, 3);
        Add("head", "head", looks.Skin, 3);
        Add("head", "ball", looks.Skin, 3, Place(0, 0.095f, 0.112f, 0.017f, 0.026f, 0.022f), false);
        foreach (var x in new[] { -1, 1 })
        {
            Add("head", "ball", looks.Skin, 3, Place(x * 0.083f, 0.10f, 0, 0.014f, 0.03f, 0.02f), false);
            Add("head", "ball", ink, 3, Place(x * 0.034f, 0.118f, 0.095f, 0.0095f, 0.013f, 0.009f), false);
            Add("head", "ball", looks.Hair == 2 ? ink : looks.Hair, 3, Place(x * 0.036f, 0.150f, 0.092f, 0.022f, 0.0055f, 0.012f, x * -0.22f), false);
        }
        Add("head", "ball", ink, 3, Place(0, 0.052f, 0.09f, 0.028f, 0.007f, 0.012f), false);
        AddHair(looks, (mesh, place) => Add("head", mesh, looks.Hair, 4, place, false));
        foreach (var (s, n) in new[] { ("L", 0), ("R", 1) })
        {
            Add("arm" + s, "sleeve", looks.Shirt, 5 + n);
            Add("arm" + s, "upperarm", looks.Skin, 7 + n);
            Add("fore" + s, "forearm", looks.Skin, 7 + n);
            Add("hand" + s, "hand", looks.Skin, 7 + n);
            Add("hand" + s, "ball", looks.Skin, 7 + n, Place(n == 0 ? -0.03f : 0.03f, -0.045f, 0.025f, 0.013f, 0.034f, 0.014f), false);
            Add("thigh" + s, "shortsleg", looks.Shorts, 5 + n);
            Add("thigh" + s, "thigh", looks.Skin, 9 + n);
            Add("shin" + s, "knee", looks.Skin, 9 + n);
            Add("shin" + s, "sock", looks.Socks, 11 + n);
            Add("boot" + s, "boot", ink, 4);
        }
    }

    private static void AddHair(Looks looks, Action<string, Transform3D> add)
    {
        static Transform3D At(float x, float y, float z, float sx, float sy, float sz) => new(Basis.FromScale(new(sx, sy, sz)), new(x, y, z));
        add("ball", At(0, 0.158f, -0.018f, 0.088f, 0.078f, 0.103f)); // The cap of hair everyone has.
        switch (looks.Style)
        {
            case 9: // Brenda: a neat grey bun and a parting.
                add("ball", At(0, 0.215f, -0.075f, 0.052f, 0.048f, 0.052f));
                add("ball", At(0.045f, 0.178f, 0.055f, 0.05f, 0.028f, 0.04f));
                add("ball", At(-0.05f, 0.172f, 0.05f, 0.036f, 0.034f, 0.04f));
                add("ball", At(0, 0.09f, -0.07f, 0.076f, 0.075f, 0.045f));
                break;
            case 0: // Quiff.
                add("ball", At(0.01f, 0.222f, 0.045f, 0.058f, 0.04f, 0.055f));
                break;
            case 1: // Curls.
                for (var i = 0; i < 9; i++)
                    add("ball", At(Mathf.Cos(i * 0.7f) * 0.062f, 0.2f + 0.022f * (i % 2), Mathf.Sin(i * 0.7f) * 0.068f - 0.015f, 0.036f, 0.036f, 0.036f));
                break;
            case 2: // Ponytail.
                add("ball", At(0, 0.16f, -0.125f, 0.03f, 0.035f, 0.035f));
                add("ball", At(0, 0.09f, -0.145f, 0.024f, 0.075f, 0.026f));
                break;
            case 3: // Long at the back.
                add("ball", At(0, 0.07f, -0.065f, 0.082f, 0.105f, 0.045f));
                break;
        }
    }

    private static readonly Dictionary<int, ShaderMaterial> Shadows = [];

    private static ShaderMaterial ShadowFor(int index)
    {
        if (Shadows.TryGetValue(index, out var material)) return material;
        material = new() { Shader = Data };
        material.SetShaderParameter("colour_number", 1f);
        material.SetShaderParameter("part", (float)Part(index, 0));
        material.SetShaderParameter("flag", 3f);
        return Shadows[index] = material;
    }

    public void Show(Drawn drawn)
    {
        foreach (var material in _materials) material.SetShaderParameter("flag", (float)drawn);
        _node.Visible = true;
    }

    /// <summary>Lets go of the shared shapes and materials when the game closes.</summary>
    public static void Forget()
    {
        foreach (var shared in Meshes.Values.Cast<IDisposable>().Concat(Shadows.Values).Append(_data).OfType<IDisposable>()) shared.Dispose();
        Meshes.Clear();
        Shadows.Clear();
        _data = null;
    }

    public void Hide() => _node.Visible = false;
    public void Remove() => _node.QueueFree();

    /// <param name="rightHand">Where the right hand is holding on, if it is.</param>
    public void Take(Pose p, Vector3? rightHand = null)
    {
        var root = new Transform3D(new Basis(Vector3.Up, p.Yaw), p.Root);
        var pelvis = root * new Transform3D(Basis.FromEuler(p.Pelvis), new(0, p.Hip, 0));
        var chest = pelvis * new Transform3D(Basis.FromEuler(p.Chest), new(0, 0.12f, 0));
        var head = chest * new Transform3D(Basis.FromEuler(p.Head), new(0, 0.50f, 0.012f));
        (_bones["pelvis"], _bones["chest"], _bones["head"]) = (pelvis, chest, head);
        foreach (var (s, x) in new[] { ("L", 1f), ("R", -1f) })
        {
            var shoulder = chest * new Vector3(x * 0.185f, 0.375f, 0);
            var hand = s == "R" && rightHand is { } held ? held : shoulder + chest.Basis * (s == "L" ? p.HandL : p.HandR);
            Bend(shoulder, hand, UpperArm, Forearm, chest.Basis * new Vector3(x * 0.55f, -0.35f, -0.8f), chest.Basis.Z, "arm" + s, "fore" + s, out var wrist, out var alongArm);
            _bones["hand" + s] = new(Aim(alongArm, chest.Basis.Z), wrist);

            var hip = pelvis * new Vector3(x * 0.095f, -0.03f, 0);
            var foot = hip + root.Basis * (s == "L" ? p.FootL : p.FootR);
            foot.Y = Mathf.Max(foot.Y, 0.085f);
            Bend(hip, foot, Thigh, Shin, pelvis.Basis * new Vector3(x * 0.12f, 0.1f, 1), pelvis.Basis.Z, "thigh" + s, "shin" + s, out var ankle, out var alongShin);
            // Flat on the ground when the leg is under him, pointing along the shin when it isn't.
            var forward = pelvis.Basis.Z;
            var flat = Mathf.Clamp((-alongShin.Y - 0.45f) * 2.5f, 0, 1) * (1 - Mathf.SmoothStep(0.1f, 0.3f, ankle.Y) * 0.6f);
            var up = (-alongShin).Lerp(Vector3.Up, flat).Normalized();
            _bones["boot" + s] = new(Aim(-up, forward), ankle);
        }
        foreach (var piece in _pieces)
        {
            var at = _bones[piece.Bone] * piece.Local;
            piece.Mesh.GlobalTransform = at;
            if (piece.Shadow is null) continue;
            Vector3 Flat(Vector3 v) => new(v.X - Light.X / Light.Y * v.Y, v.Y * 0.002f, v.Z - Light.Z / Light.Y * v.Y);
            piece.Shadow.GlobalTransform = new(new Basis(Flat(at.Basis.X), Flat(at.Basis.Y), Flat(at.Basis.Z)), Flat(at.Origin) + Vector3.Up * 0.01f);
        }
    }

    private void Bend(Vector3 from, Vector3 to, float a, float b, Vector3 pole, Vector3 front, string upper, string lower, out Vector3 end, out Vector3 along)
    {
        var line = to - from;
        var length = Mathf.Clamp(line.Length(), 0.12f, (a + b) * 0.995f);
        line = line.LengthSquared() < 0.0001f ? Vector3.Down : line.Normalized();
        end = from + line * length;
        var near = (a * a - b * b + length * length) / (2 * length);
        var off = Mathf.Sqrt(Mathf.Max(0, a * a - near * near));
        var side = pole - line * pole.Dot(line);
        side = side.LengthSquared() < 0.0001f ? line.Cross(Vector3.Right).Normalized() : side.Normalized();
        var joint = from + line * near + side * off;
        along = (end - joint).Normalized();
        _bones[upper] = new(Aim((joint - from).Normalized(), front), from);
        _bones[lower] = new(Aim(along, front), joint);
    }

    /// <summary>Turns a piece that hangs down -Y so that it points somewhere, with its front kept to the front.</summary>
    private static Basis Aim(Vector3 down, Vector3 front)
    {
        var y = -down.Normalized();
        var z = front - y * front.Dot(y);
        z = z.LengthSquared() < 0.0005f ? y.Cross(Mathf.Abs(y.X) < 0.9f ? Vector3.Right : Vector3.Forward).Normalized() : z.Normalized();
        return new(y.Cross(z).Normalized(), y, z);
    }

    // ---------------------------------------------------------------- Meshes, each a stack of ovals

    private static ArrayMesh MeshFor(string name)
    {
        if (Meshes.TryGetValue(name, out var mesh)) return mesh;
        // height, half width, half depth, forward shift
        return Meshes[name] = name switch
        {
            "torso" => Loft((-0.04f, 0.13f, 0.095f, 0), (0.03f, 0.142f, 0.1f, 0), (0.14f, 0.146f, 0.103f, 0.004f), (0.26f, 0.166f, 0.113f, 0.01f),
                (0.34f, 0.176f, 0.107f, 0.004f), (0.395f, 0.165f, 0.088f, 0), (0.43f, 0.10f, 0.068f, 0), (0.45f, 0.056f, 0.052f, 0)),
            "pelvis" => Loft((-0.10f, 0.10f, 0.085f, 0), (-0.05f, 0.152f, 0.11f, -0.008f), (0.03f, 0.152f, 0.11f, -0.006f), (0.10f, 0.138f, 0.098f, 0), (0.13f, 0.12f, 0.085f, 0)),
            "neck" => Loft((0.40f, 0.055f, 0.055f, 0), (0.46f, 0.047f, 0.049f, 0.004f), (0.54f, 0.047f, 0.05f, 0.01f)),
            "head" => Loft((-0.005f, 0.026f, 0.03f, 0.05f), (0.02f, 0.05f, 0.062f, 0.03f), (0.055f, 0.066f, 0.086f, 0.012f), (0.10f, 0.079f, 0.098f, 0.002f),
                (0.15f, 0.081f, 0.10f, -0.004f), (0.195f, 0.07f, 0.086f, -0.01f), (0.225f, 0.04f, 0.052f, -0.012f), (0.232f, 0.012f, 0.015f, -0.012f)),
            "sleeve" => Loft((-0.19f, 0.066f, 0.066f, 0), (-0.185f, 0.068f, 0.068f, 0), (-0.08f, 0.066f, 0.069f, 0), (0.0f, 0.062f, 0.068f, 0), (0.045f, 0.035f, 0.04f, 0)),
            "upperarm" => Loft((-0.31f, 0.036f, 0.038f, 0), (-0.24f, 0.042f, 0.044f, 0), (-0.12f, 0.046f, 0.05f, 0.004f), (0, 0.045f, 0.045f, 0)),
            "forearm" => Loft((-0.265f, 0.024f, 0.021f, 0), (-0.2f, 0.028f, 0.027f, 0), (-0.08f, 0.041f, 0.041f, 0), (0.01f, 0.038f, 0.039f, 0), (0.035f, 0.02f, 0.02f, 0)),
            "hand" => Loft((-0.155f, 0.014f, 0.01f, 0.018f), (-0.13f, 0.03f, 0.014f, 0.014f), (-0.08f, 0.037f, 0.017f, 0.004f), (-0.03f, 0.031f, 0.018f, 0), (0.01f, 0.022f, 0.018f, 0)),
            "shortsleg" => Loft((-0.255f, 0.098f, 0.103f, 0), (-0.25f, 0.1f, 0.105f, 0), (-0.12f, 0.094f, 0.102f, 0), (0, 0.082f, 0.095f, 0), (0.04f, 0.05f, 0.06f, 0)),
            "thigh" => Loft((-0.45f, 0.044f, 0.048f, 0), (-0.38f, 0.052f, 0.056f, 0), (-0.25f, 0.067f, 0.073f, 0), (-0.1f, 0.075f, 0.082f, 0)),
            "knee" => Loft((-0.12f, 0.046f, 0.05f, 0), (-0.06f, 0.047f, 0.052f, 0), (0, 0.047f, 0.053f, 0.004f), (0.04f, 0.036f, 0.04f, 0.002f)),
            "sock" => Loft((-0.42f, 0.034f, 0.038f, 0), (-0.33f, 0.037f, 0.041f, 0), (-0.2f, 0.053f, 0.06f, -0.01f), (-0.12f, 0.054f, 0.061f, -0.01f), (-0.075f, 0.053f, 0.057f, 0), (-0.07f, 0.045f, 0.05f, 0)),
            "boot" => Boot(),
            _ => Loft(Enumerable.Range(0, 9).Select(i => -Mathf.Pi / 2 + i * Mathf.Pi / 8)
                .Select(a => (Mathf.Sin(a), Mathf.Max(0.02f, Mathf.Cos(a)), Mathf.Max(0.02f, Mathf.Cos(a)), 0f)).ToArray()),
        };
    }

    private static ArrayMesh Boot() => Loft((-0.085f, 0.043f, 0.128f, 0.055f), (-0.07f, 0.046f, 0.135f, 0.057f), (-0.04f, 0.042f, 0.122f, 0.047f),
        (-0.01f, 0.038f, 0.075f, 0.012f), (0.03f, 0.036f, 0.044f, 0), (0.05f, 0.03f, 0.036f, 0));

    private static ArrayMesh Loft(params (float Y, float X, float Z, float Forward)[] rings)
    {
        const int sides = 14;
        var tool = new SurfaceTool();
        tool.Begin(Mesh.PrimitiveType.Triangles);
        Vector3 At(int ring, int side)
        {
            var (y, x, z, f) = rings[ring];
            var a = side % sides * Mathf.Tau / sides;
            return new(Mathf.Cos(a) * x, y, Mathf.Sin(a) * z + f);
        }
        void Vertex(int ring, int side)
        {
            var (low, high) = (Mathf.Max(0, ring - 1), Mathf.Min(rings.Length - 1, ring + 1));
            var normal = (At(high, side) - At(low, side)).Cross(At(ring, side + 1) - At(ring, side + sides - 1)).Normalized();
            tool.SetNormal(normal);
            tool.AddVertex(At(ring, side));
        }
        for (var r = 0; r + 1 < rings.Length; r++)
            for (var s = 0; s < sides; s++)
            {
                Vertex(r, s); Vertex(r + 1, s); Vertex(r + 1, s + 1);
                Vertex(r, s); Vertex(r + 1, s + 1); Vertex(r, s + 1);
            }
        foreach (var (ring, up) in new[] { (0, Vector3.Down), (rings.Length - 1, Vector3.Up) })
            for (var s = 0; s < sides; s++)
            {
                tool.SetNormal(up);
                tool.AddVertex(new(0, rings[ring].Y, rings[ring].Forward));
                tool.SetNormal(up); tool.AddVertex(At(ring, s));
                tool.SetNormal(up); tool.AddVertex(At(ring, s + 1));
            }
        return tool.Commit();
    }

    /// <summary>A loose object in the same drawing style: the ball, the goal frame, a stretched shirt, a card.</summary>
    public static MeshInstance3D Prop(Node parent, Mesh? mesh, int colour, int part, int flag = 1)
    {
        var material = new ShaderMaterial { Shader = Data };
        material.SetShaderParameter("colour_number", (float)colour);
        material.SetShaderParameter("part", (float)part);
        material.SetShaderParameter("flag", (float)flag);
        var prop = new MeshInstance3D { Mesh = mesh ?? MeshFor("ball"), MaterialOverride = material };
        parent.AddChild(prop);
        return prop;
    }
}
