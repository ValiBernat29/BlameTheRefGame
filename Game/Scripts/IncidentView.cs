namespace BlameTheRef.Game;

/// <summary>
/// Acts out an incident from the side. The rules decide what happened and how well it was seen;
/// this only shows it.
/// </summary>
internal sealed partial class IncidentView : Control
{
    private const float Contact = 1.0f;

    private readonly Incident _incident;
    private readonly SightLevel _sight;
    private readonly int _heat;
    private readonly bool? _replay;
    private readonly bool _bigCall;
    private readonly float _length;
    private int _showingsLeft;
    private float _time;
    private Figure _attacker = null!, _defender = null!;

    /// <summary>Raised once the incident has been shown.</summary>
    public event Action? Finished;

    /// <param name="replay">For a replay: whether the call was right.</param>
    public IncidentView(Incident incident, SightLevel sight, int heat, bool? replay = null, bool bigCall = false)
    {
        (_incident, _sight, _heat, _replay, _bigCall) = (incident, sight, heat, replay, bigCall);
        _length = incident.Situation.Kind == IncidentKind.Challenge ? 2.3f : 2.6f;
        _showingsLeft = sight == SightLevel.Sharp ? 2 : 1;
        ClipContents = true;
    }

    /// <summary>Freezes the action at a moment, for screenshots.</summary>
    public void FreezeAt(float time)
    {
        SetProcess(false);
        _time = time;
        QueueRedraw();
    }

    public override void _Ready()
    {
        var shirtPull = _incident.Situation.Kind == IncidentKind.ShirtPull;
        _attacker = FigureFor(_incident.Attacker, 1);
        _defender = FigureFor(_incident.Defender, shirtPull ? 1 : -1);
    }

    private static Figure FigureFor(Player player, float facing)
    {
        Color[] skins = [new("#f0c39c"), new("#c98d62"), new("#8a5a3b"), new("#5b3a28"), new("#e3ab80")];
        Color[] hairs = [new("#2b2024"), new("#5a3622"), new("#b5532b"), new("#1b1720"), new("#8d8478")];
        var seed = player.Name.Sum(c => c);
        return new(Palette.Kit(player.Side), Palette.Paper, skins[seed % 5], hairs[seed / 5 % 5], facing);
    }

    public override void _Process(double delta)
    {
        if (_showingsLeft == 0) return;
        // Sharp views are slow and close. Everything else is gone before you know it.
        _time += (float)delta * (_sight == SightLevel.Sharp ? 0.6f : 1.0f);
        if (_time >= _length + 0.25f)
        {
            if (--_showingsLeft > 0) _time = 0;
            else
            {
                _time = _length;
                Finished?.Invoke();
            }
        }
        QueueRedraw();
    }

    public override void _Draw()
    {
        var zoom = _sight == SightLevel.Seen ? 0.62f : 1f;
        var scale = Size.Y / 2.75f * zoom;
        var ground = Size.Y * (_sight == SightLevel.Seen ? 0.76f : 0.86f);
        Vector2 At(Vector2 metres) => new(Size.X / 2 + metres.X * scale, ground - metres.Y * scale);

        DrawBackground(ground);
        var time = Mathf.Min(_time, _length);
        if (_sight == SightLevel.Unseen) DrawUnseen(At, scale, time);
        else if (_incident.Situation.Kind == IncidentKind.Challenge) DrawChallenge(At, scale, time);
        else DrawShirtPull(At, scale, time);
        if (_replay is { } right) DrawVerdict(right);
        DrawRect(new(Vector2.Zero, Size), Palette.Ink, false, 6);
    }

