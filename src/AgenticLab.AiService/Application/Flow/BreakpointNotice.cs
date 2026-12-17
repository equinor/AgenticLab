namespace AgenticLab.AiService.Application.Flow;

/// <summary>An execution-boundary pause or release, identified uniquely within a flow run.</summary>
public sealed record BreakpointNotice(string Id, string Kind, string? Tool, bool Paused, bool Manual)
{
    // For the tracer only. The wire payload belongs on the separate tool-result event.
    [System.Text.Json.Serialization.JsonIgnore]
    internal Microsoft.Extensions.AI.FunctionResultContent? ToolResult { get; init; }
}
