namespace BlameTheRef.Rules;

public static class Scoring
{
    /// <summary>1 for the right call, a half for the right restart with a card one step out, otherwise 0.</summary>
    public static double Score(Incident incident, Decision decision)
    {
        var truth = incident.Truth;
        if (decision.Restart == truth.Restart) return CardScore(decision.Card, truth.Card);

        // A foul can be answered by letting play run, but only if there was an advantage to gain.
        if (decision.Restart != Restart.Advantage || truth.Restart != Restart.FoulByDefender || !incident.Situation.AdvantageOn) return 0;
        var due = truth.AfterAdvantage ?? truth.Card;
        // Law 12.4 (p. 120): never for serious foul play. Sending him off anyway is half of the right answer.
        return due == Card.Red ? decision.Card == Card.Red ? 0.5 : 0 : CardScore(decision.Card, due);
    }

    private static double CardScore(Card shown, Card due) => Math.Abs((int)shown - (int)due) switch { 0 => 1, 1 => 0.5, _ => 0 };
}
