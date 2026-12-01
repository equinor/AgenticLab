using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using AgenticLab.Examples.ProspectEvaluation.Data;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace AgenticLab.Examples.ProspectEvaluation.Process;

internal static class ProspectJson
{
    // Tool results and evidence packets go to a model, not into HTML, so apostrophes and plus signs stay readable.
    public static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        MaxDepth = 32, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };
    public static string Serialize(object value) => JsonSerializer.Serialize(value, value.GetType(), Options);
    public static string Hash(object value) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(Serialize(value))));
}

/// <summary>One reviewing specialist and the slice of an evaluation it is allowed to see.</summary>
internal sealed record Discipline(string AgentName, string Key, string Title, Func<Evaluation, ISlice?> Slice);

internal static class ProspectDisciplines
{
    public static IReadOnlyList<Discipline> All { get; } =
    [
        new("prospect-subsurface", "subsurface", "Subsurface", evaluation => evaluation.Subsurface),
        new("prospect-wells", "wells", "Wells", evaluation => evaluation.Wells),
        new("prospect-surf", "surf", "SURF", evaluation => evaluation.Surf),
        new("prospect-process", "process", "Process", evaluation => evaluation.Process),
        new("prospect-facilities", "facilities", "Facilities", evaluation => evaluation.Facilities),
        new("prospect-cost-schedule", "costSchedule", "Cost and schedule", evaluation => evaluation.CostSchedule),
        new("prospect-operations", "operations", "Operations", evaluation => evaluation.Operations),
        new("prospect-commercial", "commercial", "Commercial and authority", evaluation => evaluation.Commercial),
        new("prospect-economics", "economics", "Economic analysis", evaluation => evaluation.Economics),
    ];

    public const string Economics = "prospect-economics";
    public static IReadOnlyList<string> AgentNames { get; } = All.Select(discipline => discipline.AgentName).ToArray();
    public static Discipline? Find(string? agentName) => All.FirstOrDefault(discipline => string.Equals(discipline.AgentName, agentName, StringComparison.Ordinal));
}

/// <summary>What the host sends to a specialist, or the receipt it already holds for an unchanged slice.</summary>
internal sealed record ReviewRequest(string CaseId, int Revision, Discipline Discipline, ISlice Slice, string SliceHash, Prospect Prospect, Concept Concept,
    ConceptLimits Limits, IReadOnlyList<RevisionKpis> EarlierRevisions, SpecialistReview? Existing);

internal interface IProspectProcess
{
    CaseSnapshot Create(string conversationId, string prospectId);
    CaseSnapshot? Find(string conversationId);
    CaseSnapshot Get(string conversationId, string caseId);
    CaseSnapshot Draft(string conversationId, Concept concept, string rationale);
    CaseSnapshot RunEconomics(string conversationId);
    ReviewRequest PrepareReview(string conversationId, string agentName, int revision);
    CaseSnapshot RecordReview(string conversationId, string caseId, string agentName, int revision, string sliceHash, ReviewAnswer answer);
    CaseSnapshot Submit(string conversationId, int revision, Recommendation decision, string summary);
    CaseSnapshot Archive(string conversationId, string caseId);
    int Cleanup();
}

internal sealed class ProspectProcess(TimeProvider clock, IOptions<ProspectOptions> options) : IProspectProcess
{
    // A specialist that reports insufficient evidence can be asked once more about the same estimate.
    private const int MaxAnswersPerEstimate = 2;
    private readonly object _gate = new();
    private readonly Dictionary<string, CaseState> _cases = new(StringComparer.Ordinal);
    private readonly ProspectOptions _options = options.Value;

    private sealed record Revision(int Number, Concept Concept, string Rationale, Evaluation Evaluation, IReadOnlyDictionary<string, string> Hashes)
    {
        public bool EconomicsRun { get; set; }
    }

    private sealed class CaseState(string id, string conversation, Prospect prospect, DateTimeOffset accessed)
    {
        public string Id { get; } = id;
        public string Conversation { get; } = conversation;
        public Prospect Prospect { get; } = prospect;
        public DateTimeOffset Accessed { get; set; } = accessed;
        public CaseStage Stage { get; set; } = CaseStage.Screening;
        public List<Revision> Revisions { get; } = [];
        public Dictionary<(string Agent, string Hash), SpecialistReview> Reviews { get; } = [];
        public Dictionary<(string Agent, string Hash), int> Answers { get; } = [];
        public RecommendationRecord? Recommendation { get; set; }
        public List<CaseAudit> Audit { get; } = [];
        public int AuditSequence { get; set; }
    }

