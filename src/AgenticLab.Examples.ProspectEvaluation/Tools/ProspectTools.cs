using System.ComponentModel;
using System.Text.Json;
using AgenticLab.Examples.ProspectEvaluation.Agents;
using AgenticLab.Examples.ProspectEvaluation.Process;
using AgenticLab.Extensibility.Runtime;
using Microsoft.Extensions.AI;

namespace AgenticLab.Examples.ProspectEvaluation.Tools;

/// <summary>
/// The coordinator's host tools. A rejected request is returned as a result (rejected, status, reason) instead of thrown,
/// so the model can read why the host refused and correct the request.
/// </summary>
internal sealed class ProspectTools(IProspectProcess process, IAgentRunContext context, IAgentDelegation delegation)
{
    private static readonly TimeSpan ReviewDeadline = TimeSpan.FromSeconds(60);

    private string Conversation => context.Current is { } identity
        && string.Equals(identity.AgentName, ProspectCoordinator.AgentName, StringComparison.OrdinalIgnoreCase)
        ? identity.ConversationId : throw new ProspectException(409, "A host-bound Prospect coordinator run is required.");

    [Description("Read the active synthetic case: prospect ID, stage, parameter limits, unavailable options, revisions with KPIs, review status and revisions remaining. Start a case in the example panel if none exists.")]
    public string ProspectGetCase() => Guard(() => View(process.Find(Conversation)
        ?? throw new ProspectException(409, "Start a prospect in the Prospect Evaluation panel first.")));

    [Description("Draft the next concept revision. The host checks the limits, rejects unavailable options and calculates the technical, cost and schedule estimates for all disciplines. Uses one of the case's limited revisions.")]
    public string ProspectDraftConcept(
        [Description("SubseaTieback, FixedPlatform or Fpso.")] string developmentType,
        [Description("Number of production wells, within the case limits.")] int producerCount,
        [Description("Vertical, Deviated or Horizontal.")] string wellType,
        [Description("Processing capacity in thousand boe per day, within the case limits.")] double processingCapacityKboed,
        [Description("Pipeline or ShuttleTanker.")] string exportRoute,
        [Description("GasTurbine or PowerFromShore. For a tie-back, GasTurbine means host-supplied power.")] string powerSource,
        [Description("Why this concept, or what changed since the previous revision; at most 2000 characters.")] string rationale) => Guard(() =>
        {
            var concept = new Concept(Parse<DevelopmentType>(developmentType, "developmentType"), producerCount, Parse<WellType>(wellType, "wellType"),
                processingCapacityKboed, Parse<ExportRoute>(exportRoute, "exportRoute"), Parse<PowerSource>(powerSource, "powerSource"));
            var snapshot = process.Draft(Conversation, concept, rationale);
            var revision = snapshot.Revisions[^1];
            var estimates = revision.Evaluation;
            return new
            {
                revision = revision.Number, concept, revisionsRemaining = snapshot.MaxRevisions - snapshot.Revisions.Count,
                estimates = new { estimates.Subsurface, estimates.Wells, estimates.Surf, estimates.Process, estimates.Facilities,
                    estimates.CostSchedule, estimates.Operations, estimates.Commercial },
                missingReviews = revision.MissingReviews,
            };
        });

    [Description("Calculate cash flow, NPV, IRR, break-even price, unit cost, risked NPV and sensitivities for the latest revision, and compare it with earlier revisions.")]
    public string ProspectRunEconomics() => Guard(() =>
    {
        var snapshot = process.RunEconomics(Conversation);
        var revision = snapshot.Revisions[^1];
        var economics = revision.Evaluation.Economics!;
        return new
        {
            revision = revision.Number, economics.Kpis, economics.Sensitivities, economics.Notes, snapshot.BestRevision,
            comparison = snapshot.Revisions.Where(item => item.Evaluation.Economics is not null).Select(item => new
            {
                revision = item.Number, item.Evaluation.Economics!.Kpis.NpvMusd, item.Evaluation.Economics.Kpis.RiskedNpvMusd,
                item.Evaluation.Economics.Kpis.BreakEvenUsdPerBoe, item.Evaluation.Economics.Kpis.CapexMusd,
            }),
            revisionsRemaining = snapshot.MaxRevisions - snapshot.Revisions.Count, missingReviews = revision.MissingReviews,
        };
    });

