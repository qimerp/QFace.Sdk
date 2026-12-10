namespace QimErp.Shared.Common.Entities;

/// <summary>Values must stay aligned with the Platform RetentionPolicy catalog.</summary>
public enum RetentionClass
{
    Transient = 0,
    Operational = 1,
    Statutory = 2,
    Permanent = 3,
}
