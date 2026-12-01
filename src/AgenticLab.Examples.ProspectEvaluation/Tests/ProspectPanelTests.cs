using System.Globalization;
using AgenticLab.Examples.ProspectEvaluation.Components;
using AgenticLab.Examples.ProspectEvaluation.Data;
using AgenticLab.Examples.ProspectEvaluation.Process;
using AgenticLab.Extensibility.Examples;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Xunit;

namespace AgenticLab.Examples.ProspectEvaluation.Tests;

public sealed class ProspectPanelTests
{
    [Fact]
    public async Task LateCaseResponseCannotOverwriteNewConversation()
    {
        var client = new FakeClient();
        var old = client.Process.Create("old", "lyngholm");
        var current = client.Process.Create("current", "dypmark");
        client.DelayedRead = new(TaskCreationOptions.RunContinuationsAsynchronously);
        using var controller = new ProspectCaseController(client);
        var stale = controller.SetContextAsync(Context("old"));
        await controller.SetContextAsync(Context("current"));
        client.DelayedRead.SetResult(old);
        await stale;
        Assert.Equal(current.Id, controller.Snapshot!.Id);
    }

    [Fact]
    public async Task SelectionFollowsTheLatestRevisionThenTheRecommendationUnlessTheUserChooses()
    {
        var client = new FakeClient();
        Evaluate(client.Process, "conversation", recommend: false);
        using var controller = new ProspectCaseController(client);
        await controller.SetContextAsync(Context("conversation"));
        Assert.Equal(2, controller.Selected!.Number);
        client.Process.Submit("conversation", 1, Recommendation.Proceed, "Revision 1 is better.");
        await controller.RefreshAsync();
        Assert.Equal(1, controller.Selected!.Number);
        controller.Select(2);
        Assert.Equal(2, controller.Selected!.Number);
    }

    [Fact]
    public async Task RunningContextBlocksStartAndResetArchivesTheCase()
    {
        var client = new FakeClient();
        using var controller = new ProspectCaseController(client);
        await controller.SetContextAsync(Context("conversation") with { Running = true });
        await controller.StartAsync("lyngholm");
        Assert.Null(client.Process.Find("conversation"));
        await Assert.ThrowsAsync<InvalidOperationException>(() => controller.ArchiveAsync());

        await controller.SetContextAsync(Context("conversation"));
        await controller.StartAsync("unknown");
        Assert.NotNull(controller.Error);
        await controller.StartAsync("lyngholm");
        Assert.Null(controller.Error);
        var id = controller.Snapshot!.Id;
        await controller.ArchiveAsync();
        Assert.Null(controller.Snapshot);
        Assert.Equal(CaseStage.Archived, client.Process.Get("conversation", id).Stage);
    }

    [Fact]
    public async Task RegisteredPanelRendersRevisionsReviewsAndAccessibleCharts()
    {
        var client = new FakeClient();
        var recommended = Evaluate(client.Process, "conversation", recommend: true);
        var html = await Render(client, "conversation");
        Assert.Contains("Synthetic data", html);
        Assert.Contains("Recommendation recorded", html);
        Assert.Contains("Recommendation: proceed", html);
        Assert.Contains(recommended.Recommendation!.Hash[..12], html);
        Assert.Contains("1 (recommended)", html);
        Assert.Contains("Specialist reviews (9 of 9)", html);
        Assert.Contains("Risked NPV by revision", html);
        Assert.Contains("Cash flow table", html);
        Assert.Contains("CAPEX phasing table", html);
        Assert.Contains("Schedule table", html);
        Assert.Equal(4, html.Split("role=\"img\"").Length - 1);
        Assert.Equal(4, html.Split("role=\"img\" aria-label=\"").Length - 1);
        Assert.Contains(">Fabrication</text>", html);
        Assert.DoesNotContain("@current", html);
        Assert.DoesNotContain("NaN", html);
    }

    [Fact]
    public async Task PanelWithoutACaseOrConceptStaysReadOnly()
    {
        var client = new FakeClient();
        var empty = await Render(client, "conversation");
        Assert.Contains("Start evaluation", empty);
        Assert.Contains("Lyngholm (Oil)", empty);
        Assert.DoesNotContain("class=\"chart\"", empty);

        client.Process.Create("conversation", "tangvik");
        var opened = await Render(client, "conversation");
        Assert.Contains("Reset evaluation", opened);
        Assert.Contains("Awaiting first concept", opened);
        Assert.Contains("No concept yet", opened);
        Assert.DoesNotContain("Approve", opened);
    }

