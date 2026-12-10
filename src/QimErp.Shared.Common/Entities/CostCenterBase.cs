namespace QimErp.Shared.Common.Entities;

public abstract class CostCenterBase : GuidAuditableEntity
{
    public string Code { get; protected set; } = string.Empty;
    public string Name { get; protected set; } = string.Empty;
    public string? Description { get; protected set; }

    public bool IsActive => DataStatus == DataState.Active;

    protected CostCenterBase() { }

    protected CostCenterBase(
        Guid id,
        string code,
        string name,
        string? description = null)
    {
        Id = id;
        Code = code;
        Name = name;
        Description = description;
        AsActive();
    }

    public CostCenterBase UpdateInfo(string code, string name, string? description = null)
    {
        if (string.IsNullOrWhiteSpace(code))
            throw new ArgumentException("Cost center code is required", nameof(code));
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Cost center name is required", nameof(name));

        Code = code;
        Name = name;
        Description = description;
        return this;
    }

    public CostCenterBase Activate()
    {
        AsActive();
        return this;
    }

    public new CostCenterBase Deactivate()
    {
        base.Deactivate();
        return this;
    }
}
