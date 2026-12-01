namespace AgenticLab.Web.Learning;

/// <summary>The colour role of a guide figure element, matching the actor colours used across the guide.</summary>
internal enum GuideTone { Neutral, Harness, Model, Tool, User, Accent, Warning }

/// <summary>One reveal of a guide lesson: a short title and one or two sentences, shown as the lesson caption.</summary>
internal sealed record GuideStep(string Title, string Text);

/// <summary>
/// A card, ring or node in a guide figure. It appears at <paramref name="RevealAt"/>; its links to other lessons
/// appear at <paramref name="LessonsRevealAt"/>, so a summary reveal can point back to where each idea is taught.
/// </summary>
internal sealed record GuideItem(
    string Title,
    string Text,
    int RevealAt = 0,
    GuideTone Tone = GuideTone.Neutral,
    string? Label = null,
    string? Code = null,
    IReadOnlyList<string>? Lessons = null,
    int LessonsRevealAt = 0);

/// <summary>A table row that appears at <paramref name="RevealAt"/>; the first cell is the row heading.</summary>
internal sealed record GuideRow(IReadOnlyList<string> Cells, int RevealAt = 0);

/// <summary>One part of a stacked size bar, sized relative to the other bars in the same figure.</summary>
internal sealed record GuideSegment(string Label, int Size, GuideTone Tone);

/// <summary>One stacked bar, for example a model request in one round.</summary>
internal sealed record GuideBar(string Label, IReadOnlyList<GuideSegment> Segments, int RevealAt = 0);

/// <summary>A figure block. A block is not rendered before <see cref="RevealAt"/>; later reveals fill it in.</summary>
internal abstract record GuideBlock(int RevealAt, string? Heading);

/// <summary>Cards in a grid of up to <paramref name="Columns"/> columns.</summary>
internal sealed record GuideCards(int RevealAt, string? Heading, IReadOnlyList<GuideItem> Items, int Columns = 3)
    : GuideBlock(RevealAt, Heading);

/// <summary>One central item with up to six items placed around it.</summary>
internal sealed record GuideHub(int RevealAt, string? Heading, GuideItem Center, IReadOnlyList<GuideItem> Items)
    : GuideBlock(RevealAt, Heading);

/// <summary>A table whose rows can appear one reveal at a time.</summary>
internal sealed record GuideTable(int RevealAt, string? Heading, IReadOnlyList<string> Header, IReadOnlyList<GuideRow> Rows)
    : GuideBlock(RevealAt, Heading);

/// <summary>Nested rings, innermost first: each ring wraps the ones before it.</summary>
internal sealed record GuideRings(int RevealAt, string? Heading, IReadOnlyList<GuideItem> Rings)
    : GuideBlock(RevealAt, Heading);

/// <summary>Stacked bars drawn to one scale, with an optional size limit marked on every bar.</summary>
internal sealed record GuideBars(int RevealAt, string? Heading, IReadOnlyList<GuideBar> Bars, int? Limit = null, string? LimitLabel = null)
    : GuideBlock(RevealAt, Heading);

/// <summary>Items connected left to right by arrows, with an optional note for a path that leads back.</summary>
internal sealed record GuidePath(int RevealAt, string? Heading, IReadOnlyList<GuideItem> Items, string? Back = null)
    : GuideBlock(RevealAt, Heading);

/// <summary>Four items in a cycle: top left, top right, bottom right, bottom left, then back to the start.</summary>
internal sealed record GuideCycle(int RevealAt, string? Heading, IReadOnlyList<GuideItem> Items, string? Caption = null)
    : GuideBlock(RevealAt, Heading);

/// <summary>A short paragraph, optionally linking to the lessons it mentions.</summary>
internal sealed record GuideNote(int RevealAt, string Text, IReadOnlyList<string>? Lessons = null)
    : GuideBlock(RevealAt, null);

/// <summary>The position where a lesson's own interactive content is rendered, for example a scenario picker.</summary>
internal sealed record GuideSlot(int RevealAt, string? Heading = null) : GuideBlock(RevealAt, Heading);

/// <summary>A data-driven lesson: one caption per reveal and the figure blocks those reveals build up.</summary>
internal sealed record GuideStory(string StageId, string Label, IReadOnlyList<GuideStep> Steps, IReadOnlyList<GuideBlock> Blocks)
{
    /// <summary>Every reveal index used by the figure, so tests can check that each reveal adds something.</summary>
    internal IEnumerable<int> RevealIndexes() => Blocks.SelectMany(block => block switch
    {
        GuideCards cards => cards.Items.SelectMany(ItemIndexes).Prepend(block.RevealAt),
        GuideHub hub => hub.Items.Prepend(hub.Center).SelectMany(ItemIndexes).Prepend(block.RevealAt),
        GuideTable table => table.Rows.Select(row => row.RevealAt).Prepend(block.RevealAt),
        GuideRings rings => rings.Rings.SelectMany(ItemIndexes).Prepend(block.RevealAt),
        GuideBars bars => bars.Bars.Select(bar => bar.RevealAt).Prepend(block.RevealAt),
        GuidePath path => path.Items.SelectMany(ItemIndexes).Prepend(block.RevealAt),
        GuideCycle cycle => cycle.Items.SelectMany(ItemIndexes).Prepend(block.RevealAt),
        _ => [block.RevealAt],
    });

    /// <summary>Every lesson identifier the figure links to.</summary>
    internal IEnumerable<string> LinkedLessons() => Blocks.SelectMany(block => block switch
    {
        GuideCards cards => cards.Items.SelectMany(LessonIds),
        GuideHub hub => hub.Items.Prepend(hub.Center).SelectMany(LessonIds),
        GuideRings rings => rings.Rings.SelectMany(LessonIds),
        GuidePath path => path.Items.SelectMany(LessonIds),
        GuideCycle cycle => cycle.Items.SelectMany(LessonIds),
        GuideNote note => note.Lessons ?? [],
        _ => [],
    });

    private static IEnumerable<int> ItemIndexes(GuideItem item) =>
        item.Lessons is { Count: > 0 } ? [item.RevealAt, item.LessonsRevealAt] : [item.RevealAt];

    private static IEnumerable<string> LessonIds(GuideItem item) => item.Lessons ?? [];
}

/// <summary>Reveal progress through one guide story; selections inside a lesson's slot are not part of it.</summary>
internal sealed class GuideReveal(GuideStory story)
{
    internal GuideStory Story { get; } = story;
    internal int Beat { get; private set; }
    internal GuideStep Step => Story.Steps[Beat];
    internal bool CanPrevious => Beat > 0;
    internal bool CanNext => Beat < Story.Steps.Count - 1;
    internal bool IsRevealed(int revealAt) => revealAt <= Beat;
    internal bool IsNew(int revealAt) => Beat > 0 && revealAt == Beat;
    internal void Move(int offset) => Beat = (int)Math.Clamp((long)Beat + offset, 0, Story.Steps.Count - 1);
    internal void Complete() => Beat = Story.Steps.Count - 1;
    internal void Restart() => Beat = 0;
}
