namespace QimErp.Shared.Common.Services.Workflow;

public static class WorkflowTriggerConditionEvaluator
{
    /// <summary>Throws <see cref="WorkflowTriggerConditionException"/> when a rule cannot be checked; it is never read as "not met".</summary>
    public static bool EvaluateAll(IWorkflowEnabled entity, IEnumerable<WorkflowTriggerCondition> conditions)
    {
        var rules = conditions.ToList();
        var type = entity.GetType();
        foreach (var rule in rules)
        {
            if (WorkflowConditionEvaluator.Problem(type, rule) is { } problem)
                throw WorkflowTriggerConditionException.BrokenRule(entity, problem);
        }

        var undecided = new List<string>();
        return WorkflowConditionEvaluator.Combine(rules, rule =>
        {
            var decided = WorkflowConditionEvaluator.Decide(
                WorkflowConditionField.Find(type, rule.Field)!,
                rule,
                WorkflowConditionField.FindProperty(type, rule.Field)!.GetValue(entity));
            if (decided is null)
                undecided.Add(rule.Field);
            return decided;
        }) ?? throw WorkflowTriggerConditionException.UnclearFields(entity, undecided.Distinct());
    }

    /// <summary>Kept for step conditions inside running approvals; changing its answers breaks their replay.</summary>
    public static bool EvaluateValue(object? actualValue, WorkflowOperators @operator, object expectedValue)
    {
        return @operator switch
        {
            WorkflowOperators.Equals => Equals(actualValue, expectedValue?.ToString()) ||
                                        Equals(actualValue?.ToString(), expectedValue?.ToString()),
            WorkflowOperators.NotEquals => !Equals(actualValue, expectedValue?.ToString()) &&
                                         !Equals(actualValue?.ToString(), expectedValue?.ToString()),
            WorkflowOperators.GreaterThan => CompareValues(actualValue, expectedValue) > 0,
            WorkflowOperators.LessThan => CompareValues(actualValue, expectedValue) < 0,
            WorkflowOperators.GreaterThanOrEqual => CompareValues(actualValue, expectedValue) >= 0,
            WorkflowOperators.LessThanOrEqual => CompareValues(actualValue, expectedValue) <= 0,
            WorkflowOperators.Contains => actualValue?.ToString()?.Contains(expectedValue?.ToString() ?? "", StringComparison.OrdinalIgnoreCase) == true,
            WorkflowOperators.StartsWith => actualValue?.ToString()?.StartsWith(expectedValue?.ToString() ?? "", StringComparison.OrdinalIgnoreCase) == true,
            WorkflowOperators.EndsWith => actualValue?.ToString()?.EndsWith(expectedValue?.ToString() ?? "", StringComparison.OrdinalIgnoreCase) == true,
            _ => false
        };
    }

    private static int CompareValues(object? actualValue, object expectedValue)
    {
        if (actualValue is IComparable comparable && TryConvertComparable(expectedValue, actualValue.GetType(), out var converted))
            return comparable.CompareTo(converted);

        if (decimal.TryParse(actualValue?.ToString(), out var actualDecimal) &&
            decimal.TryParse(expectedValue?.ToString(), out var expectedDecimal))
            return actualDecimal.CompareTo(expectedDecimal);

        return 0;
    }

    private static bool TryConvertComparable(object expectedValue, Type targetType, out object? converted)
    {
        converted = null;
        try
        {
            if (targetType.IsEnum && expectedValue is string enumString)
            {
                converted = Enum.Parse(targetType, enumString, ignoreCase: true);
                return true;
            }

            converted = Convert.ChangeType(expectedValue, targetType, CultureInfo.InvariantCulture);
            return true;
        }
        catch
        {
            return false;
        }
    }
}
