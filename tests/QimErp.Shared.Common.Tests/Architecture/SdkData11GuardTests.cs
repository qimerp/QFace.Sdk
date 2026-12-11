using System.Reflection;
using FluentAssertions;
using QimErp.Shared.Common.Events;
using Xunit;

namespace QimErp.Shared.Common.Tests.Architecture;

public class SdkData11GuardTests
{
    private static readonly string[] ForbiddenPii =
    [
        "FirstName",
        "LastName",
        "MiddleName",
        "PreferredName",
        "Email",
        "PhoneNumber",
        "SsnitNumber",
        "TaxIdentificationNumber",
        "NhilNumber",
        "GhanaCardNumber",
        "JobTitle",
        "OrganizationalUnitName",
        "LocationName",
        "SupervisorName",
        "SupervisorEmail",
        "AuthorizationHeader",
    ];

    [Fact]
    public void EmployeeSyncEvent_is_ids_only_envelope()
    {
        var props = DeclaredNames(typeof(EmployeeSyncEvent)).ToHashSet(StringComparer.Ordinal);

        props.Should().Contain([
            "EventId", "EventType", "TenantId", "EmployeeId", "Version", "OccurredAt", "CorrelationId"
        ]);
        props.Should().NotContain(ForbiddenPii);

        var employeeId = Guid.CreateVersion7();
        var evt = EmployeeSyncEvent.Create(employeeId, "tenant-1", version: 3, correlationId: "c-1");
        evt.EventType.Should().Be(EmployeeSyncEvent.EventTypeName);
        evt.EmployeeId.Should().Be(employeeId);
        evt.TenantId.Should().Be("tenant-1");
        evt.Version.Should().Be(3);
        evt.EventId.Should().NotBe(Guid.Empty);
    }

    [Fact]
    public void Legacy_EmployeeChangedEvent_is_obsolete()
    {
#pragma warning disable CS0618
        typeof(EmployeeChangedEvent)
            .GetCustomAttribute<ObsoleteAttribute>()
            .Should().NotBeNull("legacy EmployeeChangedEvent must stay Obsolete under DATA-11");
#pragma warning restore CS0618
    }

    [Fact]
    public void EmployeeSyncRequest_uses_EmployeeSyncEvent_carrier()
    {
        var path = FindSourceFile("EmployeeSyncRequest.cs", "QimErp.Shared.Common");
        path.Should().NotBeNull();
        var content = File.ReadAllText(path!);

        content.Should().Contain("SyncEvent");
        content.Should().Contain("EmployeeSyncEvent");
        content.Should().Contain("EmployeeId");
        content.Should().Contain("TenantId");
    }

    private static string[] DeclaredNames(Type type) =>
        type.GetProperties(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
            .Select(p => p.Name)
            .ToArray();

    private static string? FindSourceFile(string fileName, string projectFolder)
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            var project = dir.GetDirectories(projectFolder, SearchOption.AllDirectories)
                .FirstOrDefault(d => !d.FullName.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}", StringComparison.Ordinal)
                                  && !d.FullName.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal)
                                  && !d.Name.EndsWith("Tests", StringComparison.Ordinal));
            if (project is not null)
            {
                var match = project.GetFiles(fileName, SearchOption.AllDirectories).FirstOrDefault();
                if (match is not null) return match.FullName;
            }
            dir = dir.Parent;
        }
        return null;
    }
}
