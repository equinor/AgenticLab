using System.ComponentModel;
using ModelContextProtocol.Server;

namespace AgenticLab.Examples.ProspectEvaluation.Protocols;

/// <summary>Read-only MCP adapters over the module's input-data API. They call it only when a tool is invoked.</summary>
[McpServerToolType]
public sealed class ProspectMcpTools(IHttpClientFactory clients)
{
    /// <summary>The named HTTP client registered for the MCP role.</summary>
    public const string ClientName = "prospect-inputs";

    /// <summary>The exact names offered to the coordinator, excluding tools from other modules.</summary>
    public static IReadOnlyList<string> Names { get; } =
        ["ProspectResources", "ProspectReservoir", "ProspectMetocean", "ProspectBenchmarks", "ProspectCommercialTerms"];

    /// <summary>Reads the resource range and chance of success.</summary>
    [McpServerTool(Name = "ProspectResources"), Description("Read the synthetic prospect database entry: P90/mean/P10 resources in MMboe, probability of geological success and exploration cost. The prospect ID comes from ProspectGetCase.")]
    public Task<string> Resources([Description("The active case's prospect ID.")] string prospectId, CancellationToken cancellationToken) => Read(prospectId, "resources", cancellationToken);

    /// <summary>Reads reservoir and fluid characteristics.</summary>
    [McpServerTool(Name = "ProspectReservoir"), Description("Read synthetic reservoir characteristics: fluid type, depth, pressure, permeability, vertical-well rate and gas fraction.")]
    public Task<string> Reservoir([Description("The active case's prospect ID.")] string prospectId, CancellationToken cancellationToken) => Read(prospectId, "reservoir", cancellationToken);

    /// <summary>Reads location and metocean data.</summary>
    [McpServerTool(Name = "ProspectMetocean"), Description("Read synthetic location data: water depth, wave height, distance to the nearest host and its spare capacity, and distance to shore.")]
    public Task<string> Metocean([Description("The active case's prospect ID.")] string prospectId, CancellationToken cancellationToken) => Read(prospectId, "metocean", cancellationToken);

    /// <summary>Reads illustrative unit costs, never a validated cost database.</summary>
    [McpServerTool(Name = "ProspectBenchmarks"), Description("Read illustrative unit-cost benchmarks for wells, subsea equipment, topsides, substructures, pipelines and cables. Training data, not a validated cost database.")]
    public Task<string> Benchmarks([Description("The active case's prospect ID.")] string prospectId, CancellationToken cancellationToken) => Read(prospectId, "benchmarks", cancellationToken);

    /// <summary>Reads illustrative price, fiscal and permitting terms.</summary>
    [McpServerTool(Name = "ProspectCommercialTerms"), Description("Read illustrative commercial terms: price, tax and discount rates, tariffs, emissions cost and permitting time.")]
    public Task<string> CommercialTerms([Description("The active case's prospect ID.")] string prospectId, CancellationToken cancellationToken) => Read(prospectId, "commercial", cancellationToken);

    private async Task<string> Read(string prospectId, string resource, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(prospectId) || prospectId.Length > 60) throw new ArgumentException("A bounded prospect ID is required.");
        using var http = clients.CreateClient(ClientName);
        using var response = await http.GetAsync($"{ProspectExample.ApiPath}/prospects/{Uri.EscapeDataString(prospectId)}/{resource}", cancellationToken);
        response.EnsureSuccessStatusCode();
        var content = await response.Content.ReadAsStringAsync(cancellationToken);
        return content.Length <= 16_000 ? content : throw new InvalidOperationException("Input data exceeded the result limit.");
    }
}
