using System.Text.Json;
using System.Text.RegularExpressions;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Moq;
using QFace.Sdk.Temporal.Options;
using QimErp.Shared.Common.Extensions;
using QimErp.Shared.Common.Services.MultiTenancy;
using QimErp.Shared.Common.Services.Notifications.Unified;
using QimErp.Shared.Common.TenantSetup;
using Temporalio.Client;
using Xunit;

namespace QimErp.Shared.Common.Tests.Notifications;

public sealed partial class UnifiedNotificationCatalogTests
{
    [GeneratedRegex("^unified-notify-[0-9a-f]{32}$")]
    private static partial Regex WorkflowIdPattern();

    [Fact(DisplayName = "Catalog event keys are unique case-insensitively and have non-empty metadata")]
    public void AllEventKeys_AreUnique_AndWellFormed()
    {
        NotificationEventCatalog.All.Should().NotBeEmpty();

        var keys = NotificationEventCatalog.All.Select(d => d.EventKey).ToList();
        keys.Select(k => k.ToLowerInvariant()).Should().OnlyHaveUniqueItems();

        foreach (var def in NotificationEventCatalog.All)
        {
            def.EventKey.Should().NotBeNullOrWhiteSpace();
            def.Module.Should().NotBeNullOrWhiteSpace();
            def.Category.Should().NotBeNullOrWhiteSpace();
            def.Label.Should().NotBeNullOrWhiteSpace();
            def.Description.Should().NotBeNullOrWhiteSpace();
            def.DefaultChannels.Should().NotBeEmpty($"event '{def.EventKey}' must have at least one default channel");

            if (def.AudienceOptions is not null)
            {
                def.AudienceOptions.Should().NotBeEmpty();
                def.DefaultAudience.Should().NotBeNullOrWhiteSpace();
                def.AudienceOptions.Should().Contain(def.DefaultAudience!);
            }
        }
    }

    [Fact(DisplayName = "Mandatory events default to at least InApp and Email, Instant delivery, and disallow user override")]
    public void MandatoryEvents_HaveInAppAndEmail_Instant_AndNoUserOverride()
    {
        var mandatory = NotificationEventCatalog.All
            .Where(d => d.Tier == NotificationEventTier.Mandatory)
            .ToList();

        mandatory.Should().NotBeEmpty();

        foreach (var def in mandatory)
        {
            def.DefaultChannels.Should().Contain(NotificationChannelKind.InApp, $"mandatory event '{def.EventKey}' must include InApp");
            def.DefaultChannels.Should().Contain(NotificationChannelKind.Email, $"mandatory event '{def.EventKey}' must include Email");
            def.DefaultDeliveryMode.Should().Be(NotificationDeliveryMode.Instant, $"mandatory event '{def.EventKey}' must be Instant");
            def.DefaultAllowUserOverride.Should().BeFalse($"mandatory event '{def.EventKey}' cannot allow user override");
        }
    }

    [Fact(DisplayName = "Catalog covers all expected modules and audience-configurable leave events")]
    public void Catalog_CoversAllModules_AndAudienceEvents()
    {
        var expectedModules = new[]
        {
            "feed", "leave", "people", "learning", "performance",
            "payroll", "finance", "operations", "platform", "support", "reporting"
        };

        foreach (var module in expectedModules)
        {
            NotificationEventCatalog.ByModule(module).Should().NotBeEmpty($"module '{module}' should have catalog events");
        }

        var sickDay = NotificationEventCatalog.Find("leave.sick_day.reported");
        sickDay.Should().NotBeNull();
        sickDay!.DefaultAudience.Should().Be("DirectManager");
        sickDay.AudienceOptions.Should().BeEquivalentTo(["DirectManager", "DirectManagerAndTeam", "DirectManagerAndHr"]);

        var workLocation = NotificationEventCatalog.Find("work_location.changed");
        workLocation.Should().NotBeNull();
        workLocation!.DefaultAudience.Should().Be("DirectManager");
        workLocation.AudienceOptions.Should().BeEquivalentTo(["DirectManager", "DirectManagerAndTeam"]);

        NotificationEventCatalog.Find("FEED.MENTIONED").Should().NotBeNull();
        NotificationEventCatalog.Find("does.not.exist").Should().BeNull();
        NotificationEventCatalog.Find("").Should().BeNull();
        NotificationEventCatalog.ByModule("unknown").Should().BeEmpty();
    }

    [Fact(DisplayName = "Only the five Fleet events name a required module, and it is Fleet")]
    public void OnlyFleetEvents_RequireAModule()
    {
        NotificationEventCatalog.All
            .Where(d => d.RequiredModuleKey is not null)
            .Select(d => (d.EventKey, d.RequiredModuleKey, Email: d.DefaultChannels.Contains(NotificationChannelKind.Email)))
            .Should().BeEquivalentTo(new[]
            {
                ("operations.fleet.vehicle_blocked", ModuleKeys.Fleet, false),
                ("operations.fleet.driver_changed", ModuleKeys.Fleet, true),
                ("operations.fleet.document_expiring", ModuleKeys.Fleet, true),
                ("operations.fleet.incident_reported", ModuleKeys.Fleet, true),
                ("operations.fleet.disposal_requested", ModuleKeys.Fleet, true)
            });

        NotificationEventCatalog.All
            .Where(d => d.EventKey.StartsWith("operations.fleet.", StringComparison.OrdinalIgnoreCase))
            .Should().HaveCount(5)
            .And.OnlyContain(d => d.Module == "operations"
                && d.Category == "Fleet"
                && d.DefaultChannels.Contains(NotificationChannelKind.InApp)
                && d.Tier != NotificationEventTier.Mandatory
                && d.DefaultAllowUserOverride
                && d.RequiredModuleKey == ModuleKeys.Fleet);
    }

