namespace QimErp.Shared.Common.Services.Workflow;

public interface IFeatureFlagService
{
    Task<bool> IsEnabledAsync(string flagName, string? tenantId = null, CancellationToken cancellationToken = default);
}
