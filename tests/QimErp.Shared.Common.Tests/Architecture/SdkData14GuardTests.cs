using System.Text.RegularExpressions;
using FluentAssertions;
using Xunit;

namespace QimErp.Shared.Common.Tests.Architecture;

/// <summary>
/// DATA-14: calendar dates are DateOnly; locks DateOnly JSON converters and zero
/// Shared Entities DateTime calendar-name debt (inventory data14-dateonly.csv = 0).
/// Instant *Date residuals stay Exceptioned (DECISIONS 2026-10-16).
/// </summary>
public class SdkData14GuardTests
{
    private static readonly string[] FleetModuleRoots =
    [
        "QFace.Sdk",
        "QimErp.Accounting",
        "QimErp.CoreHr",
        "QimErp.HROperations",
        "QimErp.IAM",
        "QimErp.Operations",
        "QimErp.Payroll",
        "QimErp.Platform",
        "QimErp.Proxy",
    ];

    private static readonly HashSet<string> ExceptionFileNames = new(StringComparer.Ordinal)
    {
        "EmployeeMessage.cs",
        "LessonProgress.cs",
        "QuizAttempt.cs",
        "TransactionPostNote.cs",
    };

    private static readonly HashSet<(string File, string Prop)> ExceptionProps = new()
    {
        ("CourseEnrollment.cs", "LastAccessedDate"),
        ("Workflow.cs", "Date"),
    };

