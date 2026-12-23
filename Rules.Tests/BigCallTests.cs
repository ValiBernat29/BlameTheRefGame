using BlameTheRef.Rules;
using Xunit;
using static BlameTheRef.Rules.Tests.TestMatch;

namespace BlameTheRef.Rules.Tests;

/// <summary>
/// Sugden (home) deserves a red. Heat is 45, so the crowd is calm and nothing hits 0 or 100 by accident.
/// Sending him off costs 17 Authority and 30 Heat. Not sending him off (a yellow) costs 8 and 17.
/// </summary>
public class BigCallTests
{
    private static CallResult Make(bool right, params string[] tools) => MatchAfter(right, tools).Result;

    private static (Match Match, CallResult Result) MatchAfter(bool right, params string[] tools)
    {
        // Enough Authority and Nerve that only the effects under test matter.
        var data = With(authority: 500, heat: 45, nerve: 30);
        data = data with { Match = data.Match with { Nerve = data.Match.Nerve with { Max = 30 } } };
        var match = new Match(data, 1, tools, _ => HomeTackle(right ? Card.Red : Card.None));
        return (match, match.Decide(SendOff, BigCall(tools)));
    }

    /// <summary>What the call and the Big Call do together with three tools that change neither number.</summary>
    private static Effect Bare(bool right) => right
        ? new Effect(-17 + 15, 30 - 40)
        : new Effect(-17 - 40, 30);

    // Two tools that don't touch this call's Authority or Heat fill the hand.
    private static CallResult With2(bool right, string tool) => Make(right, tool, "i-saw-that", "zero-tolerance");

    [Fact]
    public void A_Big_Call_costs_3_more_Nerve_than_its_tools()
    {
        var match = Repeating(HomeTackle(Card.None), ["stern-lecture", "whistle-blast", "captains-word"], nerve: 7);
        Assert.NotNull(match.WhyNot(Foul, BigCall("stern-lecture", "whistle-blast", "captains-word"))); // 5 + 3.
        Assert.Null(match.WhyNot(Foul, Play("stern-lecture", "whistle-blast", "captains-word")));
        match = Repeating(HomeTackle(Card.None), ["stern-lecture", "whistle-blast", "captains-word"], nerve: 8);
        Assert.Null(match.WhyNot(Foul, BigCall("stern-lecture", "whistle-blast", "captains-word")));
    }

    [Fact]
    public void A_Big_Call_needs_the_whole_hand()
    {
        var match = Repeating(HomeTackle(Card.None), ["stern-lecture", "whistle-blast", "captains-word"]);
        Assert.NotNull(match.WhyNot(Foul, BigCall("stern-lecture", "whistle-blast")));
        match = Repeating(HomeTackle(Card.None), ["whistle-blast", "whistle-blast"]);
        Assert.NotNull(match.WhyNot(Foul, BigCall("whistle-blast", "whistle-blast")));
    }

