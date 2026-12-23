using System.Text.Json;
using BlameTheRef.Rules;
using Xunit;
using static BlameTheRef.Rules.Tests.TestMatch;

namespace BlameTheRef.Rules.Tests;

/// <summary>
/// Each tool played normally. Unless a test says otherwise Sugden (home) fouls Kettle (away) and Heat is 20,
/// so a free kick costs 5 Authority and adds 7 Heat, a yellow makes that 8 and 17, and a red 17 and 30.
/// </summary>
public class ToolTests
{
    private static Mood MoodOf(Match match, Player player) => match.Players.Single(p => p.Player == player).Mood;

    [Fact]
    public void Stern_lecture_adds_6_Heat_and_the_player_commits_no_more_fouls()
    {
        var match = Repeating(HomeTackle(Card.None), ["stern-lecture"]);
        Assert.Equal(new Effect(-5, 13), match.Decide(Foul, Play("stern-lecture")).Effect);
        Assert.Equal(Mood.Behaving, MoodOf(match, Sugden));

        var rng = new Rng(1);
        var incidents = Enumerable.Range(0, 20_000)
            .Select(i => Data.Incidents.Create(rng, new(i % 2 == 0 ? Moment.OpenPlay : Moment.Corner, 80, match.Players), 2)).ToList();
        Assert.Contains(incidents, i => i.Defender == Sugden);
        Assert.DoesNotContain(incidents, i => i.Truth.Restart != Restart.PlayOn && i.PlayerAgainst(i.Truth.Restart) == Sugden);
    }

    [Fact]
    public void Captains_word_cools_12_Heat_then_the_next_call_against_his_team_costs_4_and_6_more()
    {
        var incidents = new Queue<Incident>([HomeTackle(Card.None), AwayTackle(Card.None), HomeTackle(Card.None), HomeTackle(Card.None)]);
        var match = new Match(With(heat: 20, nerve: 10), 1, ["captains-word"], _ => incidents.Count > 0 ? incidents.Dequeue() : HomeTackle(Card.None));
        Assert.Equal(new Effect(-5, -5), match.Decide(Foul, Play("captains-word")).Effect);
        Assert.Equal(new Effect(-1, 3), match.Decide(Foul).Effect); // Against the other team.
        Assert.Equal(new Effect(-9, 13), match.Decide(Foul).Effect); // The favour is called in.
        Assert.Equal(new Effect(-5, 7), match.Decide(Foul).Effect); // And settled.
    }

    [Fact]
    public void Quick_restart_cuts_10_Heat_from_the_call_and_leaves_a_grudge()
    {
        var match = Repeating(HomeTackle(Card.Yellow), ["quick-restart"]);
        Assert.Equal(new Effect(-8, 7), match.Decide(Book, Play("quick-restart")).Effect);
        Assert.Equal(Mood.WoundUp, MoodOf(match, Sugden));
    }

    [Fact]
    public void Quick_restart_matches_the_worked_example()
    {
        // Angry crowd, free kick and yellow against home: 5 Heat instead of 15, before Brenda's own 5 for the card.
        var noExtra = With(heat: 60) with { Referee = Data.Referee with { HeatPerCard = 0 } };
        var match = new Match(noExtra, 1, ["quick-restart"], _ => HomeTackle(Card.Yellow));
        Assert.Equal(new Effect(-10, 5), match.Decide(Book, Play("quick-restart")).Effect);
    }

    [Fact]
    public void Quick_restart_and_whistle_blast_never_turn_a_cost_into_a_gain()
    {
        var match = Repeating(AwayTackle(Card.None), ["quick-restart", "whistle-blast"]);
        Assert.Equal(new Effect(0, 0), match.Decide(Foul, Play("quick-restart", "whistle-blast")).Effect);
    }

    [Fact]
    public void A_wound_up_player_is_at_fault_more_often()
    {
        double FoulPercent(Mood mood)
        {
            var players = Data.Teams.AtKickOff().Select(p => p.Player == Sugden ? p with { Mood = mood } : p).ToList();
            var rng = new Rng(5);
            var his = Enumerable.Range(0, 60_000).Select(_ => Data.Incidents.Create(rng, new(Moment.OpenPlay, 0, players), 2))
                .Where(i => i.Defender == Sugden).ToList();
            return 100.0 * his.Count(i => i.Truth.Restart == Restart.FoulByDefender) / his.Count;
        }
        Assert.Equal(54, FoulPercent(Mood.Normal), tolerance: 2);
        Assert.Equal(100 * 108 / 154.0, FoulPercent(Mood.WoundUp), tolerance: 2); // Doubled, then shared out again.
    }

