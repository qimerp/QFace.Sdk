namespace QimErp.Shared.Common.Services.Workflow;

public enum WorkflowConditionFieldType
{
    Unsupported,
    Text,
    Number,
    Date,
    Boolean,
    Choice,
    Id
}

/// <summary>A document field an approval rule can check. Options are the only values a Choice can hold. Money is checked in the company's currency, so a foreign amount must carry its exchange rate and a company-currency amount must have rate 1.</summary>
public sealed record WorkflowConditionField(
    string Name,
    WorkflowConditionFieldType Type,
    bool CanBeEmpty = true,
    IReadOnlyList<string>? Options = null)
{
    /// <summary>Null when the document has no such field.</summary>
    public static WorkflowConditionField? Find(Type documentType, string name) =>
        FindProperty(documentType, name) is { } property ? For(property) : null;

    internal static PropertyInfo? FindProperty(Type documentType, string name)
    {
        var readable = documentType
            .GetProperties(BindingFlags.Public | BindingFlags.Instance)
            .Where(p => p.GetMethod is { IsPublic: true } && p.GetIndexParameters().Length == 0)
            .ToList();

        var exact = readable.Where(p => p.Name == name).ToList();
        if (exact.Count > 0)
            return exact.MaxBy(p => InheritanceDepth(p.DeclaringType));

        var ignoringCase = readable.Where(p => string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase)).ToList();
        return ignoringCase.Count == 1 ? ignoringCase[0] : null;
    }

    private static WorkflowConditionField For(PropertyInfo property)
    {
        if (property.Name == nameof(AuditableEntity.EntityStatusName))
            return new(property.Name, WorkflowConditionFieldType.Choice, true, Enum.GetNames<DataState>());

        var underlying = Nullable.GetUnderlyingType(property.PropertyType);
        var type = underlying ?? property.PropertyType;
        var fieldType = TypeOf(type);
        return new(
            property.Name,
            fieldType,
            underlying is not null || !type.IsValueType
                || fieldType is WorkflowConditionFieldType.Id or WorkflowConditionFieldType.Date,
            type.IsEnum ? Enum.GetNames(type) : null);
    }

    private static WorkflowConditionFieldType TypeOf(Type type)
    {
        if (type.IsEnum)
            return type.IsDefined(typeof(FlagsAttribute), false)
                ? WorkflowConditionFieldType.Unsupported
                : WorkflowConditionFieldType.Choice;
        if (type == typeof(string))
            return WorkflowConditionFieldType.Text;
        if (type == typeof(Guid))
            return WorkflowConditionFieldType.Id;
        if (type == typeof(bool))
            return WorkflowConditionFieldType.Boolean;
        if (type == typeof(DateTime) || type == typeof(DateTimeOffset) || type == typeof(DateOnly))
            return WorkflowConditionFieldType.Date;
        if (type == typeof(Money) || type == typeof(AmountWithoutCurrency))
            return WorkflowConditionFieldType.Number;

        return System.Type.GetTypeCode(type) is >= TypeCode.SByte and <= TypeCode.Decimal
            ? WorkflowConditionFieldType.Number
            : WorkflowConditionFieldType.Unsupported;
    }

    private static int InheritanceDepth(Type? type)
    {
        var depth = 0;
        for (var current = type; current is not null; current = current.BaseType)
            depth++;
        return depth;
    }
}
