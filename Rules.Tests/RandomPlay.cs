using BlameTheRef.Rules;

namespace BlameTheRef.Rules.Tests;

internal static class RandomPlay
{
    /// <summary>Spends half-time at random. At a corner, runs to a random spot that the rules allow, or stands still.</summary>
    public static void TakeSpot(Match match, Rng chooser)
    {
        if (match.Phase == Phase.HalfTime) match.SpendHalfTime(chooser.Pick(TestMatch.Data.Match.HalfTime, _ => 1).Id);
        if (match.Phase != Phase.Positioning) return;
        var spot = new Spot(chooser.Between(-20, 20), chooser.Between(1, 30));
        if (match.WhyNotStandAt(spot) is not null) spot = match.Scene.RefereeStart;
        match.StandAt(new(spot, new(chooser.Between(-5, 5), 6)));
    }

    /// <summary>Picks a random decision and a random way to deliver it that the rules allow.</summary>
    public static (Decision, Delivery) Pick(Match match, Rng chooser, bool allowReplay = true)
    {
        var options = TestMatch.Data.Calls.DecisionsFor(match.Current!.Situation).ToList();
        var decision = options[chooser.Next(options.Count)];
        if (allowReplay && chooser.Next(3) == 0)
        {
            var big = new Delivery(match.Hand.Select(t => t.Id).ToList(), BigCall: true);
            if (match.WhyNot(decision, big) is null) return (decision, big);
        }
        var delivery = Delivery.Plain;
        foreach (var tool in match.Hand)
        {
            if (tool.PlaysReplay && !allowReplay) continue;
            var next = chooser.Next(3) switch
            {
                0 => delivery with { Tools = [.. delivery.Tools, tool.Id] },
                1 => delivery with { Keep = tool.Id },
                _ => delivery,
            };
            if (match.WhyNot(decision, next) is null) delivery = next;
        }
        return (decision, delivery);
    }
}
