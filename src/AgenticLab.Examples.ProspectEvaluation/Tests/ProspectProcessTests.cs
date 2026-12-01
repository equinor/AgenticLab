using AgenticLab.Examples.ProspectEvaluation.Process;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;
using Xunit;

namespace AgenticLab.Examples.ProspectEvaluation.Tests;

public sealed class ProspectProcessTests
{
    private static readonly Concept Platform = ProspectEstimatorTests.Platform;
    private static readonly Concept Tieback = ProspectEstimatorTests.Tieback;

    internal static ProspectProcess Create(int maxRevisions = 3, FakeTimeProvider? clock = null, int maxCases = 100) =>
        new(clock ?? new FakeTimeProvider(), Options.Create(new ProspectOptions { MaxRevisions = maxRevisions, MaxCases = maxCases }));

    internal static ReviewAnswer Answer(ReviewRequest request, ReviewVerdict verdict = ReviewVerdict.Ready) => new(verdict,
        "Checked against the supplied inputs.", verdict == ReviewVerdict.Ready ? [] : ["Needs attention."], ["Change producerCount."], [request.Slice.SourceIds[0]]);

    internal static void ReviewAll(IProspectProcess process, string conversation, Func<string, ReviewVerdict>? verdict = null)
    {
        foreach (var agent in ProspectDisciplines.AgentNames)
        {
            var request = process.PrepareReview(conversation, agent, 0);
            if (request.Existing is null)
                process.RecordReview(conversation, request.CaseId, agent, request.Revision, request.SliceHash, Answer(request, verdict?.Invoke(agent) ?? ReviewVerdict.Ready));
        }
    }

    [Fact]
    public void RevisionLimitAndDuplicateConceptsAreEnforcedByTheHost()
    {
        var process = Create(maxRevisions: 2);
        Assert.Equal(CaseStage.Screening, process.Create("conversation", "lyngholm").Stage);
        process.Draft("conversation", Tieback, "First concept");
        Assert.Equal(409, Assert.Throws<ProspectException>(() => process.Draft("conversation", Tieback, "Same again")).StatusCode);
        Assert.Throws<ProspectException>(() => process.Draft("conversation", Tieback with { ProducerCount = 99 }, "Out of range"));
        Assert.Throws<ProspectException>(() => process.Draft("conversation", Tieback with { ProducerCount = 5 }, " "));
        Assert.Equal(2, process.Draft("conversation", Tieback with { ProducerCount = 5 }, "One more producer").Revisions.Count);
        var limit = Assert.Throws<ProspectException>(() => process.Draft("conversation", Tieback with { ProducerCount = 6 }, "Third"));
        Assert.Contains("limit of 2 revisions", limit.Message);
    }

    [Fact]
    public void EconomicsStayHiddenUntilRunAndTheirReviewNeedsThem()
    {
        var process = Create();
        process.Create("conversation", "lyngholm");
        Assert.Throws<ProspectException>(() => process.RunEconomics("conversation"));
        Assert.Throws<ProspectException>(() => process.PrepareReview("conversation", "prospect-wells", 0));
        var draft = process.Draft("conversation", Tieback, "First concept");
        Assert.Equal(CaseStage.Evaluating, draft.Stage);
        Assert.Null(draft.Revisions[0].Evaluation.Economics);
        Assert.Null(draft.BestRevision);
        Assert.Equal(ProspectDisciplines.AgentNames, draft.Revisions[0].MissingReviews);
        Assert.Throws<ProspectException>(() => process.PrepareReview("conversation", ProspectDisciplines.Economics, 0));
        Assert.Null(process.PrepareReview("conversation", "prospect-wells", 0).Existing);
        var run = process.RunEconomics("conversation");
        Assert.NotNull(run.Revisions[0].Evaluation.Economics);
        Assert.Equal(1, run.BestRevision);
        Assert.Equal(run.Audit.Count, process.RunEconomics("conversation").Audit.Count);
    }

    [Fact]
    public void ReviewsCarryOverOnlyForUnchangedEstimates()
    {
        var process = Create();
        process.Create("conversation", "lyngholm");
        process.Draft("conversation", Platform, "Stand-alone platform");
        process.RunEconomics("conversation");
        ReviewAll(process, "conversation");
        Assert.Empty(process.Find("conversation")!.Revisions[0].MissingReviews);

        var second = process.Draft("conversation", Platform with { PowerSource = PowerSource.PowerFromShore }, "Lower emissions").Revisions[1];
        Assert.Equal(new[] { "prospect-facilities", "prospect-cost-schedule", "prospect-operations", "prospect-commercial", "prospect-economics" }, second.MissingReviews.ToArray());
        Assert.Equal(4, second.Reviews.Count);
        Assert.All(second.Reviews, review => Assert.Equal(1, review.Revision));
        Assert.NotNull(process.PrepareReview("conversation", "prospect-wells", 0).Existing);
        Assert.Null(process.PrepareReview("conversation", "prospect-facilities", 0).Existing);
        Assert.NotNull(process.PrepareReview("conversation", "prospect-facilities", 1).Existing);
        Assert.Throws<ProspectException>(() => process.PrepareReview("conversation", "prospect-facilities", 3));

        process.RunEconomics("conversation");
        Assert.Equal(1, Assert.Single(process.PrepareReview("conversation", ProspectDisciplines.Economics, 0).EarlierRevisions).Revision);
        Assert.Empty(process.PrepareReview("conversation", ProspectDisciplines.Economics, 1).EarlierRevisions);
        Assert.Empty(process.PrepareReview("conversation", "prospect-facilities", 0).EarlierRevisions);
    }

