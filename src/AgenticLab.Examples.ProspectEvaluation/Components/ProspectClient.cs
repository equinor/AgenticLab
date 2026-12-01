using System.Net;
using System.Net.Http.Json;
using AgenticLab.Examples.ProspectEvaluation.Api;
using AgenticLab.Examples.ProspectEvaluation.Process;

namespace AgenticLab.Examples.ProspectEvaluation.Components;

internal interface IProspectClient
{
    Task<IReadOnlyList<ProspectSummary>> ProspectsAsync(CancellationToken cancellationToken);
    Task<CaseSnapshot?> ActiveAsync(string conversationId, CancellationToken cancellationToken);
    Task<CaseSnapshot> StartAsync(string conversationId, string prospectId, CancellationToken cancellationToken);
    Task ArchiveAsync(string conversationId, string caseId, CancellationToken cancellationToken);
}

internal sealed class ProspectClient(HttpClient http) : IProspectClient
{
    public async Task<IReadOnlyList<ProspectSummary>> ProspectsAsync(CancellationToken cancellationToken) =>
        await http.GetFromJsonAsync<ProspectSummary[]>($"{ProspectExample.ApiPath}/prospects", cancellationToken) ?? [];

    public async Task<CaseSnapshot?> ActiveAsync(string conversationId, CancellationToken cancellationToken)
    {
        using var response = await http.GetAsync($"{ProspectExample.ApiPath}/cases/active?conversationId={Uri.EscapeDataString(conversationId)}", cancellationToken);
        if (response.StatusCode == HttpStatusCode.NoContent) return null;
        return await Read(response, cancellationToken);
    }

    public async Task<CaseSnapshot> StartAsync(string conversationId, string prospectId, CancellationToken cancellationToken)
    {
        using var response = await http.PostAsJsonAsync($"{ProspectExample.ApiPath}/cases", new CreateCaseRequest(conversationId, prospectId), cancellationToken);
        return await Read(response, cancellationToken);
    }

    public async Task ArchiveAsync(string conversationId, string caseId, CancellationToken cancellationToken)
    {
        using var response = await http.PostAsJsonAsync($"{ProspectExample.ApiPath}/cases/{Uri.EscapeDataString(caseId)}/archive", new CaseCommandRequest(conversationId), cancellationToken);
        if (response.StatusCode != HttpStatusCode.NotFound) await Read(response, cancellationToken);
    }

    private static async Task<CaseSnapshot> Read(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        if (!response.IsSuccessStatusCode)
        {
            var problem = await response.Content.ReadFromJsonAsync<ApiProblem>(cancellationToken);
            throw new HttpRequestException(problem?.Detail ?? "Prospect service unavailable.", null, response.StatusCode);
        }
        return await response.Content.ReadFromJsonAsync<CaseSnapshot>(cancellationToken)
            ?? throw new HttpRequestException("Prospect service returned an empty case.");
    }

    private sealed record ApiProblem(string? Detail);
}
