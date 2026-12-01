using AgenticLab.Examples.ProspectEvaluation.Agents;
using AgenticLab.Examples.ProspectEvaluation.Api;
using AgenticLab.Examples.ProspectEvaluation.Components;
using AgenticLab.Examples.ProspectEvaluation.Process;
using AgenticLab.Examples.ProspectEvaluation.Protocols;
using AgenticLab.Examples.ProspectEvaluation.Tools;
using AgenticLab.Extensibility.Agents;
using AgenticLab.Extensibility.Examples;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace AgenticLab.Examples.ProspectEvaluation;

/// <summary>All Prospect Evaluation contributions, explicitly loaded per host role and disabled by default.</summary>
public sealed class ProspectExample : IAiServiceExample, IMcpExample, IA2AExample, IWebExample
{
    /// <summary>The stable configuration, route and host key.</summary>
    public const string Id = "prospect";
    /// <summary>The example-owned API prefix.</summary>
    public const string ApiPath = "/examples/prospect/api";
    /// <inheritdoc />
    public ExampleManifest Manifest { get; } = new(Id, "Prospect Evaluation", [Id], [ProspectCoordinator.AgentName], RequiresUi: true)
    {
        HostPresentation = new Dictionary<string, ExampleHostPresentation>
        {
            [Id] = new("_content/AgenticLab.Examples.ProspectEvaluation/host.svg", 90),
        },
        McpToolNames = ProspectMcpTools.Names,
        RemoteAgentNames = ProspectDisciplines.AgentNames,
        ToolRisks = new Dictionary<string, ExampleToolRisk>
        {
            ["ProspectDraftConcept"] = new("Low", "Low risk: uses one of the case's limited revisions; estimates are calculated by the host."),
            ["DelegateToAgent"] = new("Low", "Low risk: sends one discipline's synthetic estimate to an allowlisted specialist and records its review."),
            ["ProspectSubmitRecommendation"] = new("Medium", "Medium risk: freezes the case's recommendation; approves nothing and commits no funds."),
        },
        Resources =
        [
            new("prospect-mcp", "Prospect input data", "MCP / HTTP / module API", ProspectMcpTools.Names.ToArray()),
            new("prospect-process", "Evaluation case", "Host-calculated synthetic estimates",
                ["ProspectGetCase", "ProspectDraftConcept", "ProspectRunEconomics", "ProspectSubmitRecommendation"]),
        ],
    };

    /// <inheritdoc />
    public IReadOnlyList<RemoteAgentDefinition> Specialists => ProspectSpecialists.All;

    /// <inheritdoc />
    public Type PanelType => typeof(ProspectPanel);

    /// <inheritdoc />
    public void AddWebServices(IServiceCollection services, IConfiguration configuration)
    {
#pragma warning disable EXTEXP0001
        services.AddHttpClient<IProspectClient, ProspectClient>(client =>
        {
            client.BaseAddress = new Uri(configuration["AiService:Url"] ?? "https+http://aiservice");
            client.Timeout = TimeSpan.FromSeconds(20);
        }).RemoveAllResilienceHandlers();
#pragma warning restore EXTEXP0001
    }

    /// <inheritdoc />
    public void AddAiServices(IServiceCollection services, IConfiguration configuration)
    {
        services.TryAddSingleton(TimeProvider.System);
        services.AddOptions<ProspectOptions>().Bind(configuration.GetSection($"Examples:{Id}"))
            .Validate(options => options.MaxCases is > 0 and <= 1000 && options.MaxRevisions is >= 1 and <= 6
                && options.InactiveTtl > TimeSpan.Zero && options.CleanupInterval > TimeSpan.Zero,
                "Prospect limits must be positive, with at most 1000 cases and 1 to 6 revisions.")
            .ValidateOnStart();
        services.AddSingleton<IProspectProcess, ProspectProcess>();
        services.AddHostedService<ProspectRetention>();
        services.AddSingleton<ProspectTools>();
        services.AddSingleton<IAgentDefinition, ProspectCoordinator>();
        services.AddSingleton<IVendorHarness, ProspectHarness>();
        services.AddOpenApi(Id, options => options.ShouldInclude = description => description.GroupName == Id);
    }

    /// <inheritdoc />
    public void MapApi(RouteGroupBuilder group) => ProspectEndpoints.Map(group);

    /// <inheritdoc />
    public void AddMcpServices(IServiceCollection services, IConfiguration configuration) =>
        services.AddHttpClient(ProspectMcpTools.ClientName, client =>
        {
            client.BaseAddress = new Uri(configuration["AiService:Url"] ?? "https+http://aiservice");
            client.Timeout = TimeSpan.FromSeconds(20);
        });

    /// <inheritdoc />
    public void AddMcpTools(IMcpServerBuilder builder) => builder.WithTools<ProspectMcpTools>();
}
