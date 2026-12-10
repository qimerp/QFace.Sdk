namespace QimErp.Shared.Common.Entities;

public abstract class OrganizationalUnitBase : GuidAuditableEntity
{
    public string Name { get; protected set; } = string.Empty;
    public string? Code { get; protected set; }
    public string? Description { get; protected set; }

    public bool IsActive => DataStatus == DataState.Active;

    protected OrganizationalUnitBase() { }

    protected OrganizationalUnitBase(
        Guid id,
        string name,
        string? code = null,
        string? description = null)
    {
        Id = id;
        Name = name;
        Code = code;
        Description = description;
        AsActive();
    }

    public OrganizationalUnitBase UpdateInfo(string name, string? code = null, string? description = null)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Organizational unit name is required", nameof(name));

        Name = name;
        Code = code;
        Description = description;
        return this;
    }

    public OrganizationalUnitBase Activate()
    {
        AsActive();
        return this;
    }

    public new OrganizationalUnitBase Deactivate()
    {
        base.Deactivate();
        return this;
    }
}
