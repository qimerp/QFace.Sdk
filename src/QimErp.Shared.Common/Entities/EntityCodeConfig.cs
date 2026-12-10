namespace QimErp.Shared.Common.Entities;

/// <summary>Per-tenant, per-entity code format: {Prefix}{Separator}{Year?}{Separator?}{SEQ:PaddingWidth}, e.g. OT-2026-0001.</summary>
public sealed class EntityCodeConfig : GuidAuditableEntity
{

    /// <summary>Logical entity name used as the lookup key. E.g. "Employee", "OvertimeRecord".</summary>
    public string EntityType { get; private set; } = string.Empty;


    /// <summary>Code prefix. E.g. "OT", "EMP", "LN". Empty string is valid.</summary>
    public string Prefix { get; private set; } = string.Empty;

    /// <summary>Separator between segments. E.g. "-", "/", "". Defaults to "-".</summary>
    public string Separator { get; private set; } = "-";

    public bool IncludeYear { get; private set; } = true;

    /// <summary>Minimum digits in the sequence number, zero-padded. Defaults to 4.</summary>
    public int PaddingWidth { get; private set; } = 4;


    public long LastSequence { get; private set; } = 0;

    /// <summary>Highest numeric value seen in manually-entered codes; the manual-to-auto switch continues from it.</summary>
    public long ManualHighWaterMark { get; private set; } = 0;


    public CodeGenerationMode Mode { get; private set; } = CodeGenerationMode.Auto;

    public CodeResetPeriod ResetPeriod { get; private set; } = CodeResetPeriod.Never;

    public string? LastResetPeriodKey { get; private set; }

    private EntityCodeConfig() { }


    public static EntityCodeConfig Create(
        string tenantId,
        string entityType,
        string prefix = "",
        string separator = "-",
        bool includeYear = true,
        int paddingWidth = 4,
        CodeGenerationMode mode = CodeGenerationMode.Auto,
        CodeResetPeriod resetPeriod = CodeResetPeriod.Never)
    {
        if (string.IsNullOrWhiteSpace(entityType))
            throw new ArgumentException("EntityType cannot be empty.", nameof(entityType));
        if (paddingWidth < 1 || paddingWidth > 20)
            throw new ArgumentOutOfRangeException(nameof(paddingWidth), "PaddingWidth must be between 1 and 20.");

        var config = new EntityCodeConfig
        {
            Id = CreateId(),
            TenantId = tenantId,
            EntityType = entityType.Trim(),
            Prefix = prefix.Trim(),
            Separator = separator,
            IncludeYear = includeYear,
            PaddingWidth = paddingWidth,
            Mode = mode,
            ResetPeriod = resetPeriod,
            LastSequence = 0,
            ManualHighWaterMark = 0,
        };
        config.AsActive();
        return config;
    }


    public void UpdateFormat(string prefix, string separator, bool includeYear, int paddingWidth)
    {
        if (paddingWidth < 1 || paddingWidth > 20)
            throw new ArgumentOutOfRangeException(nameof(paddingWidth));
        Prefix = prefix.Trim();
        Separator = separator;
        IncludeYear = includeYear;
        PaddingWidth = paddingWidth;
    }

    public void SetMode(CodeGenerationMode mode) => Mode = mode;

    public void SetResetPeriod(CodeResetPeriod period) => ResetPeriod = period;

    public void SetManualHighWaterMark(long value)
    {
        if (value > ManualHighWaterMark)
            ManualHighWaterMark = value;
        if (value > LastSequence)
            LastSequence = value;
    }

    /// <summary>A company's first config must continue the tenant-wide sequence, never re-issue codes already handed out.</summary>
    public void SeedSequenceFrom(EntityCodeConfig source)
    {
        LastSequence = source.LastSequence;
        ManualHighWaterMark = source.ManualHighWaterMark;
        LastResetPeriodKey = source.LastResetPeriodKey;
    }

    public void MarkSequenceReset(string periodKey)
    {
        LastSequence = 0;
        LastResetPeriodKey = periodKey;
    }

    /// <summary>No concurrency protection: relational providers must use the UPDATE ... RETURNING path instead.</summary>
    public long IncrementSequenceBy(int count)
    {
        LastSequence += count;
        return LastSequence;
    }


    /// <summary>Does not advance the sequence; call after reserving the value.</summary>
    public string FormatCode(long sequenceValue, DateTimeOffset? at = null)
    {
        var seq = sequenceValue.ToString().PadLeft(PaddingWidth, '0');
        var date = at ?? DateTimeOffset.UtcNow;

        if (!string.IsNullOrEmpty(Prefix) && IncludeYear)
            return $"{Prefix}{Separator}{date.Year}{Separator}{seq}";

        if (!string.IsNullOrEmpty(Prefix))
            return $"{Prefix}{Separator}{seq}";

        if (IncludeYear)
            return $"{date.Year}{Separator}{seq}";

        return seq;
    }

    /// <summary>Period key for reset detection: "2026" for yearly, "2026-05" for monthly.</summary>
    public string CurrentPeriodKey(DateTimeOffset? at = null)
    {
        var date = at ?? DateTimeOffset.UtcNow;
        return ResetPeriod switch
        {
            CodeResetPeriod.Yearly  => date.Year.ToString(),
            CodeResetPeriod.Monthly => $"{date.Year}-{date.Month:D2}",
            _                       => "never",
        };
    }
}


public enum CodeGenerationMode
{
    Auto,
    Manual,
}

public enum CodeResetPeriod
{
    Never,
    Yearly,
    Monthly,
}
