namespace AgenticLab.Web.Learning;

/// <summary>
/// Content of the data-driven guide lessons, rendered by <c>GuideLesson</c>. Each story explains one idea with
/// one caption per reveal; figures are illustrations, not captured runs or product replicas.
/// </summary>
internal static partial class GuideStories
{
    private static IReadOnlyList<GuideStory>? _all;

    /// <summary>Every data-driven lesson, in journey order.</summary>
    internal static IReadOnlyList<GuideStory> All => _all ??= Array.AsReadOnly<GuideStory>(
    [
        Context, ContextSources, ContextWindow, Memory,
        ToolsAndConnections, ToolServers, OtherAgents,
        Customizing, Skills, Products,
        RunAndImprove,
    ]);

    /// <summary>The story for a stage, or null when the stage has its own lesson component.</summary>
    internal static GuideStory? For(string? stageId) =>
        All.FirstOrDefault(story => string.Equals(story.StageId, stageId, StringComparison.OrdinalIgnoreCase));

    internal static GuideStory Context { get; } = new("inside-the-harness", "Context",
    [
        new("What the model receives", "Every round starts by building the context: the input for one model request. The model sees nothing else."),
        new("Instructions", "Standing guidance: who the agent is, how to respond and what to avoid."),
        new("Tool descriptions", "The name, purpose and input of each tool the model may request."),
        new("Conversation history", "Earlier messages of this conversation, selected for this request."),
        new("Task", "Your current message."),
        new("Tool results", "What the tools returned in this turn, each matched to the tool call that asked for it."),
        new("Sent again every round", "The next round sends all of this again, plus the new tool call and its result. Choosing what goes in, and what stays out, is context engineering."),
    ],
    [
        new GuideCards(0, "One model request", [
            new("Instructions", "", 1, GuideTone.Harness, Code: "You answer questions using Wikipedia.\nCite the page you used."),
            new("Tool descriptions", "", 2, GuideTone.Tool, Code: "SearchWiki(query): find matching pages\nGetWikiPage(title): read a page summary"),
            new("Conversation history", "", 3, GuideTone.User, Code: "user: Hi!\nassistant: Hello. What would you like to know?"),
            new("Task", "", 4, GuideTone.User, Code: "user: Who is the king of Norway?"),
            new("Tool results", "", 5, GuideTone.Tool, Code: "SearchWiki → \"Monarchy of Norway\", \"Harald V\""),
        ], 1),
        new GuideBars(6, "Round by round",
        [
            new("Round 1", ContextBase),
            new("Round 2", [.. ContextBase, Call, new("Tool result", 4, GuideTone.Tool)]),
            new("Round 3", [.. ContextBase, Call, new("Tool result", 4, GuideTone.Tool), Call, new("Tool result", 5, GuideTone.Tool)]),
        ]),
        new GuideNote(6, "Its parts: where context comes from, the context window, and memory.",
            ["context-sources", "context-window", "memory"]),
    ]);

    internal static GuideStory ContextSources { get; } = new("context-sources", "Where context comes from",
    [
        new("The product", "The system prompt and the tool descriptions come with the product. They are in every request."),
        new("You, explicitly", "Your message, the files you attach and the instruction files you wrote."),
        new("The harness, implicitly", "Conversation history, today's date, the open file, or search results fetched before the model is asked."),
        new("The model, through tools", "The model searches or reads what it needs. The content arrives as tool results."),
        new("Pushed or pulled", "Pushed context is paid for in every request, needed or not. Pulled context costs a round and arrives only if the model asks for it."),
        new("Finding the right piece", "By keyword, by meaning using an index, or by the agent exploring step by step. Attach what must be considered and let the agent find the rest."),
    ],
    [
        new GuideHub(0, null,
            new("Context for one request", "Everything the model will read.", Tone: GuideTone.Accent),
            [
                new("The product", "In every request.", 0, GuideTone.Harness, Code: "system prompt\ntool descriptions"),
                new("You", "What you choose to add.", 1, GuideTone.User, Label: "Explicit", Code: "your message\nattached files\ninstruction files"),
                new("The harness", "What it adds on its own.", 2, GuideTone.Harness, Label: "Implicit",
                    Code: "conversation history\ntoday's date, open file\nsearch results"),
                new("The model", "What it asks for.", 3, GuideTone.Model, Label: "Through tools", Code: "SearchWiki(…)\nReadFile(…)\n→ tool results"),
            ]),
        new GuideCards(4, "Pushed or pulled", [
            new("Pushed", "Put in before the model asks. Paid for in every request.", Tone: GuideTone.Harness,
                Code: "instruction file\n→ in every request"),
            new("Pulled", "Requested by the model. Costs a round and arrives only if it asks.", Tone: GuideTone.Model,
                Code: "ReadFile(\"style.md\")\n→ in this round's result"),
        ], 2),
        new GuideCards(5, "Finding the right piece", [
            new("Keyword", "Exact words, such as a function name.", Tone: GuideTone.Tool, Code: "search: \"due_date\""),
            new("Meaning", "An index of embeddings finds related text with different words.", Tone: GuideTone.Tool,
                Code: "search: \"when tasks expire\""),
            new("Exploring", "The agent lists, opens and follows references, round by round.", Tone: GuideTone.Model,
                Code: "ListFiles → ReadFile → ReadFile"),
        ]),
    ]);

