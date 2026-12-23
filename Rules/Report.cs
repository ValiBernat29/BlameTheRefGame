namespace BlameTheRef.Rules;

public sealed record Ratings
{
    public required int HighAuthority { get; init; }
    public required double Accurate { get; init; }
    public required double FailedBelow { get; init; }
}

public enum Verdict { Respected, PopularButWrong, RightButHated, OutOfYourDepth, Failed, Abandoned }

/// <summary>One call, looked back on at full time.</summary>
public sealed record ReviewedCall(Moment Moment, Incident Incident, SightLevel Sight, Decision Decision, double Score, bool TooSlow = false);

/// <summary>What the referee finds out when the match is over.</summary>
public sealed record FullTimeReport(Verdict Verdict, double Accuracy, int Authority, IReadOnlyList<ReviewedCall> Calls)
{
    public static Verdict VerdictFor(int authority, double accuracy, Ratings ratings) =>
        authority == 0 ? Verdict.Abandoned
        : accuracy < ratings.FailedBelow ? Verdict.Failed
        : (authority >= ratings.HighAuthority, accuracy >= ratings.Accurate) switch
        {
            (true, true) => Verdict.Respected,
            (true, false) => Verdict.PopularButWrong,
            (false, true) => Verdict.RightButHated,
            (false, false) => Verdict.OutOfYourDepth,
        };
}
