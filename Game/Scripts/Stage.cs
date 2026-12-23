namespace BlameTheRef.Game;

internal enum Step { Title, Run, Stand, Aim, Kick, Watch, Decide, Card, Replay, After, HalfTime, Report, Truth }

/// <summary>
/// Where a scene from the rules sits on the pitch. The rules count everything from the goal under attack, and that
/// may be either goal: the teams change ends at half-time.
/// </summary>
internal sealed record Placement(bool FarEnd)
{
    /// <summary>The middle of the goal under attack.</summary>
    public Vector3 Goal => FarEnd ? new(0, 0, 105) : Vector3.Zero;
    public float Turn => FarEnd ? Mathf.Pi : 0;

    /// <summary>A direction, turned to this end.</summary>
    public Vector3 Way(Vector3 local) => FarEnd ? new(-local.X, local.Y, -local.Z) : local;
    public Vector3 At(Vector3 local) => Goal + Way(local);
    public Vector3 Local(Vector3 world) => Way(world - Goal);
    public Vector3 World(Spot spot) => At(new((float)spot.X, 0, (float)spot.Y));

    public Spot SpotOf(Vector3 world)
    {
        var local = Local(world);
        return new(local.X, local.Z);
    }
}

/// <summary>One incident of the match and everything needed to show it, now or at full time.</summary>
internal sealed class Happening(Scene scene, Placement place, int number)
{
    public Scene Scene { get; set; } = scene;
    public Placement Place { get; } = place;
    public int Number { get; } = number;
    public bool IsSetPiece => Scene.IsSetPiece;
    /// <summary>Where the ball is before a corner or a free kick.</summary>
    public Spot KickSpot => Scene.FreeKick is { } f ? f.Ball : new(Scene.CornerFromLeft ? -33.6 : 33.6, 0.4);
    public Vector3 Kick => Place.World(KickSpot);
    /// <summary>For the small differences in how it is acted. The rules never see it.</summary>
    public int Style { get; init; }
    public Incident? Incident { get; set; }
    public Stance Stance { get; set; } = new(scene.RefereeStart, new(0, scene.IsSetPiece ? 6 : 0));
    public SightLevel Level { get; set; }
    public Decision Decision { get; set; }
}

/// <summary>
/// The pitch, the players, the crowd and the camera. It shows what the rules say and works nothing out for itself.
/// </summary>
internal sealed partial class Stage(GameData rules) : Node3D
{
    private const int LinesmanIndex = 11, ExtraIndex = 12, RefIndex = 13, BallIndex = 14;
    private const float LightRadius = 7;
    private static readonly int BallPart = Rig.Part(BallIndex, 0), GoalPart = Rig.Part(BallIndex, 8);

    private static readonly string[] Colours =
    [
        "#000000", "#120f1c", "#fbf0d6", "#ff5a3c", "#3fb6ff", "#b9a3e3", "#7fd6a0", "#ffd21a", "#e0263c", "#b9b4c2",
        "#f3c9a5", "#e0a277", "#b87548", "#8a5230", "#5e3a26", // Skin.
        "#2a1c1a", "#5a3420", "#a3562a", "#d9a24a", "#3a3340", // Hair.
    ];

    private sealed class Actor(Body body, Rig rig, Rig[] trail, int index, Vector3 home)
    {
        public readonly Body Body = body;
        public readonly Rig Rig = rig;
        public readonly Rig[] Trail = trail;
        public readonly int Index = index;
        public Vector3 Home = home;
        public Vector3 HomeGoal = home;
        public Vector3 Goal = home;
        public Pose Pose;
        public Pose Left;
    }

    private readonly SubViewport _data = new() { OwnWorld3D = true, TransparentBg = true, RenderTargetUpdateMode = SubViewport.UpdateMode.Always, HandleInputLocally = false };
    private readonly Camera3D _camera = new() { Fov = 34, Far = 500 }, _dataCamera = new() { Far = 500 };
    private readonly ShaderMaterial _pitch = new() { Shader = GD.Load<Shader>("res://Shaders/pitch.gdshader") };
    private readonly ShaderMaterial _crowd = new() { Shader = GD.Load<Shader>("res://Shaders/crowd.gdshader") };
    private readonly Vector2[] _anchors = new Vector2[16];
    private readonly List<Actor> _actors = [];
    private readonly List<(Pose Attacker, Pose Defender)> _past = [];
    private Rig _referee = null!;
    private Rig? _linesman;
    private Vector3 _linesmanAt;
    private Rig? _extra; // The taker of a corner or free kick, or the goalkeeper when open play is in the box.
    private Vector3 _extraHome;
    private MeshInstance3D _ball = null!, _ballShadow = null!, _cloth = null!, _cardProp = null!, _flag = null!;
    private Actor? _attacker, _defender, _runner;
    private Happening? _now;
    private Sight _sight = null!;

    private double _clock, _redrawClock, _poseClock, _freeze;
    private float _act, _shownHeat = 0.4f, _swirl, _shake, _shownBig, _light, _closeness = 1, _excite;
    private bool _struck;
    private int _redraws;
    private Vector3 _go; // The way the attack is going.
    private float _speed;
    private Vector3 _look, _eye, _eyeGoal, _lookGoal, _refereeFrom, _refereeGoal, _swirlAt;
    private float _fovGoal = 34;

    /// <summary>Raised when an incident or a replay has been shown.</summary>
    public event Action? Shown;

    public ShaderMaterial Ink { get; } = new() { Shader = GD.Load<Shader>("res://Shaders/ink.gdshader") };
    public float RedrawsPerSecond { get; set; } = 10;
    public Step Step { get; private set; }
    public double StepClock { get; private set; }
    /// <summary>The Heat to show, from 0 to 100. The pitch gets there in its own time.</summary>
    public float Heat { get; set; } = 40;
    public bool BigCall { get; set; }
    public Player? SentOff { get; set; }
    public Stance Stance { get; set; } = new(new(0, 24), new(0, 6));
    public Vector3 RefereeAt { get; set; }
    public bool ShowCone { get; set; } = true;
    public bool Again { get; private set; }
    /// <summary>It has all kicked off: everybody shoves everybody.</summary>
    public bool Brawl { get; set; }
    /// <summary>From 0, fresh, to 1, out of breath.</summary>
    public float Tired { get; set; }
    /// <summary>The two players under the mouse before a kick, or -1.</summary>
    public int PairPointedAt { get; set; } = -1;
    public int Warned { get; set; } = -1;
    public const float RunLength = 2.5f;
    public (Vector3 At, float Age)? Impact { get; private set; }

    public Vector3 AttackerHead => _attacker!.Rig.HeadTop;
    public Vector3 DefenderHead => _defender!.Rig.HeadTop;
    public (Vector3 Head, string Name)? Runner => _runner is { } r ? (r.Rig.HeadTop, r.Body.Player.Name) : null;
    public IEnumerable<(Vector3 Head, string Text)> Tells => _actors.Where(a => a.Body.Tell is not null && (Warned < 0 || _now!.Scene.Pairs[Warned].Attacker != a.Index)).Select(a => (a.Rig.HeadTop, a.Body.Tell!));
    public Vector3 HeadOfPair(int pair) => (_actors[_now!.Scene.Pairs[pair].Attacker].Rig.HeadTop + _actors[_now.Scene.Pairs[pair].Defender].Rig.HeadTop) / 2;
    public Vector3? LinesmanHead => _linesman?.HeadTop;

    /// <summary>These are seen through the referee's own eyes.</summary>
    public bool Eyes => Step is Step.Run or Step.Kick or Step.Watch;

