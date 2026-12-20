using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Hosting;

namespace QimErp.Shared.Common.Authorization;

public sealed class PermissionAuthorizationHandler(
    ICurrentUserService currentUser,
    IConfiguration configuration,
    ILogger<PermissionAuthorizationHandler> logger,
    IHostEnvironment? hostEnvironment = null) : AuthorizationHandler<PermissionRequirement>
{
    public const string EnforcementConfigurationKey = "Security:EnforcePermissions";

    // Only the exact token "*" grants everything. No trimming, no prefix/suffix globbing.
    public const string WildcardCode = "*";

    protected override Task HandleRequirementAsync(
        AuthorizationHandlerContext context,
        PermissionRequirement requirement)
    {
        var granted = currentUser.GetPermissions();

        var satisfied =
            granted.Contains(WildcardCode, StringComparer.Ordinal) ||
            requirement.Codes.Any(code => granted.Contains(code, StringComparer.OrdinalIgnoreCase));

        if (satisfied)
        {
            context.Succeed(requirement);
            return Task.CompletedTask;
        }

        if (!configuration.GetValue(EnforcementConfigurationKey, defaultValue: true))
        {
            if (IsBypassAllowed(hostEnvironment))
            {
                logger.LogWarning(
                    "Permission enforcement is disabled in {Environment}; allowing request that lacks permission {PermissionCodes}. Enable {ConfigurationKey} once the access token carries permission claims",
                    hostEnvironment!.EnvironmentName,
                    string.Join(", ", requirement.Codes),
                    EnforcementConfigurationKey);

                context.Succeed(requirement);
                return Task.CompletedTask;
            }

            logger.LogError(
                "{ConfigurationKey}=false is disallowed outside Development/Testing environments (current: {Environment}); denying request lacking permission {PermissionCodes}",
                EnforcementConfigurationKey,
                hostEnvironment?.EnvironmentName ?? "unknown",
                string.Join(", ", requirement.Codes));
            return Task.CompletedTask;
        }

        logger.LogWarning("Access denied: caller lacks permission {PermissionCodes}", string.Join(", ", requirement.Codes));
        return Task.CompletedTask;
    }

    private static bool IsBypassAllowed(IHostEnvironment? environment) =>
        environment is not null && (
            environment.IsDevelopment() ||
            string.Equals(environment.EnvironmentName, "Testing", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(environment.EnvironmentName, "Test", StringComparison.OrdinalIgnoreCase));
}
