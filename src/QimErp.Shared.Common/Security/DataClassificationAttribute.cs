namespace QimErp.Shared.Common.Security;

[AttributeUsage(AttributeTargets.Property | AttributeTargets.Field, AllowMultiple = false, Inherited = true)]
public sealed class DataClassificationAttribute(DataClassification classification) : Attribute
{
    public DataClassification Classification { get; } = classification;
}
