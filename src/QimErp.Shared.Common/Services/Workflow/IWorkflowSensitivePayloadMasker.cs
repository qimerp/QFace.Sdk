namespace QimErp.Shared.Common.Services.Workflow;

/// <summary>Implement on confidential entities so workflow events emit only explicit safe fields and display names.</summary>
public interface IWorkflowSensitivePayloadMasker
{
    IReadOnlyDictionary<string, object?> GetSafeWorkflowEntityData();
    string GetSafeWorkflowDisplayName();
}
