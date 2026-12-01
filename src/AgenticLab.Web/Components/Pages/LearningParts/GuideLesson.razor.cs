using System.Globalization;
using Microsoft.AspNetCore.Components;
using AgenticLab.Web.Learning;

namespace AgenticLab.Web.Components.Pages.LearningParts;

/// <summary>
/// Presents a data-driven <see cref="GuideStory"/>: one caption per reveal and figure blocks that build up with
/// manual Previous/Next. A lesson's own interactive content is passed as child content and shown at its slot.
/// </summary>
public partial class GuideLesson
{
    private GuideReveal _reveal = default!;

    /// <summary>The stable stage identifier of the data-driven lesson to present.</summary>
    [Parameter, EditorRequired] public string StageId { get; set; } = string.Empty;

    /// <summary>Interactive content rendered where the story places its slot block.</summary>
    [Parameter] public RenderFragment? ChildContent { get; set; }

    private GuideStory Story => _reveal.Story;

    /// <inheritdoc />
    protected override void OnParametersSet()
    {
        var story = GuideStories.For(StageId) ?? throw new InvalidOperationException($"No guide story for stage '{StageId}'.");
        if (_reveal?.Story != story) _reveal = new GuideReveal(story);
    }

    /// <summary>Moves one reveal, returning false when the page must navigate to another lesson.</summary>
    public bool TryMoveStep(int direction)
    {
        if (!(direction == -1 ? _reveal.CanPrevious : direction == 1 && _reveal.CanNext)) return false;
        _reveal.Move(direction);
        StateHasChanged();
        return true;
    }

    /// <summary>Enters the lesson at its final reveal, used when arriving backwards from the next lesson.</summary>
    public void MoveToLastStep()
    {
        _reveal.Complete();
        StateHasChanged();
    }

    private string RevealClass(int revealAt, string className) =>
        $"{className} reveal{(_reveal.IsRevealed(revealAt) ? string.Empty : " unrevealed")}{(_reveal.IsNew(revealAt) ? " is-new" : string.Empty)}";

    private string ItemClass(GuideItem item, string? extraClass) =>
        RevealClass(item.RevealAt, extraClass is null ? "guide-card" : $"guide-card {extraClass}");

    private static string ToneName(GuideTone tone) => tone.ToString().ToLowerInvariant();

    private static string BlockKind(GuideBlock block) => block switch
    {
        GuideCards => "cards",
        GuideHub => "hub",
        GuideTable => "table",
        GuideRings => "rings",
        GuideBars => "bars",
        GuidePath => "path",
        GuideCycle => "cycle",
        GuideNote => "note",
        _ => "slot",
    };

    // Places up to six items around the centre of a three-by-three grid so the arrangement stays balanced.
    private static string HubSlot(int count, int index)
    {
        string[] slots = count switch
        {
            <= 4 => ["tc", "ml", "mr", "bc"],
            5 => ["tl", "tr", "ml", "mr", "bc"],
            _ => ["tl", "tc", "tr", "bl", "bc", "br"],
        };
        return slots[Math.Min(index, slots.Length - 1)];
    }

    private static string CycleLabel(GuideCycle cycle) =>
        $"Cycle: {string.Join(", then ", cycle.Items.Select(item => item.Title))}, then back to {cycle.Items[0].Title}";

    private static int BarScale(GuideBars bars) =>
        Math.Max(1, bars.Limit ?? bars.Bars.Max(bar => bar.Segments.Sum(segment => segment.Size)));

    private static string Percent(int size, int scale) =>
        (size * 100.0 / scale).ToString("0.##", CultureInfo.InvariantCulture);

    private static string BarDescription(GuideBar bar) =>
        $"{bar.Label}: {string.Join(", ", bar.Segments.Select(segment => segment.Label))}";
}
