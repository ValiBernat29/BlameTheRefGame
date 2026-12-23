namespace BlameTheRef.Rules;

public static class Scoring
{
    /// <summary>1 for the right call, a half for the right restart with a card one step out, otherwise 0.</summary>
    public static double Score(Incident incident, Decision decision)
    {
        var truth = incident.Truth;
        var rightRestart = decision.Restart == truth.Restart
            // A foul can be answered by letting play run, but only if there was an advantage to gain.
            || (decision.Restart == Restart.Advantage
                && truth.Restart == Restart.FoulByDefender
                && incident.Situation.AdvantageOn);
        if (!rightRestart) return 0;

        return Math.Abs((int)decision.Card - (int)truth.Card) switch
        {
            0 => 1,
            1 => 0.5,
            _ => 0,
        };
    }
}
