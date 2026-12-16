using FluentAssertions;
using QimErp.Shared.Common.Events;
using Xunit;

namespace QimErp.Shared.Common.Tests.Events;

public sealed class JournalEntryPostedEventTests
{
    [Fact]
    public void Create_without_companyId_defaults_CompanyId_to_null()
    {
        var evt = JournalEntryPostedEvent.Create(
            Guid.NewGuid(),
            "JE-001",
            DateTime.UtcNow,
            Guid.NewGuid(),
            "2026-01",
            [],
            "tenant-1");

        evt.CompanyId.Should().BeNull();
    }

    [Fact]
    public void Create_with_companyId_sets_CompanyId()
    {
        var evt = JournalEntryPostedEvent.Create(
            Guid.NewGuid(),
            "JE-002",
            DateTime.UtcNow,
            Guid.NewGuid(),
            "2026-01",
            [],
            "tenant-1",
            companyId: "company-gh-1");

        evt.CompanyId.Should().Be("company-gh-1");
    }
}
