namespace BlameTheRef.Game;

/// <summary>
/// The pitch from above. What is bright and who is solid comes straight from the rules' Sight;
/// nothing is worked out here. At a corner it also lets the player choose where to stand.
/// </summary>
internal sealed partial class PitchView : Control
{
    private readonly Match _match;
    private readonly Scene _scene;
    private readonly int _heat;
    private readonly bool _big;
    private Stance? _stance;
    private Spot _hover;
    private Spot? _picked;
    private float _kick = -1;
    private Vector2 _kickTarget;

    /// <summary>Raised when the player has chosen a spot and a direction.</summary>
    public event Action<Stance>? Chosen;
    private event Action? KickLanded;

    /// <param name="stance">Where the referee stands, or null to let the player choose.</param>
    public PitchView(Match match, Scene scene, Stance? stance, int heat, bool big)
    {
        (_match, _scene, _stance, _heat, _big) = (match, scene, stance, heat, big);
        _hover = scene.RefereeStart;
        ClipContents = true;
    }

    private bool Choosing => _stance is null;
    private float Scale_ => _scene.Moment == Moment.Corner ? Size.Y / 34f : Size.Y / 36f;

    private Vector2 At(Spot spot) => _scene.Moment == Moment.Corner
        ? new(Size.X / 2 + (float)spot.X * Scale_, (float)(spot.Y + 2.4) * Scale_)
        : new Vector2(Size.X / 2, Size.Y / 2) + (spot - OpenPlayCentre).Px() * Scale_;

    /// <summary>In open play the picture sits between the referee and the incident.</summary>
    private Spot OpenPlayCentre => _scene.RefereeStart * 0.45;

    private Spot SpotAt(Vector2 pixel) => new((pixel.X - Size.X / 2) / Scale_, pixel.Y / Scale_ - 2.4);

    /// <summary>Where on the screen a spot on the pitch is.</summary>
    public Vector2 PixelOf(Spot spot) => GlobalPosition + At(spot);

    private void PointAt(Spot spot)
    {
        _hover = spot;
        QueueRedraw();
    }

    /// <summary>The first press picks the spot, the second the direction.</summary>
    private void Press()
    {
        if (!Choosing) return;
        if (_picked is null)
        {
            if (_match.WhyNotStandAt(_hover) is null) _picked = _hover;
        }
        else if (_picked.Value.DistanceTo(_hover) > 0.5)
        {
            _stance = new(_picked.Value, _hover);
            Chosen?.Invoke(_stance);
        }
        QueueRedraw();
    }

    /// <summary>Swings the corner in, then calls back.</summary>
    public void TakeKick(Spot target, Action landed)
    {
        _kickTarget = At(target);
        _kick = 0;
        KickLanded = landed;
    }

    public override void _GuiInput(InputEvent input)
    {
        if (!Choosing) return;
        if (input is InputEventMouseMotion motion) PointAt(SpotAt(motion.Position));
        if (input is InputEventMouseButton { Pressed: true } click)
        {
            _hover = SpotAt(click.Position);
            if (click.ButtonIndex == MouseButton.Left) Press();
            if (click.ButtonIndex == MouseButton.Right) _picked = null;
            QueueRedraw();
        }
    }

    public override void _Process(double delta)
    {
        if (_kick < 0) return;
        _kick += (float)delta;
        QueueRedraw();
        if (_kick < 1.0f) return;
        _kick = -1;
        KickLanded?.Invoke();
    }

    public override void _Draw()
    {
        var stance = _stance ?? Preview();
        DrawRect(new(Vector2.Zero, Size), Palette.Unseen(_heat));
        for (var x = 0; x < 16; x += 2)
            DrawRect(new(x * Size.X / 16, 0, Size.X / 16, Size.Y), Palette.Unseen(_heat).Lightened(0.03f));

        var blocked = Choosing && _picked is null && _match.WhyNotStandAt(_hover) is not null;
        DrawCone(stance, blocked);
        if (_scene.Moment == Moment.Corner) DrawBox();
        else DrawArc(At(new(0, 0)), 1.6f * Scale_, 0, Mathf.Tau, 48, Palette.Paper with { A = 0.6f }, 2, true);

        var seen = _match.Sight.BodiesSeen(stance, _scene.Spots);
        for (var i = 0; i < _scene.Bodies.Count; i++) DrawPlayer(_scene.Bodies[i], seen[i]);
        if (_big)
        {
            Rect2? last = null;
            foreach (var body in _scene.Bodies.Where(b => b.Tell is not null).OrderByDescending(b => b.Spot.Y)) last = DrawTell(body, last);
        }

        if (Choosing) DrawPath();
        DrawReferee(At(stance.Position));
        if (Choosing) DrawHint(blocked);
        if (_kick >= 0) DrawKick();
        DrawRect(new(Vector2.Zero, Size), Palette.Ink, false, 6);
    }

