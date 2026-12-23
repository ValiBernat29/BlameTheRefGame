using BlameTheRef.Rules;
using Xunit;
using static BlameTheRef.Rules.Tests.TestMatch;

namespace BlameTheRef.Rules.Tests;

public class FreeKickTests
{
    private static readonly GameData FreeKicksNext = Data with
    {
        Match = Data.Match with { Moments = Enumerable.Range(0, 8).Select(i => i % 2 == 0 ? Moment.OpenPlay : Moment.Corner).ToList() },
    };

    /// <summary>A match that has just given a free kick to the away side.</summary>
    private static Match AtFreeKick(ulong seed = 1, WallMinder minder = WallMinder.Referee, GameData? data = null)
    {
        var match = new Match(data ?? FreeKicksNext, seed, null, request => request.Moment == Moment.OpenPlay
            ? HomeTackle(Card.None) : Data.Incidents.Create(new Rng(seed), request, 2));
        match.Decide(Foul);
        match.MindWall(minder);
        return match;
    }

    private static Zone Trouble(Match match) => match.Scene.Pairs[match.Scene.PairOf(match.Current!.Attacker)].Zone;

    [Fact]
    public void A_free_kick_you_give_is_taken_next()
    {
        var match = AtFreeKick();
        Assert.Equal(Moment.FreeKick, match.Scene.Moment);
        Assert.Equal(Side.Away, match.Scene.Attackers); // Sugden fouled Kettle.
        Assert.Equal(Phase.Positioning, match.Phase);
    }

    [Theory]
    [InlineData(Restart.PlayOn, false)]
    [InlineData(Restart.Advantage, false)]
    [InlineData(Restart.FoulByDefender, true)] // A penalty.
    public void Any_other_call_is_followed_by_a_corner(Restart restart, bool inBox)
    {
        var incident = HomeTackle(Card.None);
        var match = new Match(FreeKicksNext, 1, null, _ => incident with { Situation = incident.Situation with { InBox = inBox, AdvantageOn = true } });
        match.Decide(new(restart));
        Assert.Equal(Moment.Corner, match.Scene.Moment);
    }

    [Fact]
    public void A_dive_gives_the_free_kick_to_the_other_side()
    {
        // In the other half, so near enough to the goal the tackler's side attacks.
        var dive = HomeTackle(Card.None);
        dive = dive with { Situation = dive.Situation with { Where = new(5, 75) } };
        var match = new Match(FreeKicksNext, 1, null, request => request.Moment == Moment.OpenPlay ? dive : Data.Incidents.Create(new Rng(1), request, 2));
        match.Decide(new(Restart.FoulByAttacker));
        Assert.Equal(Side.Home, match.Scene.Attackers);
    }

    [Fact]
    public void Free_kicks_are_set_up_properly()
    {
        for (ulong seed = 0; seed < 300; seed++)
        {
            foreach (var minder in Enum.GetValues<WallMinder>())
            {
                var scene = AtFreeKick(seed, minder).Scene;
                var kick = scene.FreeKick!;
                Assert.Equal(11, scene.Bodies.Select(b => b.Player).Distinct().Count());
                Assert.Equal(4, scene.Pairs.Count);
                Assert.Equal(2, scene.Bodies.Count(b => b.Tell is not null));
                Assert.Single(scene.Bodies, b => b.Player.Name is "Ogden" or "Pike");
                Assert.All(scene.Pairs, p => Assert.Equal(Data.Scenes.PairGap, scene.Spots[p.Attacker].DistanceTo(scene.Spots[p.Defender]), 6));
                Assert.All(scene.Pairs, p => Assert.True(scene.Bodies[p.Attacker].Player.Side == scene.Attackers && scene.Bodies[p.Defender].Player.Side != scene.Attackers));
                Assert.Equal(4, kick.Wall.Count);
                // Everybody in the wall is outside the box, on the pitch, and nobody stands on anybody else.
                Assert.All(kick.Wall, i => Assert.True(scene.Spots[i].Y >= 16.5));
                for (var i = 0; i < scene.Bodies.Count; i++)
                    for (var j = 0; j < i; j++)
                        Assert.True(scene.Spots[i].DistanceTo(scene.Spots[j]) >= 2 * Data.Sight.BodyRadius);
            }
        }
    }

