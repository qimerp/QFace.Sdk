using System.Text.Json.Serialization;
using Carter;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.Http.Json;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi.Models;
using OpenTelemetry;
using OpenTelemetry.Metrics;
using OpenTelemetry.Trace;
using QFace.Sdk.AI.Services;
using QFace.Sdk.RedisCache.Extensions;
using QFace.Sdk.RedisCache.Models;
using QFace.Sdk.Temporal.Interceptors;
using QimErp.Shared.Common.Authorization;
using QimErp.Shared.Common.Behaviours;
using QimErp.Shared.Common.Database;
using QimErp.Shared.Common.Integrations.GoogleWorkspace;
using QimErp.Shared.Common.Integrations.Microsoft365;
using QimErp.Shared.Common.Logging;
using QimErp.Shared.Common.Middlewares;
using QimErp.Shared.Common.Services.AI;
using QimErp.Shared.Common.Services.Knowledge;
using QimErp.Shared.Common.Services.TenantSetup;
using QimErp.Shared.Common.Options;
using QimErp.Shared.Common.Outbox;
using QimErp.Shared.Common.Services.Cache;
using QimErp.Shared.Common.Services.MultiTenancy;
using QimErp.Shared.Common.Services.TenantActivity;
using QimErp.Shared.Common.Services.Workflow;
using Swashbuckle.AspNetCore.SwaggerUI;

namespace QimErp.Shared.Common.Extensions;

public static class SharedServiceCollectionExtensions
{
    public static IServiceCollection AddQimErpConfiguration(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddQimErpConfigurationWithDefaults();
        services.Configure<FrontendSettings>(configuration.GetSection(FrontendSettings.SectionName));
        services.Configure<SystemOptions>(configuration.GetSection(SystemOptions.SectionName));
        return services;
    }

    /// <summary>Registers QimErp options with defaults, for hosts without IConfiguration.</summary>
    public static IServiceCollection AddQimErpConfigurationWithDefaults(this IServiceCollection services)
    {
        services.Configure<FrontendSettings>(_ => { });
        services.Configure<SystemOptions>(_ => { });
        return services;
    }

    public static void AddApplicationTestDbContext<TContext>(
        this IServiceCollection services, string connectionString) where TContext : DbContext
    {
        var descriptor = services.SingleOrDefault(s => s.ServiceType == typeof(DbContextOptions<TContext>));
        if (descriptor is not null)
        {
            services.Remove(descriptor);
        }

        services.AddDbContext<TContext>(options =>
        {
            var dataSourceBuilder = new NpgsqlDataSourceBuilder(connectionString);
            dataSourceBuilder.EnableDynamicJson();
            var dataSource = dataSourceBuilder.Build();
            options.UseQimErpNpgsql(dataSource);
        });
    }

    public static IServiceCollection RegisterMediatR(
        this IServiceCollection services, Assembly[] allCurrentAssemblies)
    {
        services.AddMediatR(cfg =>
        {
            cfg.RegisterServicesFromAssemblies(allCurrentAssemblies);
        });

        services.TryAddScoped<AnonymousRequestContext>();
        services.AddTransient(typeof(IPipelineBehavior<,>), typeof(LoggingBehaviour<,>));
        services.AddTransient(typeof(IPipelineBehavior<,>), typeof(TracingBehaviour<,>));

        return services;
    }
    /// <summary>Registers DbContext with the transactional outbox; modules must add a migration for the OutboxMessages table.</summary>
    public static IServiceCollection AddDbContextWithOutbox<TContext>(
        this IServiceCollection services, string connectionString, IConfiguration? configuration = null, bool enableVector = false) where TContext : ApplicationDbContext<TContext>
    {
        if (configuration != null)
            services.AddQimErpConfiguration(configuration);
        else
            services.AddQimErpConfigurationWithDefaults();

        services.TryAddScoped<ICurrentUserService, DesignTimeCurrentUserService>();
        services.AddScoped<ITenantContext, TenantContext>();
        services.AddScoped<ICompanyContext, CompanyContext>();

        NpgsqlDataSource? vectorDataSource = null;
        if (enableVector)
        {
            var dataSourceBuilder = new NpgsqlDataSourceBuilder(connectionString);
            dataSourceBuilder.UseVector();
            vectorDataSource = dataSourceBuilder.Build();
        }

        services
            .AddScoped<AuditEntitySaveChangesInterceptor>()
            .AddDbContext<TContext>((provider, options) =>
        {
#pragma warning disable CS0618
            NpgsqlConnection.GlobalTypeMapper.EnableDynamicJson();
#pragma warning restore CS0618
            if (vectorDataSource is not null)
            {
                options.UseQimErpNpgsql(vectorDataSource, npgsqlOptions => npgsqlOptions.UseVector());
            }
            else
            {
                options.UseQimErpNpgsql(connectionString);
            }
            options.EnableSensitiveDataLogging(false);
            options.EnableDetailedErrors(false);
            options.ConfigureWarnings(warnings => warnings.Ignore(
                RelationalEventId.CommandExecuting,
                RelationalEventId.CommandExecuted));
            var interceptor = provider.GetRequiredService<AuditEntitySaveChangesInterceptor>();
            options.AddInterceptors(interceptor);
        });

        services.AddScoped<IWorkflowAwareContext>(provider =>
            provider.GetRequiredService<TContext>());

        services.AddTransactionalOutbox<TContext>(configuration);

        return services;
    }

