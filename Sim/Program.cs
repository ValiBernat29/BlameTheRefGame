using System.Collections.Concurrent;
using BlameTheRef.Rules;
using BlameTheRef.Sim;

// Usage: Sim [matches per bot]
var matches = args.Length > 0 ? int.Parse(args[0]) : 5000;
var data = GameData.LoadDefault();
Bot[] bots =
[
    new Careful(), new Newcomer(), new Canny(), new CrowdPleaser(), new Leaning("Too hard", 1), new Leaning("Too soft", -1), new CardHappy(), new AllIn(), new RandomBot(),
    // The careful one again, each time without one part of the game. The difference is what that part is worth.
    new Careful("- look") { LooksAgain = false }, new Careful("- words") { HasWords = false },
    new Careful("- moving") { Moves = false }, new Careful("- tools") { UsesTools = false },
    new Careful("me at wall") { AlwaysMinds = WallMinder.Referee }, new Careful("he at wall") { AlwaysMinds = WallMinder.Linesman },
    new Careful("captains") { Talk = "captains" }, new Careful("tunnel") { Talk = "tunnel" }, new Careful("tea") { Talk = "tea" },
];

Console.WriteLine($"{matches} matches per bot\n");
Console.WriteLine($"{"Bot",-11}{"Abandoned",10}{"Accuracy",10}{"Authority",10}{"Heat",6}{"Flash",7}{"Big",6}{"BigRight",9}{"Sharp",7}{"Unseen",8}{"FreeKick",9}{"Up",5}{"Cool",6}  Verdicts");
foreach (var bot in bots)
{
    var results = new ConcurrentBag<(FullTimeReport Report, int Heat, int Flashpoints, int Big, int BigRight, int Up, int Cool)>();
    Parallel.For(0, matches, seed =>
    {
        var match = new Match(data, (ulong)seed);
        var rng = new Rng((ulong)seed + 1_000_000_007);
        int flashpoints = 0, big = 0, bigRight = 0, up = 0, cool = 0;
        while (!match.IsOver)
        {
            var hadBigCall = match.BigCallLeft;
            var result = bot.PlayIncident(match, data, rng);
            if (result.Flashpoint) flashpoints++;
            if (result.Effect.Authority > 0) up++;
            if (result.Effect.Heat < 0) cool++;
            if (hadBigCall && !match.BigCallLeft)
            {
                big++;
                if (result.Replay == true) bigRight++;
            }
        }
        results.Add((match.Report, match.Heat, flashpoints, big, bigRight, up, cool));
    });

    var finished = results.Where(r => r.Report.Verdict != Verdict.Abandoned).ToList();
    var calls = results.SelectMany(r => r.Report.Calls).ToList();
    var verdicts = string.Join(", ", results.GroupBy(r => r.Report.Verdict).OrderByDescending(g => g.Count())
        .Select(g => $"{g.Key} {100.0 * g.Count() / matches:0}%"));
    Console.WriteLine($"{bot.Name,-11}{100.0 * (matches - finished.Count) / matches,9:0.0}%{results.Average(r => r.Report.Accuracy),10:P0}"
        + $"{finished.Average(r => r.Report.Authority),10:0}{finished.Average(r => r.Heat),6:0}{results.Average(r => r.Flashpoints),7:0.00}"
        + $"{results.Average(r => r.Big),6:0.00}{100.0 * results.Sum(r => r.BigRight) / Math.Max(1, results.Sum(r => r.Big)),8:0}%"
        + $"{100.0 * calls.Count(c => c.Sight == SightLevel.Sharp) / calls.Count,6:0}%{100.0 * calls.Count(c => c.Sight == SightLevel.Unseen) / calls.Count,7:0}%{(double)calls.Count(c => c.Moment == Moment.FreeKick) / matches,9:0.0}{100.0 * results.Sum(r => r.Up) / calls.Count,4:0}%{100.0 * results.Sum(r => r.Cool) / calls.Count,5:0}%  {verdicts}");
}