    private void DrawBackground(float ground)
    {
        if (_bigCall)
        {
            // Rays bursting out: the Big Call takes over.
            DrawRect(new(Vector2.Zero, Size), Palette.Ink);
            var centre = new Vector2(Size.X / 2, Size.Y * 0.6f);
            for (var i = 0; i < 18; i++)
            {
                var angle = i * Mathf.Tau / 18 + _time * 0.12f;
                DrawColoredPolygon([centre, centre + Vector2.FromAngle(angle) * 900, centre + Vector2.FromAngle(angle + 0.17f) * 900],
                    i % 2 == 0 ? Palette.Yellow : new("#f2a900"));
            }
            DrawRect(new(0, ground, Size.X, Size.Y), Palette.Ink);
            return;
        }
        var unseen = _sight == SightLevel.Unseen;
        DrawRect(new(Vector2.Zero, Size), Palette.Unseen(_heat));
        // A crowd of dots that hops about more as Heat rises.
        var clock = Time.GetTicksMsec() / 1000f;
        for (var row = 0; row < 5; row++)
            for (var x = 0; x < 46; x++)
            {
                var hop = Mathf.Max(0, Mathf.Sin(clock * (2 + _heat / 14f) + x * 1.7f + row * 2.3f)) * _heat / 14f;
                var colour = ((x * 7 + row * 5) % 9) switch { 0 => Palette.Kit(Side.Home), 1 => Palette.Kit(Side.Away), _ => Palette.Faint };
                this.DrawDisc(new(x * 19 + row % 2 * 9, 16 + row * 21 - hop), 7, colour with { A = unseen ? 0.12f : 0.3f });
            }
        DrawRect(new(0, ground - 46, Size.X, Size.Y), unseen ? Palette.Unseen(_heat).Lightened(0.06f) : Palette.Seen(_heat));
        for (var i = 0; i < 8; i += 2)
            DrawRect(new(i * Size.X / 8, ground - 46, Size.X / 8, Size.Y), unseen ? Palette.Unseen(_heat).Lightened(0.09f) : Palette.SeenStripe(_heat));
        DrawLine(new(0, ground - 46), new(Size.X, ground - 46), Palette.Paper with { A = 0.5f }, 3);
    }

    /// <summary>The same dotted guess whatever really happened.</summary>
    private void DrawUnseen(Func<Vector2, Vector2> at, float scale, float time)
    {
        var sway = Mathf.Sin(time * 5) * 0.05f;
        _attacker.Draw(this, Pose.Stand(0.45f + sway), at, scale, dotted: true);
        _defender.Draw(this, Pose.Stand(-0.45f - sway), at, scale, dotted: true);
        // Somebody's back, right where you needed to look.
        var back = at(new(Mathf.Lerp(-3.2f, 0, Mathf.SmoothStep(0, 0.9f, time)), 0));
        var colour = Palette.Ink.Lightened(0.08f);
        this.DrawDisc(back + new Vector2(0, -2.02f * scale), 0.2f * scale, colour);
        DrawRect(new(back.X - 0.36f * scale, back.Y - 1.8f * scale, 0.72f * scale, 1.9f * scale), colour);
        if (time > 0.9f) DrawText("?", back + new Vector2(0, -1.0f * scale), 90, Palette.Yellow);
    }

    // ---------------------------------------------------------------- Tackles and dives

    private void DrawChallenge(Func<Vector2, Vector2> at, float scale, float time)
    {
        var id = _incident.Truth.Id;
        var clean = id == "clean-tackle";
        var attacker = AttackerPose(id, time);
        var defender = DefenderPose(id, time);

        // He knocks the ball past the tackle, unless the tackle gets there first.
        Vector2 ball;
        const float knocked = 0.78f;
        if (clean)
            ball = time < Contact
                ? new(Mathf.Min(attacker.X + 0.5f, 0.55f), 0.11f)
                : Bounce(new(0.55f, 0.11f), new(1.7f, 2.6f), time - Contact);
        else
            ball = time < knocked
                ? new(attacker.X + 0.5f, 0.11f)
                : Bounce(new(-3.4f * (Contact - knocked) + 0.4f, 0.11f), new(3.4f, 3.0f), time - knocked);

        DrawShadow(at, attacker.X, scale);
        DrawShadow(at, defender.X, scale);
        _defender.Draw(this, defender, at, scale);
        _attacker.Draw(this, attacker, at, scale);
        DrawBall(at(ball), scale);

        // Up close you can also see what was hit.
        if (_sight == SightLevel.Sharp && id != "dive" && time is > Contact - 0.02f and < Contact + 0.28f)
            DrawBurst(at(clean ? new(0.62f, 0.14f) : _defender.FootA(DefenderPose(id, Contact)) + new Vector2(-0.1f, 0.02f)), scale, (time - Contact) / 0.28f, id == "violent-tackle");
    }

