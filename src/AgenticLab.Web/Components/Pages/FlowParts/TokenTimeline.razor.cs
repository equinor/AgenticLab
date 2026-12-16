using AgenticLab.Web.Flow;
using Microsoft.AspNetCore.Components;

namespace AgenticLab.Web.Components.Pages.FlowParts;

public partial class TokenTimeline
{
    [CascadingParameter]
    private FlowRunController Run { get; set; } = default!;

    [CascadingParameter]
    private FlowViewState View { get; set; } = default!;

    private void Inspect(TokenCall call)
    {
        if (View.Layout.BottomPanelCollapsed) View.Layout.BottomPanelCollapsed = false;
        View.Cursor.SelectStage(call.ExchangeId, call.Response.Sequence, focusExecution: true);
    }

    private static string Height(long count, long peak) =>
        FormattableString.Invariant($"height:{100d * count / Math.Max(1, peak):0.####}%");

    private static string Points(TokenHistory history) =>
        string.Join(" ", history.Calls.Select((call, i) =>
            FormattableString.Invariant($"{2 * i + 1},{100 - 100d * call.RunningTotal / history.Total:0.####}")));

    private static string Describe(TokenCall call, int number, bool complete)
    {
        var label = $"Call {number} · Exchange {call.Exchange} · Turn {call.Response.Turn}";
        if (call.Usage is not { } usage) return $"{label} · Usage unavailable";

        var cache = usage.CachedInputTokens is { } cached
            ? $"{cached:N0} cached, {usage.InputTokens - cached:N0} uncached"
            : "cache not reported";
        var total = complete ? $" · {call.RunningTotal:N0} cumulative" : "";
        return $"{label} · {usage.InputTokens:N0} in ({cache}) · {usage.OutputTokens:N0} out{total}";
    }
}