    private static readonly Regex CalendarInclude = new(
        @"(Date$|Day$|^Deadline$|PeriodStart$|PeriodEnd$|PeriodStart|PeriodEnd)",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private static readonly Regex CalendarExclude = new(
        @"(At$|Utc$|^Created|^Modified|^Processed|Timestamp)",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private static readonly Regex DateTimeProp = new(
        @"^\s*public\s+(?:static\s+|virtual\s+|required\s+|new\s+)*" +
        @"(?<type>DateTime\??|System\.DateTime\??)\s+(?<name>\w+)\s*\{\s*get",
        RegexOptions.Compiled);

    [Fact]
    public void DateOnlyJsonConverters_use_ISO_date_format()
    {
        var path = FindSourceFile("JsonExtensions.cs", "QimErp.Shared.Common");
        path.Should().NotBeNull();
        var content = File.ReadAllText(path!);

        content.Should().Contain("class DateOnlyJsonConverter");
        content.Should().Contain("class NullableDateOnlyJsonConverter");
        content.Should().Contain("yyyy-MM-dd");
    }

    [Fact]
    public void SharedJsonOptions_register_DateOnly_converters()
    {
        var path = FindSourceFile("SharedServiceCollectionExtensions.cs", "QimErp.Shared.Common");
        path.Should().NotBeNull();
        var content = File.ReadAllText(path!);

        content.Should().Contain("new DateOnlyJsonConverter()");
        content.Should().Contain("new NullableDateOnlyJsonConverter()");
    }

    [Fact]
    public void TransactionPostNote_instant_Date_residuals_remain_exceptioned()
    {
        var path = FindSourceFile("TransactionPostNote.cs", "QimErp.Shared.Common");
        path.Should().NotBeNull();
        var content = File.ReadAllText(path!);

        content.Should().Contain("DateTime? ApprovedDate");
        content.Should().Contain("DateTime? RecommendedDate");
        content.Should().Contain("DateTime? PostedDate");
    }

    [Fact]
    public void SharedCommon_Entities_have_zero_calendar_DateTime_debt()
    {
        var sharedRoot = FindProjectRoot("QimErp.Shared.Common");
        sharedRoot.Should().NotBeNull();

        var hits = ScanCalendarDateTimeDebt(sharedRoot!);
        hits.Should().BeEmpty(
            because: "DATA-14 Shared.Common Entities calendar DateTime debt must stay 0; hits: {0}",
            string.Join("; ", hits));
    }

    [Fact]
    public void Fleet_Shared_Entities_have_zero_calendar_DateTime_debt_when_siblings_present()
    {
        var monorepo = FindMonorepoRoot();
        if (monorepo is null)
            return;

        var hits = new List<string>();
        foreach (var module in FleetModuleRoots)
        {
            var moduleRoot = Path.Combine(monorepo, module);
            if (!Directory.Exists(moduleRoot))
                continue;

            hits.AddRange(ScanCalendarDateTimeDebt(moduleRoot));
        }

        hits.Should().BeEmpty(
            because: "DATA-14 fleet inventory must stay 0 (data14-dateonly.csv); hits: {0}",
            string.Join("; ", hits));
    }

    [Fact]
    public void Inventory_data14_dateonly_csv_is_header_only_when_present()
    {
        var monorepo = FindMonorepoRoot();
        if (monorepo is null)
            return;

        var csv = Path.Combine(monorepo, "docs", "architecture", "inventory", "data14-dateonly.csv");
        if (!File.Exists(csv))
            return;

        var lines = File.ReadAllLines(csv)
            .Where(l => !string.IsNullOrWhiteSpace(l))
            .ToList();
        lines.Should().NotBeEmpty();
        lines[0].Should().StartWith("module,");
        lines.Count.Should().Be(1,
            because: "data14-dateonly.csv must have header only (0 debt rows)");
    }

    private static List<string> ScanCalendarDateTimeDebt(string root)
    {
        var hits = new List<string>();
        foreach (var path in Directory.EnumerateFiles(root, "*.cs", SearchOption.AllDirectories))
        {
            if (!IsEntityScanPath(path))
                continue;

            var fileName = Path.GetFileName(path);
            foreach (var line in File.ReadLines(path))
            {
                var code = line.Split("//", 2)[0];
                var match = DateTimeProp.Match(code);
                if (!match.Success)
                    continue;

                var name = match.Groups["name"].Value;
                if (CalendarExclude.IsMatch(name) || !CalendarInclude.IsMatch(name))
                    continue;
                if (ExceptionFileNames.Contains(fileName) || ExceptionProps.Contains((fileName, name)))
                    continue;

                hits.Add($"{path}:{name}");
            }
        }

        return hits;
    }

    private static bool IsEntityScanPath(string path)
    {
        var parts = path.Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        if (parts.Any(p =>
                p.Equals("bin", StringComparison.OrdinalIgnoreCase)
                || p.Equals("obj", StringComparison.OrdinalIgnoreCase)
                || p.Equals("TestResults", StringComparison.OrdinalIgnoreCase)
                || p.EndsWith("Tests", StringComparison.OrdinalIgnoreCase)
                || p.Equals("tests", StringComparison.OrdinalIgnoreCase)))
            return false;

        var hasShared = parts.Any(p => p.Contains(".Shared", StringComparison.Ordinal)
                                       || p.EndsWith("Shared", StringComparison.Ordinal));
        var hasEntities = parts.Contains("Entities", StringComparer.Ordinal);
        return hasShared && hasEntities;
    }

    private static string? FindMonorepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            var inventory = Path.Combine(dir.FullName, "docs", "architecture", "inventory");
            var hasSdk = Directory.Exists(Path.Combine(dir.FullName, "QFace.Sdk"));
            if (Directory.Exists(inventory) && hasSdk)
                return dir.FullName;
            dir = dir.Parent;
        }

        return null;
    }

    private static string? FindProjectRoot(string projectFolder)
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            var project = dir.GetDirectories(projectFolder, SearchOption.AllDirectories)
                .FirstOrDefault(d =>
                    !d.FullName.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}", StringComparison.Ordinal)
                    && !d.FullName.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal)
                    && !d.Name.EndsWith("Tests", StringComparison.Ordinal));
            if (project is not null)
                return project.FullName;

            dir = dir.Parent;
        }

        return null;
    }

    private static string? FindSourceFile(string fileName, string projectFolder)
    {
        var root = FindProjectRoot(projectFolder);
        if (root is null)
            return null;

        return Directory.GetFiles(root, fileName, SearchOption.AllDirectories).FirstOrDefault();
    }
}
