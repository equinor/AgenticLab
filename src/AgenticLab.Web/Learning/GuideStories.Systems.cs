namespace AgenticLab.Web.Learning;

internal static partial class GuideStories
{
    internal static GuideStory ToolsAndConnections { get; } = new("wider-ecosystem", "Tools and connections",
    [
        new("Built-in tools", "Functions inside the harness, such as a search or a calculator."),
        new("A computer", "Files, a terminal, a browser. These general tools let an agent write code or operate software."),
        new("Tool servers", "Tools published by someone else over a standard protocol, MCP. The harness connects to the server and offers its tools."),
        new("Other agents", "The agent hands a sub-task to another agent and gets its result back."),
        new("The person", "Asking you a question, or asking for approval, is also a step the agent can take."),
        new("Somewhere, as someone", "Each tool runs in a place, with an identity and its permissions. To the model they all look the same: a name, a description and an input."),
    ],
    [
        new GuideHub(0, null,
            new("Agent", "Every connection reaches the model as a tool description.", Tone: GuideTone.Accent, Label: "Harness + model"),
            [
                new("Built-in tools", "Code inside the harness.", 0, GuideTone.Tool, Code: "SearchWiki(query)\nCalculate(expression)"),
                new("A computer", "General tools.", 1, GuideTone.Tool, Code: "ReadFile(path)\nRunCommand(command)"),
                new("Tool servers", "Someone else's tools.", 2, GuideTone.Tool, Label: "MCP", Code: "GetCurrentTime()",
                    Lessons: ["mcp-servers"], LessonsRevealAt: 2),
                new("Other agents", "A task in, a result out.", 3, GuideTone.Model, Label: "Sub-agents, A2A",
                    Code: "DelegateToAgent(agentName, question)", Lessons: ["delegation"], LessonsRevealAt: 3),
                new("The person", "A question or an approval.", 4, GuideTone.User, Code: "AskQuestion(\"Which file?\")",
                    Lessons: ["checks-and-limits"], LessonsRevealAt: 4),
                new("Somewhere, as someone", "A place, an identity, permissions.", 5,
                    Lessons: ["where-to-run"], LessonsRevealAt: 5),
            ]),
    ]);

    internal static GuideStory ToolServers { get; } = new("mcp-servers", "Tool servers (MCP)",
    [
        new("The problem", "Without a standard, each application connects to each service in its own way. Every new pair needs new code."),
        new("Server and client", "A tool server publishes tools over MCP. An MCP client inside the harness connects to it."),
        new("Discover", "The client asks the server which tools it has. The server answers with names, descriptions and inputs."),
        new("Offer", "The harness adds the tools it chose to the model's tool descriptions, next to its own tools."),
        new("Call", "The model requests the tool, the harness forwards the call, the server runs it and the result comes back."),
        new("Things to know", "A server can run locally or remotely. Each tool it adds costs context in every request. Its descriptions are written by a third party and go straight into the model's context."),
    ],
    [
        new GuideCards(0, null, [
            new("Without a standard", "Every pair needs its own code.", 0, GuideTone.Warning,
                Code: "app A → own code → calendar\napp A → own code → tickets\napp B → own code → calendar\napp B → own code → tickets"),
            new("With MCP", "Any client can use any server.", 1, GuideTone.Accent,
                Code: "each app:     one MCP client\neach service: one MCP server"),
        ], 2),
        new GuidePath(2, "Discover, offer, call",
        [
            new("Discover", "", 2, GuideTone.Tool, Label: "Client → server",
                Code: "tools/list\n→ GetCurrentTime: \"Get the current\n  local date and time on the server.\""),
            new("Offer", "", 3, GuideTone.Harness, Label: "Harness → model",
                Code: "tool descriptions:\nSearchWiki, GetCurrentTime"),
            new("Call", "", 4, GuideTone.Model, Label: "Model → harness → server",
                Code: "GetCurrentTime()\n→ \"2026-12-01 14:05\""),
        ]),
        new GuideCards(5, "Things to know", [
            new("Local or remote", "On your machine, or a service on the network."),
            new("Costs context", "Every added tool description is sent in every request.", Tone: GuideTone.Harness,
                Lessons: ["context-window"], LessonsRevealAt: 5),
            new("Third-party text", "Descriptions and results come from the server's author.", Tone: GuideTone.Warning,
                Lessons: ["what-can-go-wrong"], LessonsRevealAt: 5),
        ]),
    ]);