    /// <summary>Why the incident wasn't seen, in the referee's own words, or null if it was.</summary>
    public string? Excuse
    {
        get
        {
            if (_now?.Incident is null || _now.Level != SightLevel.Unseen) return null;
            if (LookedAway) return "You were looking the other way";
            return RefereeAt.DistanceTo(Middle) > rules.Sight.Reach ? "Too far away to tell" : "Somebody's back is in the way";
        }
    }

    private bool LookedAway
    {
        get
        {
            var at = _now!.Place.World(_now.Stance.Position);
            var (looking, there) = (_now.Place.World(_now.Stance.LookAt) - at, Middle - at);
            return Mathf.RadToDeg(looking.AngleTo(there)) > rules.Sight.ConeDegrees / 2 - 1;
        }
    }

    private static float Facing(Vector3 from, Vector3 to) => Mathf.Atan2(to.X - from.X, to.Z - from.Z);
    private Vector3 Middle => (_attacker!.Home + _defender!.Home) / 2;
    private bool Gathered => Step is Step.Decide or Step.Card or Step.After;
    private bool Acting_ => Step is Step.Watch or Step.Truth or Step.Replay;
    /// <summary>In open play the referee joins them while they are already running.</summary>
    private bool Playing => Acting_ || Step == Step.Run;
    private float ActTime => Step == Step.Run ? Mathf.Min(0, (float)StepClock - RunLength) : _act;

    // ---------------------------------------------------------------- Building

    public override void _Ready()
    {
        AddChild(_data);
        AddChild(_camera);
        _data.AddChild(_dataCamera);
        AddChild(new MeshInstance3D { Mesh = new PlaneMesh { Size = new(600, 600) }, MaterialOverride = _pitch });
        Stand(new(-60, 0, -9), new(60, 0, -9));
        Stand(new(-43, 0, 125), new(-43, 0, -14));
        Stand(new(43, 0, -14), new(43, 0, 125));
        Stand(new(60, 0, 114), new(-60, 0, 114));
        BuildGoal(new(false));
        BuildGoal(new(true));
        _ball = Rig.Prop(_data, null, 2, BallPart);
        _ball.Scale = Vector3.One * 0.15f; // Bigger than life, so it reads from far away.
        _ballShadow = Rig.Prop(_data, null, 1, BallPart, 3);
        _cloth = Rig.Prop(_data, new CylinderMesh { TopRadius = 0.035f, BottomRadius = 0.12f, Height = 1, RadialSegments = 10 }, 3, 0);
        _cardProp = Rig.Prop(_data, new BoxMesh { Size = new(0.2f, 0.29f, 0.014f) }, 7, Rig.Part(RefIndex, 6));
        ((ShaderMaterial)_cardProp.MaterialOverride).SetShaderParameter("glow", 0.7f);
        _flag = Rig.Prop(_data, new BoxMesh { Size = new(0.42f, 0.32f, 0.02f) }, 7, Rig.Part(LinesmanIndex, 6));
        _referee = new(_data, RefIndex, new(1, 1, 1, 10, 9, 9));
        _referee.Show(Drawn.Seen);

        Ink.SetShaderParameter("data", _data.GetTexture());
        var colours = new Vector4[40];
        for (var i = 0; i < Colours.Length; i++)
        {
            var c = new Color(Colours[i]);
            colours[i] = new(c.R, c.G, c.B, 1);
        }
        Ink.SetShaderParameter("colours", colours);
    }

    /// <summary>A bank of people behind the line from one point to another, seen with the first on the left.</summary>
    private void Stand(Vector3 left, Vector3 right)
    {
        const float depth = 20, height = 13;
        var along = right - left;
        var back = Vector3.Up.Cross(along).Normalized() * depth + Vector3.Up * height;
        var (w, h) = (along.Length(), back.Length());
        var tool = new SurfaceTool();
        tool.Begin(Mesh.PrimitiveType.Triangles);
        foreach (var (u, v) in new[] { (0, 0), (0, 1), (1, 1), (0, 0), (1, 1), (1, 0) })
        {
            tool.SetUV(new(u * w, v * h));
            tool.AddVertex(left + along * u + back * v);
        }
        AddChild(new MeshInstance3D { Mesh = tool.Commit(), MaterialOverride = _crowd });
    }

    private void BuildGoal(Placement end)
    {
        void Post(Vector3 from, Vector3 to)
        {
            (from, to) = (end.At(from), end.At(to));
            var bar = Rig.Prop(_data, new BoxMesh { Size = new(0.14f, 0.14f, 1) }, 2, GoalPart);
            bar.LookAtFromPosition((from + to) / 2, to, Mathf.Abs((to - from).Normalized().Y) > 0.9f ? Vector3.Right : Vector3.Up);
            bar.Scale = new(1, 1, from.DistanceTo(to) + 0.14f);
        }
        const float w = 3.73f, h = 2.5f, back = -2.0f;
        Post(new(-w, 0, 0), new(-w, h, 0));
        Post(new(w, 0, 0), new(w, h, 0));
        Post(new(-w, h, 0), new(w, h, 0));

        // The net is chalk on the pitch layer, so everybody is drawn in front of it.
        var net = new ImmediateMesh();
        var chalk = new StandardMaterial3D { ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, AlbedoColor = Palette.Paper with { A = 0.45f }, Transparency = BaseMaterial3D.TransparencyEnum.Alpha };
        net.SurfaceBegin(Mesh.PrimitiveType.Lines, chalk);
        var wobble = new Random(4);
        Vector3 Shake(Vector3 v) => v + new Vector3(wobble.NextSingle() - 0.5f, wobble.NextSingle() - 0.5f, 0) * 0.05f;
        void Thread(Vector3 a, Vector3 b)
        {
            (a, b) = (end.At(a), end.At(b));
            for (var i = 0; i < 6; i++) { net.SurfaceAddVertex(Shake(a.Lerp(b, i / 6f))); net.SurfaceAddVertex(Shake(a.Lerp(b, (i + 1) / 6f))); }
        }
        for (var i = 0; i <= 18; i++) { var x = -w + i * w / 9; Thread(new(x, 0, back), new(x, h, back * 0.5f)); Thread(new(x, h, back * 0.5f), new(x, h, 0)); }
        for (var i = 0; i <= 7; i++)
        {
            var (y, z) = (h * i / 7, Mathf.Lerp(back, back * 0.5f, i / 7f));
            Thread(new(-w, y, z), new(w, y, z));
            foreach (var x in new[] { -w, w }) Thread(new(x, y, 0), new(x, y, z));
        }
        net.SurfaceEnd();
        AddChild(new MeshInstance3D { Mesh = net });
    }

    private static Looks LooksOf(Player player, bool keeper)
    {
        var n = player.Name.Aggregate(7, (sum, c) => sum * 31 + c) & 0x7fffffff;
        var kit = player.Side == Side.Home ? 3 : 4;
        var skin = 10 + n % 5;
        var hair = skin >= 13 ? 15 : 15 + n / 5 % 4;
        return keeper ? new(player.Side == Side.Home ? 6 : 5, 1, player.Side == Side.Home ? 6 : 5, skin, hair, 0) : new(kit, 2, kit, skin, hair, n / 7 % 5);
    }

    public float KickLength => _now?.Scene.FreeKick is null ? 1.1f : 1.5f;

    private Player Keeper(Side side) => rules.Teams.AtKickOff().First(p => p.Player.Side == side).Player;

