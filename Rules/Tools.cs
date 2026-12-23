using System.Text.Json;

namespace BlameTheRef.Rules;

public enum ToolNeeds { Nothing, AnyCard, RedCard }

/// <summary>
/// The kinds of thing a tool can do. "The player" is always the one the call goes against.
/// </summary>
public enum ToolEffectKind
{
    /// <summary>Changes Heat by the amount.</summary>
    Heat,
    /// <summary>Takes the amount off the Heat this call adds, down to 0. A negative amount adds to it.</summary>
    CutCallHeat,
    /// <summary>Takes the amount off the Authority this call costs, down to 0. A negative amount adds to it.</summary>
    CutCallAuthority,
    /// <summary>Changes Heat by the amount if the call was right, and by its opposite if not. Plays the replay.</summary>
    HeatByReplay,
    /// <summary>Changes Heat by the amount for every card shown this match, this call's included.</summary>
    HeatPerCardShown,
    /// <summary>
    /// 1: the player commits no more fouls. 2: his team's likeliest offender behaves as well.
    /// Below 0: he is wound up and fouls more often.
    /// </summary>
    CalmPlayers,
    /// <summary>His team is owed a favour: the next call against it costs more.</summary>
    OweFavour,
    /// <summary>Draws this many extra tools for the next incident. Below 0 draws fewer.</summary>
    DrawTools,
    /// <summary>The next card shown to the player gives this much extra Nerve, right or wrong.</summary>
    NerveOnNextCard,
    /// <summary>For this many incidents after this one, cards add no Heat. Below 0 they add double.</summary>
    CardsWithoutHeat,
}

/// <summary>One effect of a tool: its amount when played normally, in a right Big Call and in a wrong one.</summary>
public sealed record ToolEffect
{
    public required ToolEffectKind Kind { get; init; }
    public required int Normal { get; init; }
    public required int BigRight { get; init; }
    public required int BigWrong { get; init; }
    /// <summary>For HeatPerCardShown: the most cards that count.</summary>
    public int? CardLimit { get; init; }
}

public sealed record Tool
{
    public required string Id { get; init; }
    public required string Name { get; init; }
    public required int Nerve { get; init; }
    public required ToolNeeds Needs { get; init; }
    public required IReadOnlyList<ToolEffect> Effects { get; init; }

    public bool CanBePlayedWith(Card card) => Needs switch
    {
        ToolNeeds.Nothing => true,
        ToolNeeds.AnyCard => card != Card.None,
        ToolNeeds.RedCard => card == Card.Red,
        _ => throw new InvalidOperationException($"Unknown need {Needs}."),
    };

    /// <summary>Play restarts too fast to ask the linesman.</summary>
    public bool RulesOutLinesman { get; init; }

    /// <summary>This tool lets the player see whether the call was right.</summary>
    public bool PlaysReplay => Effects.Any(e => e.Kind == ToolEffectKind.HeatByReplay);
}

/// <summary>Every tool in the game. The numbers live in Data/tools.json.</summary>
public sealed record ToolBox
{
    public required IReadOnlyList<Tool> Tools { get; init; }

    public Tool this[string id] => Tools.FirstOrDefault(t => t.Id == id)
        ?? throw new KeyNotFoundException($"There is no tool called '{id}'.");

    public static ToolBox Parse(string json)
    {
        var box = GameData.Parse<ToolBox>(json);
        if (box.Tools.Select(t => t.Id).Distinct().Count() != box.Tools.Count)
            throw new JsonException("Two tools share an id.");
        if (box.Tools.Any(t => t.Nerve < 0))
            throw new JsonException("A tool can't cost less than 0 Nerve.");
        if (box.Tools.SelectMany(t => t.Effects).Any(e => (e.Kind == ToolEffectKind.HeatPerCardShown) != e.CardLimit.HasValue))
            throw new JsonException("HeatPerCardShown needs a cardLimit, and nothing else can have one.");
        return box;
    }
}

/// <summary>A referee's own numbers and tools. Brenda's live in Data/brenda.json.</summary>
public sealed record Referee
{
    public required string Name { get; init; }
    public required int Authority { get; init; }
    public required int NervePerCard { get; init; }
    public required int HeatPerCard { get; init; }
    /// <summary>Moving further than this many metres costs one more Leg.</summary>
    public required double ExtraLegBeyond { get; init; }
    public required IReadOnlyList<string> StartingTools { get; init; }
    /// <summary>Tools that can be won later. In Test A they can be swapped in for testing.</summary>
    public required IReadOnlyList<string> Pool { get; init; }
}
