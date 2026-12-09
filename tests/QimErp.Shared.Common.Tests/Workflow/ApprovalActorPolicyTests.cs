using QimErp.Shared.Common.Services.Workflow;
using Xunit;

namespace QimErp.Shared.Common.Tests.Workflow;

public sealed class ApprovalActorPolicyTests
{
    private static readonly Guid Maker = Guid.NewGuid();
    private static readonly Guid Subject = Guid.NewGuid();
    private static readonly Guid Reviewer = Guid.NewGuid();

    private static readonly ApprovalActorFacts Pending = new(true, true, Reviewer,
        InitiatorEmployeeId: Maker, SubjectEmployeeId: Subject);

    [Fact]
    public void AuthorizedIndependentReviewerCanDecide()
    {
        Assert.Equal(new ApprovalActions(true, true, false, null), ApprovalActorPolicy.Evaluate(Pending));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void InitiatorOrSubjectCannotDecideEvenWhenDesignated(bool initiator)
    {
        var facts = Pending with { ActingEmployeeId = initiator ? Maker : Subject };
        Assert.Equal(new ApprovalActions(false, false, false,
            initiator ? ApprovalActorPolicy.InitiatorCannotDecide : ApprovalActorPolicy.SubjectCannotDecide),
            ApprovalActorPolicy.Evaluate(facts));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void DelegationDoesNotLiftRestrictionsOnThePrincipal(bool initiator)
    {
        var facts = Pending with { DelegationPrincipalEmployeeId = initiator ? Maker : Subject };
        Assert.Equal(new ApprovalActions(false, false, false,
            initiator ? ApprovalActorPolicy.InitiatorCannotDecide : ApprovalActorPolicy.SubjectCannotDecide),
            ApprovalActorPolicy.Evaluate(facts));
    }

    [Fact]
    public void VerifiedLegacyInitiatorMatchBlocksDecision()
    {
        var facts = Pending with { ActingEmployeeId = null, InitiatorEmployeeId = null, IsLegacyInitiatorMatch = true };
        Assert.Equal(ApprovalActorPolicy.InitiatorCannotDecide, ApprovalActorPolicy.Evaluate(facts).BlockReason);
    }

    [Fact]
    public void NonDecisionAndEditPermissionsRemainIndependent()
    {
        var facts = Pending with { IsAuthorizedApprover = false, MayEdit = true };
        Assert.Equal(new ApprovalActions(false, false, true, ApprovalActorPolicy.ApproverNotAuthorized),
            ApprovalActorPolicy.Evaluate(facts));
        Assert.Equal(new ApprovalActions(false, false, true, ApprovalActorPolicy.RequestNotPending),
            ApprovalActorPolicy.Evaluate(Pending with { IsAwaitingDecision = false, MayEdit = true }));
    }
}
