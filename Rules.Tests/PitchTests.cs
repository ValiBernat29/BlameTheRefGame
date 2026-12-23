using BlameTheRef.Rules;
using Xunit;

namespace BlameTheRef.Rules.Tests;

/// <summary>Where on the pitch things happen, and how far away the linesman is.</summary>
public class PitchTests
{
    private static readonly GameData Data = GameData.LoadDefault();

    private static IEnumerable<(Incident Incident, Scene Scene)> OpenPlay(int count)
    {
        var rng = new Rng(8);
        var players = Data.Teams.AtKickOff().ToList();
        for (var i = 0; i < count; i++)
        {
            var incident = Data.Incidents.Create(rng, new(Moment.OpenPlay, 40, players), 2);
            yield return (incident, Data.Scenes.Create(rng, Moment.OpenPlay, incident, players, Data.Teams, 0));
        }
    }

    [Fact]
    public void Open_play_uses_the_whole_pitch()
    {
        var spots = OpenPlay(5000).Select(p => p.Incident.Situation.Where).ToList();
        double Percent(Func<Spot, bool> test) => 100.0 * spots.Count(test) / spots.Count;
        Assert.InRange(Percent(s => s.Y < 35), 35, 60); // The attacking third.
        Assert.InRange(Percent(s => s.Y is >= 35 and < 70), 25, 45);
        Assert.InRange(Percent(s => s.Y >= 70), 8, 20);
        Assert.InRange(Percent(s => s.X < -20), 10, 25); // Both wings.
        Assert.InRange(Percent(s => s.X > 20), 10, 25);
        Assert.InRange(Percent(s => Math.Abs(s.X) < 10), 20, 50);
    }

    [Fact]
    public void What_you_see_matches_what_the_Laws_are_told()
    {
        foreach (var (incident, scene) in OpenPlay(3000))
        {
            var (attacker, defender) = (scene.Bodies[0], scene.Bodies[1]);
            Assert.Equal((incident.Attacker, incident.Defender), (attacker.Player, defender.Player));
            Assert.Equal(Data.Scenes.PairGap, attacker.Spot.DistanceTo(defender.Spot), 6);
            Assert.InRange(((attacker.Spot + defender.Spot) * 0.5).DistanceTo(incident.Situation.Where), 0, 0.001);
            // Exactly the covering defenders are nearer to the goal than the incident is.
            var goalwards = incident.Situation.Where * (-1 / incident.Situation.Where.Length);
            double Ahead(Spot s) => (s - incident.Situation.Where).X * goalwards.X + (s - incident.Situation.Where).Y * goalwards.Y;
            var ahead = scene.Bodies.Skip(2).Count(b => b.Player.Side == incident.Defender.Side && Ahead(b.Spot) > 0.9);
            Assert.InRange(ahead, incident.Situation.Covering - 1, incident.Situation.Covering + 1);
            if (incident.Situation.Attack == Attack.ObviousChance) Assert.Equal(0, ahead);
            Assert.All(scene.Spots.Append(scene.RefereeStart), s => Assert.True(Math.Abs(s.X) <= 34 && s.Y is >= 0 and <= 105));
            Assert.Equal(scene.Bodies.Count, scene.Bodies.Select(b => b.Player).Distinct().Count());
            Assert.InRange(scene.Bodies.Count, 2, 11);
        }
    }

    [Fact]
    public void Linesmen_keep_to_their_touchlines_and_halves()
    {
        foreach (var (incident, scene) in OpenPlay(2000))
        {
            var near = incident.Situation.Where.Y <= 52.5;
            Assert.Equal(near ? 35 : -35, scene.Linesman.X);
            Assert.InRange(scene.Linesman.Y, near ? 0 : 52.5, near ? 52.5 : 105);
        }
    }

