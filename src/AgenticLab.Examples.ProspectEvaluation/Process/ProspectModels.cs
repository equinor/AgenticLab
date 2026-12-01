using System.Text.Json.Serialization;

namespace AgenticLab.Examples.ProspectEvaluation.Process;

[JsonConverter(typeof(JsonStringEnumConverter<CaseStage>))]
internal enum CaseStage { Screening, Evaluating, Recommended, Archived }

[JsonConverter(typeof(JsonStringEnumConverter<ReviewVerdict>))]
internal enum ReviewVerdict { Ready, Concern, InsufficientEvidence }

[JsonConverter(typeof(JsonStringEnumConverter<DevelopmentType>))]
internal enum DevelopmentType { SubseaTieback, FixedPlatform, Fpso }

[JsonConverter(typeof(JsonStringEnumConverter<WellType>))]
internal enum WellType { Vertical, Deviated, Horizontal }

[JsonConverter(typeof(JsonStringEnumConverter<ExportRoute>))]
internal enum ExportRoute { Pipeline, ShuttleTanker }

[JsonConverter(typeof(JsonStringEnumConverter<PowerSource>))]
internal enum PowerSource { GasTurbine, PowerFromShore }

[JsonConverter(typeof(JsonStringEnumConverter<Recommendation>))]
internal enum Recommendation { Proceed, DoNotProceed }

internal sealed record EvidenceSource(string Id, string System, string Version = "v1", bool Synthetic = true);
internal sealed record ProspectSummary(string Id, string Name, string Play, string Fluid, bool Synthetic = true);
internal sealed record ResourceEstimate(EvidenceSource Source, string Segment, double P90Mmboe, double MeanMmboe, double P10Mmboe,
    double ProbabilityOfSuccess, double ExplorationCostMusd);
internal sealed record ReservoirData(EvidenceSource Source, string Fluid, int DepthMetres, int PressureBar, int PermeabilityMd,
    double VerticalWellRateKboed, double GasFraction);
internal sealed record MetoceanData(EvidenceSource Source, int WaterDepthMetres, double SignificantWaveHeightMetres,
    int DistanceToHostKm, double HostSpareCapacityKboed, int DistanceToShoreKm, bool SeasonalIce);
internal sealed record BenchmarkData(EvidenceSource Source, double WellCostMusd, double TreeCostMusd, double ManifoldCostMusd,
    double FlowlineCostMusdPerKm, double UmbilicalCostMusdPerKm, double TopsideCostMusdPerTonne, double JacketCostMusdPerMetre,
    double FpsoHullCostMusd, double HostModificationCostMusd, double ExportPipelineCostMusdPerKm, double PowerCableCostMusdPerKm);
internal sealed record CommercialTerms(EvidenceSource Source, string Licence, double PriceUsdPerBoe, double TaxRate, double DiscountRate,
    double HostTariffUsdPerBoe, double PipelineTariffUsdPerBoe, double ShuttleCostUsdPerBoe, double Co2CostUsdPerTonne, int PermittingMonths);
internal sealed record Prospect(ProspectSummary Summary, double MinCapacityKboed, double MaxCapacityKboed, ResourceEstimate Resources,
    ReservoirData Reservoir, MetoceanData Metocean, BenchmarkData Benchmarks, CommercialTerms Commercial)
{
    public IEnumerable<EvidenceSource> Sources => [Resources.Source, Reservoir.Source, Metocean.Source, Benchmarks.Source, Commercial.Source];
}

/// <summary>The six parameters the coordinator may vary between revisions.</summary>
internal sealed record Concept(DevelopmentType DevelopmentType, int ProducerCount, WellType WellType, double ProcessingCapacityKboed,
    ExportRoute ExportRoute, PowerSource PowerSource);
internal sealed record ConceptLimits(int MinProducers, int MaxProducers, double MinCapacityKboed, double MaxCapacityKboed, string[] Unavailable, string[] Rules);
internal sealed record RevisionKpis(int Revision, Concept Concept, Kpis Kpis);

/// <summary>A discipline's estimate; its hash binds specialist reviews to exactly this content.</summary>
internal interface ISlice
{
    string[] SourceIds { get; }
    string[] Notes { get; }
}

internal sealed record SubsurfaceSlice(string[] SourceIds, int ProducerCount, WellType WellType, double RatePerWellKboed,
    double WellPotentialKboed, double DrainageFraction, double RecoverableMmboe, double LowCaseMmboe, double HighCaseMmboe, string[] Notes) : ISlice;
internal sealed record WellsSlice(string[] SourceIds, int Producers, int Injectors, WellType WellType, bool HighPressure,
    double CostPerWellMusd, double WellCostMusd, int DrillingMonths, string[] Notes) : ISlice;
internal sealed record SurfSlice(string[] SourceIds, DevelopmentType DevelopmentType, int SubseaTrees, int Manifolds, double FlowlineKm,
    double UmbilicalKm, string TieIn, double SurfCostMusd, string[] Notes) : ISlice;
