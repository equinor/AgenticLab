namespace AgenticLab.Web.Flow;

/// <summary>Illustrative USD rates per million tokens, keyed by the captured deployment or model ID.</summary>
internal sealed class TokenPricing
{
    public TokenRates Default { get; set; } = new();
    public Dictionary<string, TokenRates> Models { get; set; } = new(StringComparer.OrdinalIgnoreCase);
}

/// <summary>Input includes cache reads. Without a reported split we assume the regular input rate.</summary>
internal sealed class TokenRates
{
    public decimal Input { get; set; } = 2m;
    public decimal CachedInput { get; set; } = 0.50m;
    public decimal Output { get; set; } = 8m;

    internal bool Valid => Input >= 0 && CachedInput >= 0 && Output >= 0;

    internal TokenCost Estimate(ModelCallUsage usage)
    {
        var read = usage.CachedInputTokens ?? 0;
        return new((usage.InputTokens - read) * Input / 1_000_000m,
            read * CachedInput / 1_000_000m, usage.OutputTokens * Output / 1_000_000m);
    }
}

/// <summary>Estimated USD by billing category, rounded only for display.</summary>
internal readonly record struct TokenCost(decimal Input, decimal Cached, decimal Output)
{
    public decimal Total => Input + Cached + Output;
}
