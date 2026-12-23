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
        "held-shirt" => $"{i.Defender.Name} held {i.Attacker.Name}'s shirt. A {(i.Situation.InBox ? "penalty" : "free kick")}.",
        "blatant-hold" => $"{i.Defender.Name} all but undressed {i.Attacker.Name}. A {(i.Situation.InBox ? "penalty" : "free kick")} and a yellow.",
        "attacker-pulls" => $"{i.Attacker.Name} was the one doing the pulling. Free kick the other way.",
        _ => i.Truth.Id,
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

    /// <summary>What a tool gives, in two or three words, and then the catch.</summary>
    public static (string Gain, string Catch) Tool(Tool tool)
    {
        string Amount(int effect = 0) => Ui.Signed(tool.Effects[effect].Normal);
        return tool.Id switch
        {
            "stern-lecture" => ("HE BEHAVES", $"No more fouls from him. {Amount()} Heat"),
            "captains-word" => ($"{Amount()} HEAT", "The next call against his team costs more"),
            "quick-restart" => ($"{Amount()} HEAT", "He bears a grudge. No linesman"),
            "whistle-blast" => ($"{Amount()} AUTHORITY", "No catch"),
            "make-an-example" => ($"{Amount()} HEAT", $"Red card only. If you're wrong, +{-tool.Effects[0].Normal}"),
            "take-the-register" => ($"{Amount()} TOOLS", "Next time. Needs a card"),
            "i-saw-that" => ($"{Amount()} NERVE", "When you next book him"),
            "zero-tolerance" => ("COOL CARDS", $"No Heat from cards for {tool.Effects[0].Normal} incidents"),
            "whole-class" => ($"{Amount()} HEAT", $"For each card shown so far, up to {tool.Effects[0].CardLimit}"),
            _ => ("", ""),
        };
    }

    /// <summary>The crowd's reaction. It follows how popular the call was and never hints at whether it was right.</summary>
    public static string Reaction(CallResult result, bool againstHome, int number)
    {
        if (result.Abandoned) return "The players have stopped listening. So has everybody else.";
        if (result.Flashpoint) return "It all boils over. Handbags, then actual bags. Somebody has thrown a pie.";
        string[] lines = (againstHome, result.Effect.Heat) switch
        {
            (true, <= 0) or (false, <= -10) => ["A strange calm settles. Somebody applauds, then looks around, embarrassed.", "The noise drains away. You can hear the tea urn."],
            (true, >= 18) => ["The home end invites you to visit an optician. It is not a polite invitation.", "Four thousand people have just learned your surname.", "A man in row C has gone the colour of the corner flag."],
            (true, _) => ["Boos. Ordinary, workmanlike boos.", "The home bench stands up as one, then sits down in stages.", "'You're having a laugh, ref.' You are not."],
            (false, >= 12) => ["The away bench are on their feet. The home fans offer them directions to the coach park.", "Port Addle's manager mimes writing a letter."],
            _ => ["The home crowd approves, which is worrying in itself.", "Polite applause. Somewhere, a rattle.", "The away fans object, all sixty of them."],
        };
        return lines[number % lines.Length];
    }

    public static (string Title, string Small) HalfTime(string id) => id switch
    {
        "captains" => ("TALK TO THE\nCAPTAINS", "Both of them, sternly"),
        "tunnel" => ("STAND IN\nTHE TUNNEL", "Arms folded. Let them walk past you"),
        "tea" => ("TEA AND A\nSIT-DOWN", "Two sugars"),
        _ => (id, ""),
    };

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
