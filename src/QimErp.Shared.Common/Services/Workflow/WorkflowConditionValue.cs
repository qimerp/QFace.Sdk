namespace QimErp.Shared.Common.Services.Workflow;

/// <summary>Reads and compares rule values by what they mean, not by how they are written.</summary>
internal static partial class WorkflowConditionValue
{
    private static readonly string[] MomentFormats =
    [
        "yyyy-MM-dd'T'HH:mmK", "yyyy-MM-dd'T'HH:mm:ss.FFFFFFFK",
        "yyyy-MM-dd HH:mmK", "yyyy-MM-dd HH:mm:ss.FFFFFFFK"
    ];

    public static bool CanHold(WorkflowConditionField field, string value) => field.Type switch
    {
        WorkflowConditionFieldType.Number => ReadNumber(value) is not null,
        WorkflowConditionFieldType.Date => ReadDate(value) is { } date && date.Moment != default,
        WorkflowConditionFieldType.Boolean => bool.TryParse(value, out _),
        WorkflowConditionFieldType.Choice => IsOption(field, value),
        WorkflowConditionFieldType.Id => Guid.TryParse(value, out var id) && id != Guid.Empty,
        WorkflowConditionFieldType.Text => true,
        _ => false
    };

    public static bool IsOption(WorkflowConditionField field, string value) =>
        field.Options is null || field.Options.Contains(value, StringComparer.OrdinalIgnoreCase);

    /// <summary>True for an id or date that was never set, which still holds its .NET default.</summary>
    public static bool IsEmpty(object? value) => value switch
    {
        null => true,
        Guid id => id == Guid.Empty,
        DateTime moment => moment == default,
        DateTimeOffset moment => moment == default,
        DateOnly day => day == default,
        _ => string.IsNullOrWhiteSpace(Text(value))
    };

    /// <summary>Null when either side cannot be read as the field's type.</summary>
    public static int? Compare(WorkflowConditionFieldType type, object actual, string expected) => type switch
    {
        WorkflowConditionFieldType.Number => ReadNumber(actual) is { } left && ReadNumber(expected) is { } right
            ? left.CompareTo(right)
            : null,
        WorkflowConditionFieldType.Date => CompareDates(ReadDate(actual), ReadDate(expected)),
        WorkflowConditionFieldType.Boolean => bool.TryParse(Text(actual), out var left) && bool.TryParse(expected, out var right)
            ? left.CompareTo(right)
            : null,
        WorkflowConditionFieldType.Id => Guid.TryParse(Text(actual), out var left) && Guid.TryParse(expected, out var right)
            ? left.CompareTo(right)
            : null,
        WorkflowConditionFieldType.Choice or WorkflowConditionFieldType.Text =>
            string.Compare(Text(actual), expected, StringComparison.OrdinalIgnoreCase),
        _ => null
    };

    public static string Text(object value) => (Convert.ToString(value, CultureInfo.InvariantCulture) ?? "").Trim();

    private static decimal? ReadNumber(object value) => value switch
    {
        Money { BaseCurrencyAmount: null, ExchangeRate: <= 0 } => null,
        Money money => money.GetBaseCurrencyAmount(),
        AmountWithoutCurrency amount => amount.Amount,
        decimal number => number,
        _ => ParseNumber(Text(value))
    };

    /// <summary>True for "10,500" in a list, which could mean one number or two.</summary>
    public static bool HasUnclearComma(string list) => UnclearComma().IsMatch(list);

    [GeneratedRegex("[0-9],[0-9]{3}(?![0-9])")]
    private static partial Regex UnclearComma();

    private static decimal? ParseNumber(string text) =>
        decimal.TryParse(
            GroupedNumber().IsMatch(text) ? text.Replace(",", "") : text,
            NumberStyles.Float, CultureInfo.InvariantCulture, out var number)
            ? number
            : null;

    // "10,000" is ten thousand; "10,5" and "0,500" stay unreadable because the comma could be a decimal point.
    [GeneratedRegex(@"^[+-]?[1-9][0-9]{0,2}(,[0-9]{3})+(\.[0-9]+)?$")]
    private static partial Regex GroupedNumber();

    private static (DateTime Moment, bool IsDay)? ReadDate(object value)
    {
        switch (value)
        {
            case DateOnly day:
                return (day.ToDateTime(TimeOnly.MinValue), true);
            case DateTimeOffset moment:
                return (moment.UtcDateTime, false);
            case DateTime { Kind: DateTimeKind.Local } moment:
                return (moment.ToUniversalTime(), false);
            case DateTime moment:
                return (moment, false);
        }

        var text = Text(value);
        if (DateOnly.TryParseExact(text, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
            return (date.ToDateTime(TimeOnly.MinValue), true);

        return DateTime.TryParseExact(
            text, MomentFormats, CultureInfo.InvariantCulture,
            DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out var parsed)
            ? (parsed, false)
            : null;
    }

    /// <summary>A date without a time stands for that whole UTC day.</summary>
    private static int? CompareDates((DateTime Moment, bool IsDay)? actual, (DateTime Moment, bool IsDay)? expected)
    {
        if (actual is not { } left || expected is not { } right)
            return null;

        return left.IsDay || right.IsDay
            ? left.Moment.Date.CompareTo(right.Moment.Date)
            : left.Moment.CompareTo(right.Moment);
    }
}
