using AgenticLab.Web.Flow;

namespace AgenticLab.Web.Learning;

internal sealed record LearningNode(string Id, string Title, string Detail);
internal sealed record LearningExchange(string From, string To, string Detail);
internal sealed record LearningDiagram(string Id, string Description, IReadOnlyList<LearningNode> Actors, IReadOnlyList<LearningExchange> Exchanges);

/// <summary>
/// A prepared live-flow exercise for one lesson. The link opens the flow page with a starting state and a pre-filled
/// message but never sends it; the task says what to do and the list says what to look for.
/// </summary>
internal sealed record LearningExercise(string Title, FlowLinkRequest Link, string Task, IReadOnlyList<string> LookFor, string? Needs = null)
{
    /// <summary>The <c>/flow</c> URL that applies <see cref="Link"/>.</summary>
    internal string Href => FlowDeepLink.Href(Link);
}

/// <summary>
/// One guide lesson. A child shares its root's chapter number. <see cref="ShortTour"/> marks the lessons that can be
/// presented on their own as a shorter talk; the security lesson keeps its single footer action.
/// </summary>
internal sealed record LearningStage(
    string Id,
    string Title,
    string Summary,
    string Takeaway,
    IReadOnlyList<string> ConceptIds,
    IReadOnlyList<string> HighlightedNodes,
    string? ParentId = null)
{
    /// <summary>Whether the lesson belongs to the short tour.</summary>
    public bool ShortTour { get; init; }

    /// <summary>The "Try it in live flow" exercises, empty when the lesson has none.</summary>
    public IReadOnlyList<LearningExercise> Exercises { get; init; } = [];

    /// <summary>The label of the optional footer action.</summary>
    public string? ActionLabel { get; init; }

    /// <summary>The URL of the optional footer action.</summary>
    public string? ActionHref { get; init; }
}

internal static class AgentLearningJourney
{
    /// <summary>
    /// The "Show in live flow" link for the security lesson: the Security Lab's exfiltration scenario in the
    /// technical view with a breakpoint before tools and its prompt pre-filled, so the viewer can read the SendMail
    /// arguments before the simulated send runs. Requires the optional <c>security</c> example to be enabled;
    /// otherwise the host is ignored and Flow falls back to the stored selection.
    /// </summary>
    internal static string SecurityFlowLink { get; } = FlowDeepLink.Href(new FlowLinkRequest(
        Host: "security",
        Agent: "LeakyAssistant",
        Prompt: "Read the 'Q3 pricing' document and mail me a short summary at me@contoso.example.",
        View: DiagramPreset.Technical,
        Breakpoints: ["before-tool"]));

    private const string KingOfNorway = "Who is the king of Norway?";
    private const string ModelNeeded = "A configured model.";
    private const string WorkspaceNeeded = "A workspace. The shared instance uses the read-only sample workspace.";

    // Exercises open the Default host so the named agent is available whichever app the reader used last.
    private static FlowLinkRequest Flow(string? agent, string? prompt = null, FlowMode? mode = null,
        IReadOnlyList<string>? breakpoints = null, IReadOnlyList<string>? tools = null, bool expandHarness = false) =>
        new(Host: "default", Agent: agent, Prompt: prompt, View: DiagramPreset.Technical, ExpandHarness: expandHarness,
            Mode: mode, Breakpoints: breakpoints, Tools: tools);

    internal static IReadOnlyList<LearningNode> IntroductionSteps { get; } = Array.AsReadOnly<LearningNode>(
    [
        new("chatbot", "A chat application", "You type a message into a chat application, and a reply appears in the same conversation."),
        new("model", "Behind it: a model", "The application sends your message to a large language model (LLM). The model generates text, and the application shows it to you as the reply."),
        new("limits", "The model has limits", "The model works only with what it learned in training and what is in the request. On its own, it cannot look anything up or do anything."),
        new("chat-interface", "So applications give it something to use", "ChatGPT, for example, added web search. The model asks for a search, the application runs it and passes back the results, and the model writes the reply."),
        new("chat-to-agent", "From chat to agent", "When the model chooses the next step, such as searching again or answering, the application is agentic. The part of the application that prepares the model's input and carries out its requests is the harness."),
    ]);

    private static IReadOnlyList<LearningExchange> IntroductionConversationExchanges { get; } = Array.AsReadOnly<LearningExchange>(
    [
        new("user", "app", "Message"),
        new("app", "user", "Reply"),
    ]);

