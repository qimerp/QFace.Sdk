using System.Text.Json;
using FluentAssertions;
using QimErp.Shared.Common.Entities;
using QimErp.Shared.Common.Services.Workflow;
using QimErp.Shared.Common.Services.Workflow.Temporal;
using QimErp.Shared.Common.Workflow.Entities;
using Xunit;

namespace QimErp.Shared.Common.Tests.Workflow;

public sealed class WorkflowCompanyScopeTests
{
    [Fact]
    public void Outbox_round_trip_preserves_source_company_and_legacy_messages_have_no_implicit_company()
    {
        var company = Guid.NewGuid().ToString();
        var message = new WorkflowEventMessage { CompanyId = company, EntityType = "EmployeeLeaveRequest" };
        var decoded = JsonSerializer.Deserialize<WorkflowEventMessage>(JsonSerializer.Serialize(message))!;
        ApprovalWorkflowInput.From(decoded).CompanyId.Should().Be(company);
        var legacy = JsonSerializer.Deserialize<WorkflowEventMessage>("{}")!;
        ApprovalWorkflowInput.From(legacy).CompanyId.Should().BeNull();
    }

    [Fact]
    public void Workflow_configuration_is_tenant_metadata()
    {
        new WorkflowConfiguration().Should().BeAssignableTo<ITenantWideEntity>();
        new EntityWorkflowStep().Should().BeAssignableTo<ITenantWideEntity>();
    }
}