    [Fact]
    public void RecommendationNeedsEconomicsAllReviewsAndNoMissingEvidence()
    {
        var process = Create();
        process.Create("conversation", "lyngholm");
        Assert.Throws<ProspectException>(() => process.Submit("conversation", 0, Recommendation.Proceed, "Nothing drafted"));
        process.Draft("conversation", Tieback, "First concept");
        Assert.Contains("economics", Assert.Throws<ProspectException>(() => process.Submit("conversation", 0, Recommendation.Proceed, "Too early")).Message);
        process.RunEconomics("conversation");
        Assert.Contains("still needs reviews", Assert.Throws<ProspectException>(() => process.Submit("conversation", 0, Recommendation.Proceed, "Unreviewed")).Message);
        ReviewAll(process, "conversation", agent => agent == "prospect-wells" ? ReviewVerdict.InsufficientEvidence : ReviewVerdict.Ready);
        Assert.Contains("insufficient evidence", Assert.Throws<ProspectException>(() => process.Submit("conversation", 0, Recommendation.Proceed, "Blocked")).Message);

        var wells = process.PrepareReview("conversation", "prospect-wells", 0);
        process.RecordReview("conversation", wells.CaseId, "prospect-wells", 1, wells.SliceHash, Answer(wells, ReviewVerdict.Concern));
        var done = process.Submit("conversation", 0, Recommendation.Proceed, "Risked NPV is positive.");
        Assert.Equal(CaseStage.Recommended, done.Stage);
        Assert.True(done.Recommendation!.BestEvaluatedRevision);
        Assert.Equal(new[] { "Wells: Needs attention." }, done.Recommendation.OpenConcerns.ToArray());
        Assert.Equal(done.Recommendation.Hash, process.Submit("conversation", 0, Recommendation.DoNotProceed, "Changed my mind").Recommendation!.Hash);
        Assert.Throws<ProspectException>(() => process.Draft("conversation", Tieback with { ProducerCount = 5 }, "Too late"));
        Assert.Throws<ProspectException>(() => process.RunEconomics("conversation"));
        Assert.Throws<ProspectException>(() => process.RecordReview("conversation", wells.CaseId, "prospect-wells", 1, wells.SliceHash, Answer(wells)));
    }

    [Fact]
    public void InsufficientEvidenceAllowsOneMoreRequestAndBlocksOnlyProceed()
    {
        var process = Create();
        process.Create("conversation", "lyngholm");
        process.Draft("conversation", Tieback, "First concept");
        process.RunEconomics("conversation");
        ReviewAll(process, "conversation", agent => agent == "prospect-wells" ? ReviewVerdict.InsufficientEvidence : ReviewVerdict.Ready);
        Assert.NotNull(process.PrepareReview("conversation", "prospect-surf", 0).Existing);
        var again = process.PrepareReview("conversation", "prospect-wells", 0);
        Assert.Null(again.Existing);
        process.RecordReview("conversation", again.CaseId, "prospect-wells", 1, again.SliceHash, Answer(again, ReviewVerdict.InsufficientEvidence));
        Assert.Equal(ReviewVerdict.InsufficientEvidence, process.PrepareReview("conversation", "prospect-wells", 0).Existing!.Verdict);

        var blockers = process.Find("conversation")!.Revisions[0].ProceedBlockers;
        Assert.Contains("prospect-wells reported insufficient evidence", Assert.Single(blockers));
        Assert.Throws<ProspectException>(() => process.Submit("conversation", 1, Recommendation.Proceed, "Go"));
        var record = process.Submit("conversation", 1, Recommendation.DoNotProceed, "The wells estimate could not be checked.").Recommendation!;
        Assert.Equal(Recommendation.DoNotProceed, record.Decision);
        Assert.Equal(new[] { "Wells: Needs attention." }, record.OpenConcerns.ToArray());
    }