    internal static GuideStory OtherAgents { get; } = new("delegation", "Other agents",
    [
        new("A tool call that delegates", "The calling agent requests a tool such as DelegateToAgent, with the other agent's name and a task."),
        new("The other agent is an agent too", "It has its own harness and model, with its own instructions, tools and context."),
        new("Task in, result out", "Only the task goes in and only the result comes back. The caller does not see the other agent's steps."),
        new("Sub-agent or remote agent", "A sub-agent runs inside the same application. A remote agent runs in another service, possibly another team's. A2A standardizes how to find remote agents and exchange messages with them."),
        new("Why, and at what cost", "A specialist has tools or knowledge the caller lacks, the caller's context stays small, and parts can run in parallel. It costs more model calls, and trust crosses a boundary."),
    ],
    [
        new GuidePath(0, null,
        [
            new("Calling agent", "Its round 1 ends with this tool call.", 0, GuideTone.Harness,
                Code: "DelegateToAgent(\n  agentName: \"research\",\n  question: \"Who invented the\n    World Wide Web?\")"),
            new("Other agent", "Own instructions, tools and context. Its rounds stay on its side.", 1, GuideTone.Model,
                Label: "Own harness + model", Code: "round 1 … round n"),
            new("Result", "The only thing the caller receives, as the tool result.", 2, GuideTone.Tool,
                Code: "\"Tim Berners-Lee, in 1989.\""),
        ]),
        new GuideCards(3, null, [
            new("Sub-agent", "Started by the harness with a fresh context, for example to research one question.", Tone: GuideTone.Harness,
                Label: "Same application"),
            new("Remote agent", "Reached over the network. A2A standardizes how to find it and exchange messages.", Tone: GuideTone.Model,
                Label: "Another service"),
        ], 2),
        new GuideCards(4, null, [
            new("Specialist", "Tools or knowledge the caller lacks.", Tone: GuideTone.Tool),
            new("Smaller context", "Only the result enters the caller's context.", Tone: GuideTone.Accent),
            new("Parallel", "Independent parts can run at the same time.", Tone: GuideTone.Accent),
            new("Cost and trust", "More model calls; the result comes from outside your harness.", Tone: GuideTone.Warning),
        ], 4),
    ]);

