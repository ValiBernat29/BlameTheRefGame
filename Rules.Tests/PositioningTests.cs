using BlameTheRef.Rules;
using Xunit;
using static BlameTheRef.Rules.Tests.TestMatch;

namespace BlameTheRef.Rules.Tests;

public class PositioningTests
{
    private static Match AtCorner(ulong seed = 1, Incident? incident = null, int legs = 10) => new(
        Data with { Match = Data.Match with
        {
            Moments = Enumerable.Repeat(Moment.Corner, 8).ToList(),
            Legs = Data.Match.Legs with { Start = legs },
        } }, seed, null, incident is null ? null : _ => incident);

    private static readonly Incident ShirtPull = new(
        new(IncidentKind.ShirtPull, Side.Home, InBox: true),
        new("held-shirt", IncidentType.ShirtPull, Restart.FoulByDefender, Card.None), Sugden, Kettle);

    [Fact]
    public void Corners_let_you_choose_a_spot_before_anything_happens()
    {
        var match = AtCorner();
        Assert.Equal(Phase.Positioning, match.Phase);
        Assert.Null(match.Current);
        Assert.Throws<InvalidOperationException>(() => match.Decide(new(Restart.PlayOn)));
        match.StandAt(new(match.Scene.RefereeStart, new(0, 6)));
        Assert.NotNull(match.Current);
        Assert.NotNull(match.WhyNotStandAt(new(0, 20))); // Too late to move.
    }

    [Theory]
    [InlineData(5.9, 0)]
    [InlineData(6.1, 1)]
    [InlineData(11.9, 1)]
    [InlineData(12.1, 3)] // 2, and Brenda's extra one.
    [InlineData(18.1, 4)]
    public void Distance_costs_Legs(double metres, int legs)
    {
        var match = AtCorner();
        var start = match.Scene.RefereeStart;
        Assert.Equal(legs, match.LegsTo(start - new Spot(0, metres)));
    }

    [Fact]
    public void Moving_spends_Legs_and_half_time_gives_4_back()
    {
        var match = AtCorner();
        while (match.CallsMade < 3)
        {
            match.StandAt(new(match.Scene.RefereeStart, new(0, 6)));
            match.Decide(new(Restart.PlayOn));
        }
        var spot = new Spot(match.Scene.RefereeStart.X + (match.Scene.RefereeStart.X > 0 ? -13 : 13), match.Scene.RefereeStart.Y);
        match.StandAt(new(spot, new(0, 6)));
        Assert.Equal(7, match.Legs);
        match.Decide(new(Restart.PlayOn));
        Assert.Equal(10, match.Legs); // 11, but never above 10.
    }

    [Theory]
    [InlineData(0, 6)]
    [InlineData(1, 12)]
    [InlineData(2, 12)]
    [InlineData(3, 18)]
    [InlineData(10, 60)]
    public void Reach_is_where_the_Legs_run_out(int legs, double metres)
    {
        var match = AtCorner(legs: legs);
        Assert.Equal(metres, match.Reach);
        Spot At(double distance) => match.Scene.RefereeStart - new Spot(0, distance);
        Assert.True(match.LegsTo(At(metres - 0.01)) <= legs);
        Assert.True(match.LegsTo(At(metres + 0.01)) > legs);
    }

    [Fact]
    public void Some_places_are_out_of_reach()
    {
        var match = AtCorner(legs: 1);
        Assert.NotNull(match.WhyNotStandAt(new(0, 2)));
        Assert.NotNull(match.WhyNotStandAt(new(0, -1)));
        Assert.NotNull(match.WhyNotStandAt(new(35, 20)));
        Assert.Null(match.WhyNotStandAt(match.Scene.RefereeStart));
        Assert.NotNull(AtCorner(legs: 10).WhyNotStandAt(AtCorner(legs: 10).Scene.Bodies[0].Spot));
    }

    [Fact]
    public void Corners_are_set_up_properly()
    {
        for (ulong seed = 0; seed < 300; seed++)
        {
            var scene = AtCorner(seed).Scene;
            Assert.Equal(12, scene.Bodies.Count);
            Assert.Equal(12, scene.Bodies.Select(b => b.Player).Distinct().Count());
            Assert.Equal(2, scene.Bodies.Count(b => b.Tell is not null));
            Assert.Single(scene.Bodies, b => b.Player.Name is "Ogden" or "Pike"); // One goalkeeper.
        }
    }

    [Fact]
    public void Signs_and_habits_are_worth_reading()
    {
        int atSign = 0, atHabit = 0, matches = 4000;
        for (ulong seed = 0; seed < (ulong)matches; seed++)
        {
            var match = AtCorner(seed, ShirtPull); // Grimble Town attack, and they like the near post.
            var body = match.Scene.Bodies.Single(b => b.Player == Sugden);
            if (body.Tell is not null) atSign++;
            if (match.Scene.CornerFromLeft ? body.Spot.X < -3.5 : body.Spot.X > 3.5) atHabit++;
        }
        // Two of four pairs show a sign, so guessing would be right half the time.
        Assert.InRange(100.0 * atSign / matches, 65, 85);
        // The near post has 5 of the 16 places across the layouts.
        Assert.InRange(100.0 * atHabit / matches, 40, 60);
    }

