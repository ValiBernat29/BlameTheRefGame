using BlameTheRef.Rules;
using Xunit;
using static BlameTheRef.Rules.Card;
using static BlameTheRef.Rules.Restart;

namespace BlameTheRef.Rules.Tests;

public class ScoringTests
{
    private static double Score(Restart trueRestart, Card trueCard, Restart restart, Card card, bool advantageOn = false) =>
        Scoring.Score(
            new(new(IncidentKind.Challenge, Side.Home, InBox: false, advantageOn), new("test", IncidentKind.Challenge, trueRestart, trueCard),
                new("Attacker", Side.Home), new("Defender", Side.Away)),
            new(restart, card));

    [Theory]
    [InlineData(PlayOn, None, PlayOn, None, 1)]
    [InlineData(FoulByDefender, Yellow, FoulByDefender, Yellow, 1)]
    [InlineData(FoulByDefender, Yellow, FoulByDefender, None, 0.5)]
    [InlineData(FoulByDefender, Yellow, FoulByDefender, Red, 0.5)]
    [InlineData(FoulByDefender, None, FoulByDefender, Yellow, 0.5)]
    [InlineData(FoulByDefender, Red, FoulByDefender, None, 0)]
    [InlineData(FoulByDefender, None, FoulByDefender, Red, 0)]
    [InlineData(FoulByAttacker, Yellow, FoulByDefender, Yellow, 0)]
    [InlineData(FoulByDefender, None, PlayOn, None, 0)]
    [InlineData(PlayOn, None, FoulByDefender, None, 0)]
    public void Right_half_right_and_wrong(Restart trueRestart, Card trueCard, Restart restart, Card card, double expected) =>
        Assert.Equal(expected, Score(trueRestart, trueCard, restart, card));

    [Theory]
    [InlineData(FoulByDefender, None, true, 1)]
    [InlineData(FoulByDefender, Yellow, true, 0.5)]
    [InlineData(FoulByDefender, None, false, 0)]
    [InlineData(PlayOn, None, true, 0)]
    [InlineData(FoulByAttacker, None, true, 0)]
    public void Advantage_needs_a_foul_and_an_advantage(Restart trueRestart, Card trueCard, bool advantageOn, double expected) =>
        Assert.Equal(expected, Score(trueRestart, trueCard, Advantage, None, advantageOn));

    [Fact]
    public void Stopping_play_for_a_foul_is_right_even_with_an_advantage_on() =>
        Assert.Equal(1, Score(FoulByDefender, Yellow, FoulByDefender, Yellow, advantageOn: true));
}