    internal static GuideStory Customizing { get; } = new("customizing", "Customizing an agent",
    [
        new("Three kinds of change", "Text the model reads, capabilities it can request, and rules the harness enforces. Plus the choice of model."),
        new("Instructions", "Standing text, sent with every request or when matching files are involved."),
        new("Skill", "A procedure, loaded when a task matches its description or when you name it."),
        new("Custom agent", "A role: its own instructions and tool selection. Built-in roles such as Ask, Plan and Agent are examples."),
        new("Tool or tool server", "A capability that the model can request."),
        new("Rule or hook", "Code that the harness runs at a fixed point of the loop, whatever the model does."),
        new("Model", "It sets the quality, speed and cost of every request."),
        new("Included is not followed", "Instructions are always sent, and the model can still ignore them. Only rules and hooks run whatever the model does."),
        new("Who owns it", "The vendor, your organization, the project (files in the repository) or you. A plugin bundles several of these for sharing."),
        new("Which lever", "Choosing and configuring these parts is harness engineering. Someone who builds an agent writes the harness; someone who uses one configures it."),
    ],
    [
        new GuideCards(0, null, [
            new("Text", "What the model reads.", Tone: GuideTone.Harness, Label: "Guides"),
            new("Capabilities", "What the model can request.", Tone: GuideTone.Tool, Label: "Enables"),
            new("Rules", "What the harness checks and runs.", Tone: GuideTone.Accent, Label: "Enforces"),
            new("Model", "Which model does the work.", Tone: GuideTone.Model, Label: "Chooses"),
        ], 4),
        new GuideTable(1, "Levers", ["Lever", "Adds", "Applies", "Who triggers it"],
        [
            new(["Instructions", "Standing text", "Every request, or when matching files are involved", "The harness, always"], 1),
            new(["Skill", "A procedure", "When a task matches, or when you name it", "The model, or you"], 2),
            new(["Custom agent", "A role: instructions and a tool selection", "When you select it, or another agent delegates to it", "You, or an agent"], 3),
            new(["Tool or tool server", "A capability", "When the model calls it", "The model"], 4),
            new(["Rule or hook", "Code at a fixed point of the loop", "When that point is reached", "The harness, always"], 5),
            new(["Model", "Quality, speed and cost", "Every request", "You"], 6),
        ]),
        new GuideCards(7, "Included is not followed", [
            new("Instruction", "The model may still request a delete.", Tone: GuideTone.Harness, Code: "Do not delete files."),
            new("Rule", "The delete cannot run, whatever the model writes.", Tone: GuideTone.Accent,
                Code: "delete tool not offered,\nor a hook blocks it"),
        ], 2),
        new GuideCards(8, "Who owns it", [
            new("Vendor", "Built into the product."),
            new("Organization", "Policies for everyone."),
            new("Project", "Files in the repository, shared with the team."),
            new("You", "Personal settings and files.", Tone: GuideTone.User),
        ], 4),
        new GuideTable(9, "Which lever", ["If you need", "Use"],
        [
            new(["Something always true for the project", "Instructions"], 9),
            new(["A procedure needed only for some tasks", "A skill"], 9),
            new(["A recurring role with its own tools", "A custom agent"], 9),
            new(["Something the agent cannot do yet", "A tool or tool server"], 9),
            new(["Something that must never happen", "A rule or hook, not text"], 9),
        ]),
        new GuideNote(9, "Next: skills, and a configured agent with all of these parts.", ["skills", "anatomy-of-agent"]),
    ]);

    internal static GuideStory Skills { get; } = new("skills", "Skills",
    [
        new("The cost of always", "Every always-on instruction is paid for in every request and competes for the model's attention."),
        new("A skill is a folder", "A name, a one-line description and a body of instructions. It can also hold scripts, templates and examples."),
        new("Level 1: the description", "The harness lists each skill's name and description in the context. Nothing more."),
        new("Level 2: the body", "When a task matches a description, the model asks for the skill and the harness returns the body. You can also ask for a skill by name."),
        new("Level 3: other files", "The body points to them. The model reads or runs them with the agent's existing tools, only when the body says so."),
        new("The description decides", "If it does not say when to use the skill, the skill is not loaded. It is a prompt, like a tool description."),
        new("Guidance, not permission", "A skill adds no tools, and nothing enforces its steps. A script in a skill runs with the agent's access, so use skills you trust."),
        new("Instructions or skill", "Always true for the project: instructions. A procedure for one kind of task: a skill."),
    ],
    [
        new GuideBars(0, "Three tasks; only the first needs the procedure",
        [
            new("Instruction, task 1", [Rest, Procedure]),
            new("Instruction, task 2", [Rest, Procedure]),
            new("Instruction, task 3", [Rest, Procedure]),
            new("Skill, task 1", [Rest, Description, new("Skill body", 6, GuideTone.Harness)]),
            new("Skill, task 2", [Rest, Description]),
            new("Skill, task 3", [Rest, Description]),
        ]),
        new GuideCards(1, "A skill folder", [
            new("skills/review-code/", "", Tone: GuideTone.Tool,
                Code: "SKILL.md       name, description, body\nchecklist.md   read only if the body says so"),
        ], 1),
        new GuideCards(2, "Three levels", [
            new("Level 1: description", "", 2, GuideTone.Accent, Label: "In the context from the start",
                Code: "review-code: Review code and report\nbugs, risks and improvements."),
            new("Level 2: body", "", 3, GuideTone.Harness, Label: "Loaded when needed",
                Code: "ReadSkill(\"review-code\")\n→ steps 1 to 4"),
            new("Level 3: other files", "", 4, GuideTone.Tool, Label: "Read when the body says so",
                Code: "ReadFile(\"skills/review-code/\n  checklist.md\")"),
        ]),
        new GuideCards(5, "The description decides", [
            new("Loaded", "Says what it does and when to use it.", Tone: GuideTone.Accent,
                Code: "review-code: Review code for bugs\nand risks. Use when asked to\nreview or check code."),
            new("Not loaded", "The model cannot tell when it applies.", Tone: GuideTone.Warning, Code: "misc: Miscellaneous notes."),
        ], 2),
        new GuideCards(6, null, [
            new("Guidance, not permission", "A skill adds no tools and nothing enforces its steps. Bundled scripts run with the agent's access.",
                Tone: GuideTone.Warning),
        ], 1),
        new GuideTable(7, "Instructions or skill", ["", "Instructions", "Skill"],
        [
            new(["In the context", "Always", "Description always; body when needed"], 7),
            new(["Holds", "Standing facts and rules", "A procedure for one kind of task"], 7),
            new(["Loaded by", "The harness", "The model, or you by name"], 7),
        ]),
        new GuideNote(7, "This is load on demand, one of the four responses to a growing context.", ["context-window"]),
    ]);

