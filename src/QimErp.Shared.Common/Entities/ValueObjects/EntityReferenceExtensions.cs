namespace QimErp.Shared.Common.Entities.ValueObjects;

public static class EntityReferenceExtensions
{
    public static EntityReference ToEntityReference(this EmployeeBase employee)
    {
        if (employee == null)
            throw new ArgumentNullException(nameof(employee));

        return EntityReference.ForEmployee(
            employee.Id,
            employee.Code,
            $"{employee.FirstName} {employee.LastName}".Trim());
    }

    public static EntityReference ToEntityReference(this EmployeeValueObject employee)
    {
        if (employee == null)
            throw new ArgumentNullException(nameof(employee));

        return EntityReference.ForEmployee(
            employee.Id,
            employee.Code,
            employee.Name);
    }
}