    [Fact]
    public void Where_people_stand_gives_no_hint_of_the_truth()
    {
        for (ulong seed = 0; seed < 300; seed++)
        {
            string Setup(Truth truth) => string.Join(",", AtCorner(seed, ShirtPull with { Truth = truth }).Scene.Bodies);
            Assert.Single(Data.Incidents.TruthsFor(IncidentKind.ShirtPull).Select(t => Setup(t.Truth)).Distinct());
        }
    }

    [Fact]
    public void Tired_referees_are_further_from_open_play()
    {
        double Average(int spent)
        {
            var rng = new Rng(1);
            var players = Data.Teams.AtKickOff().ToList();
            return Enumerable.Range(0, 3000).Average(_ =>
                Data.Scenes.Create(rng, Moment.OpenPlay, HomeTackle(Card.None), players, Data.Teams, spent).RefereeStart.Length);
        }
        Assert.Equal(8, Average(10) - Average(0), tolerance: 0.5);
    }

    [Fact]
    public void A_sharp_view_saves_3_Authority()
    {
        var data = With() with { Sight = Data.Sight };
        var levels = new HashSet<SightLevel>();
        for (ulong seed = 0; seed < 100; seed++)
        {
            var match = new Match(data, seed, null, _ => HomeTackle(Card.None));
            var level = match.SightLevel;
            levels.Add(level);
            Assert.Equal(level == SightLevel.Sharp ? -2 : -5, match.Decide(Foul).Effect.Authority);
        }
        Assert.Equal(3, levels.Count);
    }

    [Fact]
    public void The_linesman_is_right_three_times_in_four_and_adds_3_Heat()
    {
        int right = 0, matches = 4000;
        for (ulong seed = 0; seed < (ulong)matches; seed++)
        {
            var match = new Match(With(), seed, null, _ => HomeTackle(Card.Yellow));
            var opinion = match.AskLinesman();
            Assert.Equal(opinion, match.AskLinesman()); // He doesn't change his mind.
            if (opinion == Book) right++;
            Assert.Equal(40, match.Heat);
            Assert.Equal(new Effect(-5, 10), match.Decide(Foul).Effect);
            Assert.Null(match.LinesmanSays);
        }
        Assert.Equal(75, 100.0 * right / matches, tolerance: 2.5);
    }

    [Fact]
    public void Quick_restart_is_too_quick_for_the_linesman()
    {
        var match = Repeating(HomeTackle(Card.None), ["quick-restart"]);
        Assert.Null(match.WhyNot(Foul, Play("quick-restart")));
        match.AskLinesman();
        Assert.NotNull(match.WhyNot(Foul, Play("quick-restart")));
    }

    [Theory]
    [InlineData(50, 0.65, Verdict.Respected)]
    [InlineData(50, 0.64, Verdict.PopularButWrong)]
    [InlineData(49, 0.65, Verdict.RightButHated)]
    [InlineData(49, 0.64, Verdict.OutOfYourDepth)]
    [InlineData(90, 0.39, Verdict.Failed)]
    [InlineData(90, 0.40, Verdict.PopularButWrong)]
    [InlineData(0, 1.0, Verdict.Abandoned)]
    public void Verdicts(int authority, double accuracy, Verdict verdict) =>
        Assert.Equal(verdict, FullTimeReport.VerdictFor(authority, accuracy, Data.Match.Ratings));

    [Fact]
    public void The_report_lists_every_call_and_only_at_full_time()
    {
        var match = new Match(Data, 5);
        Assert.Throws<InvalidOperationException>(() => match.Report);
        while (!match.IsOver)
        {
            RandomPlay.TakeSpot(match, new Rng(1));
            match.Decide(new(Restart.PlayOn));
        }
        Assert.Equal(8, match.Report.Calls.Count);
        Assert.Equal(match.Accuracy, match.Report.Calls.Average(c => c.Score));
    }

    [Fact]
    public void The_preview_is_exactly_what_happens()
    {
        var chooser = new Rng(9);
        for (ulong seed = 0; seed < 300; seed++)
        {
            var match = new Match(Data, seed, [.. Data.Referee.StartingTools, .. Data.Referee.Pool]);
            while (!match.IsOver)
            {
                RandomPlay.TakeSpot(match, chooser);
                if (chooser.Next(3) == 0) match.AskLinesman();
                var (decision, delivery) = RandomPlay.Pick(match, chooser);
                var (ifRight, ifWrong) = match.Preview(decision, delivery);
                var result = match.Decide(decision, delivery);
                if (result.Replay is null) Assert.Equal(ifRight, ifWrong);
                Assert.Equal(result.Replay == false ? ifWrong : ifRight, result.Effect);
            }
        }
    }
}
