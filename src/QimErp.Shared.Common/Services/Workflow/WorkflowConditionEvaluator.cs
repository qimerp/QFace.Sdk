namespace QimErp.Shared.Common.Services.Workflow;

/// <summary>The one reading of an approval rule, shared by document saves, the preview and the settings check.</summary>
public static class WorkflowConditionEvaluator
{
    /// <summary>Why the rule can never be checked, in words for the person reading it; null when it can.</summary>
    public static string? Problem(Type documentType, WorkflowTriggerCondition condition)
    {
        if (string.IsNullOrWhiteSpace(condition.Field))
            return "A rule does not name a field.";

        return WorkflowConditionField.Find(documentType, condition.Field) is { } field
            ? Problem(field, condition)
            : $"The rule on {condition.Field} names a field this document does not have.";
    }

    public static string? Problem(WorkflowConditionField field, WorkflowTriggerCondition condition)
    {
        if (field.Type == WorkflowConditionFieldType.Unsupported)
            return $"{field.Name} cannot be used in a rule.";
        if (!Supports(field.Type, condition.Operator))
            return $"The rule on {field.Name} uses a comparison that field does not support.";

        if (condition.Logic is { } logic && !Enum.IsDefined(logic))
            return $"The rule on {field.Name} is joined to the rule above by neither And nor Or.";

        var expected = ExpectedValues(condition);
        if (expected.Count == 0)
            return field.CanBeEmpty && condition.Operator is WorkflowOperators.Equals or WorkflowOperators.NotEquals
                ? null
                : $"The rule on {field.Name} needs a value.";

        if (field.Type == WorkflowConditionFieldType.Number
            && condition.Operator is WorkflowOperators.In or WorkflowOperators.NotIn
            && WorkflowConditionValue.HasUnclearComma(condition.Value!))
            return $"The rule on {field.Name} lists numbers unclearly. Write each number without separators and put a space after each comma.";

        return expected.All(value => CouldMatch(field, condition.Operator, value))
            ? null
            : $"The rule on {field.Name} has a value that field cannot have.";
    }

    /// <summary>Null means undecided: the actual value cannot settle the rule, for example an empty amount in "greater than" or a choice that is not one of the options.</summary>
    public static bool? Decide(WorkflowConditionField field, WorkflowTriggerCondition condition, object? actual)
    {
        var expected = ExpectedValues(condition);
        var isEmpty = WorkflowConditionValue.IsEmpty(actual);
        if (expected.Count == 0)
            return condition.Operator switch
            {
                WorkflowOperators.Equals => isEmpty,
                WorkflowOperators.NotEquals => !isEmpty,
                _ => null
            };

        if (isEmpty)
            return IsOrdered(condition.Operator) ? null : condition.Operator is WorkflowOperators.NotEquals or WorkflowOperators.NotIn;

        var text = WorkflowConditionValue.Text(actual!);
        if (field.Type == WorkflowConditionFieldType.Choice && !WorkflowConditionValue.IsOption(field, text))
            return null;

        return condition.Operator switch
        {
            WorkflowOperators.Equals or WorkflowOperators.In => EqualsAny(field.Type, actual!, expected),
            WorkflowOperators.NotEquals or WorkflowOperators.NotIn => !EqualsAny(field.Type, actual!, expected),
            WorkflowOperators.Contains or WorkflowOperators.StartsWith or WorkflowOperators.EndsWith =>
                HasPart(condition.Operator, text, expected[0]),
            _ => IsInOrder(condition.Operator, WorkflowConditionValue.Compare(field.Type, actual!, expected[0]))
        };
    }

    /// <summary>Top to bottom: "A or B and C" is (A or B) and C. An undecided rule leaves the answer undecided only when it could change it.</summary>
    public static bool? Combine(
        IReadOnlyList<WorkflowTriggerCondition> conditions,
        Func<WorkflowTriggerCondition, bool?> decide)
    {
        if (conditions.Count == 0)
            return true;

        var result = decide(conditions[0]);
        foreach (var condition in conditions.Skip(1))
        {
            var next = decide(condition);
            result = condition.Logic == WorkflowLogicOperator.Or ? result | next : result & next;
        }

        return result;
    }

    private static bool Supports(WorkflowConditionFieldType type, WorkflowOperators @operator) => @operator switch
    {
        WorkflowOperators.Equals or WorkflowOperators.NotEquals => true,
        WorkflowOperators.In or WorkflowOperators.NotIn => type != WorkflowConditionFieldType.Boolean,
        WorkflowOperators.Contains or WorkflowOperators.StartsWith or WorkflowOperators.EndsWith =>
            type is WorkflowConditionFieldType.Text or WorkflowConditionFieldType.Choice,
        _ => IsOrdered(@operator) && type is WorkflowConditionFieldType.Number or WorkflowConditionFieldType.Date
    };

    private static bool CouldMatch(WorkflowConditionField field, WorkflowOperators @operator, string value) =>
        IsPart(@operator)
            ? field.Options is null || field.Options.Any(option => HasPart(@operator, option, value))
            : WorkflowConditionValue.CanHold(field, value);

    private static bool IsPart(WorkflowOperators @operator) => @operator is
        WorkflowOperators.Contains or WorkflowOperators.StartsWith or WorkflowOperators.EndsWith;

    private static bool HasPart(WorkflowOperators @operator, string text, string part) => @operator switch
    {
        WorkflowOperators.StartsWith => text.StartsWith(part, StringComparison.OrdinalIgnoreCase),
        WorkflowOperators.EndsWith => text.EndsWith(part, StringComparison.OrdinalIgnoreCase),
        _ => text.Contains(part, StringComparison.OrdinalIgnoreCase)
    };

    private static bool IsOrdered(WorkflowOperators @operator) => @operator is
        WorkflowOperators.GreaterThan or WorkflowOperators.LessThan
        or WorkflowOperators.GreaterThanOrEqual or WorkflowOperators.LessThanOrEqual;

    private static List<string> ExpectedValues(WorkflowTriggerCondition condition)
    {
        const StringSplitOptions trimmed = StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries;
        if (condition.Operator is WorkflowOperators.In or WorkflowOperators.NotIn)
            return [.. (condition.Value ?? "").Split(',', trimmed)];

        return string.IsNullOrWhiteSpace(condition.Value) ? [] : [condition.Value.Trim()];
    }

    private static bool? EqualsAny(WorkflowConditionFieldType type, object actual, List<string> expected)
    {
        bool? result = false;
        foreach (var value in expected)
            result |= WorkflowConditionValue.Compare(type, actual, value) is { } order ? order == 0 : null;
        return result;
    }

    private static bool? IsInOrder(WorkflowOperators @operator, int? order) => (@operator, order) switch
    {
        (_, null) => null,
        (WorkflowOperators.GreaterThan, { } value) => value > 0,
        (WorkflowOperators.LessThan, { } value) => value < 0,
        (WorkflowOperators.GreaterThanOrEqual, { } value) => value >= 0,
        (WorkflowOperators.LessThanOrEqual, { } value) => value <= 0,
        _ => null
    };
}