    private Stance Preview()
    {
        if (_picked is { } picked)
            return new(picked, picked.DistanceTo(_hover) > 0.5 ? _hover : new(0, 6));
        return new(_hover, _hover.DistanceTo(new(0, 6)) > 0.5 ? new(0, 6) : new(0, 0));
    }

    private void DrawCone(Stance stance, bool blocked)
    {
        var area = _match.Sight.AreaInView(stance, _scene.Spots, 240).Select(At).ToArray();
        var bright = blocked ? Palette.Unseen(_heat).Lightened(0.12f) : Palette.Seen(_heat);
        for (var i = 1; i + 1 < area.Length; i++)
        {
            if (area[0].DistanceTo(area[i]) < 1 || Mathf.Abs((area[i] - area[0]).Cross(area[i + 1] - area[0])) < 0.5f) continue;
            DrawPrimitive([area[0], area[i], area[i + 1]], [bright, bright, bright], []);
        }
        if (blocked) return;
        DrawDashedLine(area[0], area[1], Palette.Yellow, 4, 16);
        DrawDashedLine(area[0], area[^1], Palette.Yellow, 4, 16);
    }

    private void DrawBox()
    {
        var chalk = Palette.Paper with { A = 0.75f };
        void Line(double x1, double y1, double x2, double y2, float width = 3) => DrawLine(At(new(x1, y1)), At(new(x2, y2)), chalk, width, true);
        Line(-60, 0, 60, 0);
        Line(-20.15, 0, -20.15, 16.5); Line(20.15, 0, 20.15, 16.5); Line(-20.15, 16.5, 20.15, 16.5);
        Line(-9.16, 0, -9.16, 5.5); Line(9.16, 0, 9.16, 5.5); Line(-9.16, 5.5, 9.16, 5.5);
        DrawArc(At(new(0, 11)), 9.15f * Scale_, 0.925f, Mathf.Pi - 0.925f, 40, chalk, 3, true);
        this.DrawDisc(At(new(0, 11)), 4, chalk);
        // The goal.
        var goal = new Rect2(At(new(-3.66, -1.9)), new(7.32f * Scale_, 1.9f * Scale_));
        for (var i = 0; i <= 18; i++)
            DrawLine(goal.Position + new Vector2(i * goal.Size.X / 18, 0), goal.Position + new Vector2(i * goal.Size.X / 18, goal.Size.Y), chalk with { A = 0.3f }, 1);
        DrawRect(goal, Palette.Paper, false, 4);
        // The corner taker, waiting by the edge of the picture.
        var taker = CornerSpot();
        this.DrawDisc(taker, 10, Palette.Ink);
        this.DrawDisc(taker, 8, Palette.Kit(_scene.Attackers));
        this.DrawDisc(taker + new Vector2(_scene.CornerFromLeft ? 14 : -14, 6), 5, Palette.Paper);
    }

    private Vector2 CornerSpot() => new(_scene.CornerFromLeft ? 26 : Size.X - 26, At(new(0, 0.6)).Y);

