namespace BlameTheRef.ArtTest;

internal enum Step { Stand, Aim, Kick, Watch, Decide, Card, After, Truth }

/// <summary>
/// One corner in the game's own style, played on the pitch: choose a spot, look, watch, blame somebody.
/// Every rule and everything the referee can see comes from the Rules library.
/// </summary>
internal sealed partial class Corner : Node3D
{
    private const int TakerIndex = 12, RefIndex = 13, BallIndex = 14;
    private static readonly int BallPart = Rig.Part(BallIndex, 0), GoalPart = Rig.Part(BallIndex, 8);

    private static readonly string[] Colours =
    [
        "#000000", "#120f1c", "#fbf0d6", "#ff5a3c", "#3fb6ff", "#b9a3e3", "#7fd6a0", "#ffd21a", "#e0263c", "#b9b4c2",
        "#f3c9a5", "#e0a277", "#b87548", "#8a5230", "#5e3a26", // Skin.
        "#2a1c1a", "#5a3420", "#a3562a", "#d9a24a", "#3a3340", // Hair.
    ];

    private sealed class Actor(Body body, Rig rig, Rig[] trail, int index)
    {
        public readonly Body Body = body;
        public readonly Rig Rig = rig;
        public readonly Rig[] Trail = trail;
        public readonly int Index = index;
        public readonly Vector3 Home = Ground(body.Spot);
        public Vector3 Goal = Ground(body.Spot);
        public Pose Pose;
        public Pose Left;
    }

    private readonly GameData _rules = GameData.LoadDefault();
    private readonly SubViewport _data = new() { OwnWorld3D = true, TransparentBg = true, RenderTargetUpdateMode = SubViewport.UpdateMode.Always, HandleInputLocally = false };
    private readonly Camera3D _camera = new() { Fov = 34, Far = 400 }, _dataCamera = new() { Far = 400 };
    private readonly ShaderMaterial _pitch = new() { Shader = GD.Load<Shader>("res://Shaders/pitch.gdshader") };
    private readonly ShaderMaterial _ink = new() { Shader = GD.Load<Shader>("res://Shaders/ink.gdshader") };
    private readonly AudioStreamPlayer _whistle = new(), _crowd = new() { VolumeDb = -6 };
    private readonly Vector2[] _anchors = new Vector2[16];
    private readonly List<Actor> _actors = [];
    private readonly List<(Pose Attacker, Pose Defender)> _past = [];
    private Overlay _overlay = null!;
    private Rig _referee = null!, _taker = null!;
    private MeshInstance3D _ball = null!, _ballShadow = null!, _cloth = null!, _cardProp = null!;
    private Actor _attacker = null!, _defender = null!;

    private Func<Match> _sameAgain = null!;
    private ulong _seed = (ulong)Random.Shared.Next(1, 100000);
    private int _authority = 100;
    private Spot _hover, _picked;
    private Stance _stance = new(new(0, 24), new(0, 6));
    private double _clock, _stepClock, _redrawClock, _poseClock, _freeze;
    private float _act, _actSpeed = 1, _shownHeat = 0.3f, _shownBig, _light, _closeness = 0.6f;
    private bool _again, _struck;
    private int _redraws;
    private Decision _decision;
    private Vector3 _look, _eye, _eyeGoal, _lookGoal, _refereeFrom, _refereeAt, _refereeGoal;
    private float _fovGoal = 34;

    public Match Match { get; private set; } = null!;
    public Step Step { get; private set; }
    public Incident Incident { get; private set; } = null!;
    public Restart? Blamed { get; private set; }
    public CallResult? Result { get; private set; }
    public string? Linesman { get; private set; }
    public int Heat { get; private set; } = 35;
    public int Authority => _authority;
    public int Seed => (int)_seed;
    public Camera3D Camera => _camera;
    public ShaderMaterial Ink => _ink;
    public float RedrawsPerSecond { get; set; } = 10;
    public bool BigCallLook { get; set; }
    public Vector3 AttackerHead => _attacker.Rig.HeadTop;
    public Vector3 DefenderHead => _defender.Rig.HeadTop;
    public Vector3 RefereeHead => _referee.HeadTop;
    public Vector3 RefereeFeet => _refereeAt;
    public Vector3 Start => Ground(Match.Scene.RefereeStart);
    public Vector3 Ball => _ball.Position;
    public string? Blocked { get; private set; }
    public int Legs => Match.LegsTo(Step == Step.Stand ? _hover : _picked);
    public bool SlowMotion => Step == Step.Watch && _again;
    public (Vector3 At, float Age)? Impact { get; private set; }
    public IEnumerable<(Vector3 Head, string Text)> Tells => _actors.Where(a => a.Body.Tell is not null).Select(a => (a.Rig.HeadTop, a.Body.Tell!));