    [Obsolete("Standalone Consumer hosts are retired. Host Temporal workers in WebApi; use ConsumerUserContextService for activity audit context.")]
    public static IServiceCollection AddDbContextWithOutboxConsumer<TContext>(
        this IServiceCollection services, string connectionString, IConfiguration? configuration = null) where TContext : ApplicationDbContext<TContext>
    {
        if (configuration != null)
            services.AddQimErpConfiguration(configuration);
        else
            services.AddQimErpConfigurationWithDefaults();

        services.AddSingleton<TenantContext>();
        services.AddSingleton<ITenantContext>(sp => sp.GetRequiredService<TenantContext>());
        services.AddSingleton<ITenantScopeSetter>(
            sp => sp.GetRequiredService<TenantContext>());
        // Singleton is safe only because CompanyContext keeps its scope in a static AsyncLocal.
        services.AddSingleton<CompanyContext>();
        services.AddSingleton<ICompanyContext>(sp => sp.GetRequiredService<CompanyContext>());
        services.AddSingleton<ICompanyScopeSetter>(sp => sp.GetRequiredService<CompanyContext>());
        services.AddSingleton<ConsumerUserContextService>();
        services.AddSingleton<ICurrentUserService>(sp => sp.GetRequiredService<ConsumerUserContextService>());
        services.AddSingleton<ITenantContextSetter>(sp => sp.GetRequiredService<ConsumerUserContextService>());

        services
            .AddScoped<AuditEntitySaveChangesInterceptor>()
            .AddDbContext<TContext>((provider, options) =>
            {
    #pragma warning disable CS0618
            NpgsqlConnection.GlobalTypeMapper.EnableDynamicJson();
#pragma warning restore CS0618
                options.UseQimErpNpgsql(connectionString);
                options.EnableSensitiveDataLogging(false);
                options.EnableDetailedErrors(false);
                options.ConfigureWarnings(warnings => warnings.Ignore(
                    RelationalEventId.CommandExecuting,
                    RelationalEventId.CommandExecuted));
                var interceptor = provider.GetRequiredService<AuditEntitySaveChangesInterceptor>();
                options.AddInterceptors(interceptor);
            });
        services.AddScoped<IWorkflowAwareContext>(provider =>
            provider.GetRequiredService<TContext>());

        services.AddTransactionalOutbox<TContext>(configuration);

        return services;
    }

    public const string CorsOriginsKey = "Cors:AllowedOrigins";
    public const string DefaultCorsPolicy = "ConfiguredOrigins";
    public const string SignalRCorsPolicy = "SignalRCors";

    /// <summary>Allows only origins listed under Cors:AllowedOrigins; Development also allows any localhost origin.</summary>
    public static IServiceCollection AddCorsConfig(this IServiceCollection services, IConfiguration? configuration = null)
    {
        services.AddCors();
        services.AddOptions<Microsoft.AspNetCore.Cors.Infrastructure.CorsOptions>()
            .Configure<IHostEnvironment, IConfiguration>((options, environment, appConfiguration) =>
            {
                var allowedOrigins = (configuration ?? appConfiguration).GetSection(CorsOriginsKey).Get<string[]>() ?? [];
                var allowLocalhost = environment.IsDevelopment();

                bool IsAllowed(string origin) =>
                    allowedOrigins.Contains(origin, StringComparer.OrdinalIgnoreCase)
                    || (allowLocalhost && IsLocalhostOrigin(origin));

                options.AddPolicy(DefaultCorsPolicy, policy => policy
                    .SetIsOriginAllowed(IsAllowed)
                    .AllowAnyMethod()
                    .AllowAnyHeader());

                options.AddPolicy(SignalRCorsPolicy, policy => policy
                    .SetIsOriginAllowed(IsAllowed)
                    .AllowAnyMethod()
                    .AllowAnyHeader()
                    .AllowCredentials());
            });
        return services;
    }

    private static bool IsLocalhostOrigin(string origin) =>
        Uri.TryCreate(origin, UriKind.Absolute, out var uri)
        && (uri.IsLoopback || uri.Host.Equals("localhost", StringComparison.OrdinalIgnoreCase));

