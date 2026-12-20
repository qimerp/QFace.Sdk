using Microsoft.Extensions.Http;
using System.Net.Http;
using QFace.Sdk.RedisCache.Models;
using QFace.Sdk.RedisCache.Services;
using QFace.Sdk.RedisCache.Services.Providers;

namespace QFace.Sdk.RedisCache.Extensions;

public static class RedisCacheExtensions
{
    public static IServiceCollection AddRedisCache(
        this IServiceCollection services, 
        IConfiguration configuration)
    {
        services.Configure<RedisCacheOptions>(configuration.GetSection("RedisCache"));
        
        services.AddHttpClient("UpstashRedis");
        
        services.AddSingleton<IRedisProvider>(sp => CreateRedisProvider(sp));
        
        services.AddScoped<IRedisCacheService, RedisCacheService>();
        services.AddScoped<IGlobalRedisCacheService, GlobalRedisCacheService>();
        
        return services;
    }
    
    private static IRedisProvider CreateRedisProvider(IServiceProvider serviceProvider)
    {
        var options = serviceProvider.GetRequiredService<IOptions<RedisCacheOptions>>().Value;
        var loggerFactory = serviceProvider.GetRequiredService<ILoggerFactory>();
        var logger = loggerFactory.CreateLogger("RedisCacheExtensions");
        
        logger.LogInformation("Creating Redis provider: {Provider}", options.Provider);
        
        return options.Provider switch
        {
            RedisProvider.Upstash => new UpstashRedisProvider(
                options.Upstash,
                serviceProvider.GetRequiredService<IHttpClientFactory>(),
                loggerFactory.CreateLogger<UpstashRedisProvider>()
            ),
            RedisProvider.StackExchange => new StackExchangeRedisProvider(
                options.StackExchange,
                loggerFactory.CreateLogger<StackExchangeRedisProvider>()
            ),
            _ => throw new ArgumentOutOfRangeException(
                nameof(options.Provider), 
                $"Unknown Redis provider: {options.Provider}")
        };
    }
}

