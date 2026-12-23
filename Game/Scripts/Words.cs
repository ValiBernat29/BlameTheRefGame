namespace BlameTheRef.Game;

/// <summary>Everything the game says. Dry, British, played straight.</summary>
internal static class Words
{
    /// <summary>What really happened, in one line.</summary>
    public static string Truth(Incident i)
    {
        var (a, d) = (i.Attacker.Name, i.Defender.Name);
        return i.Truth.Id switch
        {
            "clean-tackle" => $"{d} won the ball cleanly, and {a} fell over the leg.",
            "stumble" => $"{a} tripped over {a}. Nobody touched him, and he wasn't pretending.",
            "careless-tackle" => $"{d} was late and caught {a}'s ankle.",
            "ball-then-man" => $"{d} got the ball, and then all of {a}.",
            "reckless-tackle" => $"{d} went through {a}'s shins.",
            "violent-tackle" => $"{d} went in studs up on {a}'s knee.",
            "dive" => $"Nobody touched {a}. He dived.",
            "shoulder" => $"Shoulder to shoulder. {d} was stronger.",
            "clipped-heels" => $"{d} clipped {a}'s heels.",
            "push" => $"{d} put both hands in {a}'s back.",
            "pull-back" => $"{d} pulled {a} back by the shirt.",
            "hand-off" => $"{a} put a hand in {d}'s face.",
            "running-dive" => $"{d} never touched {a}. He dived.",
            "fair-header" => $"{a} and {d} both went for the ball. They bumped.",
            "climbing" => $"{d} climbed all over {a}.",
            "loose-elbow" => $"{d} jumped with an arm out, into {a}'s face.",
            "swung-elbow" => $"{d} swung an elbow at {a}.",
            "backs-in" => $"{a} never jumped. He backed into {d} and tipped him over.",
            "off-the-chest" => $"It hit {d} on the chest, never the arm.",
            "arm-tucked" => $"It hit {d}'s arm, which was tucked in against him.",
            "arm-out" => $"It hit {d}'s arm, which was stuck out.",
            "hand-to-ball" => $"{d} put his hand to the ball.",
            "attacker-handles" => $"It came back off {d}, and {a} controlled it with his arm.",
            "fair-tussle" => $"{a} and {d}, six of one.",
            "hand-on-shirt" => $"{d} had a hand on {a}'s shirt, but {a} jumped freely.",
            "held-shirt" => $"{d} held {a} down by the shirt.",
            "blatant-hold" => $"{d} all but undressed {a}.",
            "attacker-pulls" => $"{a} was the one doing the pulling.",
            _ => i.Truth.Id,
        };
    }

    /// <summary>The call it deserved.</summary>
    public static string Due(Incident i)
    {
        var due = Call(new(i.Truth.Restart, i.Truth.Card), i);
        return i.Situation.AdvantageOn && i.Truth.Restart == Rules.Restart.FoulByDefender && i.Truth.AfterAdvantage != Card.Red
            ? $"{due}, or advantage{(i.Truth.AfterAdvantage == Card.None ? "" : " and a yellow after")}" : due;
    }

    /// <summary>The reasons, from the Laws of the Game 2026/27.</summary>
    public static IEnumerable<string> Why(Incident i) => i.Grounds.Select(ground => ground switch
    {
        Ground.NoOffence => i.Truth.Id switch
        {
            "arm-tucked" => "The arm didn't make his body bigger: no offence (p. 116)",
            "off-the-chest" => "Only the arm below the armpit counts as handball (p. 116)",
            "hand-on-shirt" => "It is only holding if it stops him moving (glossary)",
            "shoulder" => "A fair charge: shoulder to shoulder, going for the ball (p. 119)",
            _ => "Contact, or falling over, is not an offence (p. 115)",
        },
        Ground.Careless => "Careless: a foul, no card (p. 115)",
        Ground.Reckless => "Reckless, no thought for his safety: yellow (p. 115)",
        Ground.ExcessiveForce => "Excessive force: red (p. 115)",
        Ground.Push => "Pushing: a foul (p. 115)",
        Ground.Hold => "Holding that stops him moving: a foul (p. 116)",
        Ground.HoldAtSetPiece => "Holding at a set piece, with the ball in play: a foul and a yellow (p. 230)",
        Ground.Strike => "A hand in the face: a foul (p. 115)",
        Ground.HandBigger => "The arm made his body bigger: handball (p. 116)",
        Ground.HandDeliberate => "Hand to ball, on purpose: handball (p. 116)",
        Ground.Simulation => "Simulation: yellow (p. 122)",
        Ground.StopsPromisingAttack => "It stopped a promising attack: yellow (p. 122)",
        Ground.PromisingAttackButPenalty => "It stopped a promising attack, but the penalty makes up for that: no extra card (p. 122)",
        Ground.DeniesObviousChance => "It denied an obvious chance: red (p. 123)",
        _ => "It denied an obvious chance, but it's a penalty and he meant to play fair: yellow, not red (p. 124)",
    });

