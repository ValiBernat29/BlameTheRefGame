using BlameTheRef.Rules;
using Xunit;

namespace BlameTheRef.Rules.Tests;

/// <summary>Authority and Heat must never reveal whether a call was correct.</summary>
public class NoLeakTests
{
    private static readonly GameData Data = GameData.LoadDefault();

    [Fact]
    public void Changing_only_the_truth_never_changes_what_the_player_is_told()
    {
        var situations =
            from kind in Enum.GetValues<IncidentKind>()
            from side in Enum.GetValues<Side>()
            from inBox in new[] { false, true }
            from advantage in new[] { false, true }
            select new Situation(kind, side, inBox, advantage);

        var scoresDiffered = false;
        foreach (var situation in situations)
            foreach (var decision in Data.Calls.DecisionsFor(situation))
                foreach (var heat in new[] { 0, 49, 50, 75, 99 })
                    foreach (var authority in new[] { 5, 30, 90 })
                    {
                        var incidents = Data.Incidents.TruthsFor(situation.Kind)
                            .Select(t => new Incident(situation, t.Truth)).ToList();
                        var told = incidents.Select(i => new Match(
                            Data with { Match = Data.Match with { Authority = authority, StartingHeat = heat } },
                            (_, _) => i).Decide(decision));
                        Assert.Single(told.Distinct());
                        scoresDiffered |= incidents.Select(i => Scoring.Score(i, decision)).Distinct().Count() > 1;
                    }
        // Guards the test itself: the truths compared must really include right and wrong calls.
        Assert.True(scoresDiffered);
    }

    [Fact]
    public void Swapping_every_truth_in_a_match_leaves_the_whole_match_looking_the_same()
    {
        var accuracyDiffered = false;
        for (ulong seed = 0; seed < 300; seed++)
        {
            var (told, accuracy) = Play(seed, swapTruths: false);
            var (toldAfterSwap, accuracyAfterSwap) = Play(seed, swapTruths: true);
            Assert.Equal(told, toldAfterSwap);
            accuracyDiffered |= accuracy != accuracyAfterSwap;
        }
        Assert.True(accuracyDiffered);
    }

    private static (List<object> Told, double Accuracy) Play(ulong seed, bool swapTruths)
    {
        var rng = new Rng(seed);
        var chooser = new Rng(seed + 1_000_000);
        var match = new Match(Data, (moment, heat) =>
        {
            var incident = Data.Incidents.Create(rng, moment, heat);
            if (!swapTruths) return incident;
            var truths = Data.Incidents.TruthsFor(incident.Situation.Kind).Select(t => t.Truth).ToList();
            return incident with { Truth = truths[(truths.IndexOf(incident.Truth) + 1) % truths.Count] };
        });
        var told = new List<object>();
        while (match.Current is { } incident)
        {
            var options = Data.Calls.DecisionsFor(incident.Situation).ToList();
            told.Add(incident.Situation);
            told.Add(match.Decide(options[chooser.Next(options.Count)]));
        }
        return (told, match.Accuracy);
    }

    [Fact]
    public void Public_facts_give_no_hint_of_the_truth()
    {
        var rng = new Rng(3);
        var incidents = Enumerable.Range(0, 200_000)
            .Select(_ => Data.Incidents.Create(rng, Moment.OpenPlay, 40)).ToList();

        foreach (var group in incidents.GroupBy(i => i.Truth.Id))
        {
            double Percent(Func<Situation, bool> fact) => 100.0 * group.Count(i => fact(i.Situation)) / group.Count();
            Assert.Equal(50, Percent(s => s.AttackingSide == Side.Home), tolerance: 2);
            Assert.Equal(15, Percent(s => s.InBox), tolerance: 2);
            Assert.Equal(25, Percent(s => s.AdvantageOn), tolerance: 2);
        }
    }
}
