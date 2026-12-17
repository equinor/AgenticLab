namespace AgenticLab.Web.Flow;

/// <summary>One captured response and its exact destination in Execution.</summary>
internal sealed record TokenCall(string ExchangeId, int Exchange, FlowEvent Response, long RunningTotal,
    string? Model, TokenRates Rates, bool DefaultRates, TokenCost Cost, decimal RunningCost,
    string? Agent, TimeSpan? Gap, string? PromptPreview)
{
    public ModelCallUsage? Usage => Response.Usage;
}

/// <summary>All retained responses stay available for navigation regardless of the replay cursor.</summary>
internal sealed record TokenHistory(IReadOnlyList<TokenCall> Calls, long Input, long Output, long Cached,
    long Uncached, long Peak, int Reported, TokenCost Cost, decimal StartCost, decimal GrowthCost, decimal UnknownCost)
{
    public long Total => Input + Output;
    public long Unclassified => Input - Cached - Uncached;
    public TimeSpan? MaxGap => Calls.Max(call => call.Gap);

    internal const int Intervals = 5;

    /// <summary>Rounds up to equal intervals, keeping ticks within the displayed token or USD precision.</summary>
    internal static decimal AxisLimit(decimal maximum, bool tokens)
    {
        if (maximum == 0) return 0;

        var minimum = tokens ? 1m : 0.0000000001m;
        var interval = maximum / Intervals;
        var unit = minimum;
        while (unit * 10 <= interval) unit *= 10;
        var step = (interval / unit) switch
        {
            < 2 => Math.Max(minimum, unit / 5),
            < 5 => Math.Max(minimum, unit / 2),
            > 8 => unit * 2,
            _ => unit
        };
        return decimal.Ceiling(interval / step) * step * Intervals;
    }

    /// <summary>Counts each round-trip once, never adding delivery summaries or cache reads again.</summary>
    public static TokenHistory Build(IReadOnlyList<ExecutionExchange> exchanges, TokenPricing pricing)
    {
        var calls = new List<TokenCall>();
        long input = 0, output = 0, cached = 0, uncached = 0, peak = 0;
        var reported = 0;
        var totalCost = new TokenCost();
        decimal startCost = 0, growthCost = 0, unknownCost = 0;
        foreach (var exchange in exchanges)
        {
            var firstCall = calls.Count;
            string? model = null;
            int? requestTurn = null;
            foreach (var stage in exchange.Stages)
            {
                if (stage.Kind == "llm-request")
                {
                    requestTurn = stage.Turn;
                    model = HostDetailsBuilder.CapturedField(stage.Data, "model");
                }
                if (stage.Kind != "llm-response") continue;

                var id = requestTurn == stage.Turn ? model : null;
                var configured = id is null ? null : pricing.Models.GetValueOrDefault(id);
                var rates = configured ?? pricing.Default;
                var cost = new TokenCost();
                if (stage.Usage is { } usage)
                {
                    cost = rates.Estimate(usage);
                    totalCost = new(totalCost.Input + cost.Input, totalCost.Cached + cost.Cached, totalCost.Output + cost.Output);
                    reported++;
                    input += usage.InputTokens;
                    output += usage.OutputTokens;
                    peak = Math.Max(peak, usage.InputTokens + usage.OutputTokens);
                    if (usage.CachedInputTokens is { } read)
                    {
                        cached += read;
                        var regular = usage.InputTokens - read;
                        uncached += regular;
                        if (calls.Count == 0)
                        {
                            startCost = cost.Input;
                        }
                        else if (calls[^1].Usage is { } previous &&
                                 string.Equals(calls[^1].Model, id, StringComparison.OrdinalIgnoreCase))
                        {
                            // Context growth can explain at most the uncached portion, never a cache write.
                            var growth = Math.Clamp(usage.InputTokens - previous.InputTokens, 0, regular);
                            growthCost += growth * rates.Input / 1_000_000m;
                        }
                    }
                    else
                    {
                        unknownCost += cost.Input;
                    }
                }

                var gap = stage.ModelStartedAt - calls.LastOrDefault()?.Response.ModelStartedAt;
                var prompt = calls.Count == firstCall ? FlowEventMapping.TruncatePreview(exchange.Message) : null;
                calls.Add(new(exchange.Id, exchange.Number, stage, input + output, id, rates, configured is null,
                    cost, totalCost.Total, exchange.Agent, gap >= TimeSpan.Zero ? gap : null, prompt));
            }
        }

        return new(calls, input, output, cached, uncached, peak, reported, totalCost, startCost, growthCost, unknownCost);
    }
}
