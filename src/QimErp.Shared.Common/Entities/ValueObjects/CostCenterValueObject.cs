namespace QimErp.Shared.Common.Entities.ValueObjects;

public class CostCenterValueObject
{
    public Guid Id { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    
    public string? Description { get; set; }
    
    public CostCenterValueObject() { }
    
    public CostCenterValueObject(
        Guid id,
        string code,
        string name,
        string? description = null)
    {
        Id = id;
        Code = code;
        Name = name;
        Description = description;
    }
}
