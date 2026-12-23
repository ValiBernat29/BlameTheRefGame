using Xunit;
using System.Text.Json;
using BlameTheRef.Rules;
using static BlameTheRef.Rules.Card;
using static BlameTheRef.Rules.IncidentKind;
using static BlameTheRef.Rules.Restart;

namespace BlameTheRef.Rules.Tests;

/// <summary>The expected numbers are typed in from GAME_DESIGN.md section 14, not read from the data file.</summary>
public class CallTableTests
{
    private const int Calm = 40;
    private static readonly CallTable Table = GameData.LoadDefault().Calls;

    /// <summary>A situation where the given restart goes against the given side.</summary>
    private static Situation Against(Side side, IncidentKind kind, Restart restart, bool inBox)
    {
        var home = new Situation(kind, Side.Home, inBox);
        return home.GoesAgainst(restart) == side ? home : home with { AttackingSide = Side.Away };
    }

    [Theory]
    [InlineData(Challenge, false, PlayOn, -7, 5, 2, -4)]
    [InlineData(Challenge, false, Advantage, -4, 3, 2, -3)]
    [InlineData(Challenge, false, FoulByDefender, -6, 7, 4, -2)]
    [InlineData(Challenge, false, FoulByAttacker, -7, 9, 4, -1)]
    [InlineData(Challenge, true, PlayOn, -7, 5, 2, -4)]
    [InlineData(Challenge, true, Advantage, -4, 3, 2, -3)]
    [InlineData(Challenge, true, FoulByDefender, -9, 13, 5, -3)]
    [InlineData(Challenge, true, FoulByAttacker, -7, 9, 4, -1)]
    [InlineData(ShirtPull, false, PlayOn, -7, 5, 2, -4)]
    [InlineData(ShirtPull, false, FoulByDefender, -6, 7, 4, -2)]
    [InlineData(ShirtPull, false, FoulByAttacker, -6, 7, 4, -2)]
    [InlineData(ShirtPull, true, PlayOn, -7, 5, 2, -4)]
    [InlineData(ShirtPull, true, FoulByDefender, -9, 13, 5, -3)]
    [InlineData(ShirtPull, true, FoulByAttacker, -6, 7, 4, -2)]
    public void Each_row_with_every_card_and_mood(
        IncidentKind kind, bool inBox, Restart restart, int homeAuthority, int homeHeat, int awayAuthority, int awayHeat)
    {
        (Card Card, Effect Home, Effect Away)[] cards =
        [
            (None, new(0, 0), new(0, 0)),
            (Yellow, new(1, 5), new(2, 3)),
            (Red, new(-6, 16), new(3, 11)),
        ];
        var atHome = Against(Side.Home, kind, restart, inBox);
        var away = Against(Side.Away, kind, restart, inBox);

        foreach (var (card, homeCard, awayCard) in cards)
        {
            if (restart == PlayOn && card != None) continue;
            var decision = new Decision(restart, card);
            var homeTotal = new Effect(homeAuthority, homeHeat) + homeCard;
            var awayTotal = new Effect(awayAuthority, awayHeat) + awayCard;

            Assert.Equal(homeTotal, Table.EffectOf(atHome, decision, Calm));
            Assert.Equal(awayTotal, Table.EffectOf(away, decision, Calm));
            Assert.Equal(homeTotal + new Effect(-1, 2), Table.EffectOf(atHome, decision, 50));
            Assert.Equal(awayTotal, Table.EffectOf(away, decision, 50));
        }
    }

    [Fact]
    public void Worked_example_from_the_design_doc()
    {
        // Late tackle by the home side, angry crowd, free kick and yellow.
        var lateTackle = new Situation(Challenge, AttackingSide: Side.Away, InBox: false);
        Assert.Equal(new Effect(-6, 14), Table.EffectOf(lateTackle, new(FoulByDefender, Yellow), 60));
    }

    [Theory]
    [InlineData(49, -6, 7)]
    [InlineData(50, -7, 9)]
    public void The_crowd_turns_angry_at_exactly_50(int heat, int authority, int heatChange)
    {
        var tackle = new Situation(Challenge, AttackingSide: Side.Away, InBox: false);
        Assert.Equal(new Effect(authority, heatChange), Table.EffectOf(tackle, new(FoulByDefender), heat));
    }

    [Theory]
    [InlineData(PlayOn, Side.Home)]
    [InlineData(FoulByAttacker, Side.Home)]
    [InlineData(Advantage, Side.Away)]
    [InlineData(FoulByDefender, Side.Away)]
    public void A_call_goes_against_the_side_that_loses_out(Restart restart, Side expected) =>
        Assert.Equal(expected, new Situation(Challenge, Side.Home, false).GoesAgainst(restart));

    [Fact]
    public void Decisions_on_offer()
    {
        // Play on, plus three restarts with none, yellow or red.
        Assert.Equal(10, Table.DecisionsFor(new(Challenge, Side.Home, false)).Count());
        Assert.Equal(10, Table.DecisionsFor(new(Challenge, Side.Home, true)).Count());
        // Section 14 has no advantage row for shirt pulls.
        Assert.Equal(7, Table.DecisionsFor(new(ShirtPull, Side.Home, true)).Count());
    }

    [Fact]
    public void A_decision_that_is_not_on_offer_is_refused() =>
        Assert.Throws<ArgumentException>(
            () => Table.EffectOf(new(Challenge, Side.Home, false), new(PlayOn, Yellow), Calm));

    [Fact]
    public void Numbers_come_from_the_data()
    {
        var harsher = Table with { Penalty = new() { Home = new(-20, 30), Away = new(-1, 1) } };
        var shirtPull = new Situation(ShirtPull, AttackingSide: Side.Away, InBox: true);
        Assert.Equal(new Effect(-20, 30), harsher.EffectOf(shirtPull, new(FoulByDefender), Calm));
    }

    [Theory]
    [InlineData("\"penalty\"", "\"penalti\"")]
    [InlineData("\"heat\": 13", "\"heet\": 13")]
    [InlineData("\"authority\": -9, \"heat\": 13 ", "\"authority\": -9 ")]
    [InlineData("\"Advantage\"", "\"PlayOn\"")]
    [InlineData("\"ShirtPull\"", "\"ShirtTug\"")]
    public void Mistakes_in_the_data_are_caught_when_it_loads(string right, string wrong)
    {
        var json = GameData.ReadFile("calls.json");
        Assert.Contains(right, json);
        Assert.Throws<JsonException>(() => CallTable.Parse(json.Replace(right, wrong)));
    }

    [Fact]
    public void The_rules_library_does_not_use_Godot() =>
        Assert.DoesNotContain(
            typeof(CallTable).Assembly.GetReferencedAssemblies(),
            a => a.Name!.Contains("Godot", StringComparison.OrdinalIgnoreCase));
}
