using System.Text.Json;
using BlameTheRef.Rules;
using Xunit;

namespace BlameTheRef.Rules.Tests;

public class IncidentTests
{
    private const int Sample = 100_000;
    private static readonly GameData Data = GameData.LoadDefault();

    private static readonly Dictionary<(Moment, int), List<Incident>> Rolled = [];

    /// <summary>A large sample of incidents, shared between the tests that need the same one.</summary>
    private static List<Incident> Roll(Moment moment, int heat)
    {
        if (Rolled.TryGetValue((moment, heat), out var sample)) return sample;
        var rng = new Rng(1);
        var request = new IncidentRequest(moment, heat, Data.Teams.AtKickOff().ToList());
        sample = Enumerable.Range(0, Sample).Select(_ => Data.Incidents.Create(rng, request, windUpFactor: 2)).ToList();
        return Rolled[(moment, heat)] = sample;
    }

    private static double Percent(IEnumerable<Incident> incidents, Func<Incident, bool> test)
    {
        var list = incidents.ToList();
        return 100.0 * list.Count(test) / list.Count;
    }

    [Theory]
    [InlineData(0)]
    [InlineData(40)]
    [InlineData(100)]
    public void Truths_come_up_as_often_as_the_data_says(int heat)
    {
        foreach (var kind in Roll(Moment.Corner, heat).GroupBy(i => i.Situation.Kind))
            foreach (var odds in Data.Incidents.TruthsFor(kind.Key))
                Assert.Equal(odds.PercentAt(heat), Percent(kind, i => i.Truth.Id == odds.Id), tolerance: 1.5);
    }

    [Fact]
    public void Heat_makes_incidents_nastier()
    {
        double Cards(int heat) => Percent(Roll(Moment.OpenPlay, heat), i => i.Truth is { Kind: IncidentKind.Challenge, Facts.Force: Force.Reckless or Force.Excessive });
        Assert.True(Cards(100) > Cards(50) + 3);
        Assert.True(Cards(50) > Cards(0) + 3);
    }

    [Fact]
    public void Shirt_pulls_only_happen_at_corners_and_corners_are_always_in_the_box()
    {
        Assert.DoesNotContain(Roll(Moment.OpenPlay, 40), i => i.Situation.Kind == IncidentKind.ShirtPull);
        Assert.All(Roll(Moment.Corner, 40), i => Assert.True(i.Situation is { InBox: true, AdvantageOn: false }));
    }

    [Theory]
    [InlineData(Moment.OpenPlay)]
    [InlineData(Moment.Corner)]
    public void Every_truth_has_a_call_that_scores_full_marks(Moment moment)
    {
        foreach (var incident in Roll(moment, 50).DistinctBy(i => (i.Situation with { Where = default, Covering = 0 }, i.Truth)))
            Assert.Contains(Data.Calls.DecisionsFor(incident.Situation), d => Scoring.Score(incident, d) == 1);
    }

    [Theory]
    [InlineData("\"calmPercent\": 34", "\"calmPercent\": 35")]
    [InlineData("\"calmPercent\": 34, ", "")]
    [InlineData("\"id\": \"dive\"", "\"id\": \"clean-tackle\"")]
    [InlineData("\"moment\": \"Corner\"", "\"moment\": \"OpenPlay\"")]
    [InlineData("\"advantagePercent\": 25", "\"advantagePercent\": 125")]
    [InlineData("\"weight\": 14", "\"weight\": 0")]
    [InlineData("\"x\": 32, \"y\": 75", "\"x\": 36, \"y\": 75")]
    [InlineData("\"offence\": \"Push\"", "\"offence\": \"Shove\"")]
    public void Mistakes_in_the_data_are_caught_when_it_loads(string right, string wrong)
    {
        var json = GameData.ReadFile("incidents.json");
        Assert.Contains(right, json);
        Assert.Throws<JsonException>(() => IncidentTable.Parse(json.Replace(right, wrong)));
    }
}
