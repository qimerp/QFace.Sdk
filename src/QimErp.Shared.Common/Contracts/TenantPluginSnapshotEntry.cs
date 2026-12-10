namespace QimErp.Shared.Common.Contracts;

public sealed record TenantPluginSnapshotEntry(
    int Revision,
    IReadOnlyList<string> InstalledPluginKeys);
