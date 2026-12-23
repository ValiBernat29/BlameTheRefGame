namespace BlameTheRef.Rules;

public sealed record Flashpoint
{
    public required int AtHeat { get; init; }
    public required int Authority { get; init; }
    public required int HeatAfter { get; init; }
}

/// <summary>How a match is set up. The numbers live in Data/match.json.</summary>
public sealed record MatchSettings
{
    public required int Authority { get; init; }
    public required int StartingHeat { get; init; }
    public required Flashpoint Flashpoint { get; init; }
    public required IReadOnlyList<Moment> Moments { get; init; }
}

/// <summary>Everything the player learns straight after a call. Whether it was correct is not here.</summary>
public sealed record CallResult(Effect Effect, bool Flashpoint, int Authority, int Heat, bool Abandoned);

/// <summary>One match: a run of incidents, each answered with a decision.</summary>
public sealed class Match
{
    private readonly GameData _data;
    private readonly Func<Moment, int, Incident> _nextIncident;
    private readonly List<double> _scores = [];

    /// <summary>The same seed and the same decisions always replay the same match.</summary>
    public Match(GameData data, ulong seed) : this(data, IncidentsFrom(data, new Rng(seed))) { }

    /// <summary>A match with chosen incidents. The function receives the moment and the current Heat.</summary>
    public Match(GameData data, Func<Moment, int, Incident> nextIncident)
    {
        _data = data;
        _nextIncident = nextIncident;
        Authority = data.Match.Authority;
        Heat = data.Match.StartingHeat;
        Advance();
    }

    public int Authority { get; private set; }
    public int Heat { get; private set; }

    /// <summary>The incident waiting for a call, or null once the match is over.</summary>
    public Incident? Current { get; private set; }

    public bool Abandoned => Authority == 0;
    public bool IsOver => Current is null;

    /// <summary>The share of correct decisions, from 0 to 1. Stays hidden until the match is over.</summary>
    public double Accuracy => IsOver
        ? _scores.Average()
        : throw new InvalidOperationException("Accuracy is hidden until full time.");

    public CallResult Decide(Decision decision)
    {
        var incident = Current ?? throw new InvalidOperationException("The match is over.");
        var effect = _data.Calls.EffectOf(incident.Situation, decision, Heat);
        _scores.Add(Scoring.Score(incident, decision));

        var flashpoint = _data.Match.Flashpoint;
        var authority = Authority + effect.Authority;
        var heat = Math.Max(0, Heat + effect.Heat);
        var boiledOver = heat >= flashpoint.AtHeat;
        if (boiledOver)
        {
            authority += flashpoint.Authority;
            heat = flashpoint.HeatAfter;
        }
        Authority = Math.Clamp(authority, 0, _data.Match.Authority);
        Heat = heat;

        Advance();
        return new(effect, boiledOver, Authority, Heat, Abandoned);
    }

    private void Advance()
    {
        var played = _scores.Count;
        Current = Abandoned || played == _data.Match.Moments.Count
            ? null
            : _nextIncident(_data.Match.Moments[played], Heat);
    }

    private static Func<Moment, int, Incident> IncidentsFrom(GameData data, Rng rng) =>
        (moment, heat) => data.Incidents.Create(rng, moment, heat);
}