    [Fact]
    public void A_lectured_player_stays_calm_even_after_a_quick_restart()
    {
        var match = Repeating(HomeTackle(Card.None), ["stern-lecture", "quick-restart"]);
        match.Decide(Foul, new(["stern-lecture"], Keep: "quick-restart"));
        match.Decide(Foul, Play("quick-restart"));
        Assert.Equal(Mood.Behaving, MoodOf(match, Sugden));
    }

    [Fact]
    public void Whistle_blast_saves_5_Authority_and_two_save_10()
    {
        Assert.Equal(new Effect(-3, 17), Repeating(HomeTackle(Card.Yellow), ["whistle-blast"]).Decide(Book, Play("whistle-blast")).Effect);
        Assert.Equal(new Effect(-7, 30), Repeating(HomeTackle(Card.Red), ["whistle-blast", "whistle-blast"])
            .Decide(SendOff, Play("whistle-blast", "whistle-blast")).Effect);
    }

    [Theory]
    [InlineData(Card.Red, 0, true)]
    [InlineData(Card.Yellow, 60, false)]
    public void Make_an_example_plays_the_replay(Card deserved, int heatChange, bool right)
    {
        var result = Repeating(HomeTackle(deserved), ["make-an-example"]).Decide(SendOff, Play("make-an-example"));
        Assert.Equal(new Effect(-17, heatChange), result.Effect); // 30 for the red, then 30 less or 30 more.
        Assert.Equal(right, result.Replay);
    }

    [Fact]
    public void Tools_that_need_a_card_are_refused_without_it()
    {
        var match = Repeating(HomeTackle(Card.None), ["make-an-example", "take-the-register"]);
        Assert.NotNull(match.WhyNot(Book, Play("make-an-example")));
        Assert.NotNull(match.WhyNot(Foul, Play("take-the-register")));
        Assert.Null(match.WhyNot(Book, Play("take-the-register")));
    }

    [Fact]
    public void Take_the_register_draws_two_more_tools_for_the_next_incident()
    {
        var match = Repeating(HomeTackle(Card.Yellow), ["take-the-register", "whistle-blast", "whistle-blast", "whistle-blast", "whistle-blast", "whistle-blast"]);
        while (match.Hand.All(t => t.Id != "take-the-register")) match.Decide(Foul);
        match.Decide(Book, Play("take-the-register"));
        Assert.Equal(5, match.Hand.Count);
        match.Decide(Foul);
        Assert.Equal(3, match.Hand.Count);
    }

    [Theory]
    [InlineData(Card.Yellow)] // A right card...
    [InlineData(Card.None)] // ...and a wrong one pay the same.
    public void I_saw_that_pays_4_Nerve_on_his_next_card_right_or_wrong(Card deserved)
    {
        var match = Repeating(HomeTackle(deserved), ["i-saw-that"], nerve: 1);
        Assert.Equal(1, match.Decide(Foul, Play("i-saw-that")).Nerve); // Costs 1, gains 1.
        Assert.Equal(10, match.Decide(Book).Nerve); // 3 without tools, 2 for the card, 4 for the warning.
    }

    [Fact]
    public void I_saw_that_does_not_pay_for_another_players_card()
    {
        var incidents = new Queue<Incident>([HomeTackle(Card.None), AwayTackle(Card.None)]);
        var match = new Match(With(nerve: 1), 1, ["i-saw-that"], _ => incidents.Count > 0 ? incidents.Dequeue() : HomeTackle(Card.None));
        match.Decide(Foul, Play("i-saw-that"));
        Assert.Equal(6, match.Decide(Book).Nerve);
    }