    [Fact(DisplayName = "WorkflowId is deterministic, lowercase hex, and scoped by tenant, event key, and occurrence")]
    public void WorkflowId_IsDeterministic_AndScoped()
    {
        var id1 = UnifiedNotificationConstants.WorkflowId("tenant-a", "feed.mentioned", "post:123:mention:1");
        var id2 = UnifiedNotificationConstants.WorkflowId("tenant-a", "feed.mentioned", "post:123:mention:1");
        var diffTenant = UnifiedNotificationConstants.WorkflowId("tenant-b", "feed.mentioned", "post:123:mention:1");
        var diffEvent = UnifiedNotificationConstants.WorkflowId("tenant-a", "feed.commented", "post:123:mention:1");
        var diffOccurrence = UnifiedNotificationConstants.WorkflowId("tenant-a", "feed.mentioned", "post:123:mention:2");

        id1.Should().Be(id2);
        WorkflowIdPattern().IsMatch(id1).Should().BeTrue();
        id1.Should().NotBe(diffTenant);
        id1.Should().NotBe(diffEvent);
        id1.Should().NotBe(diffOccurrence);
    }

    [Fact(DisplayName = "Unified notification enums serialize as strings")]
    public void Enums_SerializeAsStrings()
    {
        JsonSerializer.Serialize(NotificationEventTier.CompanyConfigurable).Should().Be("\"CompanyConfigurable\"");
        JsonSerializer.Serialize(NotificationDeliveryMode.SmartEmail).Should().Be("\"SmartEmail\"");
        JsonSerializer.Serialize(NotificationChannelKind.InApp).Should().Be("\"InApp\"");
    }

    [Fact(DisplayName = "TemporalUnifiedNotificationSender refuses to send when tenant context is missing")]
    public async Task Sender_ThrowsWhenTenantMissing()
    {
        var client = Mock.Of<ITemporalClient>();
        var options = Microsoft.Extensions.Options.Options.Create(new TemporalOptions());
        var tenantContext = new TenantContext();
        var sender = new TemporalUnifiedNotificationSender(client, options, tenantContext);

        var request = new UnifiedNotificationRequest
        {
            EventKey = "feed.mentioned",
            OccurrenceId = "occ-1",
            SourceModule = "feed",
            SourceEntityType = "Post",
            SourceEntityId = "post-1",
            Title = "Mentioned",
            OccurredAt = DateTimeOffset.UtcNow
        };

        var act = async () => await sender.SendAsync(request);
        await act.Should().ThrowAsync<InvalidOperationException>()
            .WithMessage("*workspace*");
    }

    [Fact(DisplayName = "AddUnifiedNotifications registers TemporalUnifiedNotificationSender as Scoped with TryAdd")]
    public void AddUnifiedNotifications_RegistersScopedSender()
    {
        var services = new ServiceCollection();
        services.AddUnifiedNotifications();

        var descriptor = services.SingleOrDefault(d => d.ServiceType == typeof(IUnifiedNotificationSender));
        descriptor.Should().NotBeNull();
        descriptor!.Lifetime.Should().Be(ServiceLifetime.Scoped);
        descriptor.ImplementationType.Should().Be(typeof(TemporalUnifiedNotificationSender));
    }

    [Fact(DisplayName = "UnifiedNotificationRequest round-trips exclusion lists and AlreadyDispatchedChannels via JSON")]
    public void Request_RoundTripsExclusionsAndAlreadyDispatchedChannels()
    {
        var excludedEmployeeId = Guid.NewGuid();
        var request = new UnifiedNotificationRequest
        {
            EventKey = "feed.post.reported",
            OccurrenceId = "report:42",
            SourceModule = "feed",
            SourceEntityType = "PostReport",
            SourceEntityId = "42",
            Title = "Post reported",
            AudienceRoleOrPermission = "hr.news.manage",
            ExcludedEmployeeIds = [excludedEmployeeId],
            ExcludedUserIds = ["user-excluded-1"],
            AlreadyDispatchedChannels = [NotificationChannelKind.Email],
            OccurredAt = DateTimeOffset.UtcNow
        };

        var json = JsonSerializer.Serialize(request);
        json.Should().Contain("\"Email\"");

        var roundTripped = JsonSerializer.Deserialize<UnifiedNotificationRequest>(json);
        roundTripped.Should().NotBeNull();
        roundTripped!.ExcludedEmployeeIds.Should().ContainSingle().Which.Should().Be(excludedEmployeeId);
        roundTripped.ExcludedUserIds.Should().ContainSingle().Which.Should().Be("user-excluded-1");
        roundTripped.AlreadyDispatchedChannels.Should().ContainSingle().Which.Should().Be(NotificationChannelKind.Email);

        var defaultRequest = new UnifiedNotificationRequest();
        defaultRequest.ExcludedEmployeeIds.Should().BeNull();
        defaultRequest.ExcludedUserIds.Should().BeNull();
        defaultRequest.AlreadyDispatchedChannels.Should().BeNull();
    }
}