    [Fact]
    public void There_is_one_Big_Call_per_match()
    {
        var (match, _) = MatchAfter(true, "whistle-blast", "whistle-blast", "whistle-blast");
        Assert.False(match.BigCallLeft);
        Assert.NotNull(match.WhyNot(SendOff, BigCall("whistle-blast", "whistle-blast", "whistle-blast")));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Right_gives_15_Authority_and_cools_40_and_wrong_costs_40_Authority(bool right)
    {
        var result = Make(right, "i-saw-that", "zero-tolerance", "take-the-register");
        Assert.Equal(Bare(right), result.Effect);
        Assert.Equal(right, result.Replay);
    }

    [Fact]
    public void A_half_right_Big_Call_is_wrong()
    {
        var match = Repeating(HomeTackle(Card.Yellow), ["whistle-blast", "whistle-blast", "i-saw-that"]);
        Assert.False(match.Decide(SendOff, BigCall("whistle-blast", "whistle-blast", "i-saw-that")).Replay);
    }

    [Fact]
    public void Nobody_argues_with_the_call_after_a_right_Big_Call()
    {
        var (match, _) = MatchAfter(true, "i-saw-that", "zero-tolerance", "take-the-register");
        Assert.Equal(0, match.Decide(Foul).Effect.Authority);
        Assert.NotEqual(0, match.Decide(Foul).Effect.Authority);

        (match, _) = MatchAfter(false, "i-saw-that", "zero-tolerance", "take-the-register");
        Assert.NotEqual(0, match.Decide(Foul).Effect.Authority);
    }

    [Fact]
    public void A_wrong_Big_Call_can_end_the_match()
    {
        var match = Repeating(HomeTackle(Card.None), ["whistle-blast", "whistle-blast", "whistle-blast"], authority: 60);
        Assert.True(match.Decide(SendOff, BigCall("whistle-blast", "whistle-blast", "whistle-blast")).Abandoned);
    }

    [Theory]
    [InlineData("captains-word", 0, -24, 0, 12)]
    [InlineData("quick-restart", 0, -20, 0, 10)]
    [InlineData("whistle-blast", 10, 0, -5, 0)]
    [InlineData("make-an-example", 0, -60, 0, 30)]
    [InlineData("stern-lecture", 0, 6, 0, 6)]
    [InlineData("whole-class", 0, -8, 0, 4)]
    public void Tools_double_when_right_and_backfire_when_wrong(
        string tool, int rightAuthority, int rightHeat, int wrongAuthority, int wrongHeat)
    {
        Assert.Equal(Bare(true) + new Effect(rightAuthority, rightHeat), With2(true, tool).Effect);
        Assert.Equal(Bare(false) + new Effect(wrongAuthority, wrongHeat), With2(false, tool).Effect);
    }

    [Fact]
    public void Stern_lecture_calms_two_players_when_right_and_winds_him_up_when_wrong()
    {
        // Pratt and the others each have less trouble in them than Sugden, so the first of them behaves too.
        var match = Repeating(HomeTackle(Card.None), ["stern-lecture", "i-saw-that", "zero-tolerance"]);
        match.Decide(Foul, BigCall("stern-lecture", "i-saw-that", "zero-tolerance"));
        Assert.Equal(["Pratt", "Sugden"], match.Players.Where(p => p.Mood == Mood.Behaving).Select(p => p.Player.Name));

        match = Repeating(HomeTackle(Card.Red), ["stern-lecture", "i-saw-that", "zero-tolerance"]);
        match.Decide(Foul, BigCall("stern-lecture", "i-saw-that", "zero-tolerance"));
        Assert.Equal(["Sugden"], match.Players.Where(p => p.Mood == Mood.WoundUp).Select(p => p.Player.Name));
    }

    [Theory]
    [InlineData(true, 7)]
    [InlineData(false, 1)]
    public void Take_the_register_draws_4_more_or_2_fewer(bool right, int handSize)
    {
        // The other tools are whistle blasts, so only the register changes the next hand.
        string[] tools = ["take-the-register", .. Enumerable.Repeat("whistle-blast", 9)];
        var match = new Match(With(authority: 500, nerve: 10), 1, tools, _ => HomeTackle(right ? Card.Yellow : Card.None));
        while (match.Hand.All(t => t.Id != "take-the-register")) match.Decide(Foul);
        match.Decide(Book, BigCall(match.Hand.Select(t => t.Id).ToArray()));
        Assert.Equal(handSize, match.Hand.Count);
    }

    [Theory]
    [InlineData(true, 10)]
    [InlineData(false, 4)]
    public void I_saw_that_pays_8_or_takes_4(bool right, int nerveAfter)
    {
        // 9 Nerve pays for the Big Call (3 + 3), leaving 3, then 1 back: 4.
        var match = Repeating(HomeTackle(right ? Card.None : Card.Red), ["i-saw-that", "whistle-blast", "whistle-blast"], authority: 500, nerve: 9);
        Assert.Equal(4, match.Decide(Foul, BigCall("i-saw-that", "whistle-blast", "whistle-blast")).Nerve);
        Assert.Equal(nerveAfter, match.Decide(Book).Nerve); // +2 +2, then +8 or -4.
    }

    [Theory]
    [InlineData(true, 7, 6)]
    [InlineData(false, 27, 3)]
    public void Zero_tolerance_lasts_6_incidents_or_doubles_card_Heat_for_3(bool right, int heatPerBooking, int incidents)
    {
        // A free kick and yellow is 7 Heat plus 10 for the card.
        var data = With(authority: 5000, heat: 0, nerve: 10);
        data = data with { Match = data.Match with { Flashpoint = data.Match.Flashpoint with { AtHeat = 10_000 } } };
        data = data with { Calls = data.Calls with { AngryCrowd = data.Calls.AngryCrowd with { FromHeat = 10_000 } } };
        var match = new Match(data, 1, ["zero-tolerance", "i-saw-that", "i-saw-that"], _ => HomeTackle(right ? Card.None : Card.Red));
        match.Decide(Foul, BigCall("zero-tolerance", "i-saw-that", "i-saw-that"));
        for (var i = 0; i < incidents; i++) Assert.Equal(heatPerBooking, match.Decide(Book).Effect.Heat);
        Assert.Equal(17, match.Decide(Book).Effect.Heat);
    }
}
