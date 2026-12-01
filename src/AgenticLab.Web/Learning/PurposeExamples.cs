namespace AgenticLab.Web.Learning;

/// <summary>An illustrative agent purpose: what it works on, with which context, and products that serve it.</summary>
internal sealed record PurposeExample(string Id, string Title, string Task, string Context, string ApplicationExamples);

/// <summary>The purposes compared in the products lesson. Products can span several purposes.</summary>
internal static class PurposeExamples
{
    internal static IReadOnlyList<PurposeExample> All { get; } = Array.AsReadOnly<PurposeExample>(
    [
        new("chat", "Chat", "Research a question", "Question, conversation and retrieved sources",
            "ChatGPT, Gemini, Claude"),
        new("coding", "Coding", "Write code and build applications",
            "Requirements, design, code, tests and delivery guidance across the software development lifecycle (SDLC)",
            "GitHub Copilot, Claude Code, Gemini Code Assist"),
        new("office", "Office", "Prepare for my next meeting", "Request, calendar details and relevant documents",
            "Microsoft 365 Copilot, Gemini for Google Workspace"),
        new("custom", "Custom", "Investigate an equipment alert", "Alert, operating guidance and recent measurements",
            "An in-house equipment monitoring agent or a custom business application"),
    ]);

    /// <summary>The purpose selected when the lesson opens.</summary>
    internal static PurposeExample Default => All[1];
}