    public CaseSnapshot Create(string conversationId, string prospectId)
    {
        ValidateText(conversationId, 100, "Conversation ID");
        var prospect = ProspectFixtures.Get(prospectId);
        lock (_gate)
        {
            CleanupLocked();
            if (_cases.Values.Any(state => state.Conversation == conversationId && state.Stage != CaseStage.Archived))
                throw new ProspectException(409, "Archive the current case before starting another.");
            if (_cases.Count >= _options.MaxCases) throw new ProspectException(503, "The sandbox is at capacity; wait for inactive cases to expire.");
            var state = new CaseState(Guid.NewGuid().ToString("n"), conversationId, prospect, clock.GetUtcNow());
            _cases.Add(state.Id, state);
            Audit(state, "Opened", $"Synthetic evaluation of the {prospect.Summary.Name} prospect opened.");
            return Snapshot(state);
        }
    }

    public CaseSnapshot? Find(string conversationId)
    {
        lock (_gate)
        {
            CleanupLocked();
            var state = _cases.Values.FirstOrDefault(item => item.Conversation == conversationId && item.Stage != CaseStage.Archived);
            if (state is null) return null;
            state.Accessed = clock.GetUtcNow();
            return Snapshot(state);
        }
    }

    public CaseSnapshot Get(string conversationId, string caseId)
    {
        lock (_gate) return Snapshot(Require(conversationId, caseId));
    }

    public CaseSnapshot Draft(string conversationId, Concept concept, string rationale)
    {
        ValidateText(rationale, 2000, "Rationale");
        lock (_gate)
        {
            var state = Editable(conversationId);
            if (state.Revisions.Count >= _options.MaxRevisions)
                throw new ProspectException(409, $"The limit of {_options.MaxRevisions} revisions is reached; recommend one of the evaluated revisions.");
            if (state.Revisions.FirstOrDefault(revision => revision.Concept == concept) is { } same)
                throw new ProspectException(409, $"Revision {same.Number} already evaluates this concept.");
            var evaluation = ProspectEstimator.Evaluate(state.Prospect, concept);
            var hashes = ProspectDisciplines.All.ToDictionary(discipline => discipline.AgentName,
                discipline => ProspectJson.Hash(discipline.Slice(evaluation)!), StringComparer.Ordinal);
            state.Revisions.Add(new(state.Revisions.Count + 1, concept, rationale.Trim(), evaluation, hashes));
            state.Stage = CaseStage.Evaluating;
            Audit(state, "Drafted", $"{concept.DevelopmentType}, {concept.ProducerCount} {concept.WellType} producers.");
            return Snapshot(state);
        }
    }

    public CaseSnapshot RunEconomics(string conversationId)
    {
        lock (_gate)
        {
            var state = Editable(conversationId);
            var revision = state.Revisions.LastOrDefault() ?? throw new ProspectException(409, "Draft a concept before running the economics.");
            if (!revision.EconomicsRun)
            {
                revision.EconomicsRun = true;
                Audit(state, "Economics", $"Revision {revision.Number} economics calculated.");
            }
            return Snapshot(state);
        }
    }

    public ReviewRequest PrepareReview(string conversationId, string agentName, int revision)
    {
        var discipline = ProspectDisciplines.Find(agentName) ?? throw new ProspectException(400, "Specialist is not allowlisted.");
        lock (_gate)
        {
            var state = Editable(conversationId);
            var target = Select(state, revision);
            if (discipline.AgentName == ProspectDisciplines.Economics && !target.EconomicsRun)
                throw new ProspectException(409, "Run the economics for this revision before requesting the economics review.");
            var key = (discipline.AgentName, target.Hashes[discipline.AgentName]);
            var existing = state.Reviews.GetValueOrDefault(key);
            var stands = existing is not null && (existing.Verdict != ReviewVerdict.InsufficientEvidence || state.Answers[key] >= MaxAnswersPerEstimate);
            var earlier = discipline.AgentName != ProspectDisciplines.Economics ? [] : state.Revisions
                .Where(item => item.EconomicsRun && item.Number < target.Number)
                .Select(item => new RevisionKpis(item.Number, item.Concept, item.Evaluation.Economics!.Kpis)).ToArray();
            return new(state.Id, target.Number, discipline, discipline.Slice(target.Evaluation)!, key.Item2, state.Prospect, target.Concept,
                ProspectEstimator.Limits(state.Prospect), earlier, stands ? existing : null);
        }
    }

