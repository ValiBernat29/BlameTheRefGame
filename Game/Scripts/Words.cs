namespace BlameTheRef.Game;

/// <summary>Everything the game says. Dry, British, played straight.</summary>
internal static class Words
{
    public static string Truth(Incident i) => i.Truth.Id switch
    {
        "clean-tackle" => $"{i.Defender.Name} won the ball cleanly.",
        "careless-tackle" => $"{i.Defender.Name} caught {i.Attacker.Name} late. A foul, nothing more.",
        "reckless-tackle" => $"{i.Defender.Name} went through {i.Attacker.Name}'s shin. Reckless: a yellow.",
        "violent-tackle" => $"{i.Defender.Name} went in studs up on {i.Attacker.Name}'s knee. A red, all day long.",
        "dive" => $"Nobody touched {i.Attacker.Name}. A dive: a yellow.",
        "fair-tussle" => $"{i.Attacker.Name} and {i.Defender.Name}, six of one. Play on.",
        "held-shirt" => $"{i.Defender.Name} held {i.Attacker.Name}'s shirt. A penalty.",
        "blatant-hold" => $"{i.Defender.Name} all but undressed {i.Attacker.Name}. A penalty and a yellow.",
        "attacker-pulls" => $"{i.Attacker.Name} was the one doing the pulling. Free kick out.",
        _ => i.Truth.Id,
    };

    public static string Headline(Incident i, SightLevel sight) => (sight, i.Situation.Kind) switch
    {
        (SightLevel.Unseen, _) => $"Something happened between {i.Attacker.Name} and {i.Defender.Name}",
        (_, IncidentKind.ShirtPull) => $"{i.Attacker.Name} and {i.Defender.Name} get to know each other",
        _ => $"{i.Attacker.Name} goes down under {i.Defender.Name}'s challenge",
    };

    public static string View(SightLevel sight) => sight switch
    {
        SightLevel.Sharp => "SHARP VIEW: close and clear. You'll see it twice, and this call costs less Authority.",
        SightLevel.Seen => "IN VIEW: you saw it once, at full speed, from a distance.",
        _ => "UNSEEN: you were looking at somebody's back. You can guess, or ask.",
    };

    public static string Restart(Restart restart, Incident i) => restart switch
    {
        Rules.Restart.PlayOn => "Play on\nnothing in it",
        Rules.Restart.Advantage => i.Situation.AdvantageOn ? "Advantage\na team-mate is clear" : "Advantage\nnobody is clear",
        Rules.Restart.FoulByDefender => $"Foul by {i.Defender.Name}\n{(i.Situation.InBox ? "PENALTY" : "free kick")}",
        _ => $"Foul by {i.Attacker.Name}\n{(i.Situation.Kind == IncidentKind.Challenge ? "he dived" : "free kick out")}",
    };

    public static string Call(Decision d, Incident i)
    {
        var restart = d.Restart switch
        {
            Rules.Restart.PlayOn => "Play on",
            Rules.Restart.Advantage => "Advantage",
            Rules.Restart.FoulByDefender => (i.Situation.InBox ? "Penalty, foul by " : "Free kick, foul by ") + i.Defender.Name,
            _ => $"Free kick, {(i.Situation.Kind == IncidentKind.Challenge ? "dive" : "foul")} by {i.Attacker.Name}",
        };
        return d.Card == Card.None ? restart : $"{restart}, {d.Card.ToString().ToLowerInvariant()} card";
    }

    public static string Tool(string id) => id switch
    {
        "stern-lecture" => "He commits no more fouls today. +6 Heat while the crowd waits.",
        "captains-word" => "\u221212 Heat. His team is owed a favour: the next call against them costs more.",
        "quick-restart" => "This call adds 10 less Heat. No linesman, and he bears a grudge.",
        "whistle-blast" => "This call costs 5 less Authority.",
        "make-an-example" => "Red card only. Plays the replay: \u221230 Heat if you're right, +30 if not.",
        "take-the-register" => "Any card. Draw 2 more tools for the next incident.",
        "i-saw-that" => "The next card you show him pays 4 extra Nerve.",
        "zero-tolerance" => "Your cards add no Heat for the next 3 incidents.",
        "whole-class" => "\u22124 Heat for every card shown so far, up to 5.",
        _ => "",
    };

    /// <summary>The crowd's reaction. It follows how popular the call was and never hints at whether it was right.</summary>
    public static string Reaction(CallResult result, bool againstHome, int number)
    {
        if (result.Abandoned) return "The players have stopped listening. So has everybody else.";
        if (result.Flashpoint) return "It all boils over. Handbags, then actual bags. Somebody has thrown a pie.";
        string[] lines = (againstHome, result.Effect.Heat) switch
        {
            (_, <= 0) => ["A strange calm settles. Somebody applauds, then looks around, embarrassed.", "The noise drains away. You can hear the tea urn."],
            (true, >= 18) => ["The home end invites you to visit an optician. It is not a polite invitation.", "Four thousand people have just learned your surname.", "A man in row C has gone the colour of the corner flag."],
            (true, _) => ["Boos. Ordinary, workmanlike boos.", "The home bench stands up as one, then sits down in stages.", "'You're having a laugh, ref.' You are not."],
            (false, >= 12) => ["The away bench are on their feet. The home fans offer them directions to the coach park.", "Port Addle's manager mimes writing a letter."],
            _ => ["The home crowd approves, which is worrying in itself.", "Polite applause. Somewhere, a rattle.", "The away fans object, all sixty of them."],
        };
        return lines[number % lines.Length];
    }

    public static (string Title, string Text) Verdict(Verdict verdict) => verdict switch
    {
        Rules.Verdict.Respected => ("RESPECTED", "You got it right and they let you. Nobody will remember your name, which is the highest praise there is."),
        Rules.Verdict.PopularButWrong => ("POPULAR BUT WRONG", "They cheered you off the pitch. The back room has asked for your phone number."),
        Rules.Verdict.RightButHated => ("RIGHT BUT HATED", "You were right. A steward will walk you to your car. He suggests you walk quickly."),
        Rules.Verdict.OutOfYourDepth => ("OUT OF YOUR DEPTH", "Wrong and unpopular. There is a refresher course on Tuesday. Bring a pencil."),
        Rules.Verdict.Failed => ("FAILED MATCH", "Fewer than four calls in ten were right. The assessor's pen ran out."),
        _ => ("MATCH ABANDONED", "Your Authority ran out before the clock did. The disciplinary panel would like a word."),
    };
}
