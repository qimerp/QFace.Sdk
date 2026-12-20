namespace QimErp.Shared.Common.Entities;

public abstract class StationBase : GuidAuditableEntity
{
    public string Name { get; protected set; } = string.Empty;
    public string? Code { get; protected set; }
    public Guid? OrganizationalUnitId { get; protected set; }

    public bool IsActive => DataStatus == DataState.Active;

    protected StationBase() { }

    protected StationBase(
        Guid id,
        string name,
        string? code = null)
    {
        Id = id;
        Name = name;
        Code = code;
        AsActive();
    }

    public StationBase UpdateInfo(string name, string? code = null)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Station name is required", nameof(name));

        Name = name;
        Code = code;
        return this;
    }

    public StationBase WithOrganizationalUnit(Guid? organizationalUnitId)
    {
        OrganizationalUnitId = organizationalUnitId;
        return this;
    }

    public StationBase Activate()
    {
        AsActive();
        return this;
    }

    public new StationBase Deactivate()
    {
        base.Deactivate();
        return this;
    }
}
