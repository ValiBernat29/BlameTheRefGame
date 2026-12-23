using BlameTheRef.Rules;
using Xunit;
using static BlameTheRef.Rules.Tests.TestMatch;

namespace BlameTheRef.Rules.Tests;

/// <summary>What Authority, Heat, Nerve and Legs are good for.</summary>
public class StakesTests
{
    private static Match OpenPlay(int authority = 90, int heat = 20, int nerve = 10, int legs = 10, ulong seed = 1, string[]? tools = null)
    {
        var data = With(authority, heat, nerve);
        return new(data with { Match = data.Match with { Respect = Data.Match.Respect, Legs = Data.Match.Legs with { Start = legs } } },
            seed, tools, _ => HomeTackle(Card.None));
    }

    private static Match AtCorner(ulong seed = 1, int authority = 90, int nerve = 5) => new(Data with
    {
        Referee = Data.Referee with { Authority = authority },
        Match = Data.Match with { Moments = Enumerable.Repeat(Moment.Corner, 8).ToList(), Nerve = Data.Match.Nerve with { Start = nerve } },
    }, seed);

    // ---- Authority

    [Theory]
    [InlineData(60, 4)]
    [InlineData(59, 7)]
    public void Respected_referees_stir_up_less(int authority, int heat) =>
        Assert.Equal(heat, OpenPlay(authority).Decide(Foul).Effect.Heat);

    [Theory]
    [InlineData(30, 1)]
    [InlineData(29, 2)]
    public void Ignored_referees_pay_more_for_every_tool(int authority, int cost)
    {
        var match = OpenPlay(authority, tools: ["whistle-blast", "whistle-blast", "whistle-blast"]);
        Assert.Equal(cost, match.CostOf(Play("whistle-blast")));
        Assert.Equal(cost * 3 + 3, match.CostOf(BigCall("whistle-blast", "whistle-blast", "whistle-blast")));
        match.Decide(Foul, Play("whistle-blast"));
        Assert.Equal(Math.Min(10, 10 - cost + 1), match.Nerve);
    }

    // ---- Heat

    [Theory]
    [InlineData(49, null)]
    [InlineData(50, 20)]
    [InlineData(70, 14)]
    [InlineData(99, 9)]
    public void The_hotter_it_is_the_less_time_there_is(int heat, int? seconds) =>
        Assert.Equal(seconds, OpenPlay(heat: heat).SecondsToDecide);

    [Fact]
    public void Running_out_of_time_is_playing_on_with_5_extra_Heat()
    {
        var (late, chosen) = (OpenPlay(), OpenPlay());
        Assert.Equal(chosen.Decide(new(Restart.PlayOn)).Effect + new Effect(0, 5), late.RunOutOfTime().Effect);
        while (!late.IsOver) late.Decide(new(Restart.PlayOn));
        Assert.Equal(new[] { true, false }, late.Report.Calls.Take(2).Select(c => c.TooSlow));
        Assert.Equal(Restart.PlayOn, late.Report.Calls[0].Decision.Restart);
    }

    // ---- Nerve

    [Fact]
    public void A_word_costs_2_Nerve_takes_6_Heat_and_moves_the_trouble_elsewhere()
    {
        for (ulong seed = 0; seed < 400; seed++)
        {
            var match = AtCorner(seed);
            var pair = (int)(seed % (ulong)match.Scene.Pairs.Count);
            match.Warn(pair);
            Assert.Equal((3, 44), (match.Nerve, match.Heat));
            Assert.NotNull(match.WhyNotWarn((pair + 1) % match.Scene.Pairs.Count)); // One per kick.
            match.StandAt(new(match.Scene.RefereeStart, new(0, 6)));
            var trouble = match.Scene.PairOf(match.Current!.Attacker);
            Assert.True(trouble >= 0 && trouble != pair);
            Assert.Equal(trouble, match.Scene.PairOf(match.Current.Defender));
        }
    }

    [Fact]
    public void Words_need_Nerve_and_somebody_who_listens()
    {
        Assert.Null(AtCorner().WhyNotWarn(0));
        Assert.NotNull(AtCorner(nerve: 1).WhyNotWarn(0));
        Assert.NotNull(AtCorner(authority: 29).WhyNotWarn(0));
        Assert.NotNull(OpenPlay().WhyNotWarn(0));
    }

    [Fact]
    public void Looking_again_costs_1_Nerve_and_only_helps_when_it_was_seen_from_afar()
    {
        var levels = new HashSet<SightLevel>();
        for (ulong seed = 0; seed < 100; seed++)
        {
            var match = OpenPlay(seed: seed);
            levels.Add(match.SightLevel);
            Assert.Equal(match.SightLevel == SightLevel.Seen, match.WhyNotLookAgain() is null);
            if (match.SightLevel != SightLevel.Seen) continue;
            match.LookAgain();
            Assert.Equal(9, match.Nerve);
            Assert.NotNull(match.WhyNotLookAgain());
            Assert.NotNull(OpenPlay(seed: seed, nerve: 0).WhyNotLookAgain());
        }
        Assert.Equal(3, levels.Count);
    }

    // ---- Legs

    [Fact]
    public void A_sprint_costs_3_Legs_and_nearly_always_gives_a_sharp_view()
    {
        int before = 0, after = 0;
        for (ulong seed = 0; seed < 1000; seed++)
        {
            var match = OpenPlay(seed: seed);
            if (match.SightLevel == SightLevel.Sharp) before++;
            Assert.Equal(match.Sprint(), match.SightLevel);
            if (match.SightLevel == SightLevel.Sharp) after++;
            Assert.Equal(7, match.Legs);
            Assert.Equal(5, match.Stance!.Position.Length, 6);
            Assert.NotNull(match.WhyNotSprint());
        }
        Assert.InRange(before, 100, 600);
        Assert.InRange(after, 950, 1000);
    }

    [Fact]
    public void There_is_no_sprinting_without_Legs_at_a_corner_or_after_the_event()
    {
        Assert.NotNull(OpenPlay(legs: 2).WhyNotSprint());
        Assert.NotNull(AtCorner().WhyNotSprint());
        var match = OpenPlay();
        match.AskLinesman();
        Assert.NotNull(match.WhyNotSprint());
    }

    // ---- No leaks

    [Fact]
    public void None_of_it_depends_on_the_truth()
    {
        foreach (var kind in Enum.GetValues<IncidentKind>())
            for (ulong seed = 0; seed < 100; seed++)
            {
                string Play(Truth truth, Moment moment)
                {
                    var match = new Match(Data with { Match = Data.Match with { Moments = Enumerable.Repeat(moment, 8).ToList() } }, seed, null,
                        _ => new(new(kind, Side.Home, moment == Moment.Corner), truth, Sugden, Kettle));
                    var told = new List<object?> { match.WhyNotSprint(), match.WhyNotWarn(0), match.SecondsToDecide };
                    if (match.Phase == Phase.Positioning)
                    {
                        match.Warn(0);
                        match.StandAt(new(match.Scene.RefereeStart, new(0, 6)));
                    }
                    else told.Add(match.Sprint());
                    told.AddRange([match.SightLevel, match.WhyNotLookAgain(), match.WhyNotAskLinesman(), match.Current!.Attacker, match.Current.Situation, match.Heat, match.Nerve, match.Legs]);
                    told.Add(match.RunOutOfTime());
                    return string.Join("|", told);
                }
                foreach (var moment in new[] { Moment.OpenPlay, Moment.Corner })
                    Assert.Single(Data.Incidents.TruthsFor(kind).Select(t => Play(t.Truth, moment)).Distinct());
            }
    }
}
