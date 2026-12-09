namespace QimErp.Shared.Common.Services.Workflow;

/// <summary>Identity and scope facts established by the owner of the approval transition.</summary>
public readonly record struct ApprovalActorFacts(
    bool IsAwaitingDecision,
    bool IsAuthorizedApprover,
    Guid? ActingEmployeeId = null,
    Guid? DelegationPrincipalEmployeeId = null,
    Guid? InitiatorEmployeeId = null,
    Guid? SubjectEmployeeId = null,
    bool IsLegacyInitiatorMatch = false,
    bool MayEdit = false);

/// <summary>
/// Additive read contract. A response describes the current actions, while each mutation must
/// evaluate the latest revision and independently authorize the caller.
/// </summary>
public sealed record ApprovalActions(bool CanApprove, bool CanReject, bool CanEdit, string? BlockReason);

public static class ApprovalActorPolicy
{
    public const string RequestNotPending = "notPending";
    public const string InitiatorCannotDecide = "initiator";
    public const string SubjectCannotDecide = "subject";
    public const string ApproverNotAuthorized = "notAuthorized";

    public static ApprovalActions Evaluate(ApprovalActorFacts facts)
    {
        var reason = BlockReason(facts);
        return new ApprovalActions(reason is null, reason is null, facts.MayEdit, reason);
    }

    private static string? BlockReason(ApprovalActorFacts facts)
    {
        if (!facts.IsAwaitingDecision)
            return RequestNotPending;
        if (facts.IsLegacyInitiatorMatch || MatchesActor(facts, facts.InitiatorEmployeeId))
            return InitiatorCannotDecide;
        if (MatchesActor(facts, facts.SubjectEmployeeId))
            return SubjectCannotDecide;

        return facts.IsAuthorizedApprover ? null : ApproverNotAuthorized;
    }

    private static bool MatchesActor(ApprovalActorFacts facts, Guid? employeeId) =>
        employeeId is { } id && id != Guid.Empty
        && (facts.ActingEmployeeId == id || facts.DelegationPrincipalEmployeeId == id);
}
