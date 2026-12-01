namespace AgenticLab.Web.Learning;

internal sealed class ToolCallingStory
{
    /// <summary>The five reveals of the tool-calls lesson; the six <see cref="Steps"/> are its on-demand worked example.</summary>
    internal static IReadOnlyList<GuideStep> Reveals { get; } = Array.AsReadOnly<GuideStep>(
    [
        new("The harness describes a tool", "Before calling the model, the harness adds a tool description to the request: a name, what the tool does and what input it takes. The model sees the description, not the code."),
        new("Answer", "Asked \"Who is the king of Norway?\", the model can answer from its training. It cannot check whether that is still true."),
        new("Tool call", "Instead, the model can return a tool call: the tool's name and its input. This is still only text. Nothing has run."),
        new("The harness runs it", "The harness checks the request, runs the tool and receives the result. The model has not seen the result yet; it gets it in the next request."),
        new("Tools to know, tools to do", "Some tools only read, like a search. Others change something, like sending an email. Both are requested the same way, so checks matter most for the second kind."),
    ]);

    internal const string SearchDescription = "SearchWiki(query: string)\nSearch Wikipedia for articles matching a query.";
    internal const string SearchCall = "SearchWiki(query: \"King of Norway\")";
    internal const string SearchResult = "\"Monarchy of Norway\"\n\"Harald V\": King of Norway since 1991";
    internal const string TrainedAnswer = "\"The king of Norway is Harald V.\"";

    internal const string Task = "Read Wikipedia's Alan Turing article and explain his contribution to computing.";
    internal const string ArticleContent = "Alan Turing was a British mathematician and computer scientist. His work helped establish the foundations of theoretical computer science and artificial intelligence.";
    internal const string Answer = "Alan Turing helped establish the foundations of theoretical computer science and artificial intelligence.\nSource: Wikipedia, Alan Turing (https://en.wikipedia.org/wiki/Alan_Turing).";

    internal static LearningToolDefinition Tool { get; } = new("GetWikiPage",
        "Look up a single Wikipedia page by its exact title and return a short summary extract.",
        [new("title", "string", true)]);
    internal static LearningToolCall Call { get; } = new("wiki-1", Tool.Name,
        new Dictionary<string, string> { ["title"] = "Alan Turing" });
    internal static LearningModelRequest FirstRequest { get; } = new(
        [new("instructions", "Use the returned article content and identify the source. Do not invent information."), new("user", Task)], [Tool]);
    internal static LearningModelRequest NextRequest { get; } = new(
        [.. FirstRequest.Messages, new("assistant", "", Call), new("tool", ArticleContent, ToolCallId: Call.Id)], [Tool]);

    internal static IReadOnlyList<LearningTurnStep> Steps { get; } = Array.AsReadOnly<LearningTurnStep>(
    [
        new("description", "Harness", "Describe the available tool",
            "The harness supplies the task and a description of GetWikiPage. The model receives the tool's name and expected argument, not its implementation or the article content.",
            "Tool description", "GetWikiPage(title: string)\nLook up a Wikipedia page by its exact title and return its summary extract.", FirstRequest),
        new("tool-request", "Model", "Request the article",
            "The model returns a tool name and arguments. This requests an article read; it does not fetch anything yet.",
            "Model's tool request", "GetWikiPage(title: \"Alan Turing\")"),
        new("permission", "Harness", "Check and invoke the tool",
            "The harness checks that GetWikiPage is enabled, that title is a string, and that this request is permitted by its configured controls. It then invokes the implementation.",
            "Harness decision", "Tool: GetWikiPage enabled\nArgument: title is a string\nDecision: invoke the permitted article read"),
        new("result", "Wikipedia tool", "Return article content",
            "The tool returns a summary extract to the harness. Returning a result does not automatically send it to the model.",
            "Illustrative article extract", ArticleContent, ExecutesTool: true),
        new("request-2", "Harness", "Supply the result to the model",
            "The harness adds the tool request and its matching result to the conversation input, then calls the model again. Only now does the model receive the article content.",
            "Next model input", "Previous messages + tool request + matching article result", NextRequest),
        new("answer", "Model", "Answer from the supplied content",
            "The model generates an answer using the supplied extract. The harness presents that answer to the user. A tool-backed answer still needs checking against its source.",
            "Answer", Answer),
    ]);

    internal int Beat { get; private set; }
    internal LearningTurnStep Step => Steps[Beat];
    internal bool CanPrevious => Beat > 0;
    internal bool CanNext => Beat < Steps.Count - 1;
    internal void Move(int offset) => Beat = (int)Math.Clamp((long)Beat + offset, 0, Steps.Count - 1);
    internal void Complete() => Beat = Steps.Count - 1;
    internal void Restart() => Beat = 0;
}