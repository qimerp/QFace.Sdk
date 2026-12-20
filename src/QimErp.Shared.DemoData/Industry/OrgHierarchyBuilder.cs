namespace QimErp.Shared.DemoData.Industry;

public static class OrgHierarchyBuilder
{
    public const int MaxDepth = 15;
    private const int TargetLeafSize = 12;
    private const int SubdivideThreshold = 30;
    private const int MinFanOut = 3;
    private const int MaxFanOut = 8;

    public sealed record BaselineUnit(
        string Code,
        string Name,
        string? ParentCode,
        OrgUnitKind Kind,
        IReadOnlyList<string> EligibleJobTitleCodes,
        string Description = "",
        decimal BudgetMin = 0,
        decimal BudgetMax = 0,
        string CostCenter = "",
        string Purpose = "",
        string Phone = "",
        string Email = "");

    public static OrgHierarchySpec Build(
        IReadOnlyList<BaselineUnit> baselineUnits,
        IReadOnlyDictionary<string, double> distribution,
        int targetEmployees,
        int seed)
    {
        if (baselineUnits.Count == 0)
            throw new ArgumentException("At least one baseline unit is required.", nameof(baselineUnits));
        if (targetEmployees <= 0)
            throw new ArgumentOutOfRangeException(nameof(targetEmployees));

        var rng = new Random(seed);
        var nodes = new List<OrgUnitNode>();
        var levelByCode = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

        foreach (var unit in baselineUnits)
        {
            var level = unit.ParentCode is null ? 1 : levelByCode[unit.ParentCode] + 1;
            levelByCode[unit.Code] = level;

            var share = distribution.TryGetValue(unit.Code, out var s) ? s : 0.0;
            var headcount = (int)Math.Round(share * targetEmployees);

            nodes.Add(new OrgUnitNode(
                Code: unit.Code,
                Name: unit.Name,
                ParentCode: unit.ParentCode,
                Level: level,
                Kind: unit.Kind,
                TargetHeadcount: headcount,
                EligibleJobTitleCodes: unit.EligibleJobTitleCodes,
                Description: unit.Description,
                BudgetMin: unit.BudgetMin,
                BudgetMax: unit.BudgetMax,
                CostCenter: unit.CostCenter,
                Purpose: unit.Purpose,
                Phone: unit.Phone,
                Email: unit.Email));
        }

        for (var pass = 0; pass < MaxDepth; pass++)
        {
            var candidates = nodes
                .Where(n => n.TargetHeadcount > SubdivideThreshold && n.Level < MaxDepth)
                .ToList();
            if (candidates.Count == 0) break;

            foreach (var parent in candidates)
            {
                var children = SubdivideNode(parent, rng).ToList();
                if (children.Count == 0) continue;

                var idx = nodes.FindIndex(n => n.Code == parent.Code);
                nodes[idx] = parent with { TargetHeadcount = 0 };
                nodes.AddRange(children);
                foreach (var child in children) levelByCode[child.Code] = child.Level;
            }
        }

        return new OrgHierarchySpec(nodes);
    }

    private static IEnumerable<OrgUnitNode> SubdivideNode(OrgUnitNode parent, Random rng)
    {
        var nextKind = NextKind(parent.Kind);
        if (nextKind is null) yield break;

        var idealFanOut = Math.Max(MinFanOut, Math.Min(MaxFanOut, parent.TargetHeadcount / TargetLeafSize));
        var actualFanOut = Math.Clamp(idealFanOut + rng.Next(-1, 2), MinFanOut, MaxFanOut);
        var perChild = parent.TargetHeadcount / actualFanOut;
        var remainder = parent.TargetHeadcount - perChild * actualFanOut;

        for (var i = 0; i < actualFanOut; i++)
        {
            var head = perChild + (i < remainder ? 1 : 0);
            var (suffix, label) = ChildLabel(parent.Kind, nextKind.Value, i);
            var headcountShare = parent.TargetHeadcount > 0
                ? (decimal)head / parent.TargetHeadcount
                : 1m;
            yield return new OrgUnitNode(
                Code: $"{parent.Code}.{suffix}",
                Name: $"{parent.Name} - {label}",
                ParentCode: parent.Code,
                Level: parent.Level + 1,
                Kind: nextKind.Value,
                TargetHeadcount: head,
                EligibleJobTitleCodes: parent.EligibleJobTitleCodes,
                Description: !string.IsNullOrEmpty(parent.Description)
                    ? $"{parent.Description} — {label} sub-unit"
                    : "",
                BudgetMin: Math.Round(parent.BudgetMin * headcountShare, 0),
                BudgetMax: Math.Round(parent.BudgetMax * headcountShare, 0),
                CostCenter: !string.IsNullOrEmpty(parent.CostCenter)
                    ? $"{parent.CostCenter}.{suffix}"
                    : "",
                Purpose: parent.Purpose,
                Phone: "",
                Email: "");
        }
    }