    public CaseSnapshot RecordReview(string conversationId, string caseId, string agentName, int revision, string sliceHash, ReviewAnswer answer)
    {
        var discipline = ProspectDisciplines.Find(agentName) ?? throw new ProspectException(400, "Unknown specialist.");
        lock (_gate)
        {
            var state = Require(conversationId, caseId);
            if (state.Stage is not (CaseStage.Screening or CaseStage.Evaluating)) throw new ProspectException(409, "The case no longer accepts reviews.");
            var target = Select(state, revision);
            if (target.Hashes[agentName] != sliceHash) throw new ProspectException(409, "The specialist reviewed a superseded estimate.");
            ValidateText(answer.Observations, 2000, "Review observations");
            if (!Enum.IsDefined(answer.Verdict) || !Bounded(answer.Concerns) || !Bounded(answer.Suggestions))
                throw new ProspectException(400, "Invalid review verdict, concerns or suggestions.");
            var allowed = discipline.Slice(target.Evaluation)!.SourceIds;
            if (answer.SourceIds is null || answer.SourceIds.Length == 0 || answer.SourceIds.Length > 10
                || answer.SourceIds.Except(allowed, StringComparer.Ordinal).Any())
                throw new ProspectException(400, "Review sources must belong to the supplied evidence packet.");
            if (answer.Verdict == ReviewVerdict.Ready && answer.Concerns.Length > 0)
                throw new ProspectException(409, "A review with unresolved concerns cannot be ready.");
            state.Answers[(agentName, sliceHash)] = state.Answers.GetValueOrDefault((agentName, sliceHash)) + 1;
            state.Reviews[(agentName, sliceHash)] = new(agentName, discipline.Title, target.Number, sliceHash, answer.Verdict, answer.Observations.Trim(),
                answer.Concerns.ToArray(), answer.Suggestions.ToArray(), answer.SourceIds.Distinct(StringComparer.Ordinal).ToArray(), clock.GetUtcNow());
            Audit(state, "Reviewed", $"{agentName}: {answer.Verdict} (revision {target.Number})");
            return Snapshot(state);
        }
    }

    public CaseSnapshot Submit(string conversationId, int revision, Recommendation decision, string summary)
    {
        ValidateText(summary, 2000, "Summary");
        if (!Enum.IsDefined(decision)) throw new ProspectException(400, "Recommendation must be Proceed or DoNotProceed.");
        lock (_gate)
        {
            var state = Active(conversationId);
            if (state.Stage == CaseStage.Recommended) return Snapshot(state);
            var target = Select(state, revision);
            if (Blockers(state, target, decision) is { Count: > 0 } blockers) throw new ProspectException(409, string.Join(" ", blockers));
            var kpis = target.Evaluation.Economics!.Kpis;
            var concerns = ReviewsFor(state, target).Where(review => review.Verdict != ReviewVerdict.Ready).SelectMany(review => review.Concerns.Count > 0
                ? review.Concerns.Select(concern => $"{review.Discipline}: {concern}") : [$"{review.Discipline}: {review.Verdict}"]).ToArray();
            var text = summary.Trim();
            state.Recommendation = new(target.Number, decision, text, kpis, Best(state) == target.Number, concerns,
                ProspectJson.Hash(new { state.Id, target.Number, decision, text, target.Hashes }), clock.GetUtcNow());
            state.Stage = CaseStage.Recommended;
            Audit(state, "Recommended", $"{decision} on revision {target.Number}; the record is frozen.");
            return Snapshot(state);
        }
    }

    public CaseSnapshot Archive(string conversationId, string caseId)
    {
        lock (_gate)
        {
            var state = Require(conversationId, caseId);
            if (state.Stage != CaseStage.Archived)
            {
                state.Stage = CaseStage.Archived;
                Audit(state, "Archived", "Case closed; its recommendation, if any, is retained in history.");
            }
            return Snapshot(state);
        }
    }

    public int Cleanup()
    {
        lock (_gate) return CleanupLocked();
    }

    private int CleanupLocked()
    {
        var expired = _cases.Values.Where(state => clock.GetUtcNow() - state.Accessed >= _options.InactiveTtl).Select(state => state.Id).ToArray();
        foreach (var id in expired) _cases.Remove(id);
        return expired.Length;
    }

    private CaseState Require(string conversationId, string caseId)
    {
        CleanupLocked();
        if (!_cases.TryGetValue(caseId, out var state) || state.Conversation != conversationId)
            throw new ProspectException(404, "Case unavailable, expired, or belongs to another conversation. Start a new case explicitly.");
        state.Accessed = clock.GetUtcNow();
        return state;
    }

