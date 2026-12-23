namespace BlameTheRef.Rules;

/// <summary>
/// The only source of randomness in a match. Written out here (SplitMix64) rather than using
/// System.Random, so a seed replays the same match on every machine and .NET version.
/// </summary>
public sealed class Rng
{
    private ulong _state;

    public Rng(ulong seed) => _state = seed;

    public ulong NextULong()
    {
        unchecked
        {
            _state += 0x9E3779B97F4A7C15UL;
            ulong z = _state;
            z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
            z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
            return z ^ (z >> 31);
        }
    }

    /// <summary>From 0 up to, but not including, 1.</summary>
    public double NextDouble() => (NextULong() >> 11) * (1.0 / (1UL << 53));

    /// <summary>A whole number from 0 up to, but not including, <paramref name="exclusiveMax"/>.</summary>
    public int Next(int exclusiveMax)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(exclusiveMax);
        return (int)(NextDouble() * exclusiveMax);
    }

    /// <summary>From <paramref name="low"/> to <paramref name="high"/>.</summary>
    public double Between(double low, double high) => low + NextDouble() * (high - low);

    /// <summary>Picks one item, using exactly one number from the generator. Items with weight 0 are never picked.</summary>
    public T Pick<T>(IEnumerable<T> items, Func<T, double> weightOf)
    {
        var options = items.Select(item => (Item: item, Weight: weightOf(item))).Where(o => o.Weight > 0).ToList();
        var roll = NextDouble() * options.Sum(o => o.Weight);
        foreach (var (item, weight) in options)
        {
            if (roll < weight) return item;
            roll -= weight;
        }
        return options[^1].Item; // Only reached through rounding.
    }
}
