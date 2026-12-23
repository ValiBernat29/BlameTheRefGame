using System.Text.Json;
using System.Text.Json.Serialization;

namespace BlameTheRef.Rules;

/// <summary>An effect for each side a call can go against.</summary>
public record SidedEffect
{
    public required Effect Home { get; init; }
    public required Effect Away { get; init; }

    public Effect Against(Side side) => side == Side.Home ? Home : Away;
}

public sealed record CallRow : SidedEffect
{
    public required IncidentKind Incident { get; init; }
    public required Restart Restart { get; init; }
}

public sealed record AngryCrowd : SidedEffect
{
    public required int FromHeat { get; init; }
}

/// <summary>How every call moves Authority and Heat. The numbers live in Data/calls.json.</summary>
public sealed record CallTable
{
    public required IReadOnlyList<CallRow> Rows { get; init; }
    public required SidedEffect Penalty { get; init; }
    public required SidedEffect Yellow { get; init; }
    public required SidedEffect Red { get; init; }
    public required AngryCrowd AngryCrowd { get; init; }

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        Converters = { new JsonStringEnumConverter(allowIntegerValues: false) },
    };

    public static CallTable LoadDefault()
    {
        using var stream = typeof(CallTable).Assembly.GetManifestResourceStream("calls.json")
            ?? throw new InvalidOperationException("calls.json is missing from the Rules library.");
        using var reader = new StreamReader(stream);
        return Parse(reader.ReadToEnd());
    }

    public static CallTable Parse(string json)
    {
        var table = JsonSerializer.Deserialize<CallTable>(json, JsonOptions)
            ?? throw new JsonException("The call table is empty.");
        var duplicate = table.Rows.GroupBy(r => (r.Incident, r.Restart)).FirstOrDefault(g => g.Count() > 1);
        if (duplicate is not null)
            throw new JsonException($"The call table has two rows for {duplicate.Key}.");
        return table;
    }

    /// <summary>Every decision the referee can make about this incident.</summary>
    public IEnumerable<Decision> DecisionsFor(Situation situation) =>
        from restart in Enum.GetValues<Restart>()
        from card in Enum.GetValues<Card>()
        let decision = new Decision(restart, card)
        where IsOffered(situation, decision)
        select decision;

    public bool IsOffered(Situation situation, Decision decision) =>
        // Playing on says nobody did anything wrong, so there is nobody to book.
        !(decision.Restart == Restart.PlayOn && decision.Card != Card.None)
        && RowFor(situation, decision.Restart) is not null;

    /// <summary>
    /// The cost of a call, using only what is public: the situation, the decision and the Heat
    /// before the call. The truth is not an input, so the result can't reveal it.
    /// </summary>
    public Effect EffectOf(Situation situation, Decision decision, int heatBeforeCall)
    {
        if (!IsOffered(situation, decision))
            throw new ArgumentException($"{decision} can't be given for {situation}.", nameof(decision));

        var against = situation.GoesAgainst(decision.Restart);
        var effect = RowFor(situation, decision.Restart)!.Against(against);
        effect += decision.Card switch
        {
            Card.None => default,
            Card.Yellow => Yellow.Against(against),
            Card.Red => Red.Against(against),
            _ => throw new ArgumentOutOfRangeException(nameof(decision)),
        };
        if (heatBeforeCall >= AngryCrowd.FromHeat)
            effect += AngryCrowd.Against(against);
        return effect;
    }

    private SidedEffect? RowFor(Situation situation, Restart restart) =>
        situation.InBox && restart == Restart.FoulByDefender
            ? Penalty
            : Rows.FirstOrDefault(r => r.Incident == situation.Kind && r.Restart == restart);
}