    private static Vector3 Ground(Spot spot) => new((float)spot.X, 0, (float)spot.Y);
    private static Spot SpotOf(Vector3 at) => new(at.X, at.Z);
    private static float Facing(Vector3 from, Vector3 to) => Mathf.Atan2(to.X - from.X, to.Z - from.Z);

    public override void _Ready()
    {
        AddChild(_data);
        AddChild(_camera);
        _data.AddChild(_dataCamera);
        AddChild(new MeshInstance3D { Mesh = new PlaneMesh { Size = new(500, 500) }, MaterialOverride = _pitch });
        BuildGoal();
        _ball = Rig.Prop(_data, null, 2, BallPart);
        _ball.Scale = Vector3.One * 0.15f; // Bigger than life, so it reads from far away.
        _ballShadow = Rig.Prop(_data, null, 1, BallPart, 3);
        _cloth = Rig.Prop(_data, new CylinderMesh { TopRadius = 0.035f, BottomRadius = 0.12f, Height = 1, RadialSegments = 10 }, 3, 0);
        _cardProp = Rig.Prop(_data, new BoxMesh { Size = new(0.2f, 0.29f, 0.014f) }, 7, Rig.Part(RefIndex, 6));
        ((ShaderMaterial)_cardProp.MaterialOverride).SetShaderParameter("glow", 0.7f);
        _referee = new(_data, RefIndex, new(1, 1, 1, 10, 9, 9));

        var layer = new CanvasLayer();
        AddChild(layer);
        var paper = new ColorRect { Material = _ink, MouseFilter = Control.MouseFilterEnum.Ignore };
        paper.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        layer.AddChild(paper);
        _ink.SetShaderParameter("data", _data.GetTexture());
        var colours = new Vector4[40];
        for (var i = 0; i < Colours.Length; i++)
        {
            var c = new Color(Colours[i]);
            colours[i] = new(c.R, c.G, c.B, 1);
        }
        _ink.SetShaderParameter("colours", colours);
        _overlay = new Overlay(this);
        _overlay.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        layer.AddChild(_overlay);
        AddChild(_whistle);
        AddChild(_crowd);
        _whistle.Stream = Sounds.Whistle(0.6f);

        if (AutoPlay.Argument("seed") is { } seed) _seed = ulong.Parse(seed);
        if (AutoPlay.Argument("heat") is { } heat) Heat = int.Parse(heat);
        NewCorner();
        (_eye, _look) = (_eyeGoal, _lookGoal);
        if (AutoPlay.IsWanted) AddChild(new AutoPlay(this, _overlay));
    }