    private static OrgUnitKind? NextKind(OrgUnitKind parent) => parent switch
    {
        OrgUnitKind.Executive => OrgUnitKind.Function,
        OrgUnitKind.Function  => OrgUnitKind.Region,
        OrgUnitKind.Region    => OrgUnitKind.Area,
        OrgUnitKind.Area      => OrgUnitKind.Branch,
        OrgUnitKind.Branch    => OrgUnitKind.Team,
        OrgUnitKind.Site      => OrgUnitKind.Team,
        OrgUnitKind.Team      => null,
        _                     => null
    };

    // Must hold more labels than MaxFanOut.
    private static readonly string[] RegionLabels =
    [
        "Greater Accra", "Ashanti", "Northern", "Western", "Western North",
        "Central", "Eastern", "Volta", "Oti", "Upper East", "Upper West",
        "Bono", "Bono East", "Ahafo", "North East", "Savannah", "Brong Ahafo"
    ];

    // Must hold more labels than MaxFanOut.
    private static readonly string[] AreaLabels =
    [
        "Central Area", "Northern Area", "Southern Area", "Eastern Area", "Western Area",
        "Industrial Area", "Commercial Area", "Suburban Area", "Metropolitan Area",
        "Urban Area", "Rural Area", "Coastal Area", "Inland Area", "Highland Area",
        "Lowland Area", "Riverside Area", "Lakeshore Area", "Border Area", "Cross-Border Area",
        "Free Zone Area", "Mining Area", "Agricultural Area", "Tourism Area",
        "Diaspora Area", "Special Economic Area"
    ];

    // Must hold more labels than MaxFanOut.
    private static readonly string[] BranchLabels =
    [
        "Main Branch", "Tema Branch", "Spintex Branch", "Madina Branch", "Kasoa Branch",
        "East Legon Branch", "Osu Branch", "Lapaz Branch", "Achimota Branch",
        "Airport City Branch", "Ridge Branch", "Cantonments Branch", "Labone Branch",
        "Adenta Branch", "Ashaiman Branch", "Dansoman Branch", "Dome Branch",
        "Ashongman Branch", "Pokuase Branch", "Amasaman Branch",
        "Adum Branch", "Kumasi Branch", "Asokwa Branch", "Bantama Branch", "Suame Branch",
        "Tafo Branch", "Manhyia Branch", "Obuasi Branch", "Ejisu Branch", "Konongo Branch",
        "Takoradi Branch", "Tamale Branch", "Cape Coast Branch", "Sunyani Branch",
        "Ho Branch", "Koforidua Branch", "Wa Branch", "Bolgatanga Branch", "Sekondi Branch",
        "Techiman Branch", "Berekum Branch", "Bekwai Branch", "Mampong Branch",
        "Hohoe Branch", "Nkawkaw Branch", "Nsawam Branch", "Tarkwa Branch",
        "Winneba Branch", "Akim Oda Branch", "Bawku Branch"
    ];

    private static (string Suffix, string Label) ChildLabel(OrgUnitKind parentKind, OrgUnitKind childKind, int index)
    {
        return childKind switch
        {
            OrgUnitKind.Region => (
                Slug(RegionLabels[index % RegionLabels.Length]),
                RegionLabels[index % RegionLabels.Length]),
            OrgUnitKind.Area => (
                $"AREA{index + 1:D2}",
                AreaLabels[index % AreaLabels.Length]),
            OrgUnitKind.Branch => (
                $"BR{index + 1:D3}",
                BranchLabels[index % BranchLabels.Length]),
            OrgUnitKind.Team => (
                $"T{index + 1:D2}",
                $"Team {index + 1}"),
            _ => ($"S{index + 1:D2}", $"Section {index + 1}")
        };
    }

    private static string Slug(string s) => s.ToUpperInvariant().Replace(' ', '_');
}
