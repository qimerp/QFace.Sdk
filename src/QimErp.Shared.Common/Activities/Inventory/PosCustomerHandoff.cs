namespace QimErp.Shared.Common.Activities.Inventory;

public static class PosCustomerTemporal
{
    public const string IntakeWorkflow = "PosCustomerIntake";
    public const string IntakeQueue = "qimerp-finance-ar-pos-customer-intake";
    public const string DeliveryQueue = "qimerp-operations-pos-customer-delivery";
    public const string CompleteActivity = "CompletePosCustomerIntake:Operations";
    public const string ApplyActivity = "ApplyScopedCustomerProjection:Operations";
}

public sealed record PosCustomerIntakeRequest(
    Guid TenantId, Guid CompanyId, Guid SessionId, Guid ActorId, Guid RequestId, Guid PayloadId);

public sealed record PosCustomerIntakeResult(Guid? CustomerId, string? ErrorCode);

public sealed record PosCustomerIntakeCompletion(PosCustomerIntakeRequest Request, PosCustomerIntakeResult Result);

public sealed record ScopedCustomerProjectionRequest(
    Guid TenantId, Guid CompanyId, Guid CustomerId, Guid PayloadId, long SourceVersion);

/// <summary>Stored only in the encrypted handoff lane. Never pass this type to Temporal.</summary>
public sealed record PosCustomerIntakePayload(string Name, string? Phone, string? Email);
