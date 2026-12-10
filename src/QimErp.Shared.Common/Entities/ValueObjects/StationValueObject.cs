namespace QimErp.Shared.Common.Entities.ValueObjects;

public class StationValueObject
{
    public Guid Id { get; set; }
    public string? Code { get; set; }
    public string Name { get; set; } = string.Empty;
    
    public StationValueObject() { }
    
    public StationValueObject(
        Guid id,
        string name,
        string? code = null)
    {
        Id = id;
        Name = name;
        Code = code;
    }

    public static StationValueObject Create(
        Guid id,
        string name,
        string? code = null)
    {
        return new StationValueObject(id, name, code);
    }
}
