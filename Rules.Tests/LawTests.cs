using BlameTheRef.Rules;
using Xunit;
using static BlameTheRef.Rules.Card;
using static BlameTheRef.Rules.Restart;

namespace BlameTheRef.Rules.Tests;

/// <summary>Typed in from the Laws of the Game 2026/27, page by page, not from the code or the data.</summary>
public class LawTests
{
    private static readonly GameData Data = GameData.LoadDefault();

    private static Truth Judge(string id, Attack attack = Attack.None, bool inBox = false, bool setPiece = false)
    {
        var odds = Data.Incidents.Truths.Single(t => t.Id == id);
        return odds.In(new(odds.Kind, Side.Home, inBox) { Attack = attack, SetPiece = setPiece });
    }

    [Theory]
    // p. 115: careless needs no card, reckless a caution, excessive force a sending-off.
    [InlineData("clean-tackle", PlayOn, None)]
    [InlineData("careless-tackle", FoulByDefender, None)]
    [InlineData("ball-then-man", FoulByDefender, Yellow)] // Playing the ball first is no excuse.
    [InlineData("reckless-tackle", FoulByDefender, Yellow)]
    [InlineData("violent-tackle", FoulByDefender, Red)]
    [InlineData("loose-elbow", FoulByDefender, Yellow)]
    [InlineData("swung-elbow", FoulByDefender, Red)]
    [InlineData("push", FoulByDefender, None)]
    // p. 122: simulation is a caution. Falling over isn't.
    [InlineData("dive", FoulByAttacker, Yellow)]
    [InlineData("running-dive", FoulByAttacker, Yellow)]
    [InlineData("stumble", PlayOn, None)]
    // p. 116: an arm that makes the body bigger, or goes to the ball. Neither is a card on its own.
    [InlineData("arm-tucked", PlayOn, None)]
    [InlineData("off-the-chest", PlayOn, None)]
    [InlineData("arm-out", FoulByDefender, None)]
    [InlineData("hand-to-ball", FoulByDefender, None)]
    [InlineData("attacker-handles", FoulByAttacker, None)]
    public void The_offence_on_its_own(string id, Restart restart, Card card) => Assert.Equal((restart, card), (Judge(id).Restart, Judge(id).Card));

    [Theory]
    // p. 122: stopping a promising attack is a caution...
    [InlineData("careless-tackle", Attack.Promising, false, Yellow)]
    [InlineData("push", Attack.Promising, false, Yellow)]
    [InlineData("pull-back", Attack.Promising, false, Yellow)]
    [InlineData("arm-out", Attack.Promising, false, Yellow)]
    [InlineData("hand-to-ball", Attack.Promising, false, Yellow)]
    // ...unless it is a penalty for an attempt to play the ball, or for a handball he didn't mean.
    [InlineData("careless-tackle", Attack.Promising, true, None)]
    [InlineData("arm-out", Attack.Promising, true, None)]
    [InlineData("push", Attack.Promising, true, Yellow)]
    [InlineData("pull-back", Attack.Promising, true, Yellow)]
    [InlineData("hand-to-ball", Attack.Promising, true, Yellow)]
    // p. 123: denying an obvious chance is a sending-off...
    [InlineData("careless-tackle", Attack.ObviousChance, false, Red)]
    [InlineData("clipped-heels", Attack.ObviousChance, false, Red)]
    [InlineData("arm-out", Attack.ObviousChance, false, Red)]
    // ...and p. 124: in the area it depends on whether he was playing the ball.
    [InlineData("careless-tackle", Attack.ObviousChance, true, Yellow)]
    [InlineData("clipped-heels", Attack.ObviousChance, true, Yellow)]
    [InlineData("arm-out", Attack.ObviousChance, true, Yellow)]
    [InlineData("push", Attack.ObviousChance, true, Red)]
    [InlineData("pull-back", Attack.ObviousChance, true, Red)]
    [InlineData("hand-to-ball", Attack.ObviousChance, true, Red)]
    // The worse of the two reasons counts.
    [InlineData("violent-tackle", Attack.Promising, true, Red)]
    [InlineData("reckless-tackle", Attack.ObviousChance, true, Yellow)]
    public void What_the_offence_stopped(string id, Attack attack, bool inBox, Card card) =>
        Assert.Equal((FoulByDefender, card), (Judge(id, attack, inBox).Restart, Judge(id, attack, inBox).Card));

