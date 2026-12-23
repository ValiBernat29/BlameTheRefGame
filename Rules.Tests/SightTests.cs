using BlameTheRef.Rules;
using Xunit;

namespace BlameTheRef.Rules.Tests;

public class SightTests
{
    // Cone 70 degrees, reach 30 m, sharp within 12 m, bodies 0.4 m in radius.
    private static readonly Sight Sight = new(TestMatch.Data.Sight with { BodyRadius = 0.4 });
    private static readonly Stance LookingUp = new(new(0, 0), new(0, 10));

    private static bool Sees(Stance stance, params Spot[] bodies) => Sight.BodiesSeen(stance, bodies)[0];

    [Theory]
    [InlineData(0, 10, true)]
    [InlineData(0, 29.9, true)]
    [InlineData(0, 30.1, false)] // Too far.
    [InlineData(0, -5, false)] // Behind.
    [InlineData(5.7, 10, true)] // 30 degrees off centre.
    [InlineData(8.4, 10, false)] // 40 degrees.
    public void The_cone(double x, double y, bool seen) => Assert.Equal(seen, Sees(LookingUp, new Spot(x, y)));

    [Fact]
    public void The_cone_works_in_every_direction()
    {
        for (var degrees = 0; degrees < 360; degrees += 5)
        {
            var ahead = Spot.FromAngle(degrees * Math.PI / 180);
            Assert.True(Sees(new(new(3, 4), new Spot(3, 4) + ahead), new Spot(3, 4) + ahead * 10));
            Assert.False(Sees(new(new(3, 4), new Spot(3, 4) + ahead), new Spot(3, 4) - ahead * 10));
        }
    }

    [Theory]
    [InlineData(0, false)] // Right behind another player.
    [InlineData(0.35, false)] // Less than half showing.
    [InlineData(0.6, true)] // More than half showing.
    [InlineData(2, true)]
    public void Bodies_cast_blind_spots(double sideways, bool seen) =>
        // The blocker is close behind the line, so the shadow is barely wider than he is.
        Assert.Equal(seen, Sees(LookingUp, new Spot(sideways, 20), new Spot(0, 18.5)));

    [Fact]
    public void A_player_in_front_is_not_hidden_by_one_behind() =>
        Assert.True(Sees(LookingUp, new Spot(0, 10), new Spot(0, 12)));

    [Fact]
    public void A_pair_is_seen_from_the_side_but_not_from_behind_one_of_them()
    {
        Spot[] pair = [new(-0.5, 10), new(0.5, 10)];
        Assert.Equal(SightLevel.Sharp, Sight.LevelOf(LookingUp, pair, 0, 1));
        Assert.Equal(SightLevel.Seen, Sight.LevelOf(new(new(0, -5), new(0, 10)), pair, 0, 1)); // 15 m away.
        Assert.Equal(SightLevel.Unseen, Sight.LevelOf(new(new(-9, 10), new(0, 10)), pair, 0, 1));
        Assert.Equal(SightLevel.Unseen, Sight.LevelOf(LookingUp, [.. pair, new(0, 7)], 0, 1)); // Somebody in the way.
    }

    [Fact]
    public void The_area_in_view_stops_at_bodies()
    {
        var outline = Sight.AreaInView(LookingUp, [new(0, 10)]);
        Assert.Equal(LookingUp.Position, outline[0]);
        Assert.Equal(9.6, outline.Skip(1).Min(p => p.DistanceTo(LookingUp.Position)), tolerance: 0.01);
        Assert.Equal(30, outline.Max(p => p.DistanceTo(LookingUp.Position)), tolerance: 0.01);
    }
}