    private static Pose AttackerPose(string id, float time)
    {
        if (time < Contact) return Pose.Run(-3.4f * (Contact - time), time * 13 + 5.0f);
        var hit = Pose.Run(0, Contact * 13 + 5.0f);
        var lying = new Pose(1.0f, 0.15f, 84, 120, 150, 95, 130, -84, -96, -78, -100);
        return id switch
        {
            // Over the top of the tackle, then a tumble.
            "clean-tackle" => Keys(time, (1.0f, hit), (1.3f, new(0.6f, 1.12f, 24, 60, 110, -50, -10, 50, -30, -20, -90)),
                (1.65f, new(1.3f, 0.55f, 50, 70, 80, 40, 60, 40, -70, -30, -100)), (1.95f, lying with { X = 1.7f })),
            // Tripped at the ankle.
            "careless-tackle" => Keys(time, (1.0f, hit), (1.3f, new(0.45f, 0.72f, 52, 70, 100, 30, 80, -45, -80, 5, -70)), (1.65f, lying)),
            // Taken out at the shin and spun over.
            "reckless-tackle" => Keys(time, (1.0f, hit), (1.25f, new(0.3f, 0.95f, 88, 100, 130, 60, 110, -95, -120, -60, -115)), (1.6f, lying with { X = 0.8f })),
            // Folded backwards at the knee.
            "violent-tackle" => Keys(time, (1.0f, hit), (1.15f, new(-0.1f, 0.8f, -12, 110, 140, -80, -60, 60, 95, -10, -40)),
                (1.5f, new(-0.5f, 0.15f, -82, -100, -130, 60, 120, 78, 30, 95, 60))),
            // Thinks about it, then takes off, arms first.
            "dive" => Keys(time, (1.0f, hit), (1.1f, new(0.32f, 0.92f, -14, 120, 160, -100, -130, 20, -10, -30, -70)),
                (1.45f, new(1.1f, 0.62f, 66, 165, 175, 150, 170, -70, -95, -60, -85)), (1.8f, lying with { X = 1.8f, ArmA1 = 168, ArmA2 = 176, ArmB1 = 150, ArmB2 = 160 })),
            _ => hit,
        };
    }

    private static Pose DefenderPose(string id, float time)
    {
        // Comes in from the right, facing left, so his foot is 0.88 m to the left of his hip when stretched.
        var slide = new Pose(0, 0.2f, -58, -60, -80, 30, 70, 84, 87, 48, -62);
        var (stretched, start) = id switch
        {
            "clean-tackle" => (slide with { X = 1.5f }, 0.5f),
            "careless-tackle" => (slide with { X = 1.05f }, 0.55f),
            "reckless-tackle" => (slide with { X = 1.0f, Hip = 0.32f, LegA1 = 93, LegA2 = 97 }, 0.62f),
            "violent-tackle" => (slide with { X = 0.98f, Hip = 0.62f, Torso = -40, LegA1 = 90, LegA2 = 97, LegB1 = 70, LegB2 = 40, ArmA1 = -110, ArmA2 = -130 }, 0.66f),
            _ => (slide with { X = 1.62f }, 0.5f), // Pulls out of it.
        };
        if (time < start) return Pose.Run(stretched.X + 0.9f + (start - time) * 3.6f, time * 13);
        var after = id switch
        {
            "clean-tackle" => stretched with { X = 1.25f },
            "careless-tackle" => stretched with { X = 0.85f },
            "reckless-tackle" => stretched with { X = 0.45f, Hip = 0.2f, LegA1 = 84, LegA2 = 87 },
            "violent-tackle" => slide with { X = 0.5f },
            _ => stretched with { X = 1.66f, LegA1 = 70, LegA2 = 20, ArmA1 = -140, ArmA2 = -165, ArmB1 = 140, ArmB2 = 165 },
        };
        return Keys(time, (start, Pose.Run(stretched.X + 0.9f, start * 13)), (Contact, stretched), (1.35f, after));
    }