    /// <summary>Clears the pitch and, if something is about to happen, puts the players on it.</summary>
    public void Load(Happening? happening, Sight sight)
    {
        foreach (var actor in _actors)
        {
            actor.Rig.Remove();
            foreach (var ghost in actor.Trail) ghost.Remove();
        }
        _actors.Clear();
        _extra?.Remove();
        _linesman?.Remove();
        (_extra, _linesman, _attacker, _defender, _runner, SentOff, Impact) = (null, null, null, null, null, null, null);
        (Brawl, PairPointedAt, Warned) = (false, -1, -1);
        (_act, Again, _struck, _freeze) = (0, false, false, 0);
        _past.Clear();
        (_now, _sight, BigCall, _light) = (happening, sight, false, 0);
        if (happening is null) return;

        var (scene, place) = (happening.Scene, happening.Place);
        for (var i = 0; i < scene.Bodies.Count; i++)
        {
            var body = scene.Bodies[i];
            var looks = LooksOf(body.Player, Keeper(body.Player.Side) == body.Player);
            var trail = new[] { new Rig(_data, i, looks, false), new Rig(_data, i, looks, false) };
            foreach (var ghost in trail) ghost.Hide();
            _actors.Add(new(body, new(_data, i, looks), trail, i, place.World(body.Spot)));
        }
        if (happening.IsSetPiece)
        {
            var kicker = rules.Teams.Of(scene.Attackers).Players.Last(p => scene.Bodies.All(b => b.Player.Name != p.Name));
            _extra = new(_data, ExtraIndex, LooksOf(new(kicker.Name, scene.Attackers), false));
        }
        else
        {
            // The goalkeeper comes out a little to meet it.
            _extra = new(_data, ExtraIndex, LooksOf(Keeper(scene.Attackers == Side.Home ? Side.Away : Side.Home), true));
            var where = happening.Incident!.Situation.Where;
            _extraHome = place.World(where * (Math.Clamp(where.Length * 0.3, 1.2, 7) / where.Length));
        }
        ShowLinesman();
        Stance = happening.Stance;
        RefereeAt = place.World(Stance.Position);
        if (happening.Incident is not null) Involve();
    }

    /// <summary>Somebody else minds the wall now, so it shuffles to another place.</summary>
    public void Rearrange(Scene scene)
    {
        _now!.Scene = scene;
        foreach (var actor in _actors) actor.HomeGoal = _now.Place.World(scene.Bodies[actor.Index].Spot);
        PoseEverybody();
    }

    private void ShowLinesman()
    {
        _linesman = new(_data, LinesmanIndex, new(1, 1, 1, 11, 17, 4));
        _linesman.Show(Drawn.Seen);
        _linesmanAt = _now!.Place.World(_now.Scene.Linesman);
    }

    /// <summary>How far into the incident the picture is, in seconds.</summary>
    public float ActedFor => _act;
    public bool Arrived => Step == Step.Run && StepClock > RunLength;

    /// <summary>Goes over what was just seen, slowly.</summary>
    public void LookAgain()
    {
        Go(Step.Watch);
        (_act, Again, _struck) = (0.45f, true, false);
        _past.Clear();
        RefereeAt = _now!.Place.World(_now.Stance.Position);
        PoseEverybody();
    }

    /// <summary>The incident is known, so the two players in it can be found.</summary>
    public void Involve()
    {
        _attacker = _actors.Single(a => a.Body.Player == _now!.Incident!.Attacker);
        _defender = _actors.Single(a => a.Body.Player == _now!.Incident!.Defender);
        // Towards the goal, more or less. In open play they come from far enough to be running.
        var place = _now!.Place;
        _go = ((place.Goal - Middle) with { Y = 0 }).Normalized().Rotated(Vector3.Up, (_now.Style % 7 - 3) * 0.1f);
        var (at, back) = (place.Local(Middle), place.Way(-_go));
        var room = Mathf.Min((104 - at.Z) / Mathf.Max(0.01f, back.Z), (33.5f - Mathf.Abs(at.X)) / Mathf.Max(0.01f, back.X * Mathf.Sign(at.X)));
        _speed = _now.IsSetPiece ? 0 : Mathf.Clamp(room / 4, 1.5f, 5);
    }

    // ---------------------------------------------------------------- Steps and the camera

    public void Go(Step step, bool cut = false)
    {
        Step = step;
        StepClock = 0;
        switch (step)
        {
            case Step.Title: View(new(9, 3.6f, 9), Vector3.Up * 1.2f, 40); break;
            case Step.Stand when _now!.Scene.FreeKick is { } kick:
                var further = Mathf.Max(0, (float)kick.Ball.Y - 29); // From further out, the camera has to go up to get it all in.
                Placed(new((float)kick.Ball.X * 0.35f, 25 + further * 0.7f, 55 + further * 1.1f), new((float)kick.Ball.X * 0.3f, 0, 12.6f + further * 0.75f), 30 + further * 0.7f);
                break;
            case Step.Stand: Placed(new(0, 21.5f, 49), new(0, 0, 11.4f), 23.5f); break;
            case Step.Run or Step.Kick:
                (_act, Again, _struck) = (0, false, false);
                foreach (var actor in _actors) actor.Home = actor.HomeGoal;
                RefereeAt = _refereeFrom = step == Step.Run ? RunUp : RefereeAt;
                break;
            case Step.Decide:
                Gather();
                _light = 1;
                break;
            case Step.Card: ShowReferee(); break;
            case Step.Replay or Step.Truth:
                (_act, Again, _struck) = (0.3f, false, false);
                _past.Clear();
                RefereeAt = _now!.Place.World(_now.Stance.Position); // Back where she was, and out of the way.
                SideOn((step == Step.Truth ? 6.2f : 5.4f) + (_now.Incident!.Situation.Kind switch { IncidentKind.Aerial => 1.2f, IncidentKind.Handball => 1.6f, _ => 0 }));
                break;
            case Step.After: ShowReferee(); break;
            case Step.Report or Step.HalfTime:
                RefereeAt = new(0, 0, 52.5f);
                View(new(2.7f, 2.2f, 60), new(2.7f, 0.75f, 52.5f), 34);
                break;
        }
        PoseEverybody();
        if (Eyes) LookThroughHerEyes();
        if (cut) (_eye, _look, _camera.Fov) = (_eyeGoal, _lookGoal, _fovGoal);
    }

    /// <summary>The camera never leaves the ground: it stops at the front of the stands.</summary>
    private void View(Vector3 eye, Vector3 look, float fov) =>
        (_eyeGoal, _lookGoal, _fovGoal) = (new(Mathf.Clamp(eye.X, -41, 41), eye.Y, Mathf.Clamp(eye.Z, -7.5f, 112.5f)), look, fov);

    private void Placed(Vector3 eye, Vector3 look, float fov) => View(_now!.Place.At(eye), _now.Place.At(look), fov);

