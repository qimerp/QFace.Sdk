namespace QimErp.Shared.Common.Entities.ValueObjects;

public class OrganizationalUnitValueObject
{
    public Guid Id { get; set; }
    public string? Code { get; set; }
    public string Name { get; set; } = string.Empty;
    
    public string? Description { get; set; }
    
    public OrganizationalUnitValueObject() { }
    
    public OrganizationalUnitValueObject(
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

    public static OrganizationalUnitValueObject Create(
        Guid id,
        string name,
        string? code = null,
        string? description = null)
    {
        return new OrganizationalUnitValueObject(id, name, code, description);
    }
}