    // ---------------------------------------------------------------- Shirt pulls

    private void DrawShirtPull(Func<Vector2, Vector2> at, float scale, float time)
    {
        const float leap = 1.45f;
        var id = _incident.Truth.Id;
        var jostle = Mathf.Sin(time * 9) * 0.03f * (time < 1.0f ? 1 : 0);
        var (ax, dx) = (0.3f + jostle, -0.36f + jostle);

        var (attackerLeap, defenderLeap) = id switch
        {
            "held-shirt" => (Pose.Leap(ax + 0.08f, 1.06f) with { Torso = -10 }, Pose.Leap(dx - 0.22f, 1.16f)),
            "blatant-hold" => (Pose.Crouch(ax + 0.1f) with { Hip = 0.82f, Torso = -34, ArmA1 = 120, ArmA2 = 150, ArmB1 = 100, ArmB2 = 140 }, Pose.Stand(dx - 0.42f) with { Torso = -16, LegA1 = 30, LegA2 = 22, LegB1 = -12, LegB2 = -20 }),
            "attacker-pulls" => (Pose.Leap(ax + 0.05f, 1.4f), Pose.Crouch(dx + 0.12f) with { Torso = 38 }),
            _ => (Pose.Leap(ax, 1.33f), Pose.Leap(dx, 1.3f)),
        };
        var attacker = Keys(time, (0, Pose.Stand(ax)), (0.95f, Pose.Crouch(ax)), (leap, attackerLeap), (1.95f, Pose.Crouch(ax)), (2.3f, Pose.Appeal(ax)));
        var defender = Keys(time, (0, Pose.Stand(dx)), (0.95f, Pose.Crouch(dx)), (leap, defenderLeap), (1.95f, Pose.Crouch(dx)), (2.3f, Pose.Stand(dx - 0.15f)));
        if (id == "blatant-hold" && time > leap)
            attacker = Keys(time, (leap, attackerLeap), (1.9f, new(ax - 0.1f, 0.15f, -80, 150, 170, 120, 150, 70, 20, 88, 50)));
        if (id == "attacker-pulls" && time > leap)
            defender = Keys(time, (leap, defenderLeap), (1.9f, new(dx + 0.1f, 0.45f, 40, 70, 90, 50, 80, 60, -80, 10, -95)), (2.3f, Pose.Appeal(dx - 0.1f)));

        DrawShadow(at, attacker.X, scale);
        DrawShadow(at, defender.X, scale);

        // Hands. Everybody's are on somebody; the question is whose are full of shirt.
        var held = id switch { "held-shirt" => 0.17f, "blatant-hold" => 0.34f, "attacker-pulls" => 0.2f, _ => 0f };
        var grip = held * Mathf.SmoothStep(0.45f, 0.95f, time) * (1 - Mathf.SmoothStep(1.7f, 1.85f, time));
        var touching = time < 1.8f;
        if (id == "attacker-pulls")
        {
            var cloth = _defender.FrontOf(defender);
            var hand = cloth + new Vector2(grip, -0.03f);
            _defender.Draw(this, defender, at, scale);
            DrawStretch(at, cloth, hand, grip, _incident.Defender.Side, scale);
            _attacker.Draw(this, attacker, at, scale, reach: touching ? hand : null);
        }
        else
        {
            var cloth = _attacker.BackOf(attacker);
            var hand = cloth + new Vector2(-grip, -0.03f);
            _attacker.Draw(this, attacker, at, scale);
            DrawStretch(at, cloth, hand, grip, _incident.Attacker.Side, scale);
            _defender.Draw(this, defender, at, scale, reach: touching ? hand : null);
        }

        var ball = time < leap
            ? new Vector2(3.6f, 2.0f).Lerp(new(0.75f, 2.45f), time / leap) + new Vector2(0, Mathf.Sin(time / leap * Mathf.Pi) * 0.5f)
            : Bounce(new(0.75f, 2.45f), new(id == "attacker-pulls" ? 3.5f : -2.6f, 0.6f), time - leap);
        DrawBall(at(ball), scale);
    }