    internal static GuideStory Products { get; } = new("agents-everywhere", "Same pattern, different products",
    [
        new("Different purposes", "Chat, coding, office and custom agents work on different tasks with different context. Choose one to compare."),
        new("The same parts", "Each is a harness with context, instructions, tools, memory and execution controls, and a model."),
        new("Four separate choices", "The model, the harness (the product), the role and where it runs. Changing one does not change the others."),
        new("Different names for the same levers", "Products name the same levers differently, and the names change. Check the product's current documentation."),
    ],
    [
        new GuideSlot(0),
        new GuideCards(1, "The same parts", [
            new("Harness", "", Tone: GuideTone.Harness, Code: "context · instructions · tools\nmemory · execution controls"),
            new("Model", "", Tone: GuideTone.Model, Code: "reads the context\nanswers or requests a tool"),
        ], 2),
        new GuideCards(2, "Four separate choices", [
            new("Model", "Which model does the work.", Tone: GuideTone.Model, Code: "a fast model\na reasoning model"),
            new("Harness", "Which software runs the loop.", Tone: GuideTone.Harness, Label: "The product", Code: "a coding app\na chat app"),
            new("Role", "Instructions and tools for one kind of job.", Tone: GuideTone.Accent, Code: "Ask · Plan · Agent\nyour own"),
            new("Where it runs", "Which machine, as whom.", Code: "your laptop\na cloud service", Lessons: ["where-to-run"], LessonsRevealAt: 2),
        ], 4),
        new GuideNote(2, "In the live flow, the Model, App and Agent selectors change the first three independently."),
        new GuideTable(3, "One product's names, checked 1 December 2026", ["This guide", "VS Code with GitHub Copilot"],
        [
            new(["Instructions", "Instructions, in files such as AGENTS.md"], 3),
            new(["Skill", "Skills (SKILL.md)"], 3),
            new(["Custom agent", "Custom agents"], 3),
            new(["Tool or tool server", "Tools and integrations, including MCP servers"], 3),
            new(["Rule or hook", "Hooks"], 3),
            new(["A bundle for sharing", "Plugins"], 3),
        ]),
        new GuideNote(3, "Other products use other names for the same levers. Their documentation says which name means which lever."),
    ]);

    internal static GuideStory EngineeringLayers { get; } = new("engineering-layers", "Prompt, context, harness, loop, graph",
    [
        new("Prompt", "The words of one instruction or message."),
        new("Context", "Everything the model sees in one request, and where it comes from."),
        new("Harness", "The software around the model: tools, checks, memory and customization."),
        new("Loop", "Repeating the agent's work, beyond one turn, until a check passes."),
        new("Graph", "Several steps or agents on a route, and who decides the path."),
        new("From symptom to layer", "Each layer wraps the ones inside it. Find the layer that fails before changing anything."),
    ],
    [
        new GuideRings(0, null,
        [
            new("Prompt engineering", "The words of one instruction.", 0, GuideTone.User, Lessons: ["prompts"]),
            new("Context engineering", "Everything the model sees.", 1, GuideTone.Accent, Lessons: ["inside-the-harness"], LessonsRevealAt: 1),
            new("Harness engineering", "Tools, checks, memory, customization.", 2, GuideTone.Harness, Lessons: ["customizing"], LessonsRevealAt: 2),
            new("Loop engineering", "Repeat until a check passes.", 3, GuideTone.Model, Lessons: ["long-running-work"], LessonsRevealAt: 3),
            new("Graph engineering", "Steps and agents on a route.", 4, GuideTone.Tool, Lessons: ["several-agents"], LessonsRevealAt: 4),
        ]),
        new GuideTable(5, "From symptom to layer", ["Symptom", "Layer"],
        [
            new(["It ignores a preference you stated", "Prompt"], 5),
            new(["It does not know something it needs", "Context"], 5),
            new(["It cannot do the task, repeats finished work, or you cannot see what it did", "Harness"], 5),
            new(["It stops early, never stops, or says it is done when it is not", "Loop"], 5),
            new(["One agent holds a long process and you cannot tell where it failed", "Graph"], 5),
        ]),
    ]);