    [Theory]
    [InlineData(5, 90)]
    [InlineData(8, 90)]
    [InlineData(18, 73)]
    [InlineData(28, 56)]
    [InlineData(38, 39)]
    [InlineData(60, 30)]
    public void The_further_away_the_linesman_is_the_less_he_knows(double metres, double percent) =>
        Assert.Equal(percent, Data.Match.Linesman.RightPercentAt(metres), 6);

    [Theory]
    [InlineData(32, 20, 90)] // Right in front of him.
    [InlineData(12, 20, 65)]
    [InlineData(-30, 20, 30)] // On the far wing.
    public void The_linesman_is_as_good_as_he_says(double x, double y, double about)
    {
        var tackle = TestMatch.HomeTackle(Card.Yellow);
        var incident = tackle with { Situation = tackle.Situation with { Where = new(x, y) } };
        int right = 0, matches = 4000;
        double promised = 0;
        for (ulong seed = 0; seed < (ulong)matches; seed++)
        {
            var match = new Match(TestMatch.With(), seed, null, _ => incident);
            promised = Math.Max(promised, match.LinesmanPercent);
            var says = match.AskLinesman();
            Assert.Equal(says, match.AskLinesman()); // He doesn't change his mind.
            Assert.Equal(match.LinesmanMetres <= 20, says.Card is not null); // From far away he can't say how bad it was.
            if (says == new Advice(Restart.FoulByDefender, says.Card is null ? null : Card.Yellow)) right++;
        }
        Assert.InRange(promised, about - 8, about + 8);
        Assert.InRange(100.0 * right / matches, promised - 9, promised + 3);
    }

    [Theory]
    [InlineData(46, 5, Restart.FoulByDefender, Moment.FreeKick)]
    [InlineData(60, 5, Restart.FoulByDefender, Moment.Corner)] // Too far out: they just pass it sideways.
    [InlineData(60, 5, Restart.FoulByAttacker, Moment.FreeKick)] // But the other side is 45 m from the other goal.
    public void Free_kicks_are_taken_where_the_foul_was(double y, double x, Restart restart, Moment next)
    {
        var tackle = TestMatch.HomeTackle(Card.None);
        var data = Data with { Match = Data.Match with { Moments = Enumerable.Range(0, 8).Select(i => i % 2 == 0 ? Moment.OpenPlay : Moment.Corner).ToList() } };
        var match = new Match(data, 1, null, _ => tackle with { Situation = tackle.Situation with { Where = new(x, Math.Min(y, 104)) } });
        match.Decide(new(restart));
        Assert.Equal(next, match.Scene.Moment);
        if (next != Moment.FreeKick) return;
        Assert.Equal(restart == Restart.FoulByDefender ? x : -x, match.Scene.FreeKick!.Ball.X);
        Assert.Equal(40, match.Scene.FreeKick.Ball.Y); // As near as they are allowed to put it down.
    }

    [Fact]
    public void Leaning_on_one_side_costs_more_every_time()
    {
        var data = TestMatch.With(authority: 90, heat: 0) with { Match = TestMatch.With(authority: 90, heat: 0).Match with { Lean = Data.Match.Lean, StartingHeat = 0 } };
        var match = new Match(data, 1, null, _ => TestMatch.HomeTackle(Card.None));
        var costs = new List<Effect>();
        for (var i = 0; i < 6; i++)
        {
            costs.Add(match.LeanCost(Side.Home));
            var plain = data.Calls.EffectOf(match.Current!.Situation, TestMatch.Foul, match.Heat);
            Assert.Equal(plain + costs[^1], match.Decide(TestMatch.Foul).Effect);
        }
        Assert.Equal([new(0, 0), new(0, 0), new(-3, 4), new(-6, 8), new(-9, 12), new(-9, 12)], costs);
        Assert.Equal((Side.Home, 6), match.Leaning);
        match.Decide(new(Restart.PlayOn)); // Against Kettle's side for once, and all is forgiven.
        Assert.Equal(default, match.LeanCost(Side.Home));
    }
}