    private void DrawPlayer(Body body, bool seen)
    {
        var centre = At(body.Spot);
        var radius = _big ? 10f : 7f;
        if (seen)
        {
            this.DrawDisc(centre, radius + 3, Palette.Paper);
            this.DrawDisc(centre, radius + 1, Palette.Ink);
            this.DrawDisc(centre, radius - 1, Palette.Kit(body.Player.Side));
        }
        else
        {
            for (var i = 0; i < 10; i++)
                this.DrawDisc(centre + Vector2.FromAngle(i * Mathf.Tau / 10) * radius, 1.8f, Palette.Paper with { A = 0.8f });
            this.DrawDisc(centre, radius * 0.45f, Palette.Kit(body.Player.Side) with { A = 0.6f });
        }
        if (!_big) return;
        var font = ThemeDB.FallbackFont;
        var width = font.GetStringSize(body.Player.Name, HorizontalAlignment.Left, -1, 12).X;
        // Names go on the side away from the nearest player, so a pair's don't overlap.
        var nearest = _scene.Bodies.Where(b => b != body).MinBy(b => b.Spot.DistanceTo(body.Spot))!;
        var away = (centre - At(nearest.Spot)).Normalized();
        var place = centre + (Mathf.Abs(away.X) > 0.5f
            ? new Vector2(away.X > 0 ? 16 : -16 - width, 5 + away.Y * 8)
            : new Vector2(-width / 2, away.Y > 0 ? 26 : -16));
        DrawStringOutline(font, place, body.Player.Name, HorizontalAlignment.Left, -1, 12, 5, Palette.Ink);
        DrawString(font, place, body.Player.Name, HorizontalAlignment.Left, -1, 12, Palette.Paper with { A = seen ? 1 : 0.6f });
    }

    private Rect2 DrawTell(Body body, Rect2? avoid)
    {
        var font = ThemeDB.FallbackFont;
        var text = body.Tell!;
        var width = font.GetStringSize(text, HorizontalAlignment.Left, -1, 13).X + 16;
        var centre = At(body.Spot) + new Vector2(0, -56);
        var box = new Rect2(centre.X - width / 2, centre.Y - 12, width, 22);
        if (avoid is { } other && box.Grow(4).Intersects(other)) box.Position = new(box.Position.X, other.Position.Y - 28);
        DrawLine(At(body.Spot) + new Vector2(0, -14), new(centre.X, box.End.Y), Palette.Paper, 2);
        DrawRect(box, Palette.Paper);
        DrawString(font, new(box.Position.X + 8, box.Position.Y + 16), text, HorizontalAlignment.Left, -1, 13, Palette.Ink);
        return box;
    }

    private void DrawReferee(Vector2 centre)
    {
        var radius = _big ? 12f : 9f;
        this.DrawDisc(centre, radius + 3, Palette.Yellow);
        this.DrawDisc(centre, radius, Palette.Ink);
        this.DrawDisc(centre, radius * 0.5f, new("#b9b4c2")); // Brenda's hair.
    }

    private void DrawPath()
    {
        var from = At(_scene.RefereeStart);
        var to = At(_picked ?? _hover);
        DrawArc(from, 14, 0, Mathf.Tau, 24, Palette.Yellow with { A = 0.6f }, 2, true);
        if (from.DistanceTo(to) > 20) DrawDashedLine(from, to, Palette.Yellow with { A = 0.6f }, 2, 8);
    }

    private void DrawHint(bool blocked)
    {
        var legs = _match.LegsTo(_picked ?? _hover);
        var text = blocked ? _match.WhyNotStandAt(_hover)!
            : _picked is null ? $"{(legs == 0 ? "Free" : legs == 1 ? "1 Leg" : $"{legs} Legs")}: click to stand here"
            : "Now click where to look (right-click to change your mind)";
        var font = ThemeDB.FallbackFont;
        var width = font.GetStringSize(text, HorizontalAlignment.Left, -1, 16).X + 20;
        var corner = At(_picked ?? _hover) + new Vector2(20, 18);
        corner = new(Mathf.Clamp(corner.X, 8, Size.X - width - 8), Mathf.Clamp(corner.Y, 8, Size.Y - 40));
        DrawRect(new(corner, new(width, 28)), Palette.Ink);
        DrawString(font, corner + new Vector2(10, 20), text, HorizontalAlignment.Left, -1, 16, blocked ? Palette.Bad : Palette.Yellow);
    }

    private void DrawKick()
    {
        var from = CornerSpot();
        var flat = from.Lerp(_kickTarget, _kick);
        var height = Mathf.Sin(_kick * Mathf.Pi) * 90;
        this.DrawDisc(flat, 6, Palette.Ink with { A = 0.4f });
        this.DrawDisc(flat - new Vector2(0, height), 10, Palette.Ink);
        this.DrawDisc(flat - new Vector2(0, height), 8, Palette.Paper);
    }
}