    private void BuildGoal()
    {
        void Post(Vector3 from, Vector3 to)
        {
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
        var chalk = new StandardMaterial3D { ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, AlbedoColor = new Color("#fbf0d6") with { A = 0.45f }, Transparency = BaseMaterial3D.TransparencyEnum.Alpha };
        net.SurfaceBegin(Mesh.PrimitiveType.Lines, chalk);
        var wobble = new Random(4);
        Vector3 Shake(Vector3 v) => v + new Vector3(wobble.NextSingle() - 0.5f, wobble.NextSingle() - 0.5f, 0) * 0.05f;
        void Thread(Vector3 a, Vector3 b)
        {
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

    /// <summary>A match of one corner, which starts as hot as the last one ended.</summary>
    public void NewCorner()
    {
        foreach (var actor in _actors)
        {
            actor.Rig.Remove();
            foreach (var ghost in actor.Trail) ghost.Remove();
        }
        _actors.Clear();
        (_attacker, _defender) = (null!, null!); // Nobody is involved until the kick.
        _taker?.Remove();
        if (_authority == 0) (_authority, Heat) = (100, 35);
        var seed = _seed;
        var data = _rules with
        {
            Match = _rules.Match with { Moments = [Moment.Corner], StartingHeat = Heat },
            Referee = _rules.Referee with { Authority = _authority },
        };
        if (AutoPlay.Argument("truth") is { } id) data = data with { Incidents = Only(id) };
        Match = new(data, _seed);
        _sameAgain = () => new(data, seed);
        (Result, Blamed, Linesman, Impact, BigCallLook) = (null, null, null, null, false);
        _past.Clear();
        var scene = Match.Scene;
        for (var i = 0; i < scene.Bodies.Count; i++)
        {
            var body = scene.Bodies[i];
            var looks = LooksOf(body.Player, _rules.Teams.AtKickOff().First(p => p.Player.Side == body.Player.Side).Player == body.Player);
            var trail = new[] { new Rig(_data, i, looks, false), new Rig(_data, i, looks, false) };
            foreach (var ghost in trail) ghost.Hide();
            _actors.Add(new(body, new(_data, i, looks), trail, i));
        }
        var kicker = _rules.Teams.Of(scene.Attackers).Players.Last(p => scene.Bodies.All(b => b.Player.Name != p.Name));
        _taker = new(_data, TakerIndex, LooksOf(new(kicker.Name, scene.Attackers), false));
        _taker.Show(Drawn.Seen);
        _referee.Show(Drawn.Seen);
        _refereeAt = _refereeFrom = _refereeGoal = Start;
        _hover = scene.RefereeStart;
        Step = Step.Stand;
        PoseEverybody();
        Go(Step.Stand);
        Wide();
    }

    /// <summary>For testing: a spot with the view that was asked for. It finds out by playing the same corner twice.</summary>
    public Stance? StanceWith(SightLevel level)
    {
        var spots = from x in Enumerable.Range(-14, 29) from y in Enumerable.Range(3, 24) orderby Math.Abs(y - 15) select new Spot(x, y);
        var twin = _sameAgain();
        twin.StandAt(new(twin.Scene.RefereeStart, new(0, 6)));
        var trouble = twin.Current!;
        var bodies = Match.Scene.Bodies.ToList();
        var (a, d) = (bodies.FindIndex(b => b.Player == trouble.Attacker), bodies.FindIndex(b => b.Player == trouble.Defender));
        var middle = (bodies[a].Spot + bodies[d].Spot) * 0.5;
        return spots.Where(s => Match.WhyNotStandAt(s) is null && s.DistanceTo(middle) > 4).Select(s => new Stance(s, middle))
            .FirstOrDefault(s => Match.Sight.LevelOf(s, Match.Scene.Spots, a, d) == level);
    }

    /// <summary>For testing: corners where only one thing ever happens.</summary>
    private IncidentTable Only(string id)
    {
        var percent = _rules.Incidents.Truths.Single(t => t.Id == id).Type == IncidentType.ShirtPull ? 100 : 0;
        var truths = _rules.Incidents.Truths.Select(t => t with { CalmPercent = t.Id == id ? 100 : 0, BoilingPercent = t.Id == id ? 100 : 0 }).ToList();
        return new() { Truths = truths, Moments = _rules.Incidents.Moments.Select(m => m with { ShirtPullPercent = percent }).ToList() };
    }

    private void Go(Step step)
    {
        Step = step;
        _stepClock = 0;
        _overlay.Refresh();
    }

    private void Wide() => View(new(0, 21.5f, 49), new(0, 0, 11.4f), 23.5f);

    private void View(Vector3 eye, Vector3 look, float fov) => (_eyeGoal, _lookGoal, _fovGoal) = (eye, look, fov);

    // ---------------------------------------------------------------- What the player does

    public override void _UnhandledInput(InputEvent input)
    {
        if (input is InputEventMouseMotion motion) Point(motion.Position);
        if (input is InputEventMouseButton { Pressed: true } click)
        {
            Point(click.Position);
            if (click.ButtonIndex == MouseButton.Left) Press(click.Position);
            if (click.ButtonIndex == MouseButton.Right) Back();
        }
        if (input is InputEventKey { Pressed: true, Echo: false } key)
        {
            if (key.Keycode == Key.Tab) _overlay.ToggleTuning();
            if (key.Keycode == Key.B) BigCallLook = !BigCallLook;
            if (key.Keycode == Key.F11) GetWindow().Mode = GetWindow().Mode == Window.ModeEnum.Fullscreen ? Window.ModeEnum.Windowed : Window.ModeEnum.Fullscreen;
        }
    }

    private void Point(Vector2 pixel)
    {
        var (from, along) = (_camera.ProjectRayOrigin(pixel), _camera.ProjectRayNormal(pixel));
        if (along.Y > -0.01f) return;
        _hover = SpotOf(from - along * (from.Y / along.Y));
        if (Step == Step.Decide) _overlay.Hovered = PlayerUnder(pixel);
    }

    private void Press(Vector2 pixel)
    {
        switch (Step)
        {
            case Step.Stand when Match.WhyNotStandAt(_hover) is null:
                _picked = _hover;
                Go(Step.Aim);
                break;
            case Step.Aim when _picked.DistanceTo(_hover) > 0.5:
                Kick();
                break;
            case Step.Decide when PlayerUnder(pixel) is { } restart:
                Blamed = restart;
                _overlay.Refresh();
                break;
        }
    }

    private void Back()
    {
        if (Step == Step.Aim) Go(Step.Stand);
        if (Step != Step.Decide) return;
        Blamed = null;
        _overlay.Refresh();
    }

    private Restart? PlayerUnder(Vector2 pixel)
    {
        float Distance(Actor a) => _camera.UnprojectPosition(a.Rig.Middle).DistanceTo(pixel);
        var (a, d) = (Distance(_attacker), Distance(_defender));
        var reach = _camera.UnprojectPosition(_attacker.Rig.HeadTop).DistanceTo(_camera.UnprojectPosition(_attacker.Goal)) * 0.6f;
        return Mathf.Min(a, d) > reach ? null : a < d ? Restart.FoulByAttacker : Restart.FoulByDefender;
    }

    private void Kick()
    {
        _stance = new(_picked, _hover);
        Match.StandAt(_stance);
        Incident = Match.Current!;
        _attacker = _actors.Single(a => a.Body.Player == Incident.Attacker);
        _defender = _actors.Single(a => a.Body.Player == Incident.Defender);
        (_act, _again, _struck) = (0, false, false);
        _overlay.Hovered = null;
        Go(Step.Kick);
        var middle = (_attacker.Home + _defender.Home) / 2;
        Closer(middle, Ground(_picked), Match.SightLevel == SightLevel.Sharp ? 8.5f : 12.5f);
    }

    /// <summary>
    /// Looks at the two players from the side, on the referee's half of it. If the rules say it was seen, the
    /// picture has to show it. The angle never depends on what really happened.
    /// </summary>
    private void Closer(Vector3 middle, Vector3 from, float distance)
    {
        var line = (_attacker.Home - _defender.Home).Normalized();
        var side = new Vector3(line.Z, 0, -line.X);
        var towards = (from - middle).Normalized();
        if (side.Dot(towards) < 0) side = -side;
        var way = (side + towards * 0.35f).Normalized();
        if (way.Z < -0.2f) way = side.Z < 0 ? -side : side; // Never from behind the goal.
        View(middle + way * distance * 0.88f + Vector3.Up * distance * 0.45f, middle + Vector3.Up * 0.75f, 34);
    }

    public void AskLinesman()
    {
        Linesman = Words.Call(Match.AskLinesman(), Incident);
        _overlay.Refresh();
    }

    public void Decide(Decision decision)
    {
        _decision = decision;
        Heat = Match.Heat;
        Result = Match.Decide(decision);
        (Heat, _authority) = (Result.Heat, Result.Authority);
        _whistle.Play();
        _crowd.Stream = Sounds.Crowd(2.5f, Mathf.Clamp(Result.Effect.Heat / 30f, 0.1f, 1));
        _crowd.Play();
        Go(Step.Card);
        var front = (_attacker.Goal + _defender.Goal) / 2 - _refereeAt;
        front = front.LengthSquared() < 0.01f ? Vector3.Forward : front.Normalized();
        var side = new Vector3(front.Z, 0, -front.X);
        if (side.Z < 0) side = -side;
        View(_refereeAt + front * 3.4f + side * 4.4f + Vector3.Up * 2.9f, _refereeAt + front * 0.8f + Vector3.Up * 1.15f, 38);
    }

    public void ShowTruth()
    {
        (_act, _again, _struck) = (0, false, false);
        _past.Clear();
        _refereeAt = Ground(_picked); // Back where she was, and out of the way.
        Go(Step.Truth);
        var middle = (_attacker.Home + _defender.Home) / 2;
        // Side on, where the contact can't hide.
        var line = (_attacker.Home - _defender.Home).Normalized();
        var side = new Vector3(line.Z, 0, -line.X);
        if (side.Z < 0) side = -side;
        View(middle + side * 6.2f + Vector3.Up * 2.6f, middle + Vector3.Up * 0.75f, 36);
    }

    public void NextCorner()
    {
        _seed++;
        NewCorner();
    }

    public void SetHeat(int heat) => Heat = heat;

    // ---------------------------------------------------------------- Every frame

    public override void _Process(double delta)
    {
        delta = Math.Min(delta, 0.1);
        _clock += delta;
        _stepClock += delta;
        Advance(delta);

        // The drawing changes a few times a second. The camera never waits for it.
        if ((_redrawClock += delta) >= 1 / RedrawsPerSecond) (_redrawClock, _redraws) = (0, _redraws + 1);
        var acting = Step is Step.Watch or Step.Truth or Step.Kick;
        if ((_poseClock += delta) >= (acting ? 1 / 24.0 : 1 / 12.0))
        {
            _poseClock = 0;
            PoseEverybody();
        }

        var ease = 1 - Mathf.Exp((float)-delta * (Step is Step.Stand or Step.Aim ? 3 : 4.5f));
        (_eye, _look) = (_eye.Lerp(_eyeGoal, ease), _look.Lerp(_lookGoal, ease));
        _camera.Fov = Mathf.Lerp(_camera.Fov, _fovGoal, ease);
        _camera.LookAtFromPosition(_eye, _look, new Vector3(0.05f, 1, 0).Normalized()); // Slightly crooked, on purpose.
        _shownHeat = Mathf.Lerp(_shownHeat, Heat / 100f, 1 - Mathf.Exp((float)-delta * 2.5f));
        _shownBig = Mathf.MoveToward(_shownBig, BigCallLook ? 1 : 0, (float)delta * 2);
        _closeness = Mathf.Lerp(_closeness, Step is Step.Stand or Step.Aim ? 0.6f : 1, ease);
        UpdateShaders();
        _overlay.QueueRedraw();
    }

    private void Advance(double delta)
    {
        switch (Step)
        {
            case Step.Stand:
                Blocked = Match.WhyNotStandAt(_hover);
                if (Blocked is null || Blocked.StartsWith("You don't")) _refereeAt = Ground(_hover);
                _stance = new(SpotOf(_refereeAt), new(0, 6));
                break;
            case Step.Aim:
                Blocked = null;
                _refereeAt = Ground(_picked);
                _stance = new(_picked, _picked.DistanceTo(_hover) > 0.5 ? _hover : new(0, 6));
                break;
            case Step.Kick when _stepClock > 1.1:
                Go(Step.Watch);
                break;
            case Step.Watch or Step.Truth:
                Act(delta);
                break;
            case Step.Decide:
                _refereeAt = _refereeFrom.Lerp(_refereeGoal, Mathf.SmoothStep(0, 1, Mathf.Clamp((float)_stepClock / 1.1f, 0, 1)));
                break;
            case Step.Card when _stepClock > 2.2:
                Go(Step.After);
                break;
        }
        if (Impact is { } hit) Impact = hit.Age > 0.3f ? null : (hit.At, hit.Age + (float)delta);
        _light = Mathf.MoveToward(_light, Step is Step.Decide or Step.Card or Step.After or Step.Truth ? 1 : 0, (float)delta * 1.5f);
    }

    private void Act(double delta)
    {
        if ((_freeze -= delta) > 0) return;
        _actSpeed = _again || Step == Step.Truth ? 0.4f : 1;
        _act += (float)delta * _actSpeed;
        var contact = Incident.Situation.Kind == IncidentKind.Challenge ? Acting.Contact : 1.4f;
        if (!_struck && _act >= contact)
        {
            _struck = true;
            // The same freeze and burst whatever really happened, so they give nothing away.
            if (Step == Step.Truth || Match.SightLevel != SightLevel.Unseen)
            {
                _freeze = 0.22;
                if (Incident.Situation.Kind == IncidentKind.Challenge) Impact = (_defender.Rig.FootTip, 0);
            }
        }
        if (_act < Acting.Length) return;
        if (Step == Step.Watch && Match.SightLevel == SightLevel.Sharp && !_again)
        {
            (_act, _again, _struck) = (0.55f, true, false);
            _past.Clear();
            Closer((_attacker.Home + _defender.Home) / 2, Ground(_picked), 6);
            return;
        }
        if (Step == Step.Truth)
        {
            if (_act > Acting.Length + 0.5f) { (_act, _struck) = (0.55f, false); _past.Clear(); }
            return;
        }
        Gather();
    }

    /// <summary>The referee arrives, and so does everybody else.</summary>
    private void Gather()
    {
        foreach (var actor in _actors) actor.Left = actor.Pose;
        var middle = (_attacker.Home + _defender.Home) / 2;
        var back = Ground(_picked) - middle;
        back = back.Length() < 0.5f ? Vector3.Back : back.Normalized();
        if (back.Z < 0.2f) back = new Vector3(back.X, 0, 0.6f).Normalized();
        _refereeFrom = _refereeAt = Ground(_picked);
        _refereeGoal = middle + back * 1.7f;
        void Place(Actor actor, float degrees, float radius) => actor.Goal = _refereeGoal - back.Rotated(Vector3.Up, Mathf.DegToRad(degrees)) * radius;
        Place(_attacker, -24, 1.9f);
        Place(_defender, 24, 1.9f);
        var others = _actors.Where(a => a != _attacker && a != _defender && a.Home.Z > 1.2f).OrderBy(a => a.Home.DistanceTo(middle)).Take(4).ToList();
        var places = new List<float> { -62, 62, -3, 96 };
        foreach (var degrees in places.Take(others.Count))
        {
            var spot = _refereeGoal - back.Rotated(Vector3.Up, Mathf.DegToRad(degrees)) * 2.6f;
            var nearest = others.MinBy(o => o.Home.DistanceTo(spot))!;
            others.Remove(nearest);
            Place(nearest, degrees, Mathf.Abs(degrees) < 10 ? 3.1f : 2.5f);
        }
        Go(Step.Decide);
        var side = new Vector3(back.Z, 0, -back.X);
        View(_refereeGoal + back * 5.2f + side * 1.5f + Vector3.Up * 3.7f, _refereeGoal - back * 1.1f + Vector3.Up * 0.85f, 38);
    }

    // ---------------------------------------------------------------- Movement

    private void PoseEverybody()
    {
        var time = (float)_clock;
        var scene = Match.Scene;
        var left = scene.CornerFromLeft;
        var corner = new Vector3(left ? -33.6f : 33.6f, 0, 0.4f);
        var seen = Match.Sight.BodiesSeen(_stance, scene.Spots);
        var gathered = Step is Step.Decide or Step.Card or Step.After;
        _cloth.Visible = false;

        foreach (var actor in _actors)
        {
            var visible = gathered ? actor.Goal.DistanceTo(_refereeAt) < LightRadius : Step == Step.Truth || seen[actor.Index];
            actor.Rig.Show(visible ? Drawn.Seen : Drawn.Unseen);
            var partner = _actors.Where(a => a != actor).MinBy(a => a.Home.DistanceTo(actor.Home))!;
            if (gathered && actor.Goal != actor.Home)
            {
                var yaw = Facing(actor.Goal, _refereeAt);
                var t = Mathf.Clamp(((float)_stepClock - 0.1f * (actor.Index % 4)) / 1.0f, 0, 1);
                if (Step != Step.Decide) t = 1;
                var protest = Acting.Protest(actor.Goal, yaw, time, actor.Index, Heat / 100f);
                var from = actor.Left.Root;
                actor.Pose = t >= 1 ? protest
                    : t < 0.35f ? actor.Left.To(Acting.Crouch(from, Facing(from, actor.Goal)), t / 0.35f)
                    : Acting.Run(from.Lerp(actor.Goal, (t - 0.35f) / 0.65f), Facing(from, actor.Goal), time * 11);
                if (from.DistanceTo(actor.Goal) < 0.5f) actor.Pose = actor.Left.To(protest, t);
            }
            else
            {
                // Watching the corner taker, with a jostle for anyone who is marked.
                var pose = Acting.Stand(actor.Home, Facing(actor.Home, corner), time, actor.Index);
                var close = partner.Home.DistanceTo(actor.Home) < 1.3f;
                if (close)
                {
                    var along = (partner.Home - actor.Home).Normalized();
                    pose = pose with { Yaw = Mathf.LerpAngle(pose.Yaw, Facing(actor.Home, partner.Home), 0.35f), Hip = 0.84f, Pelvis = pose.Pelvis + new Vector3(0.14f, 0, 0), Root = actor.Home + along * Mathf.Sin(time * 5 + actor.Index) * 0.03f,
                        HandR = new(-0.2f, -0.1f, 0.38f), HandL = new(0.3f, -0.28f, 0.1f) };
                }
                if (actor.Home.Z < 1.5f) pose = pose with { Yaw = Facing(actor.Home, new(corner.X * 0.3f, 0, 8)), Hip = 0.8f, HandL = new(0.38f, -0.02f, 0.25f), HandR = new(-0.38f, -0.02f, 0.25f) };
                if (Step is Step.Watch or Step.Truth)
                {
                    var near = actor.Home.DistanceTo(_attacker.Home) < 6;
                    var jump = near ? Mathf.Max(0, Mathf.Sin((_act - 1.0f - actor.Index % 3 * 0.1f) * 3.6f)) * (_act is > 1 and < 2 ? 1 : 0) : 0;
                    pose = (pose with { Yaw = Facing(actor.Home, _ball.Position) }).To(Acting.Leap(actor.Home, Facing(actor.Home, _ball.Position), 1.15f), jump);
                }
                actor.Pose = pose;
            }
        }
        _taker.Take(Step == Step.Kick ? Acting.Run(corner, left ? 1.3f : -1.3f, 5) : Acting.Stand(corner - new Vector3(left ? 0.9f : -0.9f, 0, 0), left ? 1.4f : -1.4f, time));
        MoveBall(corner);
        if (Step is Step.Watch or Step.Truth) PlayIncident();
        else foreach (var ghost in _attacker is null ? [] : _attacker.Trail.Concat(_defender.Trail)) ghost.Hide();
        foreach (var actor in _actors.Where(a => !(Step is Step.Watch or Step.Truth) || (a != _attacker && a != _defender))) actor.Rig.Take(actor.Pose);
        PoseReferee(time);

        _ballShadow.Transform = new(Basis.FromScale(new(0.16f, 0.002f, 0.12f)), new(_ball.Position.X + _ball.Position.Y * 0.73f, 0.01f, _ball.Position.Z - _ball.Position.Y * 0.6f));
    }

    private Vector3 CrossFrom => (_attacker.Home + _defender.Home) / 2 + (new Vector3(Match.Scene.CornerFromLeft ? -34 : 34, 0, 0) - _attacker.Home).Normalized() * 9 + Vector3.Up * 4.2f;

    private void MoveBall(Vector3 corner)
    {
        if (Step is Step.Stand or Step.Aim) _ball.Position = corner + new Vector3(0, 0.15f, 0.3f);
        else if (Step == Step.Kick)
        {
            var t = Mathf.Clamp((float)_stepClock / 1.1f, 0, 1);
            _ball.Position = corner.Lerp(CrossFrom, t) + Vector3.Up * Mathf.Sin(t * Mathf.Pi) * 2.5f;
        }
    }

    private void PlayIncident()
    {
        var hidden = Step == Step.Watch && Match.SightLevel == SightLevel.Unseen;
        var time = Mathf.Min(_act, Acting.Length + 0.5f);
        var now = hidden
            ? Acting.Unseen(_attacker.Home, _defender.Home, CrossFrom, time)
            : Acting.Act(Incident.Truth.Id, Incident.Situation.Kind, _attacker.Home, _defender.Home, CrossFrom, time);
        if (hidden) foreach (var actor in new[] { _attacker, _defender }) actor.Rig.Show(Drawn.Unseen);
        (_attacker.Pose, _defender.Pose) = (now.Attacker, now.Defender);
        _ball.Position = now.Ball;

        var (holder, held) = now.AttackerHolds ? (_attacker, _defender) : (_defender, _attacker);
        held.Rig.Take(held.Pose);
        if (now.Holding)
        {
            var shirt = now.AttackerHolds ? held.Rig.Front : held.Rig.Back;
            var away = (holder.Pose.Root - held.Pose.Root) with { Y = 0 };
            var hand = shirt + away.Normalized() * (0.04f + now.Stretch) + Vector3.Down * now.Stretch * 0.15f;
            holder.Rig.Take(holder.Pose, hand);
            if (now.Stretch > 0.03f)
            {
                var pull = holder.Rig.RightHand - shirt;
                var up = pull.Normalized();
                var x = up.Cross(Vector3.Up).Normalized();
                _cloth.Visible = true;
                _cloth.Transform = new(new Basis(x, up * pull.Length(), x.Cross(up)), shirt + pull / 2);
                var material = (ShaderMaterial)_cloth.MaterialOverride;
                material.SetShaderParameter("colour_number", held.Body.Player.Side == Side.Home ? 3f : 4f);
                material.SetShaderParameter("part", (float)Rig.Part(held.Index, 2));
            }
        }
        else holder.Rig.Take(holder.Pose);

        // Chalk outlines of where they just were.
        if (_freeze <= 0) _past.Add((now.Attacker, now.Defender));
        for (var i = 0; i < 2; i++)
        {
            var index = _past.Count - 1 - (i + 1) * 3;
            var show = !hidden && index >= 0 && _act > 0.9f && _act < 2.1f;
            foreach (var (actor, pose) in show ? new[] { (_attacker, _past[index].Attacker), (_defender, _past[index].Defender) } : [])
            {
                actor.Trail[i].Take(pose);
                actor.Trail[i].Show(Drawn.Ghost);
            }
            if (!show) { _attacker.Trail[i].Hide(); _defender.Trail[i].Hide(); }
        }
    }

    private void PoseReferee(float time)
    {
        var target = Ground(_stance.LookAt);
        if (Step is Step.Decide or Step.Card or Step.After) target = (_attacker.Goal + _defender.Goal) / 2;
        var yaw = Facing(_refereeAt, target);
        var pose = Acting.Stand(_refereeAt, yaw, time, 5) with { HandL = new(0.2f, -0.36f, 0.05f) };
        _cardProp.Visible = false;
        if (Step == Step.Aim) pose = pose with { HandR = new(-0.02f, -0.12f, 0.5f) };
        else if (Step is Step.Kick or Step.Watch) pose = pose with { Hip = 0.8f, Pelvis = new(0.3f, 0, 0), Head = new(-0.25f, 0, 0), HandL = new(0.12f, -0.38f, 0.28f), HandR = new(-0.12f, -0.38f, 0.28f) };
        else if (Step == Step.Decide && _stepClock < 1.1 && _refereeFrom.DistanceTo(_refereeGoal) > 1) pose = Acting.Run(_refereeAt, Facing(_refereeFrom, _refereeGoal), time * 11);
        else if (Step is Step.Card or Step.After)
        {
            pose = _decision.Card != Card.None ? pose with { HandR = new(-0.06f, 0.52f, 0.12f), Chest = new(-0.06f, 0, 0), HandL = new(0.16f, -0.3f, 0.12f) }
                : _decision.Restart is Restart.PlayOn or Restart.Advantage ? pose with { HandL = new(0.34f, 0.12f + Mathf.Sin(time * 7) * 0.12f, 0.32f), HandR = new(-0.34f, 0.12f + Mathf.Sin(time * 7) * 0.12f, 0.32f) }
                : pose with { HandR = new(-0.3f, 0.05f, 0.42f) };
            if (Step == Step.Card) pose = Acting.Stand(_refereeAt, yaw, time, 5).To(pose, Mathf.SmoothStep(0.1f, 0.4f, (float)_stepClock));
        }
        _referee.Take(pose);
        if (Step is not (Step.Card or Step.After) || _decision.Card == Card.None || _stepClock < 0.15 && Step == Step.Card) return;
        _cardProp.Visible = true;
        ((ShaderMaterial)_cardProp.MaterialOverride).SetShaderParameter("colour_number", _decision.Card == Card.Yellow ? 7f : 8f);
        _cardProp.Transform = new(new Basis(Vector3.Up, yaw), _referee.RightHand + Vector3.Up * 0.13f);
    }

    // ---------------------------------------------------------------- Shaders

    private const float LightRadius = 7;

    private void UpdateShaders()
    {
        var window = GetWindow().Size;
        var shrink = Mathf.Min(1, 1080f / Mathf.Max(1, window.Y)); // On a 4K screen the drawing stays at 1080 lines.
        var size = new Vector2I(Mathf.Max(2, (int)(window.X * shrink)), Mathf.Max(2, (int)(window.Y * shrink)));
        if (_data.Size != size) _data.Size = size;
        _dataCamera.GlobalTransform = _camera.GlobalTransform;
        _dataCamera.Fov = _camera.Fov;

        var middle = Mathf.Atan2((float)(_stance.LookAt.Y - _stance.Position.Y), (float)(_stance.LookAt.X - _stance.Position.X));
        var width = Mathf.DegToRad((float)_rules.Sight.ConeDegrees);
        var sight = new float[256];
        var gathered = Step is Step.Decide or Step.Card or Step.After or Step.Truth;
        if (gathered)
        {
            // Everybody is standing in front of her now: a pool of light instead of a cone.
            Array.Fill(sight, LightRadius * Mathf.SmoothStep(0, 1, _light));
            (middle, width) = (0, Mathf.Tau);
        }
        else
        {
            var area = Match.Sight.AreaInView(_stance, Match.Scene.Spots, 255);
            for (var i = 0; i < 256; i++) sight[i] = (float)area[i + 1].DistanceTo(_stance.Position);
        }
        var centre = Step == Step.Truth ? (_attacker.Home + _defender.Home) / 2 : _refereeAt;
        _pitch.SetShaderParameter("sight", sight);
        _pitch.SetShaderParameter("referee", new Vector2(centre.X, centre.Z));
        _pitch.SetShaderParameter("cone_from", middle - width / 2);
        _pitch.SetShaderParameter("cone_width", width);
        _pitch.SetShaderParameter("cone_on", Step == Step.Stand && Blocked is not null ? 0f : 1f);
        _pitch.SetShaderParameter("heat", _shownHeat);
        _pitch.SetShaderParameter("redraw", (float)(_redraws % 97));
        _pitch.SetShaderParameter("big_call", _shownBig);
        var swirl = _attacker is null || Step is Step.Stand or Step.Aim ? new(0, 0, 9) : (_attacker.Home + _defender.Home) / 2;
        _pitch.SetShaderParameter("centre", new Vector2(swirl.X, swirl.Z));

        var scale = size.Y / GetViewport().GetVisibleRect().Size.Y;
        foreach (var actor in _actors) _anchors[actor.Index] = Pixel(actor.Rig.Middle);
        (_anchors[TakerIndex], _anchors[RefIndex], _anchors[BallIndex]) = (Pixel(_taker.Middle), Pixel(_referee.Middle), Pixel(_ball.Position));
        _ink.SetShaderParameter("anchors", _anchors);
        _ink.SetShaderParameter("pixels", new Vector2(size.X, size.Y));
        _ink.SetShaderParameter("closeness", _closeness);
        _ink.SetShaderParameter("redraw", (float)(_redraws % 97));
        Vector2 Pixel(Vector3 at) => _camera.IsPositionBehind(at) ? Vector2.Zero : _camera.UnprojectPosition(at) * scale;
    }
}
