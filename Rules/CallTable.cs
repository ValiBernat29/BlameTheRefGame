using System.Text.Json;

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

    public static CallTable Parse(string json)
    {
        var table = GameData.Parse<CallTable>(json);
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
        effect += CardEffect(decision.Card, against);
        if (heatBeforeCall >= AngryCrowd.FromHeat)
            effect += AngryCrowd.Against(against);
        return effect;
    }

    /// <summary>The part of a call's cost that comes from its card.</summary>
    public Effect CardEffect(Card card, Side against) => card switch
    {
        Card.None => default,
        Card.Yellow => Yellow.Against(against),
        Card.Red => Red.Against(against),
        _ => throw new ArgumentOutOfRangeException(nameof(card)),
    };

    private SidedEffect? RowFor(Situation situation, Restart restart) =>
        situation.InBox && restart == Restart.FoulByDefender
            ? Penalty
            // The crowd doesn't care what kind of challenge it was. Only a tussle at a set piece is its own thing.
            : Rows.FirstOrDefault(r => r.Restart == restart
                && r.Incident == (situation.Kind == IncidentKind.ShirtPull ? IncidentKind.ShirtPull : IncidentKind.Challenge));
}
