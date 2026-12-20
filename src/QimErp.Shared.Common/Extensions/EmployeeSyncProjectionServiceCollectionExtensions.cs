using QimErp.Shared.Common.Services.Employees;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace QimErp.Shared.Common.Extensions;

public static class EmployeeSyncProjectionServiceCollectionExtensions
{
    public static IServiceCollection AddEmployeeSyncProjectionClient(this IServiceCollection services)
    {
        services.TryAddSingleton(TimeProvider.System);
        services.AddHttpClient(EmployeeSyncProjectionClient.HttpClientName);
        services.AddScoped<IEmployeeSyncProjectionClient, EmployeeSyncProjectionClient>();
        return services;
    }
}