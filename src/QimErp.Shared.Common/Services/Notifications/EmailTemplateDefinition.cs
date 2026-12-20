namespace QimErp.Shared.Common.Services.Notifications;

/// <summary>Infrastructure tokens (Year, Portal, SupportEmail, Company, CompanyFooter) are merged by the notification service and not listed here.</summary>
public sealed record EmailTemplateDefinition(
    string TemplateCode,
    IReadOnlyList<string> RequiredTokens,
    IReadOnlyList<string> OptionalTokens);