    [Theory]
    // p. 230: holding at a corner or free kick, with the ball in play. The glossary: only if it impedes him.
    [InlineData("held-shirt", FoulByDefender, Yellow)]
    [InlineData("blatant-hold", FoulByDefender, Yellow)]
    [InlineData("attacker-pulls", FoulByAttacker, Yellow)]
    [InlineData("hand-on-shirt", PlayOn, None)]
    [InlineData("fair-tussle", PlayOn, None)]
    public void Holding_at_a_set_piece(string id, Restart restart, Card card) =>
        Assert.Equal((restart, card), (Judge(id, inBox: true, setPiece: true).Restart, Judge(id, inBox: true, setPiece: true).Card));

    [Theory]
    [InlineData("careless-tackle", Attack.None, None)]
    [InlineData("careless-tackle", Attack.Promising, None)] // p. 120: the attack went on, so nothing was stopped.
    [InlineData("careless-tackle", Attack.ObviousChance, Yellow)] // p. 120: a caution instead of a sending-off.
    [InlineData("reckless-tackle", Attack.Promising, Yellow)]
    [InlineData("violent-tackle", Attack.None, Red)]
    public void What_is_still_due_after_advantage(string id, Attack attack, Card card) => Assert.Equal(card, Judge(id, attack).AfterAdvantage);

    [Fact]
    public void Advantage_is_marked_by_what_is_still_due()
    {
        double Score(string id, Attack attack, Card card) => Scoring.Score(
            new(new(IncidentKind.Challenge, Side.Home, false, AdvantageOn: true) { Attack = attack }, Judge(id, attack), TestMatch.Sugden, TestMatch.Kettle), new(Advantage, card));
        Assert.Equal(1, Score("careless-tackle", Attack.Promising, None));
        Assert.Equal(0.5, Score("careless-tackle", Attack.Promising, Yellow));
        Assert.Equal(1, Score("careless-tackle", Attack.ObviousChance, Yellow));
        // p. 120: advantage is not for serious foul play.
        Assert.Equal(0.5, Score("violent-tackle", Attack.None, Red));
        Assert.Equal(0, Score("violent-tackle", Attack.None, Yellow));
        Assert.Equal(0, Score("clean-tackle", Attack.None, None));
    }

    [Theory]
    [InlineData(0, 20, 0, Attack.ObviousChance)]
    [InlineData(0, 20, 1, Attack.Promising)] // Somebody is covering.
    [InlineData(0, 40, 0, Attack.Promising)] // Too far out.
    [InlineData(25, 15, 0, Attack.Promising)] // Out on the wing.
    [InlineData(0, 20, 3, Attack.None)]
    [InlineData(0, 60, 1, Attack.None)]
    public void Reading_an_attack(double x, double y, int covering, Attack attack) => Assert.Equal(attack, Data.Incidents.Attack.Of(new(x, y), covering));

    /// <summary>The same facts in the same place always deserve the same call, and there are always reasons to show.</summary>
    [Fact]
    public void Every_call_follows_from_the_facts()
    {
        var rng = new Rng(4);
        var players = Data.Teams.AtKickOff().ToList();
        var verdicts = new Dictionary<string, (Restart, Card)>();
        foreach (var moment in Enum.GetValues<Moment>())
            for (var i = 0; i < 20_000; i++)
            {
                var incident = Data.Incidents.Create(rng, new(moment, 50, players), 2);
                var s = incident.Situation;
                var key = $"{incident.Truth.Id} {s.Attack} {s.InBox} {s.SetPiece}";
                var call = (incident.Truth.Restart, incident.Truth.Card);
                if (!verdicts.TryAdd(key, call)) Assert.Equal(verdicts[key], call);
                Assert.NotEmpty(incident.Grounds);
            }
        Assert.True(verdicts.Count > 60);
    }
}
