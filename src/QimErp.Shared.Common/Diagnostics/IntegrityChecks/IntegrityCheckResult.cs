namespace QimErp.Shared.Common.Diagnostics.IntegrityChecks;

public sealed record IntegrityCheckResult(string CheckName, long Count, IReadOnlyList<string>? SampleIds = null)
{
    /// <summary>Findings this service does not own, keyed by owner. Excluded from <see cref="Count"/> and <see cref="HasFindings"/>.</summary>
    public IReadOnlyDictionary<string, long>? NotOwnedCounts { get; init; }

    public bool HasFindings => Count > 0;

    public static IntegrityCheckResult Clean(string checkName) => new(checkName, 0);
}
