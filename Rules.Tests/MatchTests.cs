using BlameTheRef.Rules;
using Xunit;

namespace BlameTheRef.Rules.Tests;

public class MatchTests
{
    private static readonly GameData Data = GameData.LoadDefault();

    // Free kick and red against home: -17 Authority, +25 Heat when calm.
    private static readonly Incident HomeTackle = new(
        new(IncidentKind.Challenge, AttackingSide: Side.Away, InBox: false),
        new("violent-tackle", IncidentType.Tackle, Restart.FoulByDefender, Card.Red));
    private static readonly Decision SendOff = new(Restart.FoulByDefender, Card.Red);

    private static Match MatchOf(Incident incident, int authority = 90, int heat = 40) => new(
        Data with { Match = Data.Match with { Authority = authority, StartingHeat = heat } },
        (_, _) => incident);

    /// <summary>Plays a whole match with decisions picked by their own generator.</summary>
    private static (List<object> Log, double Accuracy) Play(ulong seed, ulong choices)
    {
        var match = new Match(Data, seed);
        var chooser = new Rng(choices);
        var log = new List<object>();
        while (match.Current is { } incident)
        {
            var options = Data.Calls.DecisionsFor(incident.Situation).ToList();
            var decision = options[chooser.Next(options.Count)];
            log.AddRange([incident, decision, match.Decide(decision)]);
        }
        return (log, match.Accuracy);
    }

    [Fact]
    public void Same_seed_and_same_choices_replay_the_same_match()
    {
        for (ulong seed = 0; seed < 200; seed++)
        {
            var (log, accuracy) = Play(seed, choices: seed + 1000);
            var (again, accuracyAgain) = Play(seed, choices: seed + 1000);
            Assert.Equal(log, again);
            Assert.Equal(accuracy, accuracyAgain);
        }
        Assert.NotEqual(Play(1, 5).Log, Play(2, 5).Log);
    }

    [Fact]
    public void A_match_starts_at_90_Authority_and_40_Heat_and_has_8_incidents()
    {
        var match = new Match(Data, 1);
        Assert.Equal((90, 40), (match.Authority, match.Heat));
        var calls = 0;
        for (; !match.IsOver; calls++) match.Decide(new(Restart.PlayOn));
        Assert.Equal(8, calls);
        Assert.False(match.Abandoned);
    }

    [Fact]
    public void Calls_change_Authority_and_Heat()
    {
        var match = MatchOf(HomeTackle);
        Assert.Equal(new CallResult(new(-17, 25), false, 73, 65, false), match.Decide(SendOff));
    }

    [Theory]
    [InlineData(71, 71, 99, false)]
    [InlineData(72, 46, 50, true)]
    public void Reaching_100_Heat_causes_a_flashpoint(int heat, int authority, int heatAfter, bool flashpoint)
    {
        var result = MatchOf(HomeTackle, heat: heat).Decide(SendOff);
        Assert.Equal((authority, heatAfter, flashpoint), (result.Authority, result.Heat, result.Flashpoint));
    }

    [Fact]
    public void Running_out_of_Authority_abandons_the_match()
    {
        var match = MatchOf(HomeTackle, authority: 17);
        var result = match.Decide(SendOff);
        Assert.True(result.Abandoned);
        Assert.Equal(0, result.Authority);
        Assert.True(match.IsOver);
        Assert.Throws<InvalidOperationException>(() => match.Decide(SendOff));
    }

    [Fact]
    public void A_flashpoint_can_abandon_the_match()
    {
        var result = MatchOf(HomeTackle, authority: 40, heat: 90).Decide(SendOff);
        Assert.True(result is { Flashpoint: true, Abandoned: true, Authority: 0 });
    }

    [Fact]
    public void Accuracy_is_hidden_until_full_time_then_is_the_average_score()
    {
        var match = MatchOf(HomeTackle);
        Assert.Throws<InvalidOperationException>(() => match.Accuracy);
        match.Decide(SendOff);
        while (!match.IsOver)
        {
            Assert.Throws<InvalidOperationException>(() => match.Accuracy);
            match.Decide(new(Restart.PlayOn));
        }
        Assert.Equal(1 / 8.0, match.Accuracy);
    }
}
