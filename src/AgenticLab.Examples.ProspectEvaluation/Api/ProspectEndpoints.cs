using AgenticLab.Examples.ProspectEvaluation.Data;
using AgenticLab.Examples.ProspectEvaluation.Process;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace AgenticLab.Examples.ProspectEvaluation.Api;

internal static class ProspectEndpoints
{
    public static void Map(RouteGroupBuilder group)
    {
        group.WithGroupName(ProspectExample.Id);
        group.AddEndpointFilter(async (context, next) =>
        {
            context.HttpContext.RequestAborted.ThrowIfCancellationRequested();
            try { return await next(context); }
            catch (ProspectException error)
            {
                return TypedResults.Problem(statusCode: error.StatusCode, title: "Prospect sandbox request rejected", detail: error.Message);
            }
        });

        group.MapGet("/prospects", () => TypedResults.Ok(ProspectFixtures.List()))
            .WithSummary("List the synthetic prospects.");
        group.MapGet("/prospects/{prospectId}/resources", (string prospectId) => TypedResults.Ok(ProspectFixtures.Get(prospectId).Resources))
            .WithSummary("Read the synthetic resource range, chance of success and exploration cost.");
        group.MapGet("/prospects/{prospectId}/reservoir", (string prospectId) => TypedResults.Ok(ProspectFixtures.Get(prospectId).Reservoir))
            .WithSummary("Read synthetic fluid type, depth, pressure, permeability and well rate.");
        group.MapGet("/prospects/{prospectId}/metocean", (string prospectId) => TypedResults.Ok(ProspectFixtures.Get(prospectId).Metocean))
            .WithSummary("Read synthetic water depth, wave height and distances to host and shore.");
        group.MapGet("/prospects/{prospectId}/benchmarks", (string prospectId) => TypedResults.Ok(ProspectFixtures.Get(prospectId).Benchmarks))
            .WithSummary("Read illustrative unit costs; not a validated cost database.");
        group.MapGet("/prospects/{prospectId}/commercial", (string prospectId) => TypedResults.Ok(ProspectFixtures.Get(prospectId).Commercial))
            .WithSummary("Read illustrative price, fiscal, tariff and permitting terms.");

        group.MapPost("/cases", (CreateCaseRequest request, IProspectProcess process) =>
        {
            var created = process.Create(request.ConversationId, request.ProspectId);
            return TypedResults.Created($"{ProspectExample.ApiPath}/cases/{created.Id}?conversationId={Uri.EscapeDataString(created.ConversationId)}", created);
        }).WithSummary("Start an isolated synthetic evaluation bound to a conversation.");
        group.MapGet("/cases/active", IResult (string conversationId, IProspectProcess process) =>
            process.Find(conversationId) is { } current ? TypedResults.Ok(current) : TypedResults.NoContent())
            .Produces<CaseSnapshot>().Produces(StatusCodes.Status204NoContent)
            .WithSummary("Find the active case without silently creating one.");
        group.MapGet("/cases/{caseId}", (string caseId, string conversationId, IProspectProcess process) =>
            TypedResults.Ok(process.Get(conversationId, caseId))).WithSummary("Read the case, its revisions, reviews and bounded history.");
        group.MapPost("/cases/{caseId}/archive", (string caseId, CaseCommandRequest request, IProspectProcess process) =>
            TypedResults.Ok(process.Archive(request.ConversationId, caseId)))
            .WithSummary("Archive a case without affecting other conversations.");

        if (((IEndpointRouteBuilder)group).ServiceProvider.GetRequiredService<IHostEnvironment>().IsDevelopment())
            group.MapOpenApi("/openapi/{documentName}.json");
    }
}

/// <summary>Starts a new isolated evaluation for an explicit conversation.</summary>
internal sealed record CreateCaseRequest(string ConversationId, string ProspectId);
/// <summary>Identifies the conversation owning the route's case.</summary>
internal sealed record CaseCommandRequest(string ConversationId);
