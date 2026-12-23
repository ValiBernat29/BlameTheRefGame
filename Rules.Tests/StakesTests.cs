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
    [InlineData(70, 4)]
    [InlineData(69, 7)]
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
            Assert.Equal((3, 39), (match.Nerve, match.Heat));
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
    public void Looking_again_costs_1_Nerve_and_needs_something_to_remember()
    {
        var levels = new HashSet<SightLevel>();
        for (ulong seed = 0; seed < 100; seed++)
        {
            var match = OpenPlay(seed: seed);
            levels.Add(match.SightLevel);
            Assert.Equal(match.SightLevel != SightLevel.Unseen, match.WhyNotLookAgain() is null);
            if (match.SightLevel == SightLevel.Unseen) continue;
            match.LookAgain();
            Assert.Equal(9, match.Nerve);
            Assert.NotNull(match.WhyNotLookAgain());
            Assert.NotNull(OpenPlay(seed: seed, nerve: 0).WhyNotLookAgain());
        }
        Assert.Equal(3, levels.Count);
    }

    // ---- Half-time

    private static Match AtHalfTime()
    {
        var data = With(authority: 50, heat: 40, nerve: 3);
        var match = new Match(data with { Match = data.Match with { HalfTime = Data.Match.HalfTime } }, 1, null, _ => HomeTackle(Card.None));
        for (var i = 0; i < 4; i++) match.Decide(new(Restart.PlayOn));
        return match;
    }

    [Theory]
    [InlineData("captains", 0, -14, 0)]
    [InlineData("tunnel", 8, 0, 0)]
    [InlineData("tea", 0, 0, 4)]
    public void Half_time_gives_one_thing_back(string talk, int authority, int heat, int nerve)
    {
        var match = AtHalfTime();
        Assert.Equal((Phase.HalfTime, false), (match.Phase, match.IsOver));
        Assert.Null(match.Current);
        var before = (match.Authority, match.Heat, match.Nerve);
        match.SpendHalfTime(talk);
        Assert.Equal((before.Authority + authority, Math.Max(0, before.Heat + heat), Math.Min(10, before.Nerve + nerve)), (match.Authority, match.Heat, match.Nerve));
        Assert.Equal((Phase.Deciding, 4), (match.Phase, match.CallsMade));
        Assert.Throws<InvalidOperationException>(() => match.SpendHalfTime(talk)); // Only once.
        for (var i = 0; i < 4; i++) match.Decide(new(Restart.PlayOn));
        Assert.True(match.IsOver);
    }

    // ---- Control

    /// <summary>
    /// Until the referee leans on one side, there is always a call that wins Authority or cools the match, and one that does
    /// the opposite. Leaning takes that away, but a call the other way is never made dearer by it, and gives it back.
    /// </summary>
    [Fact]
    public void Every_incident_can_be_steered_both_ways()
    {
        for (ulong seed = 0; seed < 300; seed++)
        {
            var match = new Match(Data, seed);
            while (!match.IsOver)
            {
                if (match.Phase == Phase.HalfTime) match.SpendHalfTime("tea");
                if (match.Phase == Phase.Positioning) match.StandAt(new(match.Scene.RefereeStart, new(0, 6)));
                var effects = Data.Calls.DecisionsFor(match.Current!.Situation).Select(d => match.Preview(d, Delivery.Plain).IfRight).ToList();
                Assert.False(match.LeanCost(Side.Home) != default && match.LeanCost(Side.Away) != default);
                if (match.LeanCost(Side.Home) == default && match.LeanCost(Side.Away) == default)
                {
                    Assert.Contains(effects, e => e.Authority > 0);
                    Assert.Contains(effects, e => e.Heat <= 0);
                }
                Assert.Contains(effects, e => e.Authority < 0);
                Assert.Contains(effects, e => e.Heat >= 10);
                match.Decide(new(Restart.PlayOn));
            }
        }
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
                        _ => new(new(kind, Side.Home, moment == Moment.Corner) { Where = Midfield }, truth, Sugden, Kettle));
                    var told = new List<object?> { match.WhyNotWarn(0), match.SecondsToDecide };
                    if (match.Phase == Phase.Positioning)
                    {
                        match.Warn(0);
                        match.StandAt(new(match.Scene.RefereeStart, new(0, 6)));
                    }
                    told.AddRange([match.SightLevel, match.WhyNotLookAgain(), match.WhyNotAskLinesman(), match.Current!.Attacker, match.Current.Situation, match.Heat, match.Nerve, match.Legs]);
                    told.Add(match.RunOutOfTime());
                    return string.Join("|", told);
                }
                foreach (var moment in new[] { Moment.OpenPlay, Moment.Corner })
                    Assert.Single(Data.Incidents.TruthsFor(kind).Select(t => Play(t.In(new(kind, Side.Home, moment == Moment.Corner)), moment)).Distinct());
            }
    }
}
