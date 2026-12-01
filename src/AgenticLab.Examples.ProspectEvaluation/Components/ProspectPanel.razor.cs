using System.Globalization;
using AgenticLab.Examples.ProspectEvaluation.Process;
using AgenticLab.Extensibility.Examples;
using Microsoft.AspNetCore.Components;

namespace AgenticLab.Examples.ProspectEvaluation.Components;

/// <summary>Read-only view of the conversation's evaluation; only starting and resetting a case change state.</summary>
public partial class ProspectPanel
{
    private const double PlotWidth = 320;
    private const double PlotHeight = 96;
    private const double RowHeight = 16;
    private const double LabelWidth = 118;

    [Inject] private IProspectClient Client { get; set; } = default!;
    /// <summary>The current host-page snapshot and its narrowly scoped commands.</summary>
    [Parameter, EditorRequired] public ExamplePanelContext Context { get; set; } = default!;
    private ProspectCaseController _state = default!;
    private string _prospect = "lyngholm";
    private bool _disposed;
    private bool Locked => _state.Busy || Context.Running;

    protected override async Task OnInitializedAsync()
    {
        _state = new ProspectCaseController(Client);
        await _state.InitializeAsync();
    }

    protected override Task OnParametersSetAsync() => _state.SetContextAsync(Context);

    private async Task StartAsync()
    {
        if (Locked) return;
        try
        {
            if (_state.Snapshot is not null)
            {
                var conversationId = await Context.NewConversation();
                await _state.SetContextAsync(Context with { ConversationId = conversationId, RunVersion = 0 });
            }
            await _state.StartAsync(_prospect);
            if (!_disposed && _state.Snapshot is { } snapshot)
                Context.SetDraft($"Evaluate the {snapshot.Prospect.Name} prospect: read the input data, draft a development concept, run the economics, " +
                    "consult the specialists and iterate to improve risked NPV and break-even. Then record your recommendation.");
        }
        catch (Exception error) { if (!_disposed) _state.ReportError(error.Message); }
    }

    private Task RefreshAsync() => _state.RefreshAsync();

    /// <inheritdoc />
    public Task BeforeResetAsync(CancellationToken cancellationToken = default) => _state.ArchiveAsync(cancellationToken);

    private static string N(double value) => ChartGeometry.N(value);

    private static string F(double? value, string format = "0.#") =>
        value is { } number ? number.ToString(format, CultureInfo.InvariantCulture) : "-";

    private static string Amount(double? musd) => F(musd, "#,0");

    private static string Month(int month) => $"{ProspectEstimator.BaseYear + month / 12}-{month % 12 + 1:00}";

    private static string StageLabel(CaseStage stage) => stage switch
    {
        CaseStage.Screening => "Awaiting first concept",
        CaseStage.Recommended => "Recommendation recorded",
        _ => stage.ToString(),
    };

    private static string StageTone(CaseStage stage) => stage == CaseStage.Recommended ? "success" : "neutral";

    private static string RevisionLabel(CaseSnapshot snapshot, int number) =>
        snapshot.Recommendation?.Revision == number ? $"{number} (recommended)" : snapshot.BestRevision == number ? $"{number} (best)" : number.ToString(CultureInfo.InvariantCulture);

    private static string RecommendationLabel(RecommendationRecord record) =>
        record.Decision == Recommendation.Proceed ? "Recommendation: proceed" : "Recommendation: do not proceed";

    private static string RecommendationNote(RecommendationRecord record) =>
        $"Revision {record.Revision}, {(record.BestEvaluatedRevision ? "the best evaluated revision" : "not the best evaluated revision")}; risked NPV {Amount(record.Kpis.RiskedNpvMusd)} MUSD";

    private static string VerdictLabel(SpecialistReview? review, int revision) => review switch
    {
        null => "Not reviewed",
        { Verdict: ReviewVerdict.InsufficientEvidence } => "Insufficient evidence",
        _ when review.Revision != revision => $"{review.Verdict} (unchanged since revision {review.Revision})",
        _ => review.Verdict.ToString(),
    };