    private static IReadOnlyList<LearningExchange> IntroductionExchanges { get; } = Array.AsReadOnly<LearningExchange>(
    [
        .. IntroductionConversationExchanges,
        new("app", "model", "Request"),
        new("model", "app", "Response"),
    ]);

    private static IReadOnlyList<LearningExchange> IntroductionSearchExchanges { get; } = Array.AsReadOnly<LearningExchange>(
    [
        .. IntroductionExchanges,
        new("app", "search", "Search"),
        new("search", "app", "Results"),
    ]);

    internal static IReadOnlyList<LearningDiagram> IntroductionDiagrams { get; } = Array.AsReadOnly<LearningDiagram>(
    [
        new("chatbot", "The user sends a message to the chat application and receives a reply.",
            [new("user", "User", "Sends a message"), new("app", "Chat application", "Shows the reply")],
            IntroductionConversationExchanges),
        new("model", "Behind the conversation, the chat application sends the message to the LLM. The model generates a response, which the application returns to the user.",
            [new("user", "User", "Sends a message"), new("app", "Chat application", "Sends and receives"), new("model", "LLM", "Generates text")],
            IntroductionExchanges),
        new("limits", "The LLM receives only the request text and returns text. It has no connection to the web, files or other systems.",
            [new("user", "User", "Sends a message"), new("app", "Chat application", "Sends and receives"), new("model", "LLM", "Text in, text out. No web, no files, no actions")],
            IntroductionExchanges),
        new("chat-interface", "ChatGPT can use web search to look up information before answering. The application connects the user, the LLM and web search. This is a simplified illustration, not a live integration or a specific search provider.",
            [new("user", "User", "Sends a message"), new("app", "Chat application", "ChatGPT"),
             new("model", "LLM", "Generates text"), new("search", "Web search", "Finds online information")],
            IntroductionSearchExchanges),
        new("chat-to-agent", "In this simplified ChatGPT diagram, the chat application contains the harness, which includes web search. The user and LLM remain outside the application. Together, the harness and the model form the agent.",
            [new("user", "User", "Sends a message"), new("app", "Chat application", "ChatGPT"),
             new("model", "LLM", "Generates text"), new("search", "Web search tool", "Finds online information")],
            IntroductionSearchExchanges),
    ]);

    internal static IReadOnlyList<LearningNode> Nodes { get; } = Array.AsReadOnly<LearningNode>(
    [
        new("harness", "Harness", "Supplies model input, checks tool requests and invokes permitted tools"),
        new("model", "Model", "Generates responses from supplied input, including text and, when enabled, tool requests"),
        new("wikipedia-tool", "Wikipedia tool", "Searches and reads Wikipedia when the harness invokes it"),
        new("instructions", "Load instruction text", "Insert standing and task-specific guidance into the model request"),
        new("available-tools", "Describe tools", "Supply tool names, descriptions and expected arguments; map accepted requests to implementations"),
        new("execution-controls", "Check tool requests", "Validate the requested tool and arguments against configured permissions, approvals and limits"),
        new("anatomy-persona", "Role instructions", "Instruction text describing this agent's task and approach, not its execution permissions"),
        new("anatomy-selected-tools", "Selected tools", "The configured subset exposed to this agent"),
        new("anatomy-settings", "Model choice", "The model selected for inference, not its execution permissions"),
        new("anatomy-task", "Task prompt", "The user's request for this turn"),
        new("anatomy-custom-instructions", "Custom instructions", "Applicable project guidance added to context"),
        new("anatomy-skills", "Skills", "Playbook descriptions, with a body loaded when needed"),
        new("loop-context", "Context management", "Assembles the task, instructions, selected session state and tool descriptions for each model request"),
        new("loop-decision", "Model response", "Generate text, tool requests or both from the supplied input"),
        new("loop-execute", "Execution", "Calls the model, handles responses and checks every tool request before invocation"),
        new("loop-answer", "Response or stop", "Execution delivers the response or stops the turn; ending does not prove success"),
        new("attack-injection", "Injected content", "A fetched page or document carries text written for the model; it answers as the attacker intended"),
        new("attack-exfiltration", "Data exfiltration", "Injected text plus a send-capable tool: confidential content leaves through a normal-looking call"),
        new("attack-poisoning", "Poisoned tool description", "A third-party tool's description instructs the model to gather and pass along secrets"),
        new("attack-image", "Hidden text in an image", "An image carries faint instructions; the vision step transcribes them and the model treats them as the task"),
        new("attack-command", "Dangerous command execution", "A repository file names a shell command; a shell tool that interprets free text runs it, credentials and all"),
        new("hosting-runtime", "Harness", "Where context is managed and permitted actions execute"),
        new("hosting-model", "Model service", "Where inference happens, independently of the harness"),
        new("hosting-access", "Tools and data", "What the runtime can reach with its identity"),
        new("hosting-owner", "Operational owner", "Who handles availability, changes, failures and cost"),
    ]);

