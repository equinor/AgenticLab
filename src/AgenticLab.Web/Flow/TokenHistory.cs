namespace AgenticLab.Web.Flow;

/// <summary>One captured response and its exact destination in Execution.</summary>
internal sealed record TokenCall(string ExchangeId, int Exchange, FlowEvent Response, long RunningTotal)
{
    public ModelCallUsage? Usage => Response.Usage;
}

/// <summary>Reported tokens for retained model responses, bounded by the replay cursor.</summary>
internal sealed record TokenHistory(IReadOnlyList<TokenCall> Calls, long Input, long Output, long Cached,
    long Uncached, long Peak, int Reported)
{
    public long Total => Input + Output;
    public long Unclassified => Input - Cached - Uncached;

    /// <summary>Counts each round-trip once, never adding delivery summaries or cache reads again.</summary>
    public static TokenHistory Build(IReadOnlyList<ExecutionExchange> exchanges, string? exchangeId, int? sequence)
    {
        var calls = new List<TokenCall>();
        long input = 0, output = 0, cached = 0, uncached = 0, peak = 0;
        var reported = 0;
        foreach (var exchange in exchanges)
        {
            var pinned = exchange.Id == exchangeId;
            var stages = pinned ? ExecutionReplayBuilder.PrefixThrough(exchange, sequence) : exchange.Stages;
            foreach (var stage in stages.Where(s => s.Kind == "llm-response"))
            {
                if (stage.Usage is { } usage)
                {
                    reported++;
                    input += usage.InputTokens;
                    output += usage.OutputTokens;
                    peak = Math.Max(peak, usage.InputTokens + usage.OutputTokens);
                    if (usage.CachedInputTokens is { } read)
                    {
                        cached += read;
                        uncached += usage.InputTokens - read;
                    }
                }

                calls.Add(new(exchange.Id, exchange.Number, stage, input + output));
            }

            if (pinned) break;
        }

        return new(calls, input, output, cached, uncached, peak, reported);
    }
}
