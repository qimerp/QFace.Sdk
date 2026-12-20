using QimErp.Shared.Common.Database;

namespace QimErp.Shared.Common.Extensions;

public static class DbContextWithOutboxTemporalExtension
{
    /// <summary>Temporal is wired only when Temporal:Address is configured.</summary>
    public static IServiceCollection AddDbContextWithOutboxAndTemporal<TContext>(
        this IServiceCollection services,
        string connectionString,
        IConfiguration configuration)
        where TContext : ApplicationDbContext<TContext>
    {
        services.AddDbContextWithOutbox<TContext>(connectionString, configuration);
        services.AddTemporalWorkflow(configuration);
        return services;
    }
}
