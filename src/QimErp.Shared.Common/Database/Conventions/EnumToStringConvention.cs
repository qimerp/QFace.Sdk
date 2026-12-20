using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.Metadata.Conventions;

namespace QimErp.Shared.Common.Database.Conventions;

/// <summary>Stores CLR enums as strings unless a property already has an explicit conversion.</summary>
public sealed class EnumToStringConvention : IModelFinalizingConvention
{
    public void ProcessModelFinalizing(
        IConventionModelBuilder modelBuilder,
        IConventionContext<IConventionModelBuilder> context)
    {
        foreach (var entityType in modelBuilder.Metadata.GetEntityTypes())
        {
            foreach (var property in entityType.GetDeclaredProperties())
            {
                var clrType = property.ClrType;
                var enumType = Nullable.GetUnderlyingType(clrType) ?? clrType;
                if (!enumType.IsEnum)
                    continue;

                var conventionProperty = (IConventionProperty)property;
                if (conventionProperty.GetValueConverterConfigurationSource()
                    is ConfigurationSource.Explicit)
                {
                    continue;
                }

                if (property.GetValueConverter() is not null)
                    continue;

                var converterType = typeof(EnumToStringConverter<>).MakeGenericType(enumType);
                var converter = (ValueConverter)Activator.CreateInstance(converterType)!;
                property.SetValueConverter(converter);
            }
        }
    }
}
