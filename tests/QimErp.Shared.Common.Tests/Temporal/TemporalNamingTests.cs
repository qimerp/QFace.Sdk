using FluentAssertions;
using QFace.Sdk.Temporal.Helpers;
using Xunit;

namespace QimErp.Shared.Common.Tests.Temporal;

public class TemporalNamingTests
{
    [Fact]
    public void WorkflowId_ThreeArgs_PreservesLegacyFormat()
    {
        var id = TemporalNaming.WorkflowId("Approval", "LeaveRequest", "123");

        id.Should().Be("approval-LeaveRequest-123");
    }

    [Fact]
    public void WorkflowId_WithTenantId_FormatsTenantScopedId()
    {
        var id = TemporalNaming.WorkflowId("Approval", "tenant-abc", "LeaveRequest", "123");

        id.Should().Be("approval-tenant-abc-LeaveRequest-123");
    }

    [Fact]
    public void WorkflowId_WithTenantId_TrimsAllSegments()
    {
        var id = TemporalNaming.WorkflowId("  Approval ", "  tenant-abc  ", " LeaveRequest ", " 123 ");

        id.Should().Be("approval-tenant-abc-LeaveRequest-123");
    }

    [Theory]
    [InlineData("", "tenant-1", "Order", "1")]
    [InlineData("approval", "", "Order", "1")]
    [InlineData("approval", "   ", "Order", "1")]
    [InlineData("approval", "tenant-1", "", "1")]
    [InlineData("approval", "tenant-1", "Order", "")]
    public void WorkflowId_WithTenantId_ThrowsOnBlankSegments(
        string category,
        string tenantId,
        string entityType,
        string entityId)
    {
        var act = () => TemporalNaming.WorkflowId(category, tenantId, entityType, entityId);

        act.Should().Throw<ArgumentException>();
    }
}