    private void DrawStretch(Func<Vector2, Vector2> at, Vector2 cloth, Vector2 hand, float grip, Side side, float scale)
    {
        if (grip < 0.03f) return;
        Vector2[] outline = [at(cloth + new Vector2(0, 0.17f)), at(hand + new Vector2(0, 0.03f)), at(hand - new Vector2(0, 0.03f)), at(cloth - new Vector2(0, 0.17f))];
        DrawColoredPolygon(outline, Palette.Kit(side).Darkened(0.1f));
        DrawPolyline(outline, Palette.Ink, 0.03f * scale, true);
        DrawLine(at(cloth), at(hand), Palette.Ink with { A = 0.6f }, 0.015f * scale, true);
    }

    // ---------------------------------------------------------------- Bits and pieces

    private static Pose Keys(float time, params (float At, Pose Pose)[] keys)
    {
        for (var i = 1; i < keys.Length; i++)
            if (time < keys[i].At)
                return keys[i - 1].Pose.Towards(keys[i].Pose, Mathf.Max(0, time - keys[i - 1].At) / (keys[i].At - keys[i - 1].At));
        return keys[^1].Pose;
    }

    private static Vector2 Bounce(Vector2 from, Vector2 speed, float time)
    {
        var height = from.Y + speed.Y * time - 4.9f * time * time;
        return new(from.X + speed.X * time, height > 0.11f ? height : 0.11f + Mathf.Abs(Mathf.Sin(time * 6)) * 0.12f / (1 + time * 2));
    }

    private void DrawShadow(Func<Vector2, Vector2> at, float x, float scale)
    {
        DrawSetTransform(at(new(x, 0)), 0, new(1, 0.22f));
        this.DrawDisc(Vector2.Zero, 0.45f * scale, Palette.Ink with { A = 0.45f });
        DrawSetTransform(Vector2.Zero);
    }

    private void DrawBall(Vector2 centre, float scale)
    {
        this.DrawDisc(centre, 0.135f * scale, Palette.Ink);
        this.DrawDisc(centre, 0.11f * scale, Palette.Paper);
        this.DrawDisc(centre, 0.04f * scale, Palette.Ink);
    }

    private void DrawBurst(Vector2 centre, float scale, float age, bool big)
    {
        var reach = (big ? 0.62f : 0.36f) * scale;
        for (var i = 0; i < 12; i++)
        {
            var direction = Vector2.FromAngle(i * Mathf.Tau / 12 + 0.2f);
            var length = reach * (i % 2 == 0 ? 1 : 0.65f);
            DrawLine(centre + direction * length * (0.25f + 0.5f * age), centre + direction * length * (0.6f + 0.6f * age), Palette.Paper with { A = 1 - age }, 5, true);
        }
    }

    private void DrawVerdict(bool right)
    {
        if (_time < _length - 0.4f && _showingsLeft == 2) return;
        var (text, colour) = right ? ("CORRECT", Palette.Good) : ("WRONG", Palette.RedCard);
        DrawSetTransform(new(Size.X / 2, 70), -0.06f);
        DrawRect(new(-190, -46, 380, 84), Palette.Ink);
        DrawRect(new(-190, -46, 380, 84), colour, false, 6);
        DrawSetTransform(Vector2.Zero);
        DrawText(text, new(Size.X / 2, 66), 56, colour, -0.06f);
    }

    private void DrawText(string text, Vector2 centre, int size, Color colour, float angle = 0)
    {
        var font = ThemeDB.FallbackFont;
        var width = font.GetStringSize(text, HorizontalAlignment.Left, -1, size).X;
        DrawSetTransform(centre, angle);
        DrawString(font, new(-width / 2, size * 0.36f), text, HorizontalAlignment.Left, -1, size, colour);
        DrawSetTransform(Vector2.Zero);
    }
}
