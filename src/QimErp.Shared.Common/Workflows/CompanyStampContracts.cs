namespace QimErp.Shared.Common.Workflows;

/// <summary>Every module must register this activity on its tenant-setup queue; until it does, enabling multi-company fails and stays off.</summary>
public sealed class CompanyStampRequest
{
    public required string TenantId { get; init; }
    public required string CompanyId { get; init; }
    public string TriggeredBy { get; init; } = string.Empty;
}

public sealed class CompanyStampResult
{
    public bool Success { get; set; }
    public int RowsStamped { get; set; }
    public string? ErrorMessage { get; set; }
}