    public static IServiceCollection AddSwaggerDocumentation(this IServiceCollection services,
        Assembly apiAssembly, string title, string version = "v1", string? description = null)
    {
        services.AddEndpointsApiExplorer();
        services.AddSwaggerGen(options =>
        {
            options.SwaggerDoc(version, new OpenApiInfo
            {
                Title = title,
                Version = version,
                Description = description ?? $"{title} API Documentation"
            });

            options.CustomSchemaIds(type =>
            {
                if (type.IsGenericType)
                {
                    string genericTypeName = type.GetGenericTypeDefinition().Name;
                    var typeArguments = type.GetGenericArguments();
                    var typeArgumentNames = typeArguments.Select(t =>
                    {
                        return t.IsGenericType ? $"{t.GetGenericTypeDefinition().Name}_{string.Join("_", t.GetGenericArguments().Select(ta => ta.Name))}" : t.Name;
                    }).ToArray();

                    return $"{genericTypeName}_{string.Join("_", typeArgumentNames)}";
                }

                if (type.DeclaringType != null)
                {
                    string className = type.Name;
                    string declaringTypeName = type.DeclaringType.Name;
                    string nameSpace = type.Namespace?.Split('.').SkipLast(1).LastOrDefault() ?? "";
                    return $"{nameSpace}_{declaringTypeName}_{className}";
                }

                string simpleClassName = type.Name;
                string simpleNameSpace = type.FullName?.Split('.').SkipLast(1).LastOrDefault() ?? "";
                return $"{simpleNameSpace}_{simpleClassName}";
            });

            options.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
            {
                Description = "JWT Authorization header using the Bearer scheme. Example: \"Authorization: Bearer {token}\"",
                Name = "Authorization",
                In = ParameterLocation.Header,
                Type = SecuritySchemeType.ApiKey,
                Scheme = "Bearer"
            });

            options.AddSecurityRequirement(new OpenApiSecurityRequirement
            {
            {
                new OpenApiSecurityScheme
                {
                    Reference = new OpenApiReference
                    {
                        Type = ReferenceType.SecurityScheme,
                        Id = "Bearer"
                    }
                },
                Array.Empty<string>()
            }
            });

            string xmlFile = $"{apiAssembly.GetName().Name}.xml";
            string xmlPath = Path.Combine(AppContext.BaseDirectory, xmlFile);
            if (File.Exists(xmlPath))
            {
                options.IncludeXmlComments(xmlPath);
            }

            options.DocInclusionPredicate((docName, description) => true);
        });