    [Fact]
    public void The_wall_creeps_when_the_linesman_minds_it_and_you_start_by_the_box()
    {
        double Closest(Match m) => m.Scene.FreeKick!.Wall.Min(i => m.Scene.Spots[i].DistanceTo(m.Scene.FreeKick.Ball));
        var match = AtFreeKick();
        Assert.Equal(9.15, Closest(match), 6);
        Assert.InRange(match.Scene.RefereeStart.DistanceTo(match.Scene.FreeKick!.ByWall), 0, 0.001);
        match.MindWall(WallMinder.Linesman);
        Assert.Equal(7.2, Closest(match), 6);
        Assert.InRange(match.Scene.RefereeStart.Y, 14, 16);
        match.MindWall(WallMinder.Referee); // You can change your mind.
        Assert.Equal(9.15, Closest(match), 6);
        match.StandAt(new(match.Scene.RefereeStart, new(0, 6)));
        Assert.Throws<InvalidOperationException>(() => match.MindWall(WallMinder.Linesman));
    }

    [Fact]
    public void Minding_the_wall_yourself_cools_things_and_keeps_it_quiet()
    {
        (double InWall, int Heat) Play(WallMinder minder)
        {
            int inWall = 0, heat = 0;
            for (ulong seed = 0; seed < 2000; seed++)
            {
                var match = AtFreeKick(seed, minder);
                var before = match.Heat;
                match.StandAt(new(match.Scene.RefereeStart, new(0, 6)));
                heat = match.Heat - before;
                if (Trouble(match) == Zone.Wall) inWall++;
                Assert.Equal(Trouble(match) != Zone.Wall, match.Current!.Situation.InBox);
            }
            return (100.0 * inWall / 2000, heat);
        }
        var (mine, myHeat) = Play(WallMinder.Referee);
        var (his, hisHeat) = Play(WallMinder.Linesman);
        Assert.InRange(his, 20, 45);
        Assert.InRange(mine, his * 0.2, his * 0.5);
        Assert.Equal((-5, 0), (myHeat, hisHeat));
    }

    [Fact]
    public void The_linesman_sees_the_wall_or_the_box_but_not_both()
    {
        var zones = new HashSet<Zone>();
        for (ulong seed = 0; seed < 100; seed++)
        {
            var match = AtFreeKick(seed, WallMinder.Linesman);
            match.StandAt(new(match.Scene.RefereeStart, new(0, 6)));
            zones.Add(Trouble(match));
            if (Trouble(match) == Zone.Wall)
            {
                // He says so at once, and nobody has to wait for him.
                Assert.NotNull(match.LinesmanSays);
                Assert.Equal(match.Preview(Foul, Delivery.Plain).IfRight.Heat, (match.Respected ? -3 : 0) + Data.Calls.EffectOf(match.Current!.Situation, Foul, match.Heat).Heat);
            }
            else
            {
                Assert.Null(match.LinesmanSays);
                Assert.NotNull(match.WhyNotAskLinesman());
                Assert.Throws<InvalidOperationException>(() => match.AskLinesman());
            }
        }
        Assert.Contains(Zone.Wall, zones);
        Assert.True(zones.Count > 1);
    }

    /// <summary>However many have been sent off, somebody stands in the wall.</summary>
    [Fact]
    public void There_is_always_a_wall()
    {
        for (var sentOff = 0; sentOff <= 8; sentOff++)
            for (ulong seed = 0; seed < 200; seed++)
            {
                // The troublemakers go last, or there would be nobody left to cause an incident.
                var players = Data.Teams.AtKickOff().GroupBy(p => p.Player.Side)
                    .SelectMany(side => side.OrderBy(p => p.Trouble).Select((p, i) => p with { SentOff = i > 0 && i <= sentOff })).ToList();
                var rng = new Rng(seed);
                var incident = Data.Incidents.Create(rng, new(Moment.FreeKick, 40, players, Side.Home), 2);
                var scene = Data.Scenes.Create(rng, Moment.FreeKick, incident, players, Data.Teams, 0);
                Assert.True(scene.FreeKick!.Wall.Count > 0, $"{sentOff} sent off, seed {seed}: nobody in the wall.");
                Assert.Equal(scene.Bodies.Count, scene.Bodies.Select(b => b.Player).Distinct().Count());
            }
    }

    [Fact]
    public void Nobody_goes_up_for_a_header_in_a_wall()
    {
        for (ulong seed = 0; seed < 500; seed++)
        {
            var match = AtFreeKick(seed, WallMinder.Linesman);
            match.StandAt(new(match.Scene.RefereeStart, new(0, 6)));
            if (Trouble(match) == Zone.Wall) Assert.NotEqual(IncidentKind.Aerial, match.Current!.Situation.Kind);
        }
    }
}
