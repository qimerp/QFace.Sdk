using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using QimErp.Shared.Common.Entities;
using QimErp.Shared.Common.Events;
using QimErp.Shared.Common.Options;
using QimErp.Shared.Common.Services.Notifications;
using QimErp.Shared.Common.Services.Workflow;
using QimErp.Shared.Common.Workflow;
using QimErp.Shared.Common.Workflow.Entities;
using Xunit;
using MsOptions = Microsoft.Extensions.Options.Options;

namespace QimErp.Shared.Common.Tests.Workflow;

public sealed class WorkflowApprovalRecipientTests
{
    [Fact]
    public async Task Approval_emails_reach_long_endings_and_skip_broken_addresses()
    {
        const string requester = "ama@adomshelfprint.company";
        const string observer = "claims@volta.international";
        const string approver = "kofi@kumasi.finance";
        const string broken = "esi@asokwa.com\r\nBcc: other@asokwa.com";

        await using var context = new TestWorkflowDbContext(new DbContextOptionsBuilder<TestWorkflowDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        var entity = new TestWorkflowEntity { Title = "Office chairs", WorkflowInitiatedByEmail = $" {requester} " };
        context.Entities.Add(entity);
        await context.SaveChangesAsync();

        var definitions = new FakeWorkflowDefinitionProvider("test-tenant");
        definitions.SetDefinition("PURCHASE", new PublishedWorkflowDefinition
        {
            Definition = new WorkflowDefinition
            {
                Steps =
                [
                    new WorkflowStep { StepCode = "MANAGER", Name = "Manager", Order = 1 },
                    new WorkflowStep
                    {
                        StepCode = "FINANCE",
                        Name = "Finance",
                        Order = 2,
                        RequiredApprovers = [new WorkflowApprover { Value = approver }, new WorkflowApprover { Value = broken }]
                    }
                ],
                Notifications = new WorkflowNotificationSettings { OnApproval = [$" {observer} ", broken] }
            }
        });

        var sent = new List<UnifiedMessageModel>();
        var starter = new Mock<INotificationWorkflowStarter>();
        starter.Setup(s => s.SendAsync(It.IsAny<UnifiedMessageModel>()))
            .Callback<UnifiedMessageModel>(sent.Add)
            .Returns(Task.CompletedTask);

        var processor = new WorkflowApprovalProcessor(
            starter.Object,
            MsOptions.Create(new FrontendSettings { BaseUrl = "https://app.example.com" }),
            MsOptions.Create(new SystemOptions { TemporalOwnsWorkflowNotifications = false }),
            Mock.Of<IDynamicHtmlGenerator>(),
            definitions,
            NullLogger<WorkflowApprovalProcessor>.Instance);

        await processor.ProcessApprovalRequestAsync(new WorkflowApprovalRequestEvent
        {
            EntityId = entity.Id.ToString(),
            EntityType = nameof(TestWorkflowEntity),
            WorkflowCode = "PURCHASE",
            TenantId = "test-tenant",
            CurrentState = "MANAGER",
            NextStepCode = "FINANCE"
        }, context);

        var recipients = sent.SelectMany(m => m.ToEmails.Append(m.ToEmail)).Where(e => e.Length > 0).Distinct().Order();
        Assert.Equal(new[] { requester, observer, approver }.Order(), recipients);
    }
}