        return services;
    }

    internal static bool ShouldEnableSwaggerDocumentation(
        IHostEnvironment environment,
        IConfiguration configuration) =>
        environment.IsDevelopment() || configuration.GetValue<bool>("Swagger:Enabled");

    public static void UseSwaggerDocumentation(this WebApplication app,
        string title,
        string version = "v1")
    {
        var services = ((IApplicationBuilder)app).ApplicationServices;
        var environment = services.GetRequiredService<IHostEnvironment>();
        var configuration = services.GetRequiredService<IConfiguration>();
        if (!ShouldEnableSwaggerDocumentation(environment, configuration))
        {
            return;
        }

        app.UseSwagger();
        app.UseSwaggerUI(options =>
        {
            var proxyPath = configuration["Swagger:ProxyPath"] ??
                           Environment.GetEnvironmentVariable("SWAGGER_PROXY_PATH");

            var swaggerEndpoint = !string.IsNullOrEmpty(proxyPath)
                ? $"{proxyPath}/swagger/{version}/swagger.json"
                : $"/swagger/{version}/swagger.json";

            options.SwaggerEndpoint(swaggerEndpoint, $"{title} {version}");
            options.RoutePrefix = "swagger";
            options.DisplayRequestDuration();
            options.DocExpansion(DocExpansion.None);
            options.DefaultModelsExpandDepth(-1);
        });
    }

    public static void UseAppSecurity(this WebApplication app, IConfiguration configuration)
    {
        app.UseCorrelationId();
        app.UseRequestLogging(configuration);
        app.UseResponseLogging(configuration);

        app.UseAntiforgery();

        app.UseCors(DefaultCorsPolicy);
        var httpsPort = configuration["HTTPS_PORT"]
            ?? configuration["ASPNETCORE_HTTPS_PORT"];
        var aspNetCoreUrls = configuration["ASPNETCORE_URLS"];
        var hasHttpsBinding = !string.IsNullOrWhiteSpace(httpsPort)
            || (!string.IsNullOrWhiteSpace(aspNetCoreUrls)
                && aspNetCoreUrls.Contains("https://", StringComparison.OrdinalIgnoreCase));

        if (hasHttpsBinding)
        {
            app.UseHttpsRedirection();
        }

        app.UseAuthentication();
        app.UseTenantContext();
        app.UseCompanyContext();
        app.UseAuthorization();
        app.UseUserLoggingScope();

        app.MapDefaultEndpoints();
    }
    /// <summary>Does not register OpenTelemetry; call AddQimErpOpenTelemetryDefaults for that.</summary>
    public static IServiceCollection AddCoreServices(this IServiceCollection services,
        IConfiguration configuration,
        Assembly assembly, Assembly? workFlowAssembly = null)
    {

        var isAddWorkflow = workFlowAssembly != null;

        // Carter's single-assembly discovery misses modules that reference Carter only transitively, so list assemblies explicitly.
        var carterAssemblies = isAddWorkflow
            ? new[] { assembly, workFlowAssembly!, typeof(SharedServiceCollectionExtensions).Assembly }
            : new[] { assembly, typeof(SharedServiceCollectionExtensions).Assembly };
        var carterCatalog = new DependencyContextAssemblyCatalog(carterAssemblies);


        services.AddMemoryCache();
        services.AddQimErpConfiguration(configuration);

        services.AddAntiforgery();

        services.TryAddScoped<ITenantContext, TenantContext>();
        services.TryAddScoped<ICompanyContext, CompanyContext>();
        services.TryAddScoped<ITenantModuleAccessService, TenantModuleAccessService>();
        services.TryAddScoped<ITenantPluginAccessService, TenantPluginAccessService>();
        services.TryAddScoped<ITenantKnowledgeAccessService, TenantKnowledgeAccessService>();

        services.AddRedisCache(configuration);

        services.PostConfigure<RedisCacheOptions>(opts =>
        {
            var useFlatConfig = string.IsNullOrWhiteSpace(opts.StackExchange.ConnectionString) ||
                               opts.StackExchange.ConnectionString == "localhost:6379";
            var flatConnectionString = configuration["RedisCache:ConnectionString"];
            if (useFlatConfig && !string.IsNullOrWhiteSpace(flatConnectionString))
            {
                opts.StackExchange.ConnectionString = ToStackExchangeConnectionString(flatConnectionString);
                opts.StackExchange.Database = configuration.GetValue("RedisCache:Database", opts.StackExchange.Database);
                opts.StackExchange.ConnectTimeout = configuration.GetValue("RedisCache:ConnectTimeout", opts.StackExchange.ConnectTimeout);
                opts.StackExchange.SyncTimeout = configuration.GetValue("RedisCache:SyncTimeout", opts.StackExchange.SyncTimeout);
                opts.StackExchange.AbortOnConnectFail = configuration.GetValue("RedisCache:AbortOnConnectFail", opts.StackExchange.AbortOnConnectFail);
            }
        });

        services.AddScoped<IDistributedCacheService, RedisCacheService>();
        services.AddScoped<ICacheService, RedisCacheService>();
        services.AddScoped<ISharedDistributedCacheService, SharedRedisCacheService>();
        if (!configuration.GetValue("RedisCache:Enabled", true))
            services.AddHostedService<RedisCacheDisabledStartupCheck>();
        services.AddHttpClient("microsoft365-graph");
        services.AddHttpClient("microsoft365-token");
        services.AddHttpClient("microsoft365-catalog", client => client.Timeout = TimeSpan.FromSeconds(20))
            .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false });
        services.AddOptions<Microsoft365CatalogOptions>()
            .Bind(configuration.GetSection(Microsoft365CatalogOptions.SectionName));
        services.TryAddSingleton(TimeProvider.System);
        services.AddScoped<Microsoft365ConnectionResolver>();
        services.AddScoped<IMicrosoft365GraphClient, Microsoft365GraphClient>();
        services.AddHttpClient("google-calendar");
        services.AddHttpClient("google-oauth");
        services.AddScoped<IGoogleCalendarClient, GoogleCalendarClient>();
        services.AddSingleton<IAIOptionsProvider, CachedAIOptionsProvider>();
        services.AddAuth(configuration);
        services.AddCorsConfig(configuration);
        services.RegisterMediatR(isAddWorkflow ? [assembly, workFlowAssembly!] : [assembly]);
        services.AddTransient(typeof(IPipelineBehavior<,>), typeof(ValidationPipelineBehavior<,>));
        services.AddCarter(carterCatalog);
        services.AddValidatorsFromAssembly(assembly);
        services.AddHealthChecks()
            .AddCheck("liveness", () => HealthCheckResult.Healthy(), tags: ["live"])
            .AddCheck("readiness", () => HealthCheckResult.Healthy(), tags: ["ready"])
            .AddQimErpRedisHealthCheck();

        services.Configure<JsonOptions>(ApplySharedJsonSerializerOptions);
        services.ConfigureHttpJsonOptions(ApplySharedJsonSerializerOptions);

        services.AddScoped<IWorkflowConfigCacheService, WorkflowConfigCacheService>();
        services.AddScoped<IWorkflowModuleApprovalGate, WorkflowModuleApprovalGate>();
        services.AddScoped<IWorkflowService, WorkflowService>();
        services.AddScoped<IWorkflowValidationService, WorkflowValidationService>();
        services.AddScoped<IDynamicHtmlGenerator, DynamicHtmlGenerator>();
        services.AddScoped<IWorkflowApprovalProcessor, WorkflowApprovalProcessor>();
        services.AddScoped<IWorkflowRejectionProcessor, WorkflowRejectionProcessor>();
        services.AddScoped<IWorkflowReturnProcessor, WorkflowReturnProcessor>();
        services.AddScoped<IWorkflowEntityApprovalHandlerRegistry, WorkflowEntityApprovalHandlerRegistry>();


        return services;
    }

    private static void ApplySharedJsonSerializerOptions(JsonOptions options)
    {
        options.SerializerOptions.PropertyNameCaseInsensitive = true;
        options.SerializerOptions.Converters.Add(new JsonStringEnumConverter(JsonNamingPolicy.CamelCase));
        options.SerializerOptions.Converters.Add(new DateOnlyJsonConverter());
        options.SerializerOptions.Converters.Add(new NullableDateOnlyJsonConverter());
        options.SerializerOptions.WriteIndented = false;
        options.SerializerOptions.DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull;
        options.SerializerOptions.PropertyNamingPolicy = JsonNamingPolicy.CamelCase;
    }

    internal static string ToStackExchangeConnectionString(string connectionString)
    {
        if (string.IsNullOrWhiteSpace(connectionString))
            return connectionString;

        if (!connectionString.StartsWith("redis://", StringComparison.OrdinalIgnoreCase) &&
            !connectionString.StartsWith("rediss://", StringComparison.OrdinalIgnoreCase))
            return connectionString;

        var uri = new Uri(connectionString);
        var port = uri.Port > 0 ? uri.Port : 6379;
        var password = uri.UserInfo?.Split(':').LastOrDefault();
        var parts = new List<string> { $"{uri.Host}:{port}" };
        if (!string.IsNullOrEmpty(password))
            parts.Add($"password={password}");
        if (uri.Scheme.Equals("rediss", StringComparison.OrdinalIgnoreCase))
            parts.Add("ssl=true");
        return string.Join(",", parts);
    }

    public static IServiceCollection AddAuth(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddTransient<Microsoft.AspNetCore.Hosting.IStartupFilter, Security.JwtSecretGuardStartupFilter>();
        services.Configure<JwtSettings>(configuration.GetSection("Jwt"));
        services.AddSingleton(sp => sp.GetRequiredService<IOptions<JwtSettings>>().Value);
        JwtSettings jwtSettings = configuration.GetSection("Jwt").Get<JwtSettings>() ?? throw new InvalidOperationException("JWT settings not found.");
        var accessTokenAuthority = AccessTokenAuthority.Configure(services, configuration);

        services
            .AddAuthorization(options =>
            {
                options.FallbackPolicy = new Microsoft.AspNetCore.Authorization.AuthorizationPolicyBuilder()
                    .RequireAuthenticatedUser()
                    .Build();
            })
            .AddAuthentication(x =>
            {
                x.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
                x.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
            })
            .AddJwtBearer(options =>
            {
                // Validated lazily here so hosts/CLI/tests that don't invoke JwtBearer can still build; startup is enforced outside Dev/Test by JwtSecretGuard.
                var settings = configuration.GetSection("Jwt").Get<JwtSettings>() ?? jwtSettings;
                if (string.IsNullOrWhiteSpace(settings.Secret))
                    throw new InvalidOperationException("Jwt:Secret must be configured.");
                if (string.IsNullOrWhiteSpace(settings.Issuer))
                    throw new InvalidOperationException("Jwt:Issuer must be configured.");
                if (string.IsNullOrWhiteSpace(settings.Audience))
                    throw new InvalidOperationException("Jwt:Audience must be configured.");

                options.RequireHttpsMetadata = false;
                options.SaveToken = true;
                options.TokenValidationParameters = new TokenValidationParameters
                {
                    ClockSkew = TimeSpan.Zero,
                    ValidateIssuer = true,
                    ValidIssuer = settings.Issuer,
                    ValidateAudience = true,
                    ValidAudience = settings.Audience,
                    ValidateIssuerSigningKey = true,
                    IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(settings.Secret)),
                    RequireSignedTokens = true,
                    ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
                    RequireExpirationTime = true,
                    ValidateLifetime = true
                };
                options.Events = new JwtBearerEvents
                {
                    OnTokenValidated = context => accessTokenAuthority?.ValidateAsync(context) ?? Task.CompletedTask,
                    OnAuthenticationFailed = context =>
                    {
                        context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                        return Task.CompletedTask;
                    }
                };
            });

        // Replace, not TryAdd: AddAuthorization already registered the provider PermissionPolicyProvider wraps.
        services.Replace(ServiceDescriptor.Singleton<IAuthorizationPolicyProvider, PermissionPolicyProvider>());
        services.AddScoped<IAuthorizationHandler, PermissionAuthorizationHandler>();

        services.AddHttpContextAccessor();
        // Register UserContextService as the concrete type first so both interfaces resolve to the same instance.
        services.AddScoped<UserContextService>();
        services.AddScoped<ICurrentUserService>(sp => sp.GetRequiredService<UserContextService>());
        services.AddScoped<QFace.Sdk.Temporal.Interceptors.ITenantContextSetter>(
            sp => sp.GetRequiredService<UserContextService>());
        services.TryAddScoped<ITenantContext, TenantContext>();
        services.AddScoped<QFace.Sdk.Temporal.Interceptors.ITenantScopeSetter>(
            sp => (QFace.Sdk.Temporal.Interceptors.ITenantScopeSetter)sp.GetRequiredService<ITenantContext>());
        services.TryAddSingleton<QFace.Sdk.Temporal.Interceptors.IAmbientTenantAccessor, TenantContext>();
        services.TryAddScoped<ICompanyContext, CompanyContext>();
        services.AddScoped<QFace.Sdk.Temporal.Interceptors.ICompanyScopeSetter>(
            sp => (QFace.Sdk.Temporal.Interceptors.ICompanyScopeSetter)sp.GetRequiredService<ICompanyContext>());

        services.TryAddScoped<ITenantActivityRecorder, TenantActivityRecorder>();

        return services;
    }


    public static void ApplyMigrations<TContext>(this IApplicationBuilder app) where TContext : DbContext
    {
        using var scope = app.ApplicationServices.CreateScope();
        ApplyDatabaseMigrations<TContext>(scope);
    }

    private static void ApplyDatabaseMigrations<TContext>(IServiceScope scope) where TContext : DbContext
    {
        var dbContext = scope.ServiceProvider.GetRequiredService<TContext>();
        var logger = scope.ServiceProvider.GetRequiredService<ILoggerFactory>().CreateLogger(typeof(TContext));
        try
        {
            dbContext.Database.Migrate();
        }
        catch (Exception ex) when (IsDatabaseAlreadyExists(ex))
        {
            logger.LogInformation("Database was created concurrently; applying pending migrations");
            dbContext.Database.Migrate();
        }
    }

    private static bool IsDatabaseAlreadyExists(Exception ex) =>
        ex is Npgsql.PostgresException { SqlState: Npgsql.PostgresErrorCodes.DuplicateDatabase }
        || ex.InnerException is Npgsql.PostgresException { SqlState: Npgsql.PostgresErrorCodes.DuplicateDatabase };

    public static async Task SeedDatabaseAsync<TContext>(
        this IApplicationBuilder app, Func<TContext, Task> seedFunc) where TContext : DbContext
    {
        using IServiceScope scope = app.ApplicationServices.CreateScope();
        TContext dbContext = scope.ServiceProvider.GetRequiredService<TContext>();
        await seedFunc(dbContext);
    }

    public static void SeedLookups<TContext>(
        this IApplicationBuilder app,
        Func<TContext, IServiceProvider, Task> seedFunc) where TContext : DbContext
    {
        using var scope = app.ApplicationServices.CreateScope();
        var logger = scope.ServiceProvider.GetRequiredService<ILogger<TContext>>();

        try
        {
            logger.LogInformation("Starting lookup data seeding for {Context}...", typeof(TContext).Name);

            var dbContext = scope.ServiceProvider.GetRequiredService<TContext>();
            seedFunc(dbContext, scope.ServiceProvider).GetAwaiter().GetResult();

            logger.LogInformation("Lookup data seeding completed successfully for {Context}", typeof(TContext).Name);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "An error occurred while seeding lookup data for {Context}", typeof(TContext).Name);
        }
    }

    public static IServiceCollection AddAppSettings<TContext, TAppSettingsService>(
        this IServiceCollection services)
        where TContext : ApplicationDbContext<TContext>
        where TAppSettingsService : class, IAppSettingsService
    {
        services.TryAddSingleton<IAppSettingsCacheVersionStore, InMemoryAppSettingsCacheVersionStore>();
        services.AddScoped<IAppSettingsService, TAppSettingsService>();
        return services;
    }

    public static IServiceCollection AddImports<TContext, TImportService>(
        this IServiceCollection services)
        where TContext : ApplicationDbContext<TContext>
        where TImportService : class, IImportService
    {
        services.AddScoped<IImportService, TImportService>();
        return services;
    }

    /// <summary>OTLP export is enabled only when OTEL_EXPORTER_OTLP_ENDPOINT is set.</summary>
    public static WebApplicationBuilder AddQimErpOpenTelemetryDefaults(this WebApplicationBuilder builder)
    {
        RegisterOpenTelemetryCore(
            builder.Services,
            builder.Logging,
            builder.Environment,
            builder.Configuration);
        return builder;
    }

    public static IHostApplicationBuilder AddServiceDefaults<TDbContext>(this IHostApplicationBuilder builder)
        where TDbContext : DbContext
    {
        RegisterOpenTelemetryCore(
            builder.Services,
            builder.Logging,
            builder.Environment,
            builder.Configuration);

        builder.AddDefaultHealthChecks<TDbContext>();

        builder.Services.AddServiceDiscovery();

        builder.Services.ConfigureHttpClientDefaults(http =>
        {
            http.AddStandardResilienceHandler();

            http.AddServiceDiscovery();
        });

        return builder;
    }

    private static void RegisterOpenTelemetryCore(
        IServiceCollection services,
        ILoggingBuilder logging,
        IHostEnvironment environment,
        IConfiguration configuration)
    {
        logging.AddOpenTelemetry(loggingOptions =>
        {
            loggingOptions.IncludeFormattedMessage = true;
            loggingOptions.IncludeScopes = true;
        });

        var otelBuilder = services.AddOpenTelemetry()
            .WithMetrics(metrics =>
            {
                metrics.AddAspNetCoreInstrumentation()
                    .AddHttpClientInstrumentation()
                    .AddRuntimeInstrumentation()
                    .AddMeter(WorkflowApprovalGateMetrics.MeterName);
            })
            .WithTracing(tracing =>
            {
                tracing.AddSource(environment.ApplicationName)
                    .AddSource(ObservabilityTelemetry.MediatRActivitySourceName)
                    .AddAspNetCoreInstrumentation()
                    .AddHttpClientInstrumentation()
                    .AddEntityFrameworkCoreInstrumentation();
            });

        if (!string.IsNullOrWhiteSpace(configuration["OTEL_EXPORTER_OTLP_ENDPOINT"]))
            otelBuilder.UseOtlpExporter();
    }

    private static IHostApplicationBuilder AddDefaultHealthChecks<TDbContext>(this IHostApplicationBuilder builder)
        where TDbContext : DbContext
    {
        var hcBuilder = builder.Services.AddHealthChecks()
            .AddDbContextCheck<TDbContext>(
                "Database Health Check",
                failureStatus: HealthStatus.Unhealthy,
                tags: ["ready"])
            .AddCheck("self", () => HealthCheckResult.Healthy(), tags: ["live"]);

        var redisConn = builder.Configuration.GetConnectionString("Redis");
        if (!string.IsNullOrWhiteSpace(redisConn))
        {
            var connStr = ToStackExchangeConnectionString(redisConn);
            builder.Services.TryAddSingleton<StackExchange.Redis.IConnectionMultiplexer>(
                _ => StackExchange.Redis.ConnectionMultiplexer.Connect(connStr));
        }
        hcBuilder.AddQimErpRedisHealthCheck();

        var temporalAddress = builder.Configuration["Temporal:Address"];
        if (!string.IsNullOrWhiteSpace(temporalAddress))
        {
            var capturedAddress = temporalAddress;
            hcBuilder.AddCheck("temporal", () =>
            {
                try
                {
                    var parts = capturedAddress.Split(':');
                    var host = parts[0];
                    var port = parts.Length > 1 && int.TryParse(parts[1], out var p) ? p : 7233;
                    using var tcp = new System.Net.Sockets.TcpClient();
                    var connected = tcp.ConnectAsync(host, port).Wait(TimeSpan.FromSeconds(3));
                    return connected
                        ? HealthCheckResult.Healthy()
                        : HealthCheckResult.Unhealthy("Temporal TCP connect timed out after 3 s");
                }
                catch (Exception ex)
                {
                    return HealthCheckResult.Unhealthy("Temporal TCP connect failed", ex);
                }
            }, tags: ["ready"]);
        }
        else
        {
            hcBuilder.AddCheck("temporal", () => HealthCheckResult.Healthy("Temporal not configured"), tags: ["ready"]);
        }

        return builder;
    }

    private static WebApplication MapDefaultEndpoints(this WebApplication app)
    {
        // Health endpoints must stay anonymous for load balancers; AllowAnonymous overrides FallbackPolicy.
        app.MapHealthChecks("/health", new HealthCheckOptions
        {
            AllowCachingResponses = false,
            Predicate = _ => true
        }).AllowAnonymous();

        app.MapHealthChecks("/alive", new HealthCheckOptions
        {
            Predicate = r => r.Tags.Contains("live"),
            AllowCachingResponses = false
        }).AllowAnonymous();

        app.MapHealthChecks("/ready", new HealthCheckOptions
        {
            Predicate = r => r.Tags.Contains("ready"),
            AllowCachingResponses = false
        }).AllowAnonymous();

        return app;
    }

    private sealed class RedisHealthCheckRegisteredMarker { }

    public static IHealthChecksBuilder AddQimErpRedisHealthCheck(this IHealthChecksBuilder builder)
    {
        // Must be idempotent: AddCoreServices and AddDefaultHealthChecks both call this and duplicates crash startup.
        if (builder.Services.Any(sd => sd.ServiceType == typeof(RedisHealthCheckRegisteredMarker)))
            return builder;
        builder.Services.AddSingleton<RedisHealthCheckRegisteredMarker>();

        // Always register QimErpRedisHealthCheck and resolve DI multiplexer / IConfiguration at check time
        // so registration order between AddCoreServices and AddServiceDefaults never silences Redis health checks.
        builder.Services.TryAddSingleton<QimErpRedisHealthCheck>();
        return builder.AddCheck<QimErpRedisHealthCheck>("redis", failureStatus: HealthStatus.Degraded, tags: ["ready"]);
    }

    /// <summary>Bootstraps a standard module WebApi host; add only module-specific registrations after this.</summary>
    public static WebApplicationBuilder AddQimErpModule<TContext>(
        this WebApplicationBuilder builder,
        string title,
        string version,
        string description)
        where TContext : ApplicationDbContext<TContext>
    {
        builder.AddQimErpOpenTelemetryDefaults();

        var connStr = builder.Configuration.GetConnectionString("DefaultConnection")
            ?? throw new InvalidOperationException("DefaultConnection is required.");
        builder.Services.AddDbContextWithOutbox<TContext>(connStr, builder.Configuration);

        builder.Services.AddCoreServices(builder.Configuration, typeof(TContext).Assembly);

        builder.Services.AddSwaggerDocumentation(
            System.Reflection.Assembly.GetCallingAssembly()!,
            title, version, description);

        builder.Services.AddServiceDiscovery();
        builder.Services.ConfigureHttpClientDefaults(http =>
        {
            http.AddStandardResilienceHandler();
            http.AddServiceDiscovery();
        });

        builder.Services.AddOpenApi();

        return builder;
    }
}