    /// <summary>
    /// What Brenda sees, from where she stands and as high as her eyes are. Whoever gets in the way gets in the way.
    /// She concentrates on what is far off, so it looks nearer than it is, but never as near as if she were there.
    /// </summary>
    private void LookThroughHerEyes()
    {
        var running = Step == Step.Run && StepClock < RunLength - 0.2f;
        var step = (float)_clock * (running ? 10 - 3 * Tired : 2.2f);
        var away = LookedAway && Step == Step.Watch;
        var at = away ? _now!.Place.World(_now.Stance.LookAt) : _attacker is null ? Middle : (_attacker.Pose.Root + _defender!.Pose.Root) / 2;
        var forward = ((at - RefereeAt) with { Y = 0 }).Normalized();
        var bob = running ? new Vector3(0, Mathf.Abs(Mathf.Sin(step)) * 0.07f, 0) + new Vector3(forward.Z, 0, -forward.X) * Mathf.Sin(step) * 0.035f : Vector3.Up * Mathf.Sin(step) * 0.012f;
        var ball = Step == Step.Kick ? 0.6f * (1 - Mathf.Clamp((float)StepClock / KickLength, 0, 1)) : away ? 0 : 0.16f;
        var target = (at with { Y = Mathf.Lerp(1.15f, 0.8f, Mathf.Clamp(RefereeAt.DistanceTo(at) / 8, 0, 1)) }).Lerp(_ball.Position, Mathf.Min(ball, RefereeAt.DistanceTo(at) * 0.02f + (Step == Step.Kick ? 1 : 0)));
        var distance = Mathf.Max(1.6f, RefereeAt.DistanceTo(at));
        var framed = Again ? 2.4f + 0.06f * distance : 3.0f + 0.15f * distance; // How many metres fit in the picture, from top to bottom.
        (_eyeGoal, _lookGoal, _fovGoal) = (RefereeAt + Vector3.Up * 1.72f + bob, target, Mathf.Clamp(Mathf.RadToDeg(2 * Mathf.Atan(framed / 2 / distance)), 10, 74));
    }

    /// <summary>In open play she runs these last few metres while the camera comes down.</summary>
    private Vector3 RunUp
    {
        get
        {
            var at = _now!.Place.World(_now.Stance.Position);
            var from = _now.Place.Local(at + (at - Middle).Normalized() * 5 - _go * 5);
            return _now.Place.At(new(Mathf.Clamp(from.X, -36, 36), 0, Mathf.Clamp(from.Z, -3, 108)));
        }
    }

    /// <summary>Up the pitch, away from the goal under attack.</summary>
    private Vector3 UpPitch => _now!.Place.Way(Vector3.Back);

    private Vector3 SideOf()
    {
        var line = (_attacker!.Home - _defender!.Home).Normalized();
        return new(line.Z, 0, -line.X);
    }

    /// <summary>Close and level, where the contact can't hide.</summary>
    private void SideOn(float distance)
    {
        var side = SideOf();
        if (side.Dot(UpPitch) < 0) side = -side;
        View(Middle + side * distance + Vector3.Up * distance * 0.42f, Middle + Vector3.Up * 0.75f, 36);
    }

    private void ShowReferee()
    {
        RefereeAt = _refereeGoal; // A replay may have moved her.
        var front = ((_attacker!.Goal + _defender!.Goal) / 2 - RefereeAt).Normalized();
        var side = new Vector3(front.Z, 0, -front.X);
        if (side.Dot(UpPitch) < 0) side = -side;
        View(RefereeAt + front * 3.4f + side * 4.4f + Vector3.Up * 2.9f, RefereeAt + front * 0.8f + Vector3.Up * 1.1f, 38);
    }

    /// <summary>The referee arrives, and so does everybody else.</summary>
    private void Gather()
    {
        foreach (var actor in _actors) actor.Left = actor.Pose;
        var at = _now!.Place.World(_now.Stance.Position);
        var back = at - Middle;
        back = back.Length() < 0.5f ? Vector3.Back : back.Normalized();
        var up = back.Dot(UpPitch);
        if (up < 0.2f) back = (back + UpPitch * (0.6f - up)).Normalized();
        _refereeFrom = RefereeAt = at;
        _refereeGoal = Middle + back * 1.7f;
        void Place(Actor actor, float degrees, float radius) => actor.Goal = _refereeGoal - back.Rotated(Vector3.Up, Mathf.DegToRad(degrees)) * radius;
        Place(_attacker!, -24, 1.9f);
        Place(_defender!, 24, 1.9f);
        var others = _actors.Where(a => a != _attacker && a != _defender && _now.Place.Local(a.Home).Z > 1.2f).OrderBy(a => a.Home.DistanceTo(Middle)).ToList();
        if (_now.Incident!.Situation.AdvantageOn)
        {
            // Anybody can see it: a team-mate is away with the ball.
            _runner = others.LastOrDefault(a => a.Body.Player.Side == _attacker!.Body.Player.Side);
            if (_runner is not null)
            {
                others.Remove(_runner);
                _runner.Goal = Middle - back * 5.5f + new Vector3(back.Z, 0, -back.X) * 3.6f;
            }
        }
        others = others.Take(4).ToList();
        foreach (var degrees in new float[] { -62, 62, -3, 96 }.Take(others.Count))
        {
            var spot = _refereeGoal - back.Rotated(Vector3.Up, Mathf.DegToRad(degrees)) * 2.6f;
            var nearest = others.MinBy(o => o.Home.DistanceTo(spot))!;
            others.Remove(nearest);
            Place(nearest, degrees, Mathf.Abs(degrees) < 10 ? 3.1f : 2.5f);
        }
        var side = new Vector3(back.Z, 0, -back.X);
        View(_refereeGoal + back * 5.6f + side * 0.3f + Vector3.Up * 3.9f, _refereeGoal - back * 0.9f + Vector3.Up * 0.85f, 41);
    }

    /// <summary>Jumps to the end of whatever is being shown.</summary>
    public void Skip()
    {
        if (Step == Step.Watch) Shown?.Invoke();
        else StepClock += 10;
    }

    // ---------------------------------------------------------------- From the screen to the pitch and back

    public Vector2 Pixel(Vector3 at) => _camera.UnprojectPosition(at);
    public Vector2 Pixel(Spot spot) => Pixel(_now!.Place.World(spot));
    public bool Behind(Vector3 at) => _camera.IsPositionBehind(at);

    /// <summary>The spot under the mouse, or null if it points at the sky.</summary>
    public Spot? SpotUnder(Vector2 pixel)
    {
        var (from, along) = (_camera.ProjectRayOrigin(pixel), _camera.ProjectRayNormal(pixel));
        return along.Y > -0.01f || _now is null ? null : _now.Place.SpotOf(from - along * (from.Y / along.Y));
    }

    /// <summary>The marked pair under the mouse, or -1.</summary>
    public int PairUnder(Vector2 pixel)
    {
        var pairs = _now!.Scene.Pairs;
        if (pairs.Count == 0) return -1;
        float Distance(int body) => Pixel(_actors[body].Rig.Middle).DistanceTo(pixel);
        var (nearest, distance) = Enumerable.Range(0, pairs.Count).Select(p => (p, Mathf.Min(Distance(pairs[p].Attacker), Distance(pairs[p].Defender)))).MinBy(p => p.Item2);
        var height = Pixel(_actors[pairs[nearest].Attacker].Rig.HeadTop).DistanceTo(Pixel(_actors[pairs[nearest].Attacker].Home));
        return distance < height * 0.5f ? nearest : -1;
    }

    public Restart? PlayerUnder(Vector2 pixel)
    {
        float Distance(Actor a) => Pixel(a.Rig.Middle).DistanceTo(pixel);
        var (a, d) = (Distance(_attacker!), Distance(_defender!));
        var reach = Pixel(_attacker!.Rig.HeadTop).DistanceTo(Pixel(_attacker.Rig.HeadTop with { Y = 0 })) * 0.6f;
        return Mathf.Min(a, d) > reach ? null : a < d ? Restart.FoulByAttacker : Restart.FoulByDefender;
    }

    // ---------------------------------------------------------------- Every frame