    /// <summary>Where it was and what was on. Everybody in the ground can see this.</summary>
    public static string Place(Incident i)
    {
        var s = i.Situation;
        if (s.SetPiece) return s.InBox ? "In the box. A foul on the attacker is a penalty" : "In the wall, outside the box";
        var where = s.InBox ? "In the box" : s.Where.Y > 70 ? "Deep in his own half" : s.Where.Length > 45 ? "In midfield" : $"{s.Where.Length:0} m from goal";
        var cover = s.Covering switch { 0 => "nobody covering", 1 => "1 defender covering", var n => $"{n} defenders covering" };
        var worth = s.Attack switch { Attack.ObviousChance => "AN OBVIOUS CHANCE", Attack.Promising => "A PROMISING ATTACK", _ when s.Kind == IncidentKind.Aerial => "nobody had the ball", _ => "no real attack yet" };
        return $"{where}, {cover}: {worth}";
    }

    /// <summary>The Laws as far as Brenda needs them.</summary>
    public static IEnumerable<(string Name, string Text)> LawBook(GameData data)
    {
        var attack = data.Incidents.Attack;
        yield return ("CARELESS", "Late, or clumsy. A foul, no card.");
        yield return ("RECKLESS", "Didn't care if he hurt him. YELLOW. Getting the ball first is no excuse for what comes after.");
        yield return ("EXCESSIVE", "Could have broken something: studs on a knee, a swung elbow. RED.");
        yield return ("RUNNING", "Shoulder to shoulder is fair. Hands in the back, a held shirt or clipped heels are not. A hand in the face is reckless.");
        yield return ("IN THE AIR", "Bumping is fair if both go for the ball. Climbing on him isn't, and nor is backing in under him.");
        yield return ("HANDBALL", "Arm out, or hand to ball: a foul. Arm tucked in, or off the chest: play on.");
        yield return ("HOLDING", "Only if it stops him moving. At a corner or free kick it's a YELLOW too.");
        yield return ("DIVING", "YELLOW. Falling over your own feet isn't diving.");
        yield return ("A PROMISING ATTACK", $"Within {attack.PromisingWithin:0} m, {attack.PromisingCover} or fewer covering. Any foul that stops one: YELLOW. Not for a penalty, if he went for the ball or didn't mean the handball.");
        yield return ("AN OBVIOUS CHANCE", $"Within {attack.ObviousWithin:0} m, in the middle, nobody covering. Any foul that stops one: RED. For a penalty, if he went for the ball or didn't mean the handball: YELLOW.");
        yield return ("ADVANTAGE", "Only if a team-mate is clear. Then the attack wasn't stopped: no yellow for that, and a yellow in place of a red. Never for a dangerous foul.");
    }

    public static string Call(Decision d, Incident i)
    {
        var restart = d.Restart switch
        {
            Rules.Restart.PlayOn => "Play on",
            Rules.Restart.Advantage => "Advantage",
            Rules.Restart.FoulByDefender => (i.Situation.InBox ? "Penalty, foul by " : "Free kick, foul by ") + i.Defender.Name,
            _ => $"Free kick against {i.Attacker.Name}",
        };
        return d.Card == Card.None ? restart : $"{restart}, {d.Card.ToString().ToLowerInvariant()} card";
    }

    /// <summary>What the linesman says. From far away he won't go as far as a card.</summary>
    public static string Advice(Advice says, Incident i) =>
        Call(new(says.Restart, says.Card ?? Card.None), i) + (says.Card is null && says.Restart != Rules.Restart.PlayOn ? ". Couldn't tell you how bad" : "");

    /// <summary>What a tool gives, in two or three words, and then the catch.</summary>
    public static (string Gain, string Catch) Tool(Tool tool)
    {
        string Amount(int effect = 0) => Ui.Signed(tool.Effects[effect].Normal);
        return tool.Id switch
        {
            "stern-lecture" => ("HE BEHAVES", $"No more fouls from him. {Amount()} Heat"),
            "captains-word" => ($"{Amount()} HEAT", "The next call against his team costs more"),
            "quick-restart" => ($"{Amount()} HEAT", "He bears a grudge. No linesman"),
            "whistle-blast" => ($"{Amount()} AUTHORITY", $"It goes right through people: {Amount(1)} Heat"),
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
