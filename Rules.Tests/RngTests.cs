using Xunit;
using BlameTheRef.Rules;

namespace BlameTheRef.Rules.Tests;

public class RngTests
{
    [Fact]
    public void Matches_the_published_SplitMix64_sequence()
    {
        var rng = new Rng(1234567);
        ulong[] expected =
        [
            6457827717110365317, 3203168211198807973, 9817491932198370423,
            4593380528125082431, 16408922859458223821,
        ];
        Assert.Equal(expected, expected.Select(_ => rng.NextULong()));
    }

    [Fact]
    public void Same_seed_gives_the_same_numbers_and_another_seed_does_not()
    {
        static int[] Roll(ulong seed)
        {
            var rng = new Rng(seed);
            return Enumerable.Range(0, 100).Select(_ => rng.Next(1000)).ToArray();
        }

        Assert.Equal(Roll(42), Roll(42));
        Assert.NotEqual(Roll(42), Roll(43));
    }

    [Fact]
    public void Next_stays_in_range_and_reaches_every_value_about_equally()
    {
        var rng = new Rng(7);
        var counts = new int[6];
        for (int i = 0; i < 60_000; i++) counts[rng.Next(6)]++;
        Assert.All(counts, c => Assert.InRange(c, 9_500, 10_500));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Next_rejects_an_empty_range(int max) =>
        Assert.Throws<ArgumentOutOfRangeException>(() => new Rng(1).Next(max));
}
