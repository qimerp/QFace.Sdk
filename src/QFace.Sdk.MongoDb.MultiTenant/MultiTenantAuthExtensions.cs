using QFace.Sdk.Extensions.Services;

namespace QFace.Sdk.MongoDb.MultiTenant;

    public static class MultiTenantAuthExtensions
    {
        public static AuthenticationBuilder AddTenantAuthentication(
            this IServiceCollection services,
            IConfiguration configuration)
        {
            var jwtSection = configuration.GetSection("Jwt");
            var jwtOptions = new JwtOptions();
            jwtSection.Bind(jwtOptions);
            services.Configure<JwtOptions>(jwtSection);
            services.AddSingleton(jwtOptions);
            
            services.AddSingleton<ITokenService, JwtTokenService>();
            
            services.AddSingleton<IPasswordHasher, PasswordHasher>();
            
            return services.AddAuthentication(options =>
            {
                options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
                options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
                options.DefaultScheme = JwtBearerDefaults.AuthenticationScheme;
            })
            .AddJwtBearer(options =>
            {
                options.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidateIssuer = true,
                    ValidateAudience = true,
                    ValidateLifetime = true,
                    RequireExpirationTime = true,
                    ValidateIssuerSigningKey = true,
                    RequireSignedTokens = true,
                    ValidAlgorithms = new[] { SecurityAlgorithms.HmacSha256 },
                    ValidIssuer = jwtOptions.Issuer,
                    ValidAudience = jwtOptions.Audience,
                    IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtOptions.SecretKey)),
                    ClockSkew = TimeSpan.Zero
                };
                
                options.Events = new JwtBearerEvents
                {
                    OnTokenValidated = context =>
                    {
                        var tenantAccessor = context.HttpContext.RequestServices.GetRequiredService<ITenantAccessor>();
                        var tenantId = context.Principal.FindFirstValue("tenant_id");

                        if (!string.IsNullOrEmpty(tenantId))
                        {
                            tenantAccessor.SetCurrentTenantId(tenantId);
                        }

                        return Task.CompletedTask;
                    }
                };
            });
        }
        
        public static IServiceCollection AddTenantAuthorization(this IServiceCollection services)
        {
            services.AddAuthorization(options =>
            {
                options.AddPolicy("SystemAdmin", policy => 
                    policy.RequireRole("SystemAdmin"));
                
                options.AddPolicy("TenantAdmin", policy => 
                    policy.RequireRole("SystemAdmin", "TenantAdmin"));
                
                options.AddPolicy("TenantUser", policy => 
                    policy.RequireRole("SystemAdmin", "TenantAdmin", "User"));
                
                options.AddPolicy("ManageUsers", policy =>
                    policy.RequireClaim("permission", "manage_users"));
                
                options.AddPolicy("AccessReports", policy =>
                    policy.RequireClaim("permission", "access_reports"));
                
                options.AddPolicy("ManageTenants", policy =>
                    policy.RequireClaim("permission", "manage_tenants"));
            });
            
            return services;
        }
    }