    private CaseState Active(string conversationId)
    {
        CleanupLocked();
        var state = _cases.Values.FirstOrDefault(item => item.Conversation == conversationId && item.Stage != CaseStage.Archived)
            ?? throw new ProspectException(409, "Start a prospect in the example panel before asking the coordinator to act.");
        state.Accessed = clock.GetUtcNow();
        return state;
    }

    private CaseState Editable(string conversationId)
    {
        var state = Active(conversationId);
        return state.Stage == CaseStage.Recommended
            ? throw new ProspectException(409, "The recommendation is recorded and frozen; start a new case to evaluate again.") : state;
    }

    private static Revision Select(CaseState state, int revision)
    {
        if (state.Revisions.Count == 0) throw new ProspectException(409, "Draft a concept first.");
        return revision == 0 ? state.Revisions[^1] : state.Revisions.FirstOrDefault(item => item.Number == revision)
            ?? throw new ProspectException(400, $"Unknown revision {revision}.");
    }

    private static SpecialistReview[] ReviewsFor(CaseState state, Revision revision) => ProspectDisciplines.AgentNames
        .Select(agent => state.Reviews.GetValueOrDefault((agent, revision.Hashes[agent]))).OfType<SpecialistReview>().ToArray();

    // Missing economics or reviews block any recommendation; insufficient evidence and a non-positive risked NPV block only Proceed.
    private static List<string> Blockers(CaseState state, Revision revision, Recommendation decision)
    {
        var reasons = new List<string>();
        if (!revision.EconomicsRun) reasons.Add($"Run the economics for revision {revision.Number} first.");
        var reviews = ReviewsFor(state, revision);
        var missing = ProspectDisciplines.AgentNames.Except(reviews.Select(review => review.AgentName), StringComparer.Ordinal).ToArray();
        if (missing.Length > 0) reasons.Add($"Revision {revision.Number} still needs reviews from: {string.Join(", ", missing)}.");
        if (decision != Recommendation.Proceed) return reasons;
        var unsure = reviews.Where(review => review.Verdict == ReviewVerdict.InsufficientEvidence).Select(review => review.AgentName).ToArray();
        if (unsure.Length > 0) reasons.Add($"{string.Join(", ", unsure)} reported insufficient evidence for revision {revision.Number}; Proceed cannot be recommended.");
        if (revision.EconomicsRun && revision.Evaluation.Economics!.Kpis.RiskedNpvMusd <= 0)
            reasons.Add("Risked NPV is not positive; Proceed cannot be recommended for this revision.");
        return reasons;
    }

    private static int? Best(CaseState state) => state.Revisions.Where(revision => revision.EconomicsRun)
        .OrderByDescending(revision => revision.Evaluation.Economics!.Kpis.RiskedNpvMusd).ThenBy(revision => revision.Number).FirstOrDefault()?.Number;

    private void Audit(CaseState state, string action, string detail)
    {
        state.Audit.Add(new(++state.AuditSequence, clock.GetUtcNow(), action, state.Revisions.Count, detail));
        if (state.Audit.Count > 128) state.Audit.RemoveAt(0);
    }

    private CaseSnapshot Snapshot(CaseState state) => new(state.Id, state.Conversation, state.Prospect.Summary, state.Stage, _options.MaxRevisions,
        ProspectEstimator.Limits(state.Prospect), state.Revisions.Select(revision =>
        {
            var reviews = ReviewsFor(state, revision);
            return new RevisionSnapshot(revision.Number, revision.Concept, revision.Rationale,
                revision.EconomicsRun ? revision.Evaluation : revision.Evaluation with { Economics = null }, reviews,
                ProspectDisciplines.AgentNames.Except(reviews.Select(review => review.AgentName), StringComparer.Ordinal).ToArray(),
                Blockers(state, revision, Recommendation.Proceed));
        }).ToArray(), Best(state), state.Recommendation, state.Audit.ToArray(), state.Accessed + _options.InactiveTtl);

    private static bool Bounded(string[]? items) => items is { Length: <= 8 } && items.All(item => !string.IsNullOrWhiteSpace(item) && item.Length <= 500);

    private static void ValidateText(string? value, int maximum, string name)
    {
        if (string.IsNullOrWhiteSpace(value) || value.Length > maximum) throw new ProspectException(400, $"{name} is required and must be at most {maximum} characters.");
    }
}

internal sealed class ProspectRetention(IProspectProcess process, IOptions<ProspectOptions> options, TimeProvider clock) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(options.Value.CleanupInterval, clock);
        while (await timer.WaitForNextTickAsync(stoppingToken)) process.Cleanup();
    }
}