    internal static GuideStory LongRunningWork { get; } = new("long-running-work", "Loop engineering: long-running work",
    [
        new("Recap: the agent loop", "Inside one turn, the agent goes round until the model answers or a limit stops it."),
        new("Plan first", "One role investigates and proposes a plan. After a person agrees, the plan and the conversation are handed to a role that can act."),
        new("Progress outside the context", "A task list or notes file keeps track. The context gets compacted; the file does not."),
        new("A loop around the agent", "Something starts the agent again, turn after turn, until a check passes or a limit is reached."),
        new("Who says done", "A test, a rule or a second agent. Not the agent that did the work. Designing this outer loop, its stop condition and its check is loop engineering."),
    ],
    [
        new GuideCards(0, null, [
            new("The agent loop", "", Tone: GuideTone.Model, Label: "Inside one turn",
                Code: "context → model → tools → context → … → answer", Lessons: ["agent-loop"]),
        ], 1),
        new GuidePath(1, "Plan, then act",
        [
            new("Plan", "", 1, GuideTone.Accent, Label: "Read-only role", Code: "investigate\npropose a plan"),
            new("Agree", "", 1, GuideTone.User, Label: "You", Code: "approve or change\nthe plan"),
            new("Act", "", 1, GuideTone.Harness, Label: "Role with write tools", Code: "carry out the plan,\nwith the conversation"),
        ]),
        new GuideCards(2, null, [
            new("progress.md", "", Tone: GuideTone.Tool, Label: "Outside the context",
                Code: "- [x] Read the code\n- [x] Add the due date field\n- [ ] Update the tests\n- [ ] Update the README"),
        ], 1),
        new GuideCycle(3, "The loop around the agent",
        [
            new("Start the agent", "", 3, GuideTone.Harness, Code: "task + progress file"),
            new("Agent works", "", 3, GuideTone.Model, Code: "one turn, many rounds"),
            new("Check", "", 4, GuideTone.Accent, Code: "tests pass?\nreviewer agrees?"),
            new("Not done yet", "", 3, GuideTone.Warning, Code: "update progress\nstart again"),
        ], "Stops when the check passes, or when a limit on turns, time or cost is reached."),
    ]);