internal sealed class QimErpRedisHealthCheck(IServiceProvider serviceProvider) : IHealthCheck, IDisposable
{
    private readonly SemaphoreSlim _connectLock = new(1, 1);
    private StackExchange.Redis.IConnectionMultiplexer? _ownedMultiplexer;
    private string? _ownedConnectionString;
    private bool _disposed;

    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        try
        {
            var registeredMux = serviceProvider.GetService<StackExchange.Redis.IConnectionMultiplexer>();
            if (registeredMux is not null)
            {
                await registeredMux.GetDatabase().PingAsync();
                return HealthCheckResult.Healthy();
            }

            var configuration = serviceProvider.GetService<IConfiguration>();
            var rawConnectionString = ResolveRedisConnectionString(configuration);
            if (string.IsNullOrWhiteSpace(rawConnectionString))
                return HealthCheckResult.Healthy("Redis not configured");

            var normalized = SharedServiceCollectionExtensions.ToStackExchangeConnectionString(rawConnectionString);
            var ownedMux = await GetOrConnectMultiplexerAsync(normalized, configuration, cancellationToken);
            await ownedMux.GetDatabase().PingAsync();
            return HealthCheckResult.Healthy();
        }
        catch (Exception ex)
        {
            return HealthCheckResult.Degraded("Redis ping failed.", ex);
        }
    }

    private static string? ResolveRedisConnectionString(IConfiguration? configuration)
    {
        if (configuration is null)
            return null;

        if (configuration.GetValue("RedisCache:Enabled", true))
        {
            var flat = configuration["RedisCache:ConnectionString"];
            if (!string.IsNullOrWhiteSpace(flat))
                return flat;

            var nested = configuration["RedisCache:StackExchange:ConnectionString"];
            if (!string.IsNullOrWhiteSpace(nested))
                return nested;
        }

        var connStr = configuration.GetConnectionString("Redis");
        return string.IsNullOrWhiteSpace(connStr) ? null : connStr;
    }

    private async Task<StackExchange.Redis.IConnectionMultiplexer> GetOrConnectMultiplexerAsync(
        string normalizedConnectionString,
        IConfiguration? configuration,
        CancellationToken cancellationToken)
    {
        var existing = _ownedMultiplexer;
        if (existing is not null && string.Equals(_ownedConnectionString, normalizedConnectionString, StringComparison.Ordinal))
            return existing;

        await _connectLock.WaitAsync(cancellationToken);
        try
        {
            ObjectDisposedException.ThrowIf(_disposed, this);

            if (_ownedMultiplexer is not null && string.Equals(_ownedConnectionString, normalizedConnectionString, StringComparison.Ordinal))
                return _ownedMultiplexer;

            var options = StackExchange.Redis.ConfigurationOptions.Parse(normalizedConnectionString);
            if (configuration is not null && int.TryParse(configuration["RedisCache:ConnectTimeout"], out var connectTimeout) && connectTimeout > 0)
                options.ConnectTimeout = connectTimeout;

            var connected = await StackExchange.Redis.ConnectionMultiplexer.ConnectAsync(options);
            var previous = _ownedMultiplexer;
            _ownedMultiplexer = connected;
            _ownedConnectionString = normalizedConnectionString;
            previous?.Dispose();
            return connected;
        }
        finally
        {
            _connectLock.Release();
        }
    }

    public void Dispose()
    {
        if (_disposed)
            return;

        _disposed = true;
        _ownedMultiplexer?.Dispose();
        _ownedMultiplexer = null;
        _connectLock.Dispose();
    }
}



