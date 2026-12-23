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
            select new Situation(kind, side, inBox, advantage) { Where = new(6, 40), Attack = inBox ? Attack.Promising : Attack.None };
        // Every tool that doesn't play the replay, one at a time, and no tool at all.
        var deliveries = Data.Tools.Tools.Where(t => !t.PlaysReplay).Select(t => TestMatch.Play(t.Id)).Append(Delivery.Plain).ToList();

        var scoresDiffered = false;
        foreach (var situation in situations)
            foreach (var decision in Data.Calls.DecisionsFor(situation))
                foreach (var delivery in deliveries)
                    foreach (var (heat, authority) in new[] { (0, 90), (49, 30), (50, 90), (75, 5), (99, 30) })
                    {
                        var (attacker, defender) = situation.AttackingSide == Side.Home
                            ? (TestMatch.Sugden, TestMatch.Kettle) : (TestMatch.Kettle, TestMatch.Sugden);
                        var incidents = Data.Incidents.TruthsFor(situation.Kind)
                            .Select(t => new Incident(situation, t.In(situation), attacker, defender)).ToList();
                        var matches = incidents.Select(i => new Match(
                            TestMatch.With(authority, heat), 1, delivery.Tools, _ => i)).ToList();
                        if (matches[0].WhyNot(decision, delivery) is not null) continue;
                        var results = matches.Select(m => m.Decide(decision, delivery)).ToList();
                        Assert.Single(results.Distinct());
                        Assert.All(matches, m => Assert.True(
                            m.Players.SequenceEqual(matches[0].Players) && m.Hand.SequenceEqual(matches[0].Hand)));
                        scoresDiffered |= incidents.Select(i => Scoring.Score(i, decision)).Distinct().Count() > 1;
                    }
        // Guards the test itself: the truths compared must really include right and wrong calls.
        Assert.True(scoresDiffered);
    }

    [Fact]
    public void Swapping_every_truth_in_a_match_leaves_the_whole_match_looking_the_same()
    {
        var accuracyDiffered = false;
        for (ulong seed = 0; seed < 500; seed++)
        {
            var (told, accuracy) = PlayMatch(seed, swapTruths: false);
            var (toldAfterSwap, accuracyAfterSwap) = PlayMatch(seed, swapTruths: true);
            Assert.Equal(told, toldAfterSwap);
            accuracyDiffered |= accuracy != accuracyAfterSwap;
        }
        Assert.True(accuracyDiffered);
    }

    private static (List<object> Told, double Accuracy) PlayMatch(ulong seed, bool swapTruths)
    {
        var rng = new Rng(seed);
        var chooser = new Rng(seed + 1_000_000);
        string[] tools = [.. Data.Referee.StartingTools, .. Data.Referee.Pool];
        var match = new Match(Data, seed, tools, request =>
        {
            var incident = Data.Incidents.Create(rng, request, Data.Match.WindUpFactor);
            if (!swapTruths) return incident;
            var truths = Data.Incidents.TruthsFor(incident.Situation.Kind).ToList();
            return incident with { Truth = truths[(truths.FindIndex(t => t.Id == incident.Truth.Id) + 1) % truths.Count].In(incident.Situation) };
        });
        var told = new List<object>();
        while (!match.IsOver)
        {
            told.AddRange([match.Phase, string.Join(",", match.Scene.Bodies), match.Scene.RefereeStart]);
            RandomPlay.TakeSpot(match, chooser);
            told.AddRange([match.SightLevel, match.Legs]);
            var incident = match.Current!;
            // Replays are the one allowed way to learn the truth early, so this referee never asks for one.
            var (decision, delivery) = RandomPlay.Pick(match, chooser, allowReplay: false);
            told.AddRange([incident.Situation, incident.Attacker, incident.Defender, string.Join(",", match.Hand.Select(t => t.Id))]);
            var result = match.Decide(decision, delivery);
            Assert.Null(result.Replay);
            told.Add(result);
        }
        return (told, match.Accuracy);
    }

    [Fact]
    public void Public_facts_give_no_hint_of_the_truth()
    {
        var rng = new Rng(3);
        var request = new IncidentRequest(Moment.OpenPlay, 40, Data.Teams.AtKickOff().ToList());
        var incidents = Enumerable.Range(0, 200_000).Select(_ => Data.Incidents.Create(rng, request, 2)).ToList();

        foreach (var kind in incidents.GroupBy(i => i.Situation.Kind))
        foreach (var group in kind.GroupBy(i => i.Truth.Id))
        {
            // Compared with everything that looks the same.
            double Usual(Func<Incident, bool> fact) => 100.0 * kind.Count(fact) / kind.Count();
            double Percent(Func<Incident, bool> fact) => 100.0 * group.Count(fact) / group.Count();
            Assert.Equal(50, Percent(i => i.Situation.AttackingSide == Side.Home), tolerance: 2);
            Assert.Equal(Usual(i => i.Situation.InBox), Percent(i => i.Situation.InBox), tolerance: 2.5);
            foreach (var attack in Enum.GetValues<Attack>())
                Assert.Equal(Usual(i => i.Situation.Attack == attack), Percent(i => i.Situation.Attack == attack), tolerance: 2.5);
            Assert.Equal(Usual(i => i.Situation.Where.X > 20), Percent(i => i.Situation.Where.X > 20), tolerance: 2.5);
            Assert.Equal(25, Percent(i => i.Situation.AdvantageOn), tolerance: 2);
            Assert.Equal(100 * 5 / 14.0, Percent(i => i.Defender.Name is "Sugden" or "Kettle"), tolerance: 2);
        }
    }
}