    public void Tick(double delta)
    {
        _clock += delta;
        StepClock += delta;
        if (Step == Step.Title)
        {
            var turn = 0.55f * Mathf.Sin((float)_clock * 0.12f) + 0.3f;
            var centre = Middle;
            View(centre + new Vector3(Mathf.Sin(turn) * 12.5f, 3.8f, Mathf.Cos(turn) * 12.5f), centre + new Vector3(0, 1.9f, 0), 40);
        }
        if (Step == Step.Run) RefereeAt = _refereeFrom.Lerp(_now!.Place.World(_now.Stance.Position), Mathf.Clamp((float)StepClock / (RunLength - 0.2f), 0, 1));
        if (Step is Step.Stand or Step.Aim) foreach (var actor in _actors) actor.Home = actor.Home.MoveToward(actor.HomeGoal, (float)delta * 2.5f);
        if (Step == Step.Decide) RefereeAt = _refereeFrom.Lerp(_refereeGoal, Mathf.SmoothStep(0, 1, Mathf.Clamp((float)StepClock / 1.1f, 0, 1)));
        if (Acting_) Act(delta);
        if (_linesman is not null) _linesmanAt = _linesmanAt.MoveToward(_now!.Place.World(_now.Scene.Linesman), (float)delta * 20);
        if (Impact is { } hit) Impact = hit.Age > 0.3f ? null : (hit.At, hit.Age + (float)delta);

        // The drawing changes a few times a second. The camera never waits for it.
        if ((_redrawClock += delta) >= 1 / RedrawsPerSecond) (_redrawClock, _redraws) = (0, _redraws + 1);
        if ((_poseClock += delta) >= (Acting_ || Step is Step.Run or Step.Kick ? 1 / 24.0 : 1 / 12.0))
        {
            _poseClock = 0;
            PoseEverybody();
        }

        if (Eyes) LookThroughHerEyes();
        var ease = 1 - Mathf.Exp((float)-delta * (Step is Step.Stand or Step.Aim ? 3 : Step is Step.Run or Step.Watch ? 7 : 4.5f));
        (_eye, _look) = (Step == Step.Run ? _eyeGoal : _eye.Lerp(_eyeGoal, ease), _look.Lerp(_lookGoal, ease));
        _camera.Fov = Mathf.Lerp(_camera.Fov, _fovGoal, ease);
        // Everything rattles when it kicks off.
        _shake = Mathf.MoveToward(_shake, Brawl && Step == Step.Card ? 1 : 0, (float)delta * 2);
        var time = (float)_clock;
        var rattle = new Vector3(Mathf.Sin(time * 31), Mathf.Sin(time * 37 + 1), Mathf.Sin(time * 29 + 2)) * 0.05f * _shake;
        _camera.LookAtFromPosition(_eye + rattle, _look - rattle, new Vector3(0.05f, 1, 0).Normalized()); // Slightly crooked, on purpose.
        _closeness = Mathf.Lerp(_closeness, Step is Step.Stand or Step.Aim ? 0.6f : 1, ease);
        _shownHeat = Mathf.Lerp(_shownHeat, Heat / 100, 1 - Mathf.Exp((float)-delta * 3));
        _swirl += (float)delta * 0.12f * (1 + _shownHeat * 2.5f + _shake * 9);
        _shownBig = Mathf.MoveToward(_shownBig, BigCall ? 1 : 0, (float)delta * 2.2f);
        _light = Mathf.MoveToward(_light, Gathered || Step is Step.Truth or Step.Replay or Step.Report or Step.HalfTime ? 1 : 0, (float)delta * 1.5f);
        _excite = Mathf.Lerp(_excite, Step == Step.Card ? 1 : Step is Step.After or Step.Replay ? 0.5f : 0.12f + 0.25f * _shownHeat, ease * 0.6f);
        UpdateShaders();
    }

    private void Act(double delta)
    {
        if ((_freeze -= delta) > 0) return;
        _act += (float)delta * (Again || Step != Step.Watch ? 0.4f : 1);
        var kind = _now!.Incident!.Situation.Kind;
        if (!_struck && _act >= Acting.ContactOf(kind))
        {
            _struck = true;
            // Only the evidence stops to point at it. Nobody does that for a referee.
            if (Step != Step.Watch)
            {
                _freeze = 0.3;
                if (kind == IncidentKind.Challenge) Impact = (_defender!.Rig.FootTip, 0);
                if (kind == IncidentKind.Handball) Impact = (_ball.Position, 0);
            }
        }
        if (_act < Acting.Length - (Again ? 0.7f : 0)) return;
        if (Step == Step.Truth)
        {
            if (_act > Acting.Length + 0.3f) { (_act, _struck) = (0.45f, false); _past.Clear(); }
        }
        else Shown?.Invoke();
    }

    // ---------------------------------------------------------------- Movement

    private void PoseEverybody()
    {
        var time = (float)_clock;
        _cloth.Visible = _cardProp.Visible = _flag.Visible = false;
        _ball.Visible = _ballShadow.Visible = _now is not null && !(Eyes && _ball.Position.DistanceTo(_eye) < 0.9f);
        if (_now is { } now)
        {
            var corner = now.Kick;
            MoveBall(corner);
            foreach (var actor in _actors) PoseActor(actor, time, corner);
            PoseExtra(corner, time);
            if (Playing) PlayIncident();
            else foreach (var ghost in _actors.SelectMany(a => a.Trail)) ghost.Hide();
            foreach (var actor in _actors.Where(a => !Playing || (a != _attacker && a != _defender))) actor.Rig.Take(actor.Pose);
            _ballShadow.Transform = new(Basis.FromScale(new(0.16f, 0.002f, 0.12f)), new(_ball.Position.X + _ball.Position.Y * 0.73f, 0.01f, _ball.Position.Z - _ball.Position.Y * 0.6f));
        }
        PoseReferee(time);
    }

    private IReadOnlyList<Spot> Spots => _now!.IsSetPiece ? _now.Scene.Spots : [.. _now.Scene.Spots, _now.Place.SpotOf(_extraHome)];

    // While everybody runs, the light has to run with them.
    private IReadOnlyList<Spot> LiveSpots => Step != Step.Run ? Spots : [.. _actors.Select(a => _now!.Place.SpotOf(a.Pose.Root)), _now!.Place.SpotOf(_extraHome)];
    private Stance LiveStance => Step != Step.Run ? Stance : new(_now!.Place.SpotOf(RefereeAt), _now.Place.SpotOf((_attacker!.Pose.Root + _defender!.Pose.Root) / 2));

    /// <summary>The pool of light starts on the two players and goes to where she ends up.</summary>
    private Vector3 LightAt => Step switch
    {
        Step.Truth or Step.Replay => Middle,
        Step.Decide => Middle.Lerp(_refereeGoal, Mathf.SmoothStep(0, 1, Mathf.Clamp((float)StepClock / 1.1f, 0, 1))),
        _ => RefereeAt,
    };

    /// <summary>Whether somebody stands between the camera and a contact that is meant to be seen.</summary>
    private bool InTheWay(Actor actor)
    {
        if (Eyes) return actor.Pose.Root.DistanceTo(RefereeAt) < 1.4f; // Too close to be anything but a wall of shirt.
        if (!Acting_ || actor == _attacker || actor == _defender) return false;
        var eye = new Vector3(_eyeGoal.X, 0, _eyeGoal.Z);
        var (line, to) = (Middle - eye, actor.Pose.Root - eye);
        if (to.Length() < 2.6f) return true;
        var along = to.Dot(line.Normalized());
        return along > -0.5f && along < line.Length() - 0.9f && (to - line.Normalized() * along).Length() < 0.5f + 0.9f * along / line.Length();
    }

