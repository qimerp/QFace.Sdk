using System.Text.RegularExpressions;
using FluentAssertions;
using Xunit;

namespace QimErp.Shared.Common.Tests.Architecture;

public class SdkData14GuardTests
{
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
        var content = File.ReadAllText(Path.Combine(SharedRoot(), "Extensions", "JsonExtensions.cs"));

        content.Should().Contain("class DateOnlyJsonConverter");
        content.Should().Contain("class NullableDateOnlyJsonConverter");
        content.Should().Contain("yyyy-MM-dd");
    }

    [Fact]
    public void SharedJsonOptions_register_DateOnly_converters()
    {
        var content = File.ReadAllText(Path.Combine(SharedRoot(), "Extensions", "SharedServiceCollectionExtensions.cs"));

        content.Should().Contain("new DateOnlyJsonConverter()");
        content.Should().Contain("new NullableDateOnlyJsonConverter()");
    }

    [Fact]
    public void TransactionPostNote_instant_Date_residuals_remain_exceptioned()
    {
        var content = File.ReadAllText(Path.Combine(SharedRoot(), "Entities", "Helpers", "TransactionPostNote.cs"));

        content.Should().Contain("DateTime? ApprovedDate");
        content.Should().Contain("DateTime? RecommendedDate");
        content.Should().Contain("DateTime? PostedDate");
    }

    [Fact]
    public void SharedCommon_Entities_have_zero_calendar_DateTime_debt()
    {
        var hits = ScanCalendarDateTimeDebt(SharedRoot());
        hits.Should().BeEmpty(
            because: "DATA-14 Shared.Common Entities calendar DateTime debt must stay 0; hits: {0}",
            string.Join("; ", hits));
    }

    private static List<string> ScanCalendarDateTimeDebt(string root)
    {
        var hits = new List<string>();
        foreach (var path in Directory.EnumerateFiles(root, "*.cs", SearchOption.AllDirectories))
        {
            var parts = Path.GetRelativePath(root, path).Split(Path.DirectorySeparatorChar);
            if (!parts.Contains("Entities", StringComparer.Ordinal)
                || parts.Any(p => p.Equals("bin", StringComparison.OrdinalIgnoreCase)
                                  || p.Equals("obj", StringComparison.OrdinalIgnoreCase)
                                  || p.Equals("TestResults", StringComparison.OrdinalIgnoreCase)
                                  || p.EndsWith("Tests", StringComparison.OrdinalIgnoreCase)))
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
                if (fileName == "TransactionPostNote.cs")
                    continue;

                hits.Add($"{path}:{name}");
            }
        }

        return hits;
    }

    private static string SharedRoot()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir != null; dir = dir.Parent)
        {
            var root = Path.Combine(dir.FullName, "src", "QimErp.Shared.Common");
            if (File.Exists(Path.Combine(root, "QimErp.Shared.Common.csproj")))
                return root;
        }

        throw new DirectoryNotFoundException("Could not locate SDK src/QimErp.Shared.Common.");
    }
}