    [Fact]
    public void ProceedIsRefusedWhenRiskedNpvIsNotPositive()
    {
        var process = Create();
        process.Create("conversation", "tangvik");
        process.Draft("conversation", new(DevelopmentType.SubseaTieback, 2, WellType.Vertical, 10, ExportRoute.Pipeline, PowerSource.GasTurbine), "Smallest tie-back");
        process.RunEconomics("conversation");
        ReviewAll(process, "conversation");
        Assert.Contains("Risked NPV is not positive", Assert.Single(process.Find("conversation")!.Revisions[0].ProceedBlockers));
        Assert.Contains("Risked NPV is not positive", Assert.Throws<ProspectException>(() => process.Submit("conversation", 1, Recommendation.Proceed, "Go")).Message);
        Assert.Null(process.Find("conversation")!.Recommendation);
        Assert.Equal(Recommendation.DoNotProceed, process.Submit("conversation", 1, Recommendation.DoNotProceed, "No concept is positive.").Recommendation!.Decision);
    }

    [Fact]
    public void AnEarlierRevisionCanBeRecommendedAndAWorseOneIsFlagged()
    {
        var process = Create();
        foreach (var conversation in new[] { "earlier", "later" })
        {
            process.Create(conversation, "lyngholm");
            process.Draft(conversation, Tieback, "First concept");
            process.RunEconomics(conversation);
            ReviewAll(process, conversation);
            process.Draft(conversation, Tieback with { ProducerCount = 12 }, "Many more wells");
            process.RunEconomics(conversation);
            ReviewAll(process, conversation);
            Assert.Equal(1, process.Find(conversation)!.BestRevision);
            Assert.Empty(process.Find(conversation)!.Revisions[0].ProceedBlockers);
        }
        var earlier = process.Submit("earlier", 1, Recommendation.Proceed, "The first revision has the higher risked NPV.").Recommendation!;
        Assert.Equal((1, true), (earlier.Revision, earlier.BestEvaluatedRevision));
        var later = process.Submit("later", 2, Recommendation.DoNotProceed, "The larger concept destroys value.").Recommendation!;
        Assert.Equal((2, false), (later.Revision, later.BestEvaluatedRevision));
    }

    [Fact]
    public void InvalidReviewsAreNotRecorded()
    {
        var process = Create();
        var opened = process.Create("conversation", "lyngholm");
        process.Draft("conversation", Tieback, "First concept");
        var request = process.PrepareReview("conversation", "prospect-wells", 0);
        var valid = Answer(request);
        ProspectException Rejected(ReviewAnswer answer, string agent = "prospect-wells", string? hash = null, string conversation = "conversation") =>
            Assert.Throws<ProspectException>(() => process.RecordReview(conversation, opened.Id, agent, 1, hash ?? request.SliceHash, answer));

        Assert.Equal(400, Rejected(valid with { SourceIds = ["lyngholm:commercial:v1"] }).StatusCode);
        Assert.Equal(400, Rejected(valid with { SourceIds = [] }).StatusCode);
        Assert.Equal(409, Rejected(valid with { Concerns = ["Unresolved"] }).StatusCode);
        Assert.Equal(409, Rejected(valid, hash: "stale").StatusCode);
        Assert.Equal(400, Rejected(valid, agent: "poet").StatusCode);
        Assert.Equal(400, Rejected(valid with { Observations = " " }).StatusCode);
        Assert.Equal(400, Rejected(valid with { Verdict = ReviewVerdict.Concern, Concerns = Enumerable.Repeat("Concern", 9).ToArray() }).StatusCode);
        Assert.Equal(400, Rejected(valid with { Suggestions = null! }).StatusCode);
        Assert.Equal(404, Rejected(valid, conversation: "other").StatusCode);
        Assert.Equal(400, Assert.Throws<ProspectException>(() => process.PrepareReview("conversation", "poet", 0)).StatusCode);
        Assert.Empty(process.Find("conversation")!.Revisions[0].Reviews);
    }

    [Fact]
    public void CasesAreIsolatedPerConversationBoundedAndExpire()
    {
        var clock = new FakeTimeProvider();
        var process = Create(clock: clock, maxCases: 2);
        var first = process.Create("first", "lyngholm");
        process.Create("second", "tangvik");
        Assert.Equal(404, Assert.Throws<ProspectException>(() => process.Create("third", "unknown")).StatusCode);
        Assert.Equal(409, Assert.Throws<ProspectException>(() => process.Create("first", "dypmark")).StatusCode);
        Assert.Equal(503, Assert.Throws<ProspectException>(() => process.Create("third", "dypmark")).StatusCode);
        Assert.Equal(404, Assert.Throws<ProspectException>(() => process.Get("second", first.Id)).StatusCode);
        Assert.Equal("tangvik", process.Find("second")!.Prospect.Id);
        Assert.Equal(CaseStage.Archived, process.Archive("first", first.Id).Stage);
        Assert.Null(process.Find("first"));
        clock.Advance(TimeSpan.FromMinutes(61));
        Assert.Equal(2, process.Cleanup());
        Assert.Null(process.Find("second"));
    }
}