    private void PoseActor(Actor actor, float time, Vector3 corner)
    {
        var seen = Gathered ? actor.Goal.DistanceTo(LightAt) < LightRadius : Step is Step.Truth or Step.Replay || _sight.BodiesSeen(LiveStance, LiveSpots)[actor.Index];
        if (InTheWay(actor)) actor.Rig.Hide();
        else actor.Rig.Show(seen || actor == _runner ? Drawn.Seen : Drawn.Unseen);
        if (Gathered && actor == _runner)
        {
            var going = actor.Home + (actor.Goal - actor.Home) * Mathf.Min(1, (float)StepClock / 1.3f + (Step == Step.Decide ? 0 : 1));
            actor.Pose = Acting.Run(going, Facing(actor.Home, actor.Goal), time * 9);
        }
        else if (Gathered && actor.Goal != actor.Home) actor.Pose = Complain(actor, time);
        else if (Playing && !_now!.IsSetPiece)
        {
            // Everybody else goes the same way at a jog, and is where the rules say when it happens.
            var since = ActTime - Acting.ContactOf(_now.Incident!.Situation.Kind);
            var away = Mathf.Min(since, 0.5f) * Mathf.Min(_speed, 1.8f);
            var ball = _ball.Position with { Y = 0 };
            var root = actor.Home + _go * away;
            actor.Pose = since < 0.5f ? Acting.Run(root, Mathf.LerpAngle(Facing(Vector3.Zero, _go), Facing(root, ball), 0.45f), time * 7 + actor.Index * 1.3f)
                : Acting.Stand(root, Facing(root, ball), time, actor.Index);
        }
        else actor.Pose = Wait(actor, time, corner);
    }

    private Pose Complain(Actor actor, float time)
    {
        var yaw = Facing(actor.Goal, RefereeAt);
        var protest = Acting.Protest(actor.Goal, yaw, time, actor.Index, _shownHeat);
        if (Step == Step.After && actor.Body.Player == SentOff)
        {
            // The long walk.
            var away = (actor.Goal - RefereeAt).Normalized();
            return Acting.Run(actor.Goal + away * Mathf.Min(9, (float)StepClock * 1.3f), Facing(Vector3.Zero, away), time * 5) with { Head = new(0.5f, 0, 0) };
        }
        var from = actor.Left.Root;
        var t = Step == Step.Decide ? Mathf.Clamp(((float)StepClock - 0.1f * (actor.Index % 4)) / 1.0f, 0, 1) : 1;
        if (t >= 1) return Brawl && Step == Step.Card ? Shove(actor, protest, time) : protest;
        if (from.DistanceTo(actor.Goal) < 0.5f) return actor.Left.To(protest, t);
        return t < 0.35f ? actor.Left.To(Acting.Crouch(from, Facing(from, actor.Goal)), t / 0.35f)
            : Acting.Run(from.Lerp(actor.Goal, (t - 0.35f) / 0.65f), Facing(from, actor.Goal), time * 11);
    }

    /// <summary>In and out at whoever is nearest from the other side, both hands first.</summary>
    private Pose Shove(Actor actor, Pose pose, float time)
    {
        var rival = _actors.Where(a => a.Body.Player.Side != actor.Body.Player.Side && a.Goal != a.Home).MinBy(a => a.Goal.DistanceTo(actor.Goal));
        if (rival is null) return pose;
        var towards = (rival.Goal - actor.Goal).Normalized();
        var push = 0.5f + 0.5f * Mathf.Sin(time * 7 + actor.Index * 1.9f);
        var gap = Mathf.Max(0, actor.Goal.DistanceTo(rival.Goal) / 2 - 0.35f);
        return pose with { Root = actor.Goal + towards * Mathf.Min(gap, 1.2f) * (0.45f + 0.55f * push), Yaw = Facing(actor.Goal, rival.Goal), Hip = 0.84f, Pelvis = new(0.1f + 0.3f * push, 0, 0),
            HandL = new(0.08f, 0.02f, 0.28f + 0.24f * push), HandR = new(-0.08f, 0.02f, 0.28f + 0.24f * push) };
    }

    private Pose Wait(Actor actor, float time, Vector3 corner)
    {
        var ball = _ball.Position with { Y = 0 };
        if (!_now!.IsSetPiece)
        {
            var yaw = Facing(actor.Home, ball.DistanceTo(actor.Home) > 0.3f ? ball : RefereeAt);
            var stand = Acting.Stand(actor.Home, yaw, time, actor.Index);
            return Acting_ ? stand with { Hip = 0.84f, Pelvis = new(0.2f, 0, 0) } : stand;
        }
        // Watching the corner taker, with a jostle for anyone who is marked.
        var pose = Acting.Stand(actor.Home, Facing(actor.Home, corner), time, actor.Index);
        var partner = _actors.Where(a => a != actor).MinBy(a => a.Home.DistanceTo(actor.Home))!;
        var pair = _now.Scene.PairOf(actor.Body.Player);
        if (_now.Scene.FreeKick is { } kick && kick.Wall.Contains(actor.Index))
        {
            // In the wall: hands where they matter, and a jump when the ball comes over.
            var shuffle = actor.Home.DistanceTo(actor.HomeGoal) > 0.1f ? time * 9 : 0;
            pose = pose with { Yaw = Facing(actor.Home, corner), HandL = new(-0.1f, -0.42f, 0.2f), HandR = new(0.1f, -0.42f, 0.2f), Root = actor.Home + Vector3.Up * Mathf.Abs(Mathf.Sin(shuffle + actor.Index)) * 0.05f };
            if (actor.Body.Player.Side == _now.Scene.Attackers) pose = pose with { HandL = new(0.34f, -0.3f, 0.12f), HandR = new(-0.34f, -0.3f, 0.12f), Pelvis = new(0.1f, Mathf.Sin(time * 4) * 0.2f, 0) };
            if (Step == Step.Kick) return pose.To(Acting.Leap(actor.Home, pose.Yaw, 1.3f), Mathf.Max(0, Mathf.Sin(((float)StepClock - 0.55f) * 6)));
            return pose;
        }
        if (pair >= 0 && pair == Warned && !Acting_)
            return pose with { Yaw = Facing(actor.Home, RefereeAt), HandL = new(0.05f, -0.36f, -0.2f), HandR = new(-0.05f, -0.36f, -0.2f), Head = new(0.25f, 0, 0) }; // Hands behind the back, all innocence.
        if (partner.Home.DistanceTo(actor.Home) < 1.3f)
        {
            var along = (partner.Home - actor.Home).Normalized();
            pose = pose with { Yaw = Mathf.LerpAngle(pose.Yaw, Facing(actor.Home, partner.Home), 0.35f), Hip = 0.84f, Pelvis = pose.Pelvis + new Vector3(0.14f, 0, 0), Root = actor.Home + along * Mathf.Sin(time * 5 + actor.Index) * 0.03f,
                HandR = new(-0.2f, -0.1f, 0.38f), HandL = new(0.3f, -0.28f, 0.1f) };
        }
        if (_now.Place.Local(actor.Home).Z < 1.5f) pose = Guard(pose, actor.Home, _now.Place.At(new((float)_now.KickSpot.X * 0.3f, 0, 8)));
        if (!Acting_) return pose;
        var jump = actor.Home.DistanceTo(_attacker!.Home) < 6 && _act is > 1 and < 2 ? Mathf.Max(0, Mathf.Sin((_act - 1.0f - actor.Index % 3 * 0.1f) * 3.6f)) : 0;
        return (pose with { Yaw = Facing(actor.Home, ball) }).To(Acting.Leap(actor.Home, Facing(actor.Home, ball), 1.15f), jump);
    }

    private static Pose Guard(Pose pose, Vector3 at, Vector3 watching) =>
        pose with { Yaw = Facing(at, watching), Hip = 0.8f, HandL = new(0.38f, -0.02f, 0.25f), HandR = new(-0.38f, -0.02f, 0.25f) };