    [Description("Delegate a review of one discipline's estimate to an allowlisted prospect specialist over A2A. The host supplies the concept, its limits, that discipline's estimate and its input data, and records the review against the estimate. An estimate with a standing review returns it without a new request; a specialist that reported insufficient evidence can be asked once more.")]
    public async Task<string> DelegateToAgent(
        [Description("One of: prospect-subsurface, prospect-wells, prospect-surf, prospect-process, prospect-facilities, prospect-cost-schedule, prospect-operations, prospect-commercial, prospect-economics.")] string agentName,
        [Description("A focused review question, at most 2000 characters. It cannot change the evidence the host sends.")] string question,
        [Description("The revision to review; 0 for the latest.")] int revision = 0,
        CancellationToken cancellationToken = default)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(question) || question.Length > 2000) throw new ProspectException(400, "A bounded review question is required.");
            var conversation = Conversation;
            var request = process.PrepareReview(conversation, agentName, revision);
            if (request.Existing is { } existing)
                return ProspectJson.Serialize(new { caseId = request.CaseId, revision = request.Revision, reused = true,
                    note = "This estimate already has a recorded review that stands; no new request was sent.", review = existing });

            var packet = ProspectJson.Serialize(new
            {
                focusQuestion = question, caseId = request.CaseId, revision = request.Revision, discipline = request.Discipline.Title,
                prospect = request.Prospect.Summary, concept = request.Concept, limits = request.Limits, estimate = (object)request.Slice,
                inputs = Inputs(request), earlierRevisions = request.EarlierRevisions.Count > 0 ? request.EarlierRevisions : null,
            });
            using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            deadline.CancelAfter(ReviewDeadline);
            AgentDelegationResult response;
            try { response = await delegation.InvokeAsync(request.Discipline.AgentName, packet, deadline.Token); }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                throw new ProspectException(504, "The specialist did not answer in time; no review was recorded.");
            }
            cancellationToken.ThrowIfCancellationRequested();
            if (deadline.IsCancellationRequested) throw new ProspectException(504, "The specialist did not answer in time; no review was recorded.");
            if (!response.Success) throw new ProspectException(503, "Specialist unavailable; no review was recorded.");
            var recorded = process.RecordReview(conversation, request.CaseId, request.Discipline.AgentName, request.Revision, request.SliceHash, Read(response.Text));
            var reviewed = recorded.Revisions.Single(item => item.Number == request.Revision);
            return ProspectJson.Serialize(new { caseId = request.CaseId, revision = request.Revision, reused = false,
                review = reviewed.Reviews.Single(review => review.AgentName == request.Discipline.AgentName),
                missingReviews = reviewed.MissingReviews, proceedBlockers = reviewed.ProceedBlockers });
        }
        catch (ProspectException error) { return Rejected(error); }
    }

    [Description("Record the final recommendation for one evaluated revision and freeze the case. Requires the economics and a review from all nine specialists for that revision. Proceed is also refused while proceedBlockers lists a reason: a specialist reporting insufficient evidence, or a risked NPV that is not positive. Does not commit funds or approve a project.")]
    public string ProspectSubmitRecommendation(
        [Description("The revision to recommend; 0 for the latest.")] int revision,
        [Description("Proceed or DoNotProceed.")] string recommendation,
        [Description("The reasons, quoting KPIs from tool results; at most 2000 characters.")] string summary) => Guard(() =>
            View(process.Submit(Conversation, revision, Parse<Recommendation>(recommendation, "recommendation"), summary)));

    public IList<AITool> AsTools() =>
    [
        AIFunctionFactory.Create(ProspectGetCase), AIFunctionFactory.Create(ProspectDraftConcept), AIFunctionFactory.Create(ProspectRunEconomics),
        AIFunctionFactory.Create(DelegateToAgent), AIFunctionFactory.Create(ProspectSubmitRecommendation),
    ];

    // Review text and full estimates stay out of this view to keep the model's context small.
    private static object View(CaseSnapshot snapshot) => new
    {
        caseId = snapshot.Id, snapshot.Prospect, snapshot.Stage, snapshot.Limits,
        revisionsRemaining = Math.Max(0, snapshot.MaxRevisions - snapshot.Revisions.Count), snapshot.BestRevision,
        revisions = snapshot.Revisions.Select(revision => new
        {
            revision = revision.Number, revision.Concept, revision.Evaluation.Economics?.Kpis,
            reviews = revision.Reviews.Select(review => new { review.AgentName, review.Verdict, review.Concerns, review.Suggestions }),
            revision.MissingReviews, revision.ProceedBlockers,
        }),
        snapshot.Recommendation,
    };

    private static object[] Inputs(ReviewRequest request)
    {
        var prospect = request.Prospect;
        return new (EvidenceSource Source, object Data)[]
        {
            (prospect.Resources.Source, prospect.Resources), (prospect.Reservoir.Source, prospect.Reservoir), (prospect.Metocean.Source, prospect.Metocean),
            (prospect.Benchmarks.Source, prospect.Benchmarks), (prospect.Commercial.Source, prospect.Commercial),
        }.Where(item => request.Slice.SourceIds.Contains(item.Source.Id, StringComparer.Ordinal)).Select(item => item.Data).ToArray();
    }

    // Tolerates text around the object (such as a code fence) but not a missing or mistyped field.
    private static ReviewAnswer Read(string text)
    {
        if (text.Length > 16_000) throw new ProspectException(400, "Specialist response exceeded the review limit.");
        var (start, end) = (text.IndexOf('{'), text.LastIndexOf('}'));
        try
        {
            if (start < 0 || end <= start) throw new JsonException();
            var json = text[start..(end + 1)];
            using var document = JsonDocument.Parse(json);
            var root = document.RootElement;
            if (!root.TryGetProperty("verdict", out var verdict) || verdict.ValueKind != JsonValueKind.String || !root.TryGetProperty("observations", out _)
                || !root.TryGetProperty("concerns", out _) || !root.TryGetProperty("suggestions", out _) || !root.TryGetProperty("sourceIds", out _))
                throw new JsonException();
            return JsonSerializer.Deserialize<ReviewAnswer>(json, ProspectJson.Options) ?? throw new JsonException();
        }
        catch (JsonException)
        {
            throw new ProspectException(400, "Specialist returned a malformed review; no review was recorded.");
        }
    }

    private static T Parse<T>(string? value, string name) where T : struct, Enum =>
        !string.IsNullOrWhiteSpace(value) && !int.TryParse(value, out _) && Enum.TryParse<T>(value.Trim(), true, out var parsed) && Enum.IsDefined(parsed)
            ? parsed : throw new ProspectException(400, $"{name} must be one of: {string.Join(", ", Enum.GetNames<T>())}.");

    private static string Guard(Func<object> action)
    {
        try { return ProspectJson.Serialize(action()); }
        catch (ProspectException error) { return Rejected(error); }
    }

    private static string Rejected(ProspectException error) =>
        ProspectJson.Serialize(new { rejected = true, status = error.StatusCode, reason = error.Message });
}
