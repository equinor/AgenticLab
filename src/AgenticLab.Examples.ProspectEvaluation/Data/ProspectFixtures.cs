using AgenticLab.Examples.ProspectEvaluation.Process;

namespace AgenticLab.Examples.ProspectEvaluation.Data;

/// <summary>Three invented prospects in the fictional Fjordvik Basin. Every number is illustrative.</summary>
internal static class ProspectFixtures
{
    private static readonly IReadOnlyDictionary<string, Prospect> Prospects = new Dictionary<string, Prospect>(StringComparer.Ordinal)
    {
        ["lyngholm"] = new(new("lyngholm", "Lyngholm", "Shallow-marine sandstone near existing infrastructure", "Oil"), 20, 90,
            new(Source("lyngholm", "resources", "Synthetic prospect database"), "Lyngholm main segment", 45, 95, 170, 0.42, 60),
            new(Source("lyngholm", "reservoir", "Synthetic reservoir study"), "Oil", 2400, 260, 600, 9, 0.12),
            new(Source("lyngholm", "metocean", "Synthetic site survey"), 120, 2.8, 18, 40, 110, false),
            Benchmarks("lyngholm"),
            new(Source("lyngholm", "commercial", "Synthetic commercial terms"), "Fictional licence FB-101, 40% working interest", 70, 0.5, 0.08, 9, 3, 4.5, 120, 14)),
        ["dypmark"] = new(new("dypmark", "Dypmark", "Remote deep-water turbidite fan", "Gas-condensate"), 60, 220,
            new(Source("dypmark", "resources", "Synthetic prospect database"), "Dypmark central fan", 180, 420, 800, 0.30, 110),
            new(Source("dypmark", "reservoir", "Synthetic reservoir study"), "Gas-condensate", 3900, 720, 80, 16, 0.8),
            new(Source("dypmark", "metocean", "Synthetic site survey"), 1100, 4.2, 95, 30, 180, false),
            Benchmarks("dypmark"),
            new(Source("dypmark", "commercial", "Synthetic commercial terms"), "Fictional licence FB-207, 55% working interest", 42, 0.5, 0.08, 9, 3, 4.5, 120, 20)),
        ["tangvik"] = new(new("tangvik", "Tangvik", "Small fault-bounded closure", "Oil"), 5, 40,
            new(Source("tangvik", "resources", "Synthetic prospect database"), "Tangvik fault block", 8, 22, 45, 0.25, 50),
            new(Source("tangvik", "reservoir", "Synthetic reservoir study"), "Oil", 2900, 310, 150, 5, 0.2),
            new(Source("tangvik", "metocean", "Synthetic site survey"), 380, 3.6, 55, 12, 240, false),
            Benchmarks("tangvik"),
            new(Source("tangvik", "commercial", "Synthetic commercial terms"), "Fictional licence FB-312, 30% working interest", 68, 0.5, 0.08, 9, 3, 4.5, 120, 14)),
    };

    public static IReadOnlyList<ProspectSummary> List() => Prospects.Values.Select(prospect => prospect.Summary).ToArray();

    public static Prospect Get(string id) => !string.IsNullOrWhiteSpace(id) && Prospects.TryGetValue(id, out var prospect)
        ? prospect : throw new ProspectException(404, "Unknown prospect.");

    private static EvidenceSource Source(string id, string kind, string system) => new($"{id}:{kind}:v1", system);

    private static BenchmarkData Benchmarks(string id) =>
        new(Source(id, "benchmarks", "Synthetic cost benchmark set"), 55, 9, 22, 3.2, 1.6, 0.045, 1.5, 700, 160, 2.8, 2.0);
}