    [Fact]
    public void ChartGeometryKeepsEverySeriesInsideThePlotAndOnOneZeroLine()
    {
        double[] nets = [-300, -450, 60, 700, 380, -90];
        double[] cumulative = [-300, -716, -665, -110, 170, 108];
        var zero = ChartGeometry.Baseline(96, nets, cumulative);
        Assert.InRange(zero, 96 * 0.2, 96 * 0.8);
        var bars = ChartGeometry.Bars(nets, 320, 96, zero);
        Assert.Equal(nets.Length, bars.Count);
        Assert.All(bars, bar => Assert.True(bar.Y >= -1e-9 && bar.Y + bar.Height <= 96 + 1e-9 && bar.X >= 0 && bar.X + bar.Width <= 320 + 1e-9));
        Assert.All(bars.Where(bar => bar.Negative), bar => Assert.Equal(zero, bar.Y, 9));
        Assert.All(bars.Where(bar => !bar.Negative), bar => Assert.Equal(zero, bar.Y + bar.Height, 9));
        var points = ChartGeometry.Line(cumulative, 320, 96, zero).Split(' ');
        Assert.Equal(cumulative.Length, points.Length);
        Assert.All(points, point => Assert.InRange(double.Parse(point.Split(',')[1], CultureInfo.InvariantCulture), 0, 96));

        Assert.Equal(96, ChartGeometry.Baseline(96, new double[] { 10, 20 }));
        Assert.Equal(0, ChartGeometry.Baseline(96, new double[] { -10, -20 }));
        Assert.Equal(96, Assert.Single(ChartGeometry.Bars([50], 320, 96, 96)).Height, 9);
        Assert.All(ChartGeometry.Bars([0, 0], 320, 96, 96), bar => Assert.Equal(0, bar.Height));
        Assert.Empty(ChartGeometry.Bars([], 320, 96, 96));
        Assert.Equal(string.Empty, ChartGeometry.Line([], 320, 96, 96));
    }

    [Fact]
    public void ChartGeometryPlacesPhasesOnASharedTimeAxisAndFormatsForSvg()
    {
        var spans = ChartGeometry.Spans([("Concept", 0, 12), ("Fabrication", 24, 48)], 200, 16);
        Assert.Equal((0d, 0d, 50d), (spans[0].X, spans[0].Y, spans[0].Width));
        Assert.Equal((100d, 16d, 100d), (spans[1].X, spans[1].Y, spans[1].Width));
        Assert.Empty(ChartGeometry.Spans([], 200, 16));

        var culture = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("nb-NO");
            Assert.Equal("1234.57", ChartGeometry.N(1234.567));
            Assert.All(ChartGeometry.Line([1.5, 2.5], 3, 10, 10).Split(' '), point => Assert.Equal(2, point.Split(',').Length));
        }
        finally { CultureInfo.CurrentCulture = culture; }
    }

    // Two reviewed revisions of the near-infrastructure prospect; revision 1 has the higher risked NPV.
    private static CaseSnapshot Evaluate(IProspectProcess process, string conversation, bool recommend)
    {
        process.Create(conversation, "lyngholm");
        process.Draft(conversation, ProspectEstimatorTests.Tieback, "Tie back to the nearby host.");
        process.RunEconomics(conversation);
        ProspectProcessTests.ReviewAll(process, conversation);
        process.Draft(conversation, ProspectEstimatorTests.Tieback with { ProducerCount = 12 }, "Test more producers.");
        process.RunEconomics(conversation);
        ProspectProcessTests.ReviewAll(process, conversation);
        return recommend ? process.Submit(conversation, 1, Recommendation.Proceed, "Revision 1 has the higher risked NPV.") : process.Find(conversation)!;
    }

    private static async Task<string> Render(IProspectClient client, string conversation)
    {
        var services = new ServiceCollection().AddLogging().AddSingleton(client);
        await using var provider = services.BuildServiceProvider();
        await using var renderer = new HtmlRenderer(provider, provider.GetRequiredService<ILoggerFactory>());
        return await renderer.Dispatcher.InvokeAsync(async () =>
        {
            var output = await renderer.RenderComponentAsync<ProspectPanel>(ParameterView.FromDictionary(
                new Dictionary<string, object?> { ["Context"] = Context(conversation) }));
            return output.ToHtmlString();
        });
    }

    private static ExamplePanelContext Context(string conversation) =>
        new(conversation, ProspectExample.Id, "ProspectCoordinator", false, 0, _ => { }, () => Task.FromResult(conversation));

    private sealed class FakeClient : IProspectClient
    {
        public ProspectProcess Process { get; } = ProspectProcessTests.Create();
        public TaskCompletionSource<CaseSnapshot?>? DelayedRead { get; set; }

        public Task<IReadOnlyList<ProspectSummary>> ProspectsAsync(CancellationToken cancellationToken) => Task.FromResult(ProspectFixtures.List());

        public Task<CaseSnapshot?> ActiveAsync(string conversationId, CancellationToken cancellationToken)
        {
            if (conversationId == "old" && DelayedRead is { } delayed) return delayed.Task;
            return Task.FromResult(Process.Find(conversationId));
        }

        public Task<CaseSnapshot> StartAsync(string conversationId, string prospectId, CancellationToken cancellationToken) =>
            Task.FromResult(Process.Create(conversationId, prospectId));

        public Task ArchiveAsync(string conversationId, string caseId, CancellationToken cancellationToken)
        {
            Process.Archive(conversationId, caseId);
            return Task.CompletedTask;
        }
    }
}
