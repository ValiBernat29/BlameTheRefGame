using BlameTheRef.Rules;
using Xunit;
using static BlameTheRef.Rules.Tests.TestMatch;

namespace BlameTheRef.Rules.Tests;

public class MatchTests
{
    // Brenda sending off a home player costs 17 Authority and adds 30 Heat while the crowd is calm,
    // and 19 and 33 once it is angry.
    private static Match MatchOf(Incident incident, int authority = 90, int heat = 40) =>
        Repeating(incident, [], authority, heat);

    /// <summary>Plays a whole match with decisions and tools picked by their own generator.</summary>
    private static (List<object?> Log, double Accuracy) PlayAtRandom(ulong seed, ulong choices)
    {
        var match = new Match(Data, seed, [.. Data.Referee.StartingTools, .. Data.Referee.Pool]);
        var chooser = new Rng(choices);
        var log = new List<object?>();
        while (!match.IsOver)
        {
            RandomPlay.TakeSpot(match, chooser);
            log.AddRange([match.Stance, match.SightLevel, string.Join(",", match.Scene.Bodies), match.Legs]);
            if (chooser.Next(3) == 0) log.Add(match.AskLinesman());
            var incident = match.Current!;
            var (decision, delivery) = RandomPlay.Pick(match, chooser);
            log.AddRange([incident, decision, string.Join(",", match.Hand.Select(t => t.Id)), string.Join(",", delivery.Tools),
                delivery.Keep, delivery.BigCall, match.Decide(decision, delivery)]);
        }
        return (log, match.Accuracy);
    }

    [Fact]
    public void Same_seed_and_same_choices_replay_the_same_match()
    {
        for (ulong seed = 0; seed < 300; seed++)
        {
            var (log, accuracy) = PlayAtRandom(seed, choices: seed + 1000);
            var (again, accuracyAgain) = PlayAtRandom(seed, choices: seed + 1000);
            Assert.Equal(log, again);
            Assert.Equal(accuracy, accuracyAgain);
        }
        Assert.NotEqual(PlayAtRandom(1, 5).Log, PlayAtRandom(2, 5).Log);
    }

    [Fact]
    public void Kick_off()
    {
        var match = new Match(Data, 1);
        Assert.Equal((90, 40, 5, 3), (match.Authority, match.Heat, match.Nerve, match.Hand.Count));
        var calls = 0;
        for (; !match.IsOver; calls++)
        {
            RandomPlay.TakeSpot(match, new Rng(1));
            match.Decide(new(Restart.PlayOn));
        }
        Assert.Equal(8, calls);
        Assert.False(match.Abandoned);
    }

    [Fact]
    public void Calls_change_Authority_and_Heat_and_Brendas_cards_add_5_Heat()
    {
        var plain = MatchOf(HomeTackle(Card.None)).Decide(Foul);
        Assert.Equal((new Effect(-5, 7), 85, 47), (plain.Effect, plain.Authority, plain.Heat));
        var red = MatchOf(HomeTackle(Card.Red)).Decide(SendOff);
        Assert.Equal((new Effect(-17, 30), 73, 70), (red.Effect, red.Authority, red.Heat));
    }

    [Theory]
    [InlineData(66, 71, 99, false)]
    [InlineData(67, 46, 50, true)]
    public void Reaching_100_Heat_causes_a_flashpoint(int heat, int authority, int heatAfter, bool flashpoint)
    {
        var result = MatchOf(HomeTackle(Card.Red), heat: heat).Decide(SendOff);
        Assert.Equal((authority, heatAfter, flashpoint), (result.Authority, result.Heat, result.Flashpoint));
    }

    [Fact]
    public void Running_out_of_Authority_abandons_the_match()
    {
        var match = MatchOf(HomeTackle(Card.Red), authority: 17);
        var result = match.Decide(SendOff);
        Assert.True(result.Abandoned);
        Assert.Equal(0, result.Authority);
        Assert.True(match.IsOver);
        Assert.Throws<InvalidOperationException>(() => match.Decide(SendOff));
    }

    [Fact]
    public void A_flashpoint_can_abandon_the_match()
    {
        var result = MatchOf(HomeTackle(Card.Red), authority: 40, heat: 90).Decide(SendOff);
        Assert.True(result is { Flashpoint: true, Abandoned: true, Authority: 0 });
    }

    [Fact]
    public void Accuracy_is_hidden_until_full_time_then_is_the_average_score()
    {
        var match = MatchOf(HomeTackle(Card.Red));
        Assert.Throws<InvalidOperationException>(() => match.Accuracy);
        match.Decide(SendOff);
        while (!match.IsOver)
        {
            Assert.Throws<InvalidOperationException>(() => match.Accuracy);
            match.Decide(new(Restart.PlayOn));
        }
        Assert.Equal(1 / 8.0, match.Accuracy);
    }

    [Theory]
    [InlineData(false, false, 5, 8)]
    [InlineData(true, false, 5, 5)]
    [InlineData(false, true, 5, 10)]
    [InlineData(true, true, 5, 7)]
    [InlineData(false, false, 9, 10)]
    public void Nerve_comes_back_after_each_incident(bool useTool, bool card, int before, int after)
    {
        // 3 without tools or 1 with them, 2 for a card, at most 10. The whistle blast costs 1.
        var match = Repeating(HomeTackle(Card.None), ["whistle-blast"], nerve: before);
        var result = match.Decide(card ? Book : Foul, useTool ? Play("whistle-blast") : null);
        Assert.Equal(after, result.Nerve);
    }

    [Fact]
    public void A_second_yellow_is_a_sending_off_and_the_player_leaves_the_match()
    {
        var match = MatchOf(HomeTackle(Card.Yellow));
        Assert.Null(match.Decide(Book).SentOff);
        Assert.Equal(Sugden, match.Decide(Book).SentOff);
        Assert.True(match.Players.Single(p => p.Player == Sugden).SentOff);

        var rng = new Rng(1);
        for (var i = 0; i < 2000; i++)
        {
            var incident = Data.Incidents.Create(rng, new(Moment.OpenPlay, 40, match.Players), 2);
            Assert.NotEqual(Sugden, incident.Attacker);
            Assert.NotEqual(Sugden, incident.Defender);
        }
    }

    [Fact]
    public void The_troublemaker_is_involved_most()
    {
        var rng = new Rng(1);
        var players = Data.Teams.AtKickOff().ToList();
        var home = Enumerable.Range(0, 20_000).Select(_ => Data.Incidents.Create(rng, new(Moment.OpenPlay, 40, players), 2))
            .Select(i => i.Attacker.Side == Side.Home ? i.Attacker : i.Defender).ToList();
        // Sugden has 5 of his team's 14 shares.
        Assert.Equal(100 * 5 / 14.0, 100.0 * home.Count(p => p == Sugden) / home.Count, tolerance: 1.5);
    }
}