    [Fact]
    public void Zero_tolerance_stops_cards_adding_Heat_for_the_next_3_incidents()
    {
        var match = new Match(With(authority: 500, heat: 0, nerve: 10), 1, ["zero-tolerance"], _ => HomeTackle(Card.Yellow));
        Assert.Equal(17, match.Decide(Book, Play("zero-tolerance")).Effect.Heat); // Not this call.
        for (var i = 0; i < 3; i++) Assert.Equal(7, match.Decide(Book).Effect.Heat);
        Assert.Equal(17, match.Decide(Book).Effect.Heat);
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(1, -4)]
    [InlineData(5, -20)]
    [InlineData(6, -20)]
    public void Whole_class_cools_4_Heat_per_card_up_to_20(int cards, int cooling)
    {
        var match = new Match(With(authority: 500, heat: 20, nerve: 10), 1, ["whole-class"], _ => AwayTackle(Card.Yellow));
        for (var i = 0; i < cards; i++) match.Decide(Book);
        Assert.Equal(new Effect(-1, 3 + cooling), match.Decide(Foul, Play("whole-class")).Effect);
    }

    [Fact]
    public void Tools_are_drawn_three_at_a_time_and_one_can_be_kept()
    {
        var match = new Match(With(), 3);
        var kept = match.Hand[0].Id;
        Assert.Null(match.WhyNot(new(Restart.PlayOn), new([], Keep: kept)));
        match.Decide(new(Restart.PlayOn), new([], Keep: kept));
        Assert.Equal(3, match.Hand.Count);
        Assert.Equal(kept, match.Hand[0].Id);
    }

    [Fact]
    public void Every_tool_comes_round_before_any_is_drawn_again()
    {
        var match = Repeating(HomeTackle(Card.None), ["stern-lecture", "captains-word", "quick-restart", "whistle-blast", "make-an-example", "i-saw-that"]);
        var seen = match.Hand.ToList();
        match.Decide(Foul);
        seen.AddRange(match.Hand);
        Assert.Equal(6, seen.Distinct().Count());
    }

    [Fact]
    public void Tools_you_cannot_use_are_refused()
    {
        var match = Repeating(HomeTackle(Card.None), ["stern-lecture", "whistle-blast", "captains-word"], nerve: 3);
        Assert.NotNull(match.WhyNot(Foul, Play("quick-restart"))); // Not in hand.
        Assert.NotNull(match.WhyNot(Foul, Play("whistle-blast", "whistle-blast"))); // Only one of them.
        Assert.NotNull(match.WhyNot(Foul, Play("stern-lecture", "captains-word"))); // 4 Nerve.
        Assert.NotNull(match.WhyNot(Foul, new(["whistle-blast"], Keep: "whistle-blast"))); // Already played.
        Assert.Null(match.WhyNot(Foul, new(["whistle-blast", "stern-lecture"], Keep: "captains-word")));
        Assert.Throws<ArgumentException>(() => match.Decide(Foul, Play("quick-restart")));
        Assert.Equal((90, 3), (match.Authority, match.Nerve)); // A refused call changes nothing.
    }

    [Fact]
    public void Brenda_starts_with_the_eight_tools_in_the_design_doc()
    {
        var names = Data.Referee.StartingTools.Select(id => Data.Tools[id].Name).GroupBy(n => n).ToDictionary(g => g.Key, g => g.Count());
        Assert.Equal(new Dictionary<string, int>
        {
            ["Stern lecture"] = 2, ["Captain's word"] = 2, ["Quick restart"] = 1, ["Whistle blast"] = 2, ["Make an example"] = 1,
        }, names);
        Assert.Equal(4, Data.Referee.Pool.Count);
    }

    [Theory]
    [InlineData("stern-lecture", 2)]
    [InlineData("captains-word", 2)]
    [InlineData("quick-restart", 1)]
    [InlineData("whistle-blast", 1)]
    [InlineData("make-an-example", 3)]
    [InlineData("take-the-register", 0)]
    [InlineData("i-saw-that", 1)]
    [InlineData("zero-tolerance", 2)]
    [InlineData("whole-class", 2)]
    public void Nerve_costs(string tool, int nerve) => Assert.Equal(nerve, Data.Tools[tool].Nerve);

    [Theory]
    [InlineData("\"id\": \"captains-word\"", "\"id\": \"stern-lecture\"")]
    [InlineData("\"kind\": \"OweFavour\"", "\"kind\": \"OweFavor\"")]
    [InlineData(", \"cardLimit\": 5", "")]
    [InlineData("\"nerve\": 3", "\"nerve\": -3")]
    public void Mistakes_in_the_data_are_caught_when_it_loads(string right, string wrong)
    {
        var json = GameData.ReadFile("tools.json");
        Assert.Contains(right, json);
        Assert.Throws<JsonException>(() => ToolBox.Parse(json.Replace(right, wrong)));
    }
}