    internal static GuideStory ContextWindow { get; } = new("context-window", "The context window",
    [
        new("Measured in tokens", "A request has a maximum size, the context window. Every round is paid for by its size."),
        new("It grows", "Each tool result is added and sent again in every later round. More is not better: irrelevant text crowds out what matters."),
        new("Four responses", "Select what is relevant, compress what is old or long, load on demand, and isolate sub-tasks in their own context."),
        new("Compaction loses detail", "A summary replaces earlier rounds or messages. A long conversation is not a perfect record."),
        new("A stable start can be cached", "When the beginning of a request does not change, the provider can reuse its processing, which is cheaper and faster."),
        new("The aim", "The smallest set of text that lets the model do the task. That is the aim of context engineering."),
    ],
    [
        new GuideBars(0, "One turn, round by round",
        [
            new("Round 1", WindowBase),
            new("Round 2", [.. WindowBase, Call, new("Tool result", 6, GuideTone.Tool)], 1),
            new("Round 3", [.. WindowBase, Call, new("Tool result", 6, GuideTone.Tool), Call, new("Tool result", 8, GuideTone.Tool)], 1),
            new("Round 4", [.. WindowBase, Call, new("Tool result", 6, GuideTone.Tool), Call, new("Tool result", 8, GuideTone.Tool), Call, new("Tool result", 9, GuideTone.Tool)], 1),
        ], 40, "Context window"),
        new GuideCards(2, "Four responses", [
            new("Select", "Send only what this step needs.", Tone: GuideTone.Harness, Code: "3 of 40 files"),
            new("Compress", "Summarize old rounds; trim long tool output.", Tone: GuideTone.Harness, Code: "12 rounds → 1 summary"),
            new("Load on demand", "Keep it out until it is asked for.", Tone: GuideTone.Model, Code: "ReadSkill(\"review-code\")",
                Lessons: ["skills"], LessonsRevealAt: 2),
            new("Isolate", "Give a sub-task its own context.", Tone: GuideTone.Model, Code: "sub-agent:\ntask in, result out",
                Lessons: ["delegation"], LessonsRevealAt: 2),
        ], 4),
        new GuideCards(3, null, [
            new("Compaction", "The summary keeps the gist, not every detail.", 3, GuideTone.Warning,
                Code: "before: 12 rounds, 30,000 tokens\nafter:  1 summary, 800 tokens"),
            new("Caching", "A change near the start means the rest is processed again.", 4, GuideTone.Accent,
                Code: "same start  → reused\nnew start   → full price"),
        ], 2),
        new GuideNote(5, "The same aim shapes memory and skills.", ["memory", "skills"]),
    ]);

    internal static GuideStory Memory { get; } = new("memory", "Memory",
    [
        new("Within a conversation", "The harness stores the messages and sends them again with every request. That is why the agent knows what you said earlier."),
        new("A new conversation", "It starts with an empty history. The agent does not know what was said before."),
        new("What a new conversation keeps", "Whatever the agent changed outside itself, such as a file it wrote. It no longer knows it did that, but it can look."),
        new("Across conversations", "Some harnesses save notes and put them back into the context of later conversations."),
        new("Instruction files", "Memory you write by hand: standing facts and rules that the harness loads every time."),
        new("What memory is not", "It does not change the model. Nothing is learned into its training."),
        new("How long each lasts", "Notes can be stale or wrong and can hold private data, so they should be easy to read, edit and delete. Products also say chat, thread or session for a conversation."),
    ],
    [
        new GuideCards(0, null, [
            new("Conversation 1", "The history is sent with the second message.", 0, GuideTone.User,
                Code: "you: My name is Ada.\nyou: What is my name?\n→ \"Ada.\""),
            new("Conversation 2, new", "The history is empty.", 1, GuideTone.Warning,
                Code: "you: What is my name?\n→ \"I don't know.\""),
        ], 2),
        new GuideCards(2, null, [
            new("The outside world", "Changes outlive the conversation.", 2, GuideTone.Tool,
                Code: "notes.txt, written in conversation 1\n→ still there in conversation 2"),
            new("Saved notes", "Stored by the harness, added to later conversations.", 3, GuideTone.Harness,
                Code: "note: The user's name is Ada."),
            new("Instruction files", "Written by you, loaded every time.", 4, GuideTone.User, Code: "instructions/style.md"),
        ]),
        new GuideCards(5, null, [
            new("Not training", "The model stays the same. Delete the note and the agent no longer knows.", Tone: GuideTone.Warning),
        ], 1),
        new GuideTable(6, "What lasts how long", ["Kept in", "Holds", "Lasts"],
        [
            new(["Training", "What the model learned", "Until a new model version"], 6),
            new(["Context", "Everything in one request", "One round"], 6),
            new(["Conversation history", "Messages and tool results", "Until the conversation ends or expires"], 6),
            new(["The outside world", "Files and records the agent changed", "Until someone changes them"], 6),
            new(["Instruction files", "Facts and rules you wrote", "Until you edit them"], 6),
            new(["Saved notes", "Facts the harness saved", "Until edited or deleted"], 6),
        ]),
    ]);

    // Expression-bodied so that story initializers in any partial file can use them regardless of initialization order.
    private static GuideSegment Call => new("Tool call", 1, GuideTone.Model);

    private static GuideSegment[] ContextBase =>
    [
        new("Instructions", 4, GuideTone.Harness),
        new("Tool descriptions", 3, GuideTone.Tool),
        new("History", 3, GuideTone.User),
        new("Task", 1, GuideTone.User),
    ];

    private static GuideSegment[] WindowBase =>
    [
        new("Instructions", 4, GuideTone.Harness),
        new("Tool descriptions", 3, GuideTone.Tool),
        new("Task", 1, GuideTone.User),
    ];
}
