using System.Net;
using System.Net.Http.Json;
using System.Runtime.CompilerServices;
using System.Text.Json;
using AgenticLab.AiService.Application.Conversations;
using AgenticLab.AiService.Application.Discovery;
using AgenticLab.Examples.ProspectEvaluation.Agents;
using AgenticLab.Examples.ProspectEvaluation.Api;
using AgenticLab.Examples.ProspectEvaluation.Process;
using AgenticLab.Examples.ProspectEvaluation.Protocols;
using AgenticLab.Examples.ProspectEvaluation.Tools;
using AgenticLab.Extensibility.Agents;
using AgenticLab.Extensibility.Examples;
using AgenticLab.Extensibility.Runtime;
using Microsoft.Agents.AI.Hosting;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace AgenticLab.Examples.ProspectEvaluation.Tests;

public sealed class ProspectProtocolTests
{
    private const string Draft = "Stand-alone platform sized for the well potential.";

    [Theory]
    [InlineData(null)]
    [InlineData(false)]
    public void DisabledModuleContributesNothing(bool? enabled)
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            [$"Examples:{ProspectExample.Id}:Enabled"] = enabled?.ToString(),
        }).Build();
        var services = new ServiceCollection();
        foreach (var host in Enum.GetValues<ExampleHost>()) services.AddExample<ProspectExample>(configuration, host);
        using var provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = true });
        Assert.Empty(provider.GetRequiredService<ExampleCatalog>().Modules);
        Assert.Empty(provider.GetServices<IAgentDefinition>());
        Assert.Empty(provider.GetServices<IVendorHarness>());
        Assert.Null(provider.GetService<ProspectTools>());
        Assert.Null(provider.GetService<IProspectProcess>());
    }

    [Fact]
    public void ManifestClaimsExactlyTheCoordinatorItsSpecialistsAndItsMcpTools()
    {
        var module = new ProspectExample();
        Assert.Equal(new[] { ProspectCoordinator.AgentName }, module.Manifest.AgentNames.ToArray());
        Assert.Equal(ProspectDisciplines.AgentNames, module.Manifest.RemoteAgentNames);
        Assert.Equal(ProspectMcpTools.Names, module.Manifest.McpToolNames);
        Assert.Equal(ProspectDisciplines.AgentNames, module.Specialists.Select(specialist => specialist.Name).ToArray());
        Assert.Equal(9, module.Specialists.Select(specialist => specialist.Instructions).Distinct().Count());
        Assert.All(module.Specialists, specialist => Assert.Contains("You have no tools", specialist.Instructions));
        Assert.All(ProspectDisciplines.AgentNames.Concat(ProspectMcpTools.Names), name => Assert.StartsWith("prospect", name, StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task McpListsWithoutApiThenReadsInputDataOverHttp()
    {
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        var apiBuilder = CreateBuilder();
        AddBackend(apiBuilder);
        await using var api = apiBuilder.Build();
        api.MapExamples();

        var mcpBuilder = CreateBuilder();
        mcpBuilder.Configuration["AiService:Url"] = "http://127.0.0.1:1";
        mcpBuilder.Services.AddExample<ProspectExample>(mcpBuilder.Configuration, ExampleHost.Mcp);
        mcpBuilder.Services.AddMcpServer().WithHttpTransport().AddExampleTools(mcpBuilder.Services);
        await using var mcp = mcpBuilder.Build();
        mcp.MapMcp();
        await mcp.StartAsync(deadline.Token);
        await using var provider = new McpToolProvider(Endpoint("Mcp:Endpoint", mcp), NullLogger<McpToolProvider>.Instance);
        await provider.ConnectAsync(deadline.Token);
        Assert.True(provider.IsConnected, provider.Status.Error);
        Assert.Equal(ProspectMcpTools.Names.Order(), provider.ToolInfos.Select(tool => tool.Name).Order());

        await api.StartAsync(deadline.Token);
        mcpBuilder.Configuration["AiService:Url"] = Assert.Single(api.Urls);
        foreach (var name in ProspectMcpTools.Names)
        {
            var tool = Assert.IsAssignableFrom<AIFunction>(Assert.Single(provider.GetTools([name])));
            var result = await tool.InvokeAsync(new AIFunctionArguments { ["prospectId"] = "dypmark" }, deadline.Token);
            var json = JsonSerializer.Serialize(result);
            Assert.True(json.Contains("dypmark:", StringComparison.Ordinal), json);
            Assert.Contains("synthetic", json, StringComparison.OrdinalIgnoreCase);
        }
        Assert.Empty(provider.GetTools(["GetCurrentTime"]));
    }

    [Fact]
    public async Task A2AReviewsAreBoundToEstimatesAndTheRecommendationIsRecorded()
    {
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        var a2aBuilder = CreateBuilder();
        var model = new ReviewModel();
        a2aBuilder.Services.AddSingleton<IChatClient>(model);
        var agents = ProspectSpecialists.All.Select(specialist =>
        {
            var agent = a2aBuilder.AddAIAgent(specialist.Name, instructions: specialist.Instructions);
            agent.AddA2AServer();
            return (specialist.Name, Agent: agent, specialist.Description);
        }).ToArray();
        await using var remote = a2aBuilder.Build();
        foreach (var agent in agents) remote.MapA2AJsonRpc(agent.Agent, $"/a2a/{agent.Name}");
        remote.MapGet("/agents", () => Results.Ok(new { Agents = agents.Select(agent => new { agent.Name, Path = $"/a2a/{agent.Name}", agent.Description }) }));
        await remote.StartAsync(deadline.Token);
        using var gateway = new A2AAgentProvider(Endpoint("A2A:Endpoint", remote), NullLogger<A2AAgentProvider>.Instance);
        await gateway.ConnectAsync(deadline.Token);

        var builder = CreateBuilder();
        AddBackend(builder, gateway);
        await using var api = builder.Build();
        api.MapExamples();
        await api.StartAsync(deadline.Token);
        using var http = new HttpClient { BaseAddress = new Uri(Assert.Single(api.Urls)) };
        using var created = await http.PostAsJsonAsync($"{ProspectExample.ApiPath}/cases", new CreateCaseRequest("conversation", "lyngholm"), deadline.Token);
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var caseId = (await created.Content.ReadFromJsonAsync<CaseSnapshot>(deadline.Token))!.Id;

        var tools = api.Services.GetRequiredService<ProspectTools>();
        using var scope = new AgentRunScope("conversation", ProspectCoordinator.AgentName);
        Assert.Contains("\"revisionsRemaining\":3", tools.ProspectGetCase());
        Assert.Contains("\"revision\":1", tools.ProspectDraftConcept("FixedPlatform", 9, "vertical", 72.5, "Pipeline", "GasTurbine", Draft));
        Assert.Contains("\"riskedNpvMusd\"", tools.ProspectRunEconomics());
        Assert.Contains("\"rejected\":true", await tools.DelegateToAgent("poet", "Review", 0, deadline.Token));
        foreach (var agent in ProspectDisciplines.AgentNames)
            Assert.Contains("\"reused\":false", await tools.DelegateToAgent(agent, "Is this a sound basis for screening?", 0, deadline.Token));
        Assert.Equal(9, model.Calls);
        Assert.DoesNotContain(model.Packets, packet => packet.Contains("\"cashFlow\"") && !packet.Contains("\"discipline\":\"Economic analysis\""));

        Assert.Contains("\"revision\":2", tools.ProspectDraftConcept("FixedPlatform", 9, "Vertical", 72.5, "Pipeline", "PowerFromShore", "Lower emissions."));
        tools.ProspectRunEconomics();
        var reused = 0;
        foreach (var agent in ProspectDisciplines.AgentNames)
            if ((await tools.DelegateToAgent(agent, "What changed?", 0, deadline.Token)).Contains("\"reused\":true")) reused++;
        Assert.Equal(4, reused);
        Assert.Equal(14, model.Calls);
        Assert.All(model.Packets, packet => Assert.Contains("\"limits\":{", packet));
        Assert.Single(model.Packets, packet => packet.Contains("\"earlierRevisions\":[{\"revision\":1,"));

        Assert.Contains("\"decision\":\"Proceed\"", tools.ProspectSubmitRecommendation(1, "proceed", "Revision 1 has a positive risked NPV."));
        var final = (await http.GetFromJsonAsync<CaseSnapshot>($"{ProspectExample.ApiPath}/cases/{caseId}?conversationId=conversation", deadline.Token))!;
        Assert.Equal(CaseStage.Recommended, final.Stage);
        Assert.Equal(1, final.Recommendation!.Revision);
        Assert.Contains("\"rejected\":true", tools.ProspectDraftConcept("Fpso", 6, "Horizontal", 70, "ShuttleTanker", "GasTurbine", "After the record is frozen."));
        using var openApi = await http.GetAsync($"{ProspectExample.ApiPath}/openapi/{ProspectExample.Id}.json", deadline.Token);
        Assert.Equal(HttpStatusCode.OK, openApi.StatusCode);
        Assert.Contains("prospects", await openApi.Content.ReadAsStringAsync(deadline.Token));
    }

    [Theory]
    [InlineData("not-json", true, false)]
    [InlineData("{\"observations\":\"OK\",\"concerns\":[],\"suggestions\":[],\"sourceIds\":[\"lyngholm:reservoir:v1\"]}", true, false)]
    [InlineData("{\"verdict\":\"Approved\",\"observations\":\"OK\",\"concerns\":[],\"suggestions\":[],\"sourceIds\":[\"lyngholm:reservoir:v1\"]}", true, false)]
    [InlineData("{\"verdict\":\"Ready\",\"observations\":\"OK\",\"concerns\":[],\"suggestions\":[],\"sourceIds\":[\"lyngholm:commercial:v1\"]}", true, false)]
    [InlineData("unavailable", false, false)]
    [InlineData("```json\n{\"verdict\":\"Ready\",\"observations\":\"OK\",\"concerns\":[],\"suggestions\":[],\"sourceIds\":[\"lyngholm:reservoir:v1\"]}\n```", true, true)]
    public async Task OnlyAWellFormedReviewOfTheSuppliedEvidenceIsRecorded(string response, bool success, bool recorded)
    {
        var process = Started();
        var tools = new ProspectTools(process, new AgentRunContext(), new StubDelegation(success, response));
        using var scope = new AgentRunScope("conversation", ProspectCoordinator.AgentName);
        var result = await tools.DelegateToAgent("prospect-wells", "Review the wells.");
        Assert.Equal(recorded, !result.Contains("\"rejected\":true"));
        Assert.Equal(recorded ? 1 : 0, process.Find("conversation")!.Revisions[0].Reviews.Count);
    }

    [Fact]
    public void ToolsRequireHostIdentityAndReportRejectionsAsResults()
    {
        var process = Started();
        var tools = new ProspectTools(process, new AgentRunContext(), new StubDelegation(false, "offline"));
        Assert.Contains("\"rejected\":true", tools.ProspectGetCase());
        using (new AgentRunScope("conversation", "OtherAgent")) Assert.Contains("\"status\":409", tools.ProspectGetCase());
        using var scope = new AgentRunScope("conversation", "prospectcoordinator");
        Assert.Contains("\"caseId\"", tools.ProspectGetCase());
        Assert.Contains("developmentType must be one of: SubseaTieback, FixedPlatform, Fpso.", tools.ProspectDraftConcept("Spar", 4, "Vertical", 40, "Pipeline", "GasTurbine", "Unknown type"));
        Assert.Contains("the host's spare capacity of 40 kboed", tools.ProspectDraftConcept("SubseaTieback", 4, "Vertical", 60, "Pipeline", "GasTurbine", "Too large"));
        Assert.Contains("\"revisionsRemaining\":2", tools.ProspectGetCase());
        Assert.Contains("still needs reviews", tools.ProspectSubmitRecommendation(0, "Proceed", "Unreviewed"));
        Assert.Equal(new[] { "ProspectGetCase", "ProspectDraftConcept", "ProspectRunEconomics", "DelegateToAgent", "ProspectSubmitRecommendation" },
            tools.AsTools().Select(tool => tool.Name).ToArray());
        var coordinator = new ProspectCoordinator(tools, new EmptyMcp());
        Assert.Equal(new ProspectExample().Manifest.RemoteAgentNames, coordinator.RemoteAgentNames);
        Assert.True(coordinator.SupportsA2A && coordinator.SupportsMcp);
    }

    [Fact]
    public async Task ASlowSpecialistIsRejectedButCallerCancellationPropagates()
    {
        var process = Started();
        var tools = new ProspectTools(process, new AgentRunContext(), new CancellingDelegation());
        using var scope = new AgentRunScope("conversation", ProspectCoordinator.AgentName);
        Assert.Contains("\"status\":504", await tools.DelegateToAgent("prospect-wells", "Review the wells."));
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => tools.DelegateToAgent("prospect-wells", "Review the wells.", 0, cancellation.Token));
        Assert.Empty(process.Find("conversation")!.Revisions[0].Reviews);
    }

    private static ProspectProcess Started()
    {
        var process = ProspectProcessTests.Create();
        process.Create("conversation", "lyngholm");
        process.Draft("conversation", ProspectEstimatorTests.Tieback, "First concept");
        process.RunEconomics("conversation");
        return process;
    }

    private static WebApplicationBuilder CreateBuilder()
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = "Development" });
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Logging.ClearProviders();
        builder.Configuration[$"Examples:{ProspectExample.Id}:Enabled"] = "true";
        return builder;
    }

    private static void AddBackend(WebApplicationBuilder builder, IAgentDelegation? gateway = null)
    {
        builder.Services.AddSingleton<IAgentRunContext, AgentRunContext>();
        builder.Services.AddSingleton<IMcpToolSource, EmptyMcp>();
        builder.Services.AddSingleton<IAgentDelegation>(gateway ?? new StubDelegation(false, "offline"));
        builder.Services.AddExample<ProspectExample>(builder.Configuration, ExampleHost.AiService);
    }

    private static IConfiguration Endpoint(string key, WebApplication app) => new ConfigurationBuilder()
        .AddInMemoryCollection(new Dictionary<string, string?> { [key] = Assert.Single(app.Urls) }).Build();

    private sealed class EmptyMcp : IMcpToolSource
    {
        public IList<AITool> GetTools(IReadOnlyCollection<string> names) => [];
    }

    private sealed class StubDelegation(bool success, string text) : IAgentDelegation
    {
        public Task<AgentDelegationResult> InvokeAsync(string agentName, string question, CancellationToken cancellationToken = default) =>
            Task.FromResult(new AgentDelegationResult(success, text));
    }

    private sealed class CancellingDelegation : IAgentDelegation
    {
        public Task<AgentDelegationResult> InvokeAsync(string agentName, string question, CancellationToken cancellationToken = default) =>
            Task.FromException<AgentDelegationResult>(new OperationCanceledException());
    }

    // Answers Ready with the sources of the estimate it was sent, as a compliant specialist would.
    private sealed class ReviewModel : IChatClient
    {
        public int Calls { get; private set; }
        public List<string> Packets { get; } = [];
        public Task<ChatResponse> GetResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            Calls++;
            var packet = messages.Last(message => message.Role == ChatRole.User).Text;
            Packets.Add(packet);
            using var document = JsonDocument.Parse(packet);
            var sources = document.RootElement.GetProperty("estimate").GetProperty("sourceIds").EnumerateArray().Select(source => source.GetString()!).ToArray();
            var text = JsonSerializer.Serialize(new ReviewAnswer(ReviewVerdict.Ready, "The estimate follows from the supplied inputs.", [], [], sources), ProspectJson.Options);
            return Task.FromResult(new ChatResponse(new ChatMessage(ChatRole.Assistant, text)) { FinishReason = ChatFinishReason.Stop });
        }

        public async IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options = null,
            [EnumeratorCancellation] CancellationToken cancellationToken = default)
        {
            var response = await GetResponseAsync(messages, options, cancellationToken);
            yield return new ChatResponseUpdate(ChatRole.Assistant, response.Text) { FinishReason = ChatFinishReason.Stop };
        }
        public object? GetService(Type serviceType, object? serviceKey = null) => null;
        public void Dispose() { }
    }
}