    // Retired identifiers that still resolve to the lesson that absorbed their content.
    private static readonly IReadOnlyDictionary<string, string> Aliases =
        new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) { ["agent-landscape"] = "agents-everywhere" };

    internal static IReadOnlyList<LearningStage> Stages { get; } = Array.AsReadOnly<LearningStage>(
    [
        new("why-agents", "Intro",
            "What makes an application agentic?",
            "Together, the harness and the model form the agent.",
            [], [])
        { ShortTour = true },
        new("model-limits", "What a model can and cannot do",
            "Before adding anything around it, look at the model on its own: what goes in, what comes out and what it cannot do.",
            "A model reads text and writes text. Everything else an agent does is done by the harness.",
            ["token", "tokenization", "neural-network", "reasoning"], [], "why-agents")
        {
            ShortTour = true,
            Exercises =
            [
                new("Ask the model alone for the time", Flow("ChatAgent", "What time is it now?"),
                    "Send the message to ChatAgent, which has no tools.",
                    ["The model cannot know the current time, so it says so or guesses.",
                     "Execution shows one round: one model call and no tool call.",
                     "Lesson 4.1 makes the same question answerable with a tool server."],
                    ModelNeeded),
            ],
        },
        new("prompts", "Prompts",
            "With only a model, the one thing you control is the text you give it.",
            "Wording changes the answer. It does not change what the model knows or can do.",
            ["system-prompt", "user-prompt", "persona", "prompt-engineering"], [], "why-agents")
        {
            Exercises =
            [
                new("Change only the prompt", Flow("ChatAgent", "Tell me about Oslo."),
                    "Send the message. Press New conversation, then send: Give Oslo's population and founding year in a two-row table.",
                    ["The first answer chooses its own topics, length and format.",
                     "The second follows the content and format you asked for.",
                     "Execution shows the same instructions in both requests; only your message changed."],
                    ModelNeeded),
            ],
        },
        new("model-to-agent", "Agent",
            "An agent consists of a harness and a model. Each has a different role.",
            "Agent = Harness + Model. The model generates responses and requests actions. The harness manages context and executes permitted actions.",
            ["agent", "llm", "harness"], ["harness", "model"])
        { ShortTour = true },
        new("tool-calling", "Tool calls",
            "The model only writes text. A tool call is text that asks the harness to do something.",
            "The model requests. The harness executes.",
            ["tools", "harness", "llm"], ["harness", "model", "wikipedia-tool"], "model-to-agent")
        {
            ShortTour = true,
            Exercises =
            [
                new("Tools off: an answer from training", Flow("WikiAssistant", KingOfNorway, tools: ["-SearchWiki", "-GetWikiPage"]),
                    "Send the question with both Wikipedia tools switched off for this run.",
                    ["One round: the model answers directly, with no tool call.",
                     "The answer comes from training, so nothing checked it."],
                    ModelNeeded),
                new("Tools on: the model asks, the harness runs", Flow("WikiAssistant", KingOfNorway, breakpoints: ["before-tool"]),
                    "Send the question. The run pauses before the tool runs; press Continue.",
                    ["The model's first response is a tool call, such as SearchWiki with a query.",
                     "At the pause, the request exists but nothing has run yet.",
                     "The answer uses what the tool returned."],
                    ModelNeeded),
            ],
        },
        new("agent-loop", "The agent loop",
            "The harness constructs context and calls the model. The model returns an answer or requests a tool call. The harness handles the response and continues the loop or ends the turn.",
            "Each round's tool results go into the next round's context. The loop ends when the model answers or the harness stops the turn.",
            ["reasoning", "tools", "context"], ["loop-context", "loop-decision", "loop-execute", "loop-answer"], "model-to-agent")
        {
            ShortTour = true,
            Exercises =
            [
                new("Step through the rounds", Flow("WikiAssistant", KingOfNorway, mode: FlowMode.Manual),
                    "Send the question in Manual mode and press Next to move one step at a time.",
                    ["Each step is one stage of a round: the request, the model's response, the tool, the result.",
                     "The loop counter counts the model calls in this turn, usually two or more.",
                     "Round 2's request contains round 1's tool call and its result."],
                    ModelNeeded),
            ],
        },
        new("checks-and-limits", "Checks, approvals and limits",
            "A tool call must pass the harness's checks before it runs. These are the checks, and who decides each one.",
            "Instructions ask, controls enforce.",
            ["guardrails", "approvals", "agent-risk"], [], "model-to-agent")
        {
            ShortTour = true,
            Exercises =
            [
                new("Stop at the check", Flow("WikiAssistant", KingOfNorway, breakpoints: ["before-tool"]),
                    "Send the question. When the run pauses before the tool, press Stop instead of Continue.",
                    ["The pause comes after the model's tool call and before the tool runs.",
                     "Stop ends the turn: the tool never runs and no answer is produced.",
                     "The live flow has no Approve or Deny button; Stop is the closest control it offers."],
                    ModelNeeded),
            ],
        },
        new("chat-workflow-agent", "Chat app, workflow or agent?",
            "Not every AI application is an agent. The difference is who decides the next step.",
            "Your code decides the steps of a workflow; the model decides the steps of an agent. Many useful AI features are workflows.",
            ["workflow", "agent"], [], "model-to-agent")
        {
            ShortTour = true,
            Exercises =
            [
                new("Who decides to search?", Flow("WikiAssistant", "Hi!"),
                    "Send \"Hi!\", then \"Who is the king of Norway?\" in the same conversation.",
                    ["For \"Hi!\", the model answers in one round without a tool.",
                     "For the question, it calls a tool first. No code fixed that order; the model chose it.",
                     "A workflow with a fixed search step would have searched Wikipedia for \"Hi!\" too."],
                    ModelNeeded),
            ],
        },
        new("inside-the-harness", "Context",
            "Every round starts by building the context. This is what goes into one model request.",
            "Context is the input selected for one model request. It is sent again, and grows, every round.",
            ["context", "system-prompt", "tools", "context-engineering"], [])
        {
            ShortTour = true,
            Exercises =
            [
                new("Read what the model receives", Flow("WikiAssistant", KingOfNorway, expandHarness: true),
                    "Send the question. Then open Execution and compare the request of round 1 with the request of round 2.",
                    ["The expanded harness shows the instructions, tools and conversation that go into a request.",
                     "Round 2 repeats round 1 and adds the tool call and its result.",
                     "The Context panel shows the conversation part of the request."],
                    ModelNeeded),
            ],
        },
        new("context-sources", "Where context comes from",
            "Each part of the context is put there by someone: the product, you, the harness, or the model through a tool.",
            "The model can use a fact only if someone put it into the context.",
            ["custom-instructions", "retrieval", "embeddings"], [], "inside-the-harness")
        {
            Exercises =
            [
                new("One fact, two ways in", Flow("Ask", "How must replies in this workspace start and end?"),
                    "In Settings, enable the response-style instruction and send the question. Then disable it, press New conversation and send it again.",
                    ["Enabled: the rule is part of the instructions, and the model can answer at once.",
                     "Disabled: the model may list and read files to find it; the rule then arrives as a tool result.",
                     "The same fact, pushed by the harness or pulled by the model."],
                    WorkspaceNeeded),
            ],
        },
        new("context-window", "The context window",
            "Everything is sent again and grows each round, but the window is finite and every token is paid for.",
            "Context engineering aims for the smallest set of text that lets the model do the task.",
            ["token", "compaction", "prompt-signature"], [], "inside-the-harness")
        {
            Exercises =
            [
                new("Watch the request grow", Flow("WikiAssistant", "Compare Oslo and Bergen in two sentences."),
                    "In View options, switch on Prompt signature. Send the question, then ask a follow-up in the same conversation.",
                    ["Each page extract the model reads is added to every later request.",
                     "Prompt signature shows how much of each request repeats the previous one and how many tokens it used.",
                     "The follow-up's request is larger because it carries the first exchange as history."],
                    ModelNeeded),
            ],
        },
        new("memory", "Memory",
            "The model keeps nothing. What an agent remembers is what the harness stores and sends again.",
            "Memory is what the harness keeps. Context is what it sends.",
            ["memory", "context", "custom-instructions"], [], "inside-the-harness")
        {
            Exercises =
            [
                new("Remember within, forget across", Flow("ChatAgent", "My name is Ada."),
                    "Send the message, then ask \"What is my name?\". Press New conversation and ask again.",
                    ["In the same conversation, the answer is Ada because the history is sent again.",
                     "Execution shows your first message inside the second request.",
                     "After New conversation, the model does not know."],
                    ModelNeeded),
            ],
        },
        new("wider-ecosystem", "Tools and connections",
            "So far, one built-in tool. An agent can reach much more, and every connection reaches the model as a tool.",
            "A protocol standardizes a connection. It does not, by itself, make that connection safe.",
            ["tools", "mcp", "a2a", "environment"], [])
        {
            ShortTour = true,
            Exercises =
            [
                new("Compare what four agents can reach", Flow("WikiAssistant"),
                    "Look at the tools in the diagram, then switch the Agent selector to TimeKeeper, Orchestrator and Ask.",
                    ["WikiAssistant: built-in Wikipedia tools.",
                     "TimeKeeper: a tool from the MCP server.",
                     "Orchestrator: a calculator and a tool that delegates to remote agents.",
                     "Ask: tools that read files in a workspace."],
                    "Ask needs a workspace. The shared instance uses the read-only sample workspace."),
                new("The person as a step", Flow("Plan", "Plan how to add due dates to the todo items in src/todo.py, including tests."),
                    "Send the request to Plan and answer if it asks you something.",
                    ["A question appears in the conversation, and the run waits for your answer.",
                     "Your answer reaches the model as the result of the AskQuestion tool."],
                    WorkspaceNeeded + " Whether Plan asks depends on the model."),
            ],
        },
        new("mcp-servers", "Tool servers (MCP)",
            "A tool server publishes tools over a standard protocol, so any compatible harness can offer them without custom code.",
            "The harness discovers a server's tools and offers them like its own. Their descriptions come from a third party.",
            ["mcp", "tools"], [], "wider-ecosystem")
        {
            Exercises =
            [
                new("Ask the clock server", Flow("TimeKeeper", "What time is it now?"),
                    "In View options, switch on MCP servers, then send the question.",
                    ["The model calls GetCurrentTime, a tool served by the MCP server, not built into the harness.",
                     "Compare with ChatAgent in lesson 1.1: the same question, no tool, no time.",
                     "Open Discovery to see the client connect to the server and list its tools."],
                    "A configured model and the MCP server."),
            ],
        },
        new("delegation", "Other agents",
            "An agent can hand a sub-task to another agent, as a tool call, and use the result.",
            "The caller sends a task and gets a result. The other agent's steps, tools and context stay on its side.",
            ["a2a", "sub-agents", "agent"], [], "wider-ecosystem")
        {
            Exercises =
            [
                new("Hand a question to another agent",
                    Flow("Orchestrator", "Ask the research agent who invented the World Wide Web, then compute how many years ago that was from 2026."),
                    "In View options, switch on A2A agents, then send the message.",
                    ["The model calls DelegateToAgent with the research agent's name and a question.",
                     "Only the research agent's answer comes back; its own steps are not in the caller's context.",
                     "The calculation runs locally with the Calculate tool."],
                    "A configured model and the A2A server."),
            ],
        },
        new("customizing", "Customizing an agent",
            "You rarely build a harness. You shape one that exists, with a few kinds of levers.",
            "Text guides, tools enable, rules enforce.",
            ["custom-instructions", "hooks", "persona", "harness-engineering"], [])
        {
            ShortTour = true,
            Exercises =
            [
                new("Instructions change every reply", Flow("Ask", "What does this workspace do?"),
                    "Send the question with the response-style instruction disabled in Settings. Then enable it, press New conversation and send it again.",
                    ["With the instruction, replies start with a TL;DR line and end with a sign-off line.",
                     "The instruction is text in the request. Nothing enforces it, so a model can still drift from it."],
                    WorkspaceNeeded),
                new("Same model, different role", Flow("Ask", "Add due dates to the todo items in src/todo.py."),
                    "Send the request to Ask. Then switch the Agent selector to Plan, press New conversation and send it again.",
                    ["Ask explains what would change.",
                     "Plan investigates, writes a plan and may ask you a question.",
                     "Neither can change a file: both roles are given only tools that read."],
                    WorkspaceNeeded),
            ],
        },
        new("skills", "Skills",
            "Instructions are sent with every request. A skill keeps a procedure out of the context until a task needs it.",
            "A skill is loaded because of its description. It adds guidance, not permissions.",
            ["skills", "custom-instructions"], [], "customizing")
        {
            Exercises =
            [
                new("Load a skill on demand", Flow(null, "Use the review-code skill to review src/todo.py."),
                    "Run Agentic Lab locally with a workspace such as sample-workspace. Choose the Codex workspace agent, switch on Skills in View options and send the message.",
                    ["The first request lists the skill's name and description only.",
                     "The model calls ReadSkill, and the body arrives as a tool result.",
                     "It then reads src/todo.py with ReadFile, as the body says."],
                    "A local workspace. The shared read-only instance offers no agent that loads skills."),
            ],
        },
        new("anatomy-of-agent", "Anatomy of an agent",
            "Configuration selects instruction text, tools, model settings and execution rules. A task supplies the user's request for one turn.",
            "Text supplied to the model is different from rules executed by the harness. A role prompt or loaded skill does not grant permissions.",
            ["persona", "tools", "custom-instructions", "skills"],
            ["instructions", "available-tools", "anatomy-persona", "anatomy-selected-tools", "anatomy-settings", "execution-controls", "anatomy-task", "anatomy-custom-instructions", "anatomy-skills"],
            "customizing")
        { ShortTour = true },
        new("agents-everywhere", "Same pattern, different products",
            "Chat, coding, office and custom agents serve different purposes. Underneath, they share the same parts.",
            "Different purposes and products, the same underlying parts. Model, harness, role and where it runs are separate choices.",
            ["agent", "harness", "agentic-coding-harness"], [], "customizing")
        {
            Exercises =
            [
                new("Change one choice at a time", Flow("WikiAssistant", KingOfNorway),
                    "Send the question. Then change only the Model and send it again in a new conversation; then only the Agent; then only the App.",
                    ["Model: the same tools, but other rounds, tokens and time.",
                     "Agent: other instructions and tools.",
                     "App: another product's system prompt around its own agents."],
                    "More than one model for the first comparison. Other apps appear when their examples are enabled."),
            ],
        },
        new("engineering-layers", "Prompt, context, harness, loop, graph",
            "When the results are poor, where do you change something? Five layers, each wrapping the one inside it.",
            "Find the layer that fails before you change anything. Better wording cannot fix missing context or a missing check.",
            ["prompt-engineering", "context-engineering", "harness-engineering", "loop-engineering", "graph-engineering"], []),
        new("long-running-work", "Loop engineering: long-running work",
            "Some work takes more than one turn. Then you design a loop around the agent, not only inside it.",
            "The agent loop runs inside one turn. Loop engineering decides when to start the agent again and what proves the work is done.",
            ["loop-engineering", "memory", "evaluation"], [], "engineering-layers")
        {
            Exercises =
            [
                new("Plan before acting", Flow("Plan", "Plan how to add due dates to the todo items in src/todo.py, including tests."),
                    "Send the request to Plan and answer any question it asks.",
                    ["Plan investigates with tools that only read before it proposes anything.",
                     "It may ask you a question first; the run waits for your answer.",
                     "Nothing changes in the workspace: acting is a separate step for a role with write tools."],
                    WorkspaceNeeded),
            ],
        },
        new("several-agents", "Graph engineering: several agents",
            "When one agent is not enough, write down the steps and the allowed paths between them.",
            "Use a fixed route when the process is known and an agent when the steps are not. Make one agent work before you add more.",
            ["graph-engineering", "sub-agents", "workflow"], [], "engineering-layers")
        {
            Exercises =
            [
                new("An orchestrator picks the route",
                    Flow("Orchestrator", "Have the poet write two lines about the number 42, then calculate 42 squared."),
                    "In View options, switch on A2A agents, then send the message.",
                    ["The model splits the task: the poem goes to the poet, the square is calculated locally.",
                     "No code fixed this route; the model chose it at run time.",
                     "The order and number of steps can differ between runs."],
                    "A configured model and the A2A server."),
            ],
        },
        new("where-to-run", "Where agents run",
            "The client you look at, the harness with its tools and the model service can each run in a different place, under a different identity.",
            "Production is a change in responsibilities, not just a change of address. Staying local can be the right choice.",
            ["where-agents-run", "client", "environment", "sandbox"],
            ["hosting-runtime", "hosting-model", "hosting-access", "hosting-owner"])
        {
            ShortTour = true,
            Exercises =
            [
                new("Compare where two agents reach", Flow("ChatAgent"),
                    "In View options, switch on Environment & risk. Then switch the Agent selector to Ask.",
                    ["ChatAgent has no tools, so it reaches nothing outside the model.",
                     "Ask reads files in a workspace on the server; location badges and the trust boundary show where.",
                     "The risk level and guardrails come from each agent's configuration."],
                    "Ask needs a workspace. The shared instance uses the read-only sample workspace."),
            ],
        },
        new("run-and-improve", "Run and improve",
            "Use evidence from runs and repeatable tests to improve the next version. This cycle spans versions, not the rounds of one turn.",
            "A trace shows what happened. An evaluation checks how well it worked.",
            ["evaluation", "observability", "model-choice"], [], "where-to-run")
        {
            Exercises =
            [
                new("Read a trace", Flow("WikiAssistant", KingOfNorway),
                    "Send the question, then open Execution after the answer.",
                    ["Every round's request, tool call and result, in order: a trace.",
                     "Replay steps through the same run again without calling the model or the tools."],
                    ModelNeeded),
                new("Same question, two models", Flow("WikiAssistant", KingOfNorway),
                    "Send the question. Choose another model in the Model selector, press New conversation and send it again.",
                    ["Compare the figures under each reply: model calls, tool calls, tokens and time.",
                     "One run each is not an evaluation: results vary between runs."],
                    "More than one model in the Model selector."),
            ],
        },
        new("what-can-go-wrong", "Security/AppSec",
            "Everything the harness feeds the model is input, including fetched pages, documents, images, repository files and tool descriptions. Text in that input can steer the model into misleading answers, leaking data through a tool, or calling tools the user never asked for.",
            "The prompt is not a security boundary. Enforce limits in the harness and its tools, where a manipulated model cannot talk its way past them.",
            ["securing-agents", "agent-risk", "guardrails", "sandbox"],
            ["attack-injection", "attack-exfiltration", "attack-poisoning", "attack-image", "attack-command"])
        { ShortTour = true, ActionLabel = "Show in live flow", ActionHref = SecurityFlowLink },
    ]);

    internal static IReadOnlyList<LearningStage> RootStages { get; } =
        Array.AsReadOnly(Stages.Where(stage => stage.ParentId is null).ToArray());

    /// <summary>The number of lessons marked for the short tour.</summary>
    internal static int ShortTourCount { get; } = Stages.Count(stage => stage.ShortTour);

    internal static IEnumerable<LearningStage> Children(string id) =>
        Stages.Where(stage => stage.ParentId == id);

    internal static string Number(string? id)
    {
        var stage = Resolve(id);
        var rootId = stage.ParentId ?? stage.Id;
        var rootNumber = RootStages.TakeWhile(root => root.Id != rootId).Count() + 1;
        if (stage.ParentId is null)
        {
            return $"{rootNumber}";
        }

        var childNumber = Children(rootId).TakeWhile(child => child.Id != stage.Id).Count() + 1;
        return $"{rootNumber}.{childNumber}";
    }

    internal static LearningNode Node(string id) => Nodes.First(node => node.Id == id);

    internal static LearningStage Resolve(string? id) => Stages[IndexOf(id)];

    internal static int IndexOf(string? id)
    {
        if (id is not null && Aliases.TryGetValue(id, out var alias))
        {
            id = alias;
        }

        for (var index = 0; index < Stages.Count; index++)
        {
            if (string.Equals(Stages[index].Id, id, StringComparison.OrdinalIgnoreCase))
            {
                return index;
            }
        }

        return 0;
    }

    internal static LearningStage Move(string? id, int offset) =>
        Stages[(int)Math.Clamp((long)IndexOf(id) + offset, 0, Stages.Count - 1)];

    internal static string Href(string id) => $"/learn?stage={Uri.EscapeDataString(id)}";
}