internal sealed record ProcessSlice(string[] SourceIds, DevelopmentType DevelopmentType, double CapacityKboed, double PlateauKboed,
    double Utilization, string[] Equipment, double ProcessWeightTonnes, string[] Notes) : ISlice;
internal sealed record FacilitiesSlice(string[] SourceIds, DevelopmentType DevelopmentType, string Substructure, double TopsideWeightTonnes,
    double TopsideCostMusd, double SubstructureCostMusd, ExportRoute ExportRoute, double ExportCostMusd, PowerSource PowerSource,
    double PowerCostMusd, double HostModificationCostMusd, double FacilitiesCostMusd, string[] Notes) : ISlice;
internal sealed record SchedulePhase(string Name, int StartMonth, int EndMonth);
internal sealed record YearAmount(int Year, double Musd);
internal sealed record CostScheduleSlice(string[] SourceIds, double WellCostMusd, double SurfCostMusd, double FacilitiesCostMusd,
    double ContingencyMusd, double OwnerCostMusd, double CapexMusd, YearAmount[] Phasing, SchedulePhase[] Phases, int Dg2Year, int Dg3Year,
    int FirstProductionYear, string[] Notes) : ISlice;
internal sealed record OperationsSlice(string[] SourceIds, double Uptime, double FixedOpexMusdPerYear, double VariableOpexUsdPerBoe,
    double TariffUsdPerBoe, double PowerOpexMusdPerYear, double PlateauOpexMusdPerYear, int ProductionYears, string[] Notes) : ISlice;
internal sealed record CommercialSlice(string[] SourceIds, string Licence, double PriceUsdPerBoe, double TaxRate, double DiscountRate,
    double TariffUsdPerBoe, double Co2KgPerBoe, double Co2CostUsdPerTonne, int PermittingMonths, string[] Notes) : ISlice;
internal sealed record CashFlowYear(int Year, double ProductionMmboe, double RevenueMusd, double CapexMusd, double OpexMusd, double TaxMusd,
    double NetMusd, double CumulativeDiscountedMusd);
internal sealed record Sensitivity(string Name, double NpvMusd, double DeltaMusd);
internal sealed record Kpis(double NpvMusd, double? IrrPercent, double? BreakEvenUsdPerBoe, double UnitCostUsdPerBoe, double RiskedNpvMusd,
    double ProbabilityOfSuccess, double CapexMusd, double RecoveredMmboe, double PlateauKboed, int FirstProductionYear);
internal sealed record EconomicsSlice(string[] SourceIds, Concept Concept, Kpis Kpis, CashFlowYear[] CashFlow, Sensitivity[] Sensitivities, string[] Notes) : ISlice;

/// <summary>One slice per discipline; Economics stays null until the coordinator runs the economics for that revision.</summary>
internal sealed record Evaluation(SubsurfaceSlice Subsurface, WellsSlice Wells, SurfSlice Surf, ProcessSlice Process, FacilitiesSlice Facilities,
    CostScheduleSlice CostSchedule, OperationsSlice Operations, CommercialSlice Commercial, EconomicsSlice? Economics);

internal sealed record ReviewAnswer(ReviewVerdict Verdict, string Observations, string[] Concerns, string[] Suggestions, string[] SourceIds);
internal sealed record SpecialistReview(string AgentName, string Discipline, int Revision, string SliceHash, ReviewVerdict Verdict,
    string Observations, IReadOnlyList<string> Concerns, IReadOnlyList<string> Suggestions, IReadOnlyList<string> SourceIds, DateTimeOffset RecordedAt);
internal sealed record RevisionSnapshot(int Number, Concept Concept, string Rationale, Evaluation Evaluation,
    IReadOnlyList<SpecialistReview> Reviews, IReadOnlyList<string> MissingReviews, IReadOnlyList<string> ProceedBlockers);
internal sealed record RecommendationRecord(int Revision, Recommendation Decision, string Summary, Kpis Kpis, bool BestEvaluatedRevision,
    IReadOnlyList<string> OpenConcerns, string Hash, DateTimeOffset RecordedAt);
internal sealed record CaseAudit(int Sequence, DateTimeOffset At, string Action, int Revision, string Detail);
internal sealed record CaseSnapshot(string Id, string ConversationId, ProspectSummary Prospect, CaseStage Stage, int MaxRevisions,
    ConceptLimits Limits, IReadOnlyList<RevisionSnapshot> Revisions, int? BestRevision, RecommendationRecord? Recommendation,
    IReadOnlyList<CaseAudit> Audit, DateTimeOffset ExpiresAt);

internal sealed class ProspectException(int statusCode, string message) : Exception(message)
{
    public int StatusCode { get; } = statusCode;
}

internal sealed class ProspectOptions
{
    public int MaxCases { get; set; } = 100;
    public int MaxRevisions { get; set; } = 3;
    public TimeSpan InactiveTtl { get; set; } = TimeSpan.FromHours(1);
    public TimeSpan CleanupInterval { get; set; } = TimeSpan.FromMinutes(5);
}
