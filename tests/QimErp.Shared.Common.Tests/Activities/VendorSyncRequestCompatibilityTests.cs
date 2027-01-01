using FluentAssertions;
using QimErp.Shared.Common.Activities.Inventory;
using QimErp.Shared.Common.Events;
using Temporalio.Api.Common.V1;
using Temporalio.Converters;
using Xunit;

namespace QimErp.Shared.Common.Tests.Activities;

public sealed class VendorSyncRequestCompatibilityTests
{
    private const string TenantId = "tenant-a";
    private const string CompanyId = "company-a";

    private static readonly IPayloadConverter Converter = DataConverter.Default.PayloadConverter;

    private sealed class VendorSyncRequestBeforeCompany
    {
        public string TenantId { get; set; } = string.Empty;
        public VendorChangedEvent Changed { get; set; } = null!;
        public List<string>? SelectedModules { get; set; }
    }

    [Fact]
    public void A_payload_from_a_producer_without_the_company_reads_as_not_stated()
    {
        var vendorId = Guid.NewGuid();
        var legacy = new VendorSyncRequestBeforeCompany
        {
            TenantId = TenantId,
            Changed = VendorChanged(vendorId),
            SelectedModules = ["inventory"]
        };

        var restored = Read<VendorSyncRequest>(Converter.ToPayload(legacy));

        restored.CompanyStated.Should().BeFalse();
        restored.CompanyId.Should().BeEmpty();
        restored.TenantId.Should().Be(TenantId);
        restored.Changed.VendorId.Should().Be(vendorId);
        restored.SelectedModules.Should().Equal("inventory");
    }

    [Fact]
    public void A_payload_with_the_company_is_read_by_new_and_old_consumers()
    {
        var vendorId = Guid.NewGuid();
        var payload = Converter.ToPayload(new VendorSyncRequest
        {
            TenantId = TenantId,
            CompanyId = CompanyId,
            CompanyStated = true,
            Changed = VendorChanged(vendorId),
            SelectedModules = ["inventory"]
        });

        var current = Read<VendorSyncRequest>(payload);
        current.CompanyId.Should().Be(CompanyId);
        current.CompanyStated.Should().BeTrue();

        var old = Read<VendorSyncRequestBeforeCompany>(payload);
        old.TenantId.Should().Be(TenantId);
        old.Changed.VendorId.Should().Be(vendorId);
        old.SelectedModules.Should().Equal("inventory");
    }

    private static VendorChangedEvent VendorChanged(Guid vendorId) =>
        new(vendorId, "SUP-001", "Supplier", TenantId);

    private static T Read<T>(Payload payload) => (T)Converter.ToValue(payload, typeof(T))!;
}
