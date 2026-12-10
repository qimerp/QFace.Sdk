namespace QimErp.Shared.Common.Entities;

/// <summary>No fallback domain: every environment, local dev included, must set FrontendSettings:BaseUrl.</summary>
public class FrontendSettings
{
    public const string SectionName = "FrontendSettings";

    public string BaseUrl { get; set; } = string.Empty;

    public string ActivationPath { get; set; } = "/auth/activate";

    public string ResetPasswordPath { get; set; } = "/auth/reset-password";

    public string LoginPath { get; set; } = "/auth/login";
}
