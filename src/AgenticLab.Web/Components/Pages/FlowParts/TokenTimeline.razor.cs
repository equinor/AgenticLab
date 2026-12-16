using AgenticLab.Web.Flow;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.Options;

namespace AgenticLab.Web.Components.Pages.FlowParts;

public partial class TokenTimeline
{
    [Inject]
    private IOptions<TokenPricing> Pricing { get; set; } = default!;

    [CascadingParameter]
    private FlowRunController Run { get; set; } = default!;

    [CascadingParameter]
    private FlowViewState View { get; set; } = default!;

    private enum Metric { Cost, Tokens }
    private Metric _metric;
    private IReadOnlyList<ExecutionExchange>? _exchanges;
    private TokenHistory _history = default!;

    protected override void OnParametersSet()
    {
        var exchanges = Run.Projections.Exchanges;
        if (ReferenceEquals(_exchanges, exchanges)) return;
        _history = TokenHistory.Build(exchanges, Pricing.Value);
        _exchanges = exchanges;
    }

    private void Inspect(TokenCall call)
    {
        if (View.Layout.BottomPanelCollapsed) View.Layout.BottomPanelCollapsed = false;
        View.Cursor.SelectStage(call.ExchangeId, call.Response.Sequence, focusExecution: true);
    }

    private static string Height(long count, decimal limit) =>
        FormattableString.Invariant($"height:{100m * count / Math.Max(1, limit):0.####}%");

    private static string GapHeight(TimeSpan gap, TimeSpan peak) =>
        peak == TimeSpan.Zero ? "height:0" :
            FormattableString.Invariant($"height:{100 * Math.Log(1 + gap.TotalSeconds) / Math.Log(1 + peak.TotalSeconds):0.####}%");

    private static string Duration(TimeSpan time) => time.TotalSeconds switch
    {
        < 1 => $"{time.TotalMilliseconds:0} ms",
        < 60 => $"{time.TotalSeconds:0.##} s",
        < 3600 => $"{time.Minutes} min {time.Seconds} s",
        _ => $"{(int)time.TotalHours} h {time.Minutes} min"
    };

    private static string Usd(decimal value) => FormattableString.Invariant($"${value:0.00########}");

    private static string CostLabel(decimal value) => value switch
    {
        > 0 and < 0.0001m => "<$0.0001",
        < 1 => FormattableString.Invariant($"${value:0.00##}"),
        _ => FormattableString.Invariant($"${value:0.00}")
    };

    private static string Share(decimal amount, decimal total) =>
        FormattableString.Invariant($"width:{amount / total * 100:0.####}%");

    private string Points(TokenHistory history, decimal limit) =>
        string.Join(" ", history.Calls.Select((call, i) =>
        {
            var fraction = (_metric == Metric.Tokens ? call.RunningTotal : call.RunningCost) / limit;
            return FormattableString.Invariant($"{2 * i + 1},{100 - 100 * fraction:0.####}");
        }));

    private static string Describe(TokenCall call, int number, bool complete)
    {
        var label = $"Call {number} · Exchange {call.Exchange} · Turn {call.Response.Turn}";
        if (call.Usage is not { } usage) return $"{label} · Usage unavailable";

        var cache = usage.CachedInputTokens is { } cached
            ? $"{cached:N0} cached, {usage.InputTokens - cached:N0} uncached"
            : "cache not reported";
        var total = complete ? $" · {call.RunningTotal:N0} cumulative tokens · {Usd(call.RunningCost)} cumulative cost" : "";
        return $"{label} · {usage.InputTokens:N0} in ({cache}) · {usage.OutputTokens:N0} out · {Usd(call.Cost.Total)} est.{total}";
    }
}