    private void PoseExtra(Vector3 corner, float time)
    {
        if (_linesman is not null)
        {
            var minding = _now!.Scene.FreeKick is { Minder: WallMinder.Linesman } kick ? kick : null;
            var watching = minding is not null ? _now.Place.World(_now.Scene.Spots[minding.Wall[0]]) : _attacker is null ? _now.Place.World(new(0, 8)) : Middle;
            var watch = Acting.Stand(_linesmanAt, Facing(_linesmanAt, watching), time, 3);
            _linesman.Take(minding is null ? watch : watch with { HandR = new(-0.2f, 0.42f + Mathf.Sin(time * 2) * 0.03f, 0.1f) });
            _linesman.Show(Drawn.Seen);
            _flag.Visible = true;
            _flag.Transform = new(new Basis(Vector3.Up, watch.Yaw + 0.5f), _linesman.RightHand + new Vector3(0, minding is null ? -0.2f : 0.3f, 0));
        }
        if (_extra is null) return;
        var left = _now!.KickSpot.X < 0;
        var (goal, turn) = (_now.Place.Goal, _now.Place.Turn);
        if (_now.Scene.FreeKick is not null)
        {
            // Three steps back, a deep breath, and then the run-up.
            var back = corner + (corner - goal).Normalized() * 2.6f + _now.Place.Way(new(left ? -0.8f : 0.8f, 0, 0));
            var t = Step == Step.Kick ? Mathf.Clamp((float)StepClock / 0.35f, 0, 1) : _attacker is null ? 0 : 1;
            _extra.Show(!Gathered || corner.DistanceTo(LightAt) < LightRadius ? Drawn.Seen : Drawn.Unseen);
            _extra.Take(t is > 0 and < 1 ? Acting.Run(back.Lerp(corner, t), Facing(back, corner), time * 12)
                : Acting.Stand(back.Lerp(corner, t), Facing(back, goal), time) with { HandL = new(0.3f, -0.34f, 0.1f), HandR = new(-0.3f, -0.34f, 0.1f) });
            return;
        }
        if (_now.IsSetPiece)
        {
            _extra.Show(Drawn.Seen);
            _extra.Take(Step == Step.Kick ? Acting.Run(corner, turn + (left ? 1.3f : -1.3f), 5) : Acting.Stand(corner - _now.Place.Way(new(left ? 0.9f : -0.9f, 0, 0)), turn + (left ? 1.4f : -1.4f), time));
            return;
        }
        _extra.Show(!Gathered && (Step is Step.Truth or Step.Replay || _sight.BodiesSeen(LiveStance, LiveSpots)[^1]) ? Drawn.Seen : Drawn.Unseen);
        _extra.Take(Guard(Acting.Stand(_extraHome, turn, time, 4), _extraHome, _ball.Position with { Y = 0 }));
    }

    /// <summary>Where the ball comes in from: the corner flag, the free kick, or somebody's pass.</summary>
    private Vector3 BallFrom
    {
        get
        {
            if (_now!.Scene.FreeKick is not null)
            {
                var line = (_now.Kick - Middle) with { Y = 0 };
                var far = Mathf.Min(9, line.Length() - 0.5f);
                return Middle + line.Normalized() * far + Vector3.Up * (far < 8.5f ? 1.0f : 4.2f);
            }
            if (_now.IsSetPiece) return Middle + ((_now.Kick - Middle) with { Y = 0 }).Normalized() * 9 + Vector3.Up * 4.2f;
            // Somebody plays it to him: a team-mate if there is one about, or somebody we never saw.
            var mate = _actors.Where(a => a != _attacker && a.Body.Player.Side == _attacker!.Body.Player.Side && a.Home.DistanceTo(Middle) > 5).MinBy(a => Mathf.Abs(a.Home.DistanceTo(Middle) - 12));
            return mate is null ? Middle - _go * 16 : mate.Home - _go * Mathf.Min(_speed, 1.8f) * 3.5f;
        }
    }

    private void MoveBall(Vector3 corner)
    {
        if (_attacker is null) _ball.Position = corner + new Vector3(0, 0.15f, _now!.Scene.FreeKick is null ? 0.3f : 0);
        else if (Step == Step.Title) _ball.Position = Middle + _go * 0.8f + Vector3.Up * 0.15f;
        else if (Step == Step.Kick)
        {
            var wait = _now!.Scene.FreeKick is null ? 0 : 0.35f; // The taker needs his run-up.
            var t = Mathf.Clamp(((float)StepClock - wait) / (KickLength - wait), 0, 1);
            _ball.Position = corner.Lerp(BallFrom, t) + Vector3.Up * Mathf.Sin(t * Mathf.Pi) * 2.5f;
        }
        else if (Gathered && _runner is { } runner)
            _ball.Position = runner.Pose.Root + (runner.Goal - runner.Home).Normalized() * 0.7f + Vector3.Up * 0.15f;
        else if (Gathered && _ball.Position.Y > 0.2f) _ball.Position = _ball.Position with { Y = 0.15f };
    }

    private void PlayIncident()
    {
        var (attacker, defender) = (_attacker!, _defender!);
        var incident = _now!.Incident!;
        var hidden = Step == Step.Watch && _now.Level == SightLevel.Unseen;
        var time = Mathf.Min(ActTime, Acting.Length + 0.3f);
        var kind = incident.Situation.Kind;
        var now = Acting.Act(hidden ? Acting.Unseen : incident.Truth.Id, kind, new(attacker.Home, defender.Home, BallFrom, _go, _speed, _now.Style), time);
        foreach (var actor in new[] { attacker, defender }) actor.Rig.Show(hidden ? Drawn.Unseen : Drawn.Seen);
        (attacker.Pose, defender.Pose) = (now.Attacker, now.Defender);
        _ball.Position = now.Ball;

        var (holder, held) = now.AttackerHolds ? (attacker, defender) : (defender, attacker);
        held.Rig.Take(held.Pose);
        if (now.Holding) Hold(holder, held, now);
        else holder.Rig.Take(holder.Pose);

        // Chalk outlines of where they just were.
        if (_freeze <= 0) _past.Add((now.Attacker, now.Defender));
        for (var i = 0; i < 2; i++)
        {
            var index = _past.Count - 1 - (i + 1) * 3;
            if (Eyes || index < 0 || _act is < 0.9f or > 2.1f)
            {
                attacker.Trail[i].Hide();
                defender.Trail[i].Hide();
                continue;
            }
            foreach (var (actor, pose) in new[] { (attacker, _past[index].Attacker), (defender, _past[index].Defender) })
            {
                actor.Trail[i].Take(pose);
                actor.Trail[i].Show(Drawn.Ghost);
            }
        }
    }

    private void Hold(Actor holder, Actor held, Moment3D now)
    {
        var shirt = now.AttackerHolds ? held.Rig.Front : held.Rig.Back;
        var away = (holder.Pose.Root - held.Pose.Root) with { Y = 0 };
        holder.Rig.Take(holder.Pose, shirt + away.Normalized() * (0.04f + now.Stretch) + Vector3.Down * now.Stretch * 0.15f);
        if (now.Stretch <= 0.03f) return;
        var pull = holder.Rig.RightHand - shirt;
        var up = pull.Normalized();
        var x = up.Cross(Vector3.Up).Normalized();
        _cloth.Visible = true;
        _cloth.Transform = new(new Basis(x, up * pull.Length(), x.Cross(up)), shirt + pull / 2);
        var material = (ShaderMaterial)_cloth.MaterialOverride;
        material.SetShaderParameter("colour_number", held.Body.Player.Side == Side.Home ? 3f : 4f);
        material.SetShaderParameter("part", (float)Rig.Part(held.Index, 2));
    }

