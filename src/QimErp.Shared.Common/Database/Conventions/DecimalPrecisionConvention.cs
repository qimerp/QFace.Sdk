using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.Metadata.Conventions;

namespace QimErp.Shared.Common.Database.Conventions;

/// <summary>Decimal columns are numeric(19,4); properties named *Rate are numeric(19,12) so FX and tax rates keep their scale.</summary>
public sealed class DecimalPrecisionConvention : IModelFinalizingConvention
{
    public const int Precision = 19;
    public const int Scale = 4;
    public const int RateScale = 12;

    public void ProcessModelFinalizing(
        IConventionModelBuilder modelBuilder,
        IConventionContext<IConventionModelBuilder> context)
    {
        foreach (var entityType in modelBuilder.Metadata.GetEntityTypes())
        {
            foreach (var property in entityType.GetDeclaredProperties())
            {
                if ((Nullable.GetUnderlyingType(property.ClrType) ?? property.ClrType) != typeof(decimal))
                    continue;

                var scale = property.Name.EndsWith("Rate", StringComparison.Ordinal) ? RateScale : Scale;
                property.Builder.HasPrecision(Precision);
                property.Builder.HasScale(scale);
            }
        }
    }
}
