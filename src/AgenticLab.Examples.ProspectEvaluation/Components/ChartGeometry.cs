using System.Globalization;

namespace AgenticLab.Examples.ProspectEvaluation.Components;

/// <summary>Pure layout maths for the panel's inline SVG charts; coordinates use the SVG's own units.</summary>
internal static class ChartGeometry
{
    public sealed record Bar(double X, double Y, double Width, double Height, bool Negative);
    public sealed record Span(string Label, double X, double Y, double Width, double Height);

    /// <summary>The y coordinate of zero that leaves room for every series, so bars and a line can share one zero line.</summary>
    public static double Baseline(double height, params IReadOnlyList<double>[] series)
    {
        var values = series.SelectMany(item => item).ToArray();
        if (!values.Any(value => value < 0)) return height;
        if (!values.Any(value => value > 0)) return 0;
        var share = series.Where(item => item.Count > 0).Average(item =>
        {
            var (up, down) = (Math.Max(0, item.Max()), Math.Max(0, -item.Min()));
            return up + down == 0 ? 0.5 : up / (up + down);
        });
        return height * Math.Clamp(share, 0.2, 0.8);
    }

    public static IReadOnlyList<Bar> Bars(IReadOnlyList<double> values, double width, double height, double baseline)
    {
        if (values.Count == 0) return [];
        var scale = Scale(values, height, baseline);
        var slot = width / values.Count;
        var gap = Math.Min(2, slot * 0.2);
        return values.Select((value, index) =>
        {
            var size = Math.Abs(value) * scale;
            return new Bar(index * slot + gap / 2, value >= 0 ? baseline - size : baseline, slot - gap, size, value < 0);
        }).ToArray();
    }

    /// <summary>Polyline points through the centre of each value's slot.</summary>
    public static string Line(IReadOnlyList<double> values, double width, double height, double baseline)
    {
        if (values.Count == 0) return string.Empty;
        var scale = Scale(values, height, baseline);
        var slot = width / values.Count;
        return string.Join(' ', values.Select((value, index) => $"{N((index + 0.5) * slot)},{N(baseline - value * scale)}"));
    }

    /// <summary>One row per phase, positioned by its start and end on a shared time axis.</summary>
    public static IReadOnlyList<Span> Spans(IReadOnlyList<(string Label, double Start, double End)> phases, double width, double rowHeight)
    {
        var total = phases.Count == 0 ? 0 : phases.Max(phase => phase.End);
        if (total <= 0) return [];
        return phases.Select((phase, index) => new Span(phase.Label, phase.Start / total * width, index * rowHeight,
            Math.Max(1, (phase.End - phase.Start) / total * width), rowHeight - 4)).ToArray();
    }

    /// <summary>A culture-independent number for an SVG attribute.</summary>
    public static string N(double value) => value.ToString("0.##", CultureInfo.InvariantCulture);

    private static double Scale(IReadOnlyList<double> values, double height, double baseline)
    {
        var (up, down) = (Math.Max(0, values.Max()), Math.Max(0, -values.Min()));
        var scale = Math.Min(up > 0 ? baseline / up : double.PositiveInfinity, down > 0 ? (height - baseline) / down : double.PositiveInfinity);
        return double.IsFinite(scale) ? scale : 0;
    }
}
