using FluentAssertions;
using Xunit;

namespace QimErp.Shared.Common.Tests.Architecture;

/// <summary>
/// DATA-10: Temporal starts use a deterministic workflow Id; a duplicate start is idempotent.
/// </summary>
public class WorkflowStartData10GuardTests
{
    [Fact]
    public void WorkflowStarter_StartOrIgnoreAsync_fails_on_conflict_and_reports_already_running()
    {
        var path = FindSourceFile("WorkflowStarter.cs", "QFace.Sdk.Temporal");
        path.Should().NotBeNull();
        var content = File.ReadAllText(path!);
        var start = content.IndexOf("WorkflowStartLimits limits", StringComparison.Ordinal);
        var end = content.IndexOf("StartOrRaiseAsync", StringComparison.Ordinal);
        start.Should().BePositive();
        end.Should().BeGreaterThan(start);
        var body = content[start..end];
        body.Should().Contain("WorkflowIdConflictPolicy.Fail");
        body.Should().Contain("catch (WorkflowAlreadyStartedException");
        body.Should().Contain("AlreadyRunning = true");
        body.Should().Contain("ExecutionTimeout = limits.ExecutionTimeout");
    }

    [Fact]
    public void TemporalEventTransport_starts_with_UseExisting()
    {
        var path = FindSourceFile("TemporalEventTransport.cs", "QimErp.Shared.Common");
        path.Should().NotBeNull();
        var content = File.ReadAllText(path!);
        content.Should().Contain("WorkflowIdConflictPolicy.UseExisting");
    }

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