    private void PoseReferee(float time)
    {
        var target = Gathered ? (_attacker!.Goal + _defender!.Goal) / 2 : Step is Step.Report or Step.HalfTime || _now is null ? _eyeGoal : _now.Place.World(Stance.LookAt);
        var yaw = Facing(RefereeAt, target);
        var stand = Acting.Stand(RefereeAt, yaw, time, 5) with { HandL = new(0.2f, -0.36f, 0.05f) };
        var decision = _now?.Decision ?? default;
        var pose = Step switch
        {
            Step.Run when StepClock < RunLength - 0.2f => Acting.Run(RefereeAt, yaw, time * (10 - 3 * Tired)) with { Head = new(Tired * 0.4f, 0, 0) },
            Step.Aim => stand with { HandR = new(-0.02f, -0.12f, 0.5f) },
            Step.Run or Step.Kick or Step.Watch => stand with { Hip = 0.8f, Pelvis = new(0.3f, 0, 0), Head = new(-0.25f, 0, 0), HandL = new(0.12f, -0.38f, 0.28f), HandR = new(-0.12f, -0.38f, 0.28f) },
            Step.Decide when StepClock < 1.1 && _refereeFrom.DistanceTo(_refereeGoal) > 1 => Acting.Run(RefereeAt, Facing(_refereeFrom, _refereeGoal), time * 11),
            Step.Decide when BigCall => stand with { HandR = new(-0.16f, 0.1f, 0.2f), HandL = new(0.34f, -0.1f, 0.1f), Chest = new(-0.12f, 0, 0) },
            Step.Card or Step.After when decision.Card != Card.None => stand with { HandR = new(-0.06f, 0.52f, 0.12f), Chest = new(-0.06f, 0, 0), HandL = new(0.16f, -0.3f, 0.12f) },
            Step.Card or Step.After when decision.Restart is Restart.PlayOn or Restart.Advantage =>
                stand with { HandL = new(0.34f, 0.12f + Mathf.Sin(time * 7) * 0.12f, 0.32f), HandR = new(-0.34f, 0.12f + Mathf.Sin(time * 7) * 0.12f, 0.32f) },
            Step.Card or Step.After => stand with { HandR = new(-0.3f, 0.05f, 0.42f) },
            _ => stand,
        };
        // Hands on knees, blowing hard.
        if (Tired > 0.65f && Step is Step.Stand or Step.Report or Step.HalfTime)
            pose = pose with { Hip = 0.8f, Pelvis = new(0.75f + Mathf.Sin(time * 5) * 0.05f, 0, 0), Head = new(-0.35f, 0, 0), HandL = new(0.1f, -0.42f, 0.24f), HandR = new(-0.1f, -0.42f, 0.24f) };
        if (Step == Step.Card) pose = stand.To(pose, Mathf.SmoothStep(0.1f, 0.4f, (float)StepClock));
        if (Eyes && _eye.DistanceTo(RefereeAt + Vector3.Up * 1.7f) < 3) _referee.Hide(); // We are looking out of her head.
        else _referee.Show(Drawn.Seen);
        _referee.Take(pose);
        if (Step is not (Step.Card or Step.After) || decision.Card == Card.None || (Step == Step.Card && StepClock < 0.15)) return;
        _cardProp.Visible = true;
        ((ShaderMaterial)_cardProp.MaterialOverride).SetShaderParameter("colour_number", decision.Card == Card.Yellow ? 7f : 8f);
        _cardProp.Transform = new(new Basis(Vector3.Up, yaw), _referee.RightHand + Vector3.Up * 0.13f);
    }

    // ---------------------------------------------------------------- Shaders

    private void UpdateShaders()
    {
        // The size the picture is really drawn at, which is smaller than the window in fast mode.
        var visible = GetViewport().GetVisibleRect().Size;
        var window = GetWindow().ContentScaleMode == Window.ContentScaleModeEnum.Viewport ? visible : GetWindow().Size;
        var shrink = Mathf.Min(1, 1080f / Mathf.Max(1, window.Y)); // On a 4K screen the drawing stays at 1080 lines.
        var size = new Vector2I(Mathf.Max(2, (int)(window.X * shrink)), Mathf.Max(2, (int)(window.Y * shrink)));
        if (_data.Size != size) _data.Size = size;
        _dataCamera.GlobalTransform = _camera.GlobalTransform;
        _dataCamera.Fov = _camera.Fov;

        var sight = new float[256];
        var (from, width) = (0f, Mathf.Tau);
        var centre = RefereeAt;
        if (Gathered || _now is null || Step is Step.Truth or Step.Replay)
        {
            // Everybody is standing in front of her now: a pool of light instead of a cone.
            Array.Fill(sight, LightRadius * Mathf.SmoothStep(0, 1, _light));
            centre = LightAt;
        }
        else
        {
            var stance = LiveStance;
            var area = _sight.AreaInView(stance, LiveSpots, 255);
            for (var i = 0; i < 256; i++) sight[i] = (float)area[i + 1].DistanceTo(stance.Position);
            var (at, look) = (_now.Place.World(stance.Position), _now.Place.World(stance.LookAt));
            width = Mathf.DegToRad((float)rules.Sight.ConeDegrees);
            from = Mathf.Atan2(look.Z - at.Z, look.X - at.X) - width / 2;
            centre = at;
        }
        var swirl = _attacker is null || Step is Step.Stand or Step.Aim ? _now is null ? RefereeAt : _now.Place.At(new(0, 0, 9)) : Middle;
        _swirlAt = Step == Step.Title || _swirlAt.DistanceTo(swirl) > 40 ? swirl : _swirlAt.Lerp(swirl, 0.12f);
        _pitch.SetShaderParameter("sight", sight);
        _pitch.SetShaderParameter("referee", new Vector2(centre.X, centre.Z));
        _pitch.SetShaderParameter("cone_from", from);
        _pitch.SetShaderParameter("cone_width", width);
        _pitch.SetShaderParameter("cone_on", ShowCone ? 1f : 0f);
        _pitch.SetShaderParameter("cone_edges", Eyes ? 0f : 1f);
        _pitch.SetShaderParameter("heat", _shownHeat);
        _pitch.SetShaderParameter("turned", _swirl);
        _pitch.SetShaderParameter("redraw", (float)(_redraws % 97));
        _pitch.SetShaderParameter("big_call", _shownBig);
        _pitch.SetShaderParameter("centre", new Vector2(_swirlAt.X, _swirlAt.Z));
        _crowd.SetShaderParameter("heat", _shownHeat);
        _crowd.SetShaderParameter("excite", _excite);

        foreach (var actor in _actors) _anchors[actor.Index] = Anchor(actor.Rig.Middle);
        if (_extra is not null) _anchors[ExtraIndex] = Anchor(_extra.Middle);
        if (_linesman is not null) _anchors[LinesmanIndex] = Anchor(_linesman.Middle);
        (_anchors[RefIndex], _anchors[BallIndex]) = (Anchor(_referee.Middle), Anchor(_ball.Position));
        Ink.SetShaderParameter("anchors", _anchors);
        Ink.SetShaderParameter("pixels", new Vector2(size.X, size.Y));
        Ink.SetShaderParameter("closeness", _closeness);
        Ink.SetShaderParameter("redraw", (float)(_redraws % 97));
        Vector2 Anchor(Vector3 at) => _camera.IsPositionBehind(at) ? Vector2.Zero : _camera.UnprojectPosition(at) * (size.Y / visible.Y);
    }
}