    internal static GuideStory SeveralAgents { get; } = new("several-agents", "Graph engineering: several agents",
    [
        new("Steps as nodes", "A node can be code, a single model call, a tool or a whole agent."),
        new("Allowed paths", "Sequence, branch, parallel, join, back to an earlier step, or wait for a person's approval."),
        new("Who picks the route", "An orchestrating agent decides at run time, or you fix the route in advance. This is the workflow-or-agent choice one level up."),
        new("When to use which", "Steps unknown: one agent with a real stop condition. Process known: a fixed route. Make one agent work before adding more."),
        new("Not a knowledge graph", "This graph says what runs in what order, not what is known. Writing down the steps and the allowed paths is graph engineering."),
    ],
    [
        new GuidePath(0, "A route for a report",
        [
            new("Research", "", Tone: GuideTone.Model, Label: "Agent", Code: "search, read"),
            new("Write", "", Tone: GuideTone.Model, Label: "Model call", Code: "draft the report"),
            new("Review", "", Tone: GuideTone.Accent, Label: "Agent", Code: "check the facts"),
            new("Approve", "", Tone: GuideTone.User, Label: "You", Code: "yes or no"),
            new("Publish", "", Tone: GuideTone.Harness, Label: "Code", Code: "post to the wiki"),
        ], "Review can send the draft back to Write."),
        new GuideCards(1, "Allowed paths", [
            new("Sequence", "", Code: "A → B"),
            new("Branch", "", Code: "A → B or C"),
            new("Parallel and join", "", Code: "A → B and C → D"),
            new("Back", "", Code: "Review → Write"),
            new("Approval", "", Tone: GuideTone.User, Code: "→ you → Publish"),
        ], 5),
        new GuideCards(2, "Who picks the route", [
            new("An orchestrating agent", "Decides at run time which agent or tool comes next.", Tone: GuideTone.Model,
                Lessons: ["chat-workflow-agent"], LessonsRevealAt: 2),
            new("You, in advance", "Code fixes the route; agents work inside the steps.", Tone: GuideTone.Harness),
        ], 2),
        new GuideTable(3, "When to use which", ["Situation", "Use"],
        [
            new(["The steps are not known in advance", "One agent with a real stop condition"], 3),
            new(["The process is known and repeatable", "A fixed route"], 3),
            new(["One agent does not work yet", "Neither: fix that agent first"], 3),
        ]),
        new GuideCards(4, null, [
            new("Not a knowledge graph", "A knowledge graph stores facts and their relations. This graph orders work.", Tone: GuideTone.Warning),
        ], 1),
    ]);

    internal static GuideStory RunAndImprove { get; } = new("run-and-improve", "Run and improve",
    [
        new("The cycle", "Run a version on real or representative tasks, observe what happened, evaluate how well it worked, improve, and release the tested version."),
        new("A trace", "Every request, tool call and result of one run, in order. It shows what happened."),
        new("An evaluation", "Repeatable tasks with a check, each run several times, because results vary between runs."),
        new("Change one thing at a time", "The model, an instruction or a tool description. Then run the same evaluation again."),
        new("Cost is tokens times rounds", "A cheaper model that needs more rounds can cost more for the whole task."),
        new("From experiment to operated service", "Identity, state, reliability and release change as more people depend on the agent."),
    ],
    [
        new GuideCycle(0, null,
        [
            new("Run", "Invoke a version on real or representative tasks.", Tone: GuideTone.Harness),
            new("Observe", "Read traces, results and failures.", Tone: GuideTone.Model),
            new("Evaluate", "Check quality and safety against repeatable tests.", Tone: GuideTone.Tool),
            new("Improve", "Change one thing; test the next version.", Tone: GuideTone.Accent),
        ], "Release the tested version, then repeat. This cycle spans versions, not the rounds of one turn."),
        new GuideCards(1, null, [
            new("Trace", "What happened.", 1, GuideTone.Model,
                Code: "round 1  1,240 tokens → SearchWiki\nround 2  1,980 tokens → answer"),
            new("Evaluation", "How well it worked.", 2, GuideTone.Tool,
                Code: "10 tasks × 3 runs = 30 runs\n27 passed the check"),
        ], 2),
        new GuideCards(3, "Change one thing", [
            new("Model", "", Tone: GuideTone.Model, Code: "same tasks,\nanother model"),
            new("Instruction", "", Tone: GuideTone.Harness, Code: "one sentence\nchanged"),
            new("Tool description", "", Tone: GuideTone.Tool, Code: "a clearer description\nof the input"),
        ]),
        new GuideCards(4, "Cost of the whole task", [
            new("Model A", "", Tone: GuideTone.Model, Code: "2 rounds × 3,000 tokens\n= 6,000 tokens"),
            new("Model B, half the price per token", "This task costs about 1.5 times as much.", Tone: GuideTone.Warning,
                Code: "5 rounds × 3,500 tokens\n= 17,500 tokens"),
        ], 2),
        new GuideSlot(5, "From experiment to an operated service"),
    ]);

    private static GuideSegment Rest => new("Rest of the request", 6, GuideTone.Neutral);
    private static GuideSegment Procedure => new("Procedure", 6, GuideTone.Harness);
    private static GuideSegment Description => new("Skill description", 1, GuideTone.Accent);
}