    private static string VerdictTone(SpecialistReview? review) => review?.Verdict switch
    {
        ReviewVerdict.Ready => "success",
        ReviewVerdict.Concern => "warning",
        ReviewVerdict.InsufficientEvidence => "danger",
        _ => "neutral",
    };

    private static string Development(DevelopmentType type) => type switch
    {
        DevelopmentType.SubseaTieback => "Subsea tie-back",
        DevelopmentType.FixedPlatform => "Fixed platform",
        _ => "FPSO",
    };

    private static string Export(Evaluation evaluation) => evaluation.Facilities.DevelopmentType == DevelopmentType.SubseaTieback
        ? "Through the host" : evaluation.Facilities.ExportRoute == ExportRoute.Pipeline ? "Export pipeline" : "Shuttle tanker";

    private static string Power(PowerSource power) => power == PowerSource.PowerFromShore ? "power from shore" : "gas turbine";

    private static string ConceptLabel(Concept concept) =>
        $"{Development(concept.DevelopmentType)}, {concept.ProducerCount} {concept.WellType.ToString().ToLowerInvariant()} producers, " +
        $"{F(concept.ProcessingCapacityKboed)} kboed, {(concept.ExportRoute == ExportRoute.Pipeline ? "pipeline" : "shuttle tanker")}, {Power(concept.PowerSource)}";

    private static (string Title, string Detail)[] Chain(Evaluation evaluation) =>
    [
        ("Reservoir", $"{F(evaluation.Subsurface.RecoverableMmboe)} MMboe recoverable (range {F(evaluation.Subsurface.LowCaseMmboe)} to {F(evaluation.Subsurface.HighCaseMmboe)})"),
        ("Wells and subsea", $"{evaluation.Wells.Producers} producers, {evaluation.Wells.Injectors} injectors. {evaluation.Surf.TieIn}"),
        ("Facilities", $"{evaluation.Facilities.Substructure}; {F(evaluation.Process.CapacityKboed)} kboed, {Power(evaluation.Facilities.PowerSource)}"),
        ("Transport", $"{Export(evaluation)}; tariff {F(evaluation.Operations.TariffUsdPerBoe)} USD/boe"),
        ("Market", $"{F(evaluation.Commercial.PriceUsdPerBoe)} USD/boe; first production {evaluation.CostSchedule.FirstProductionYear}"),
    ];

    private static (string Label, double Start, double End)[] Phases(CostScheduleSlice slice) =>
        slice.Phases.Select(phase => (phase.Name, (double)phase.StartMonth, (double)phase.EndMonth)).ToArray();

    private static string CashFlowSummary(EconomicsSlice economics) =>
        $"Cash flow from {economics.CashFlow[0].Year} to {economics.CashFlow[^1].Year}. NPV {Amount(economics.Kpis.NpvMusd)} MUSD, " +
        $"lowest cumulative discounted value {Amount(economics.CashFlow.Min(year => year.CumulativeDiscountedMusd))} MUSD.";

    private static string PhasingSummary(CostScheduleSlice slice)
    {
        var peak = slice.Phasing.MaxBy(year => year.Musd)!;
        return $"CAPEX of {Amount(slice.CapexMusd)} MUSD from {slice.Phasing[0].Year} to {slice.Phasing[^1].Year}, peaking at {Amount(peak.Musd)} MUSD in {peak.Year}.";
    }

    private static string ScheduleSummary(CostScheduleSlice slice) =>
        $"Schedule: {string.Join(", ", slice.Phases.Select(phase => $"{phase.Name} {Month(phase.StartMonth)} to {Month(phase.EndMonth)}"))}.";

    private static string RevisionSummary(IReadOnlyList<RevisionSnapshot> revisions) =>
        $"Risked NPV by revision: {string.Join(", ", revisions.Select(revision => $"revision {revision.Number} {Amount(revision.Evaluation.Economics!.Kpis.RiskedNpvMusd)} MUSD"))}.";

    /// <inheritdoc />
    public void Dispose()
    {
        _disposed = true;
        _state.Dispose();
    }
}
