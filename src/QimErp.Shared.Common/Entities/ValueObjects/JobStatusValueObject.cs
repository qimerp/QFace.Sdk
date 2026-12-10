namespace QimErp.Shared.Common.Entities.ValueObjects;

public class JobStatusValueObject
{
    public Guid Id { get; set; }
    public string? Code { get; set; }
    public string Name { get; set; } = string.Empty;
    
    public string? Description { get; set; }
    
    public JobStatusValueObject() { }
    
    public JobStatusValueObject(
        Guid id,
        string name,
        string? code = null,
        string? description = null)
    {
        Id = id;
        Name = name;
        Code = code;
        Description = description;
    }

    public static JobStatusValueObject Create(
        Guid id,
        string name,
        string? code = null,
        string? description = null)
    {
        return new JobStatusValueObject(id, name, code, description);
    }
}
