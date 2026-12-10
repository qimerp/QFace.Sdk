using System.ComponentModel.DataAnnotations;

namespace QimErp.Shared.Common.Diagnostics.IntegrityChecks;

public class IntegrityCheckRunnerOptions
{
    public const string SectionName = "IntegrityCheckRunner";

    [Range(1, 2_592_000, ErrorMessage = "PollingIntervalSeconds must be between 1 and 2,592,000 (30 days)")]
    public int PollingIntervalSeconds { get; set; } = 86_400;
}
