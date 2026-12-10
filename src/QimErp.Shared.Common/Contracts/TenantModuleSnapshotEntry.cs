namespace QimErp.Shared.Common.Contracts;

public sealed record TenantModuleSnapshotEntry(
    int Revision,
    IReadOnlyList<string> InstalledModuleKeys);
