namespace QimErp.Shared.Common.Entities.ValueObjects;

public class JobTitleValueObject
{
    public Guid Id { get; set; }
    public string? Code { get; set; }
    public string Name { get; set; } = string.Empty;
    
    public string? Description { get; set; }
    
    public JobTitleValueObject() { }
    
    public JobTitleValueObject(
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

    public static JobTitleValueObject Create(
        Guid id,
        string name,
        string? code = null,
        string? description = null)
    {
        return new JobTitleValueObject(id, name, code, description);
    }
}
