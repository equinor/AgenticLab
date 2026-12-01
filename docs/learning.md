# In-app learning (Learn panel + guided journey)

Agentic Lab has two learning surfaces: a contextual **Learn** panel on the
[Flow page](web-flow-page.md) at `/flow` and a standalone **Agent guide** at `/learn`.
The front page at `/` offers direct links to both experiences.

Both use **Agent = Harness + Model**. The harness manages context, instructions, tools, memory and
execution controls; the model reasons and chooses an answer or next step. A tool request is not
permission: the harness checks and executes permitted actions. **Harness** means the
agent-running software, not the whole agent or a particular machine. Memory is retained state;
context is the input selected for a model request.

## In-app learning content (Learn panel)

Enable **Learn** in the Flow header to show contextual info buttons and the right-hand topic panel.
It starts off. Choose a topic from the index or an info button in the diagram; **All topics** returns
to the index. Topics cover core concepts and products, including concepts without a diagram node.
For example, Client appears in the index but not in the host anatomy because it sits outside the host.

Opening a concept enables Learn and expands its dock. The dock can be resized or collapsed;
turning Learn off hides it and clears the selected topic. It is independent of the read-only
**Details** dock, so both can remain open. Product info beside the App selector comes from the
enabled example's metadata; Default has no product topic. The info button beside the **Model**
selector opens **Choosing a model** (`model-choice`): why models differ in tool calling (deciding when
to call, argument accuracy, parallel calls, planning, reasoning cost), why extra round-trips compound
cost, and how to compare models fairly with the per-answer figures. The **Model (LLM)** topic links to it.

## Guided agent learning

Open **Agent guide** from Home or Flow in the same tab; **Live flow** opens `/flow` in that tab.
The header's product mark returns Home. From Discovery, the guide opens in a new tab.
Both Home and the guide work without AiService or model credentials:

```sh
dotnet run --project src/AgenticLab.Web
```

Choose **Agent guide** at the printed Web URL, or visit `/learn` directly. Lessons are local explanations, not live telemetry or
deployment/security maps. Their controls make no model, tool, discovery, scheduling or deployment
calls. Live-flow links navigate without sending a prompt. For Discovery, use the
[Flow overlay or standalone page](protocols.md#discovery-visualization-mcp--a2a); Learn has no
Discovery entry.

## Agent guide

The guide explains how agents work before readers learn a particular product. It is presented live
in talks and workshops, so each lesson also works as a slide. It has **25 lessons in eight
chapters**, built outward from what a model can and cannot do: one model call, one turn, what the
model sees, what the agent can reach, how it is customized, larger systems, and where it runs.
Each lesson answers the question the previous one leaves open, and introduces one idea.

Bookmark any lesson with `/learn?stage=<id>`; reload and browser Back/Forward preserve navigation.
Unknown IDs fall back to the first lesson. The retired `agent-landscape` ID opens
**5.3 Same pattern, different products**, which absorbed it. The hidden `map-to-foundry` definition
was removed; its ID now falls back like any unknown ID.

A dot in the navigation marks the **short tour**: 13 lessons that can be presented on their own.
The lesson eyebrow repeats it (for example "Stage 2.1 · Short tour"). It is a marker, not a mode:
Previous/Next still visit every lesson.

| Number | Lesson | ID | Focus | Short tour |
| --- | --- | --- | --- | --- |
| 1 | Intro | `why-agents` | A chat application, the model behind it, its limits, web search, and the harness. | Yes |
| 1.1 | What a model can and cannot do | `model-limits` | Text in and out, no actions, training cut-off, no memory, a finite window, predictions; each limit links to the lesson that handles it. | Yes |
| 1.2 | Prompts | `prompts` | Instructions and message, saying and showing what you want, standing or one-off, what wording cannot do. | |
| 2 | Agent | `model-to-agent` | Agent = Harness + Model, with each part's responsibilities. | Yes |
| 2.1 | Tool calls | `tool-calling` | A tool description, an answer from training, a tool call as text, the harness running it, tools that read or act. | Yes |
| 2.2 | The agent loop | `agent-loop` | Turns and rounds, the eight-step loop, an optional run example, what the rounds are for. | Yes |
| 2.3 | Checks, approvals and limits | `checks-and-limits` | Offered, allowed, succeeded; before, during and after a run; six outcomes of one file read. | Yes |
| 2.4 | Chat app, workflow or agent? | `chat-workflow-agent` | Who decides the next step: nobody, your code or the model. | Yes |
| 3 | Context | `inside-the-harness` | The five parts of one model request, sent again and growing every round. | Yes |
| 3.1 | Where context comes from | `context-sources` | The product, you, the harness, the model through tools; pushed or pulled; finding the right piece. | |
| 3.2 | The context window | `context-window` | Growth per round, select, compress, load on demand, isolate, compaction, caching. | |
| 3.3 | Memory | `memory` | History, a new conversation, the outside world, saved notes, instruction files, lifetimes. | |
| 4 | Tools and connections | `wider-ecosystem` | Built-in tools, a computer, tool servers, other agents, the person, a place and identity. | Yes |
| 4.1 | Tool servers (MCP) | `mcp-servers` | The wiring problem, server and client, discover, offer, call, context cost, third-party text. | |
| 4.2 | Other agents | `delegation` | Delegation as a tool call, task in and result out, sub-agents and remote agents (A2A), why and at what cost. | |
| 5 | Customizing an agent | `customizing` | Text, capabilities, rules and model; six levers; included is not followed; owners; which lever. | Yes |
| 5.1 | Skills | `skills` | The cost of always-on text, the folder, three loading levels, the description decides, guidance not permission. | |
| 5.2 | Anatomy of an agent | `anatomy-of-agent` | A configured agent; moved here unchanged from chapter 2 as the summary of customization. | Yes |
| 5.3 | Same pattern, different products | `agents-everywhere` | Purposes, the shared parts, four separate choices, one product's names for the levers. | |
| 6 | Prompt, context, harness, loop, graph | `engineering-layers` | Five nested engineering layers with their home lessons, and a symptom-to-layer table. | |
| 6.1 | Loop engineering: long-running work | `long-running-work` | Plan first, progress outside the context, a loop around the agent, an independent check. | |
| 6.2 | Graph engineering: several agents | `several-agents` | Nodes and allowed paths, who picks the route, when to use which, not a knowledge graph. | |
| 7 | Where agents run | `where-to-run` | Client, harness and model service; what leaves your machine; four operating models; identity; triggers; supervision. | Yes |
| 7.1 | Run and improve | `run-and-improve` | Run, observe, evaluate, improve; traces and evaluations; cost per task; from experiment to operated service. | |
| 8 | Security/AppSec | `what-can-go-wrong` | Injected content, exfiltration, poisoned tool descriptions, hidden text in images, dangerous commands. Unchanged apart from its number. | Yes |

Main text is product-neutral. Products appear only as labelled, dated illustrations. The guide uses
**turn** for one user message and everything until the answer or a stop, and **round** for one model
call and the tool calls it requested. Each harness responsibility has a lesson: context (3),
instructions (1.2, 5), tools (2.1, 4), memory (3.3) and execution controls (2.3). The five
engineering terms each have a home lesson: prompt (1.2), context (3), harness (5), loop (6.1) and
graph (6.2); lesson 6 maps them together.

### Try it in live flow

Most lessons end with **Try it in live flow**: one or two exercises, each with a link, a task, what
to look for and what it needs. A link opens `/flow` in a new tab through a
[deep link](web-flow-page.md#deep-links): the Default app, an agent, the technical view, optional run
options and a pre-filled message. It never sends; the reader presses Send. Exercises use only
existing agents and link options; anything else, such as a View option or a second message, is part
of the task.

| Lesson | Agent | Message or action | What it shows |
| --- | --- | --- | --- |
| 1.1 | ChatAgent | "What time is it now?" | The model alone cannot know. |
| 1.2 | ChatAgent | Two prompts about Oslo | Wording changes the answer. |
| 2.1 | WikiAssistant | "Who is the king of Norway?", tools off, then on with a before-tool breakpoint | An answer from training versus a tool call that the harness runs. |
| 2.2 | WikiAssistant | The same question in Manual mode | The rounds of one turn. |
| 2.3 | WikiAssistant | Stop at the before-tool breakpoint | The tool never runs. |
| 2.4 | WikiAssistant | "Hi!", then the king question | The model decides whether to search. |
| 3 | WikiAssistant | The king question with the harness expanded | Round 2 resends round 1 plus the tool call and result. |
| 3.1 | Ask | The workspace reply rule, instruction on and off | The same fact pushed by the harness or pulled by the model. |
| 3.2 | WikiAssistant | Oslo and Bergen, then a follow-up, with Prompt signature | The request grows. |
| 3.3 | ChatAgent | "My name is Ada.", then a new conversation | History is resent; a new conversation starts empty. |
| 4 | WikiAssistant, TimeKeeper, Orchestrator, Ask; Plan | Compare tools; a plan request | What each agent can reach; the person as a step. |
| 4.1 | TimeKeeper | "What time is it now?" | The question from 1.1 answered by an MCP tool. |
| 4.2 | Orchestrator | Research question plus a calculation | Delegation over A2A. |
| 5 | Ask; Ask and Plan | Instruction on and off; one request to both roles | Text guides; roles differ in instructions and tools. |
| 5.1 | Codex (local workspace agent) | "Use the review-code skill to review src/todo.py." | Description first, body through `ReadSkill`. |
| 5.3 | WikiAssistant | Change Model, Agent or App one at a time | Four separate choices. |
| 6.1 | Plan | A plan for due dates | Plan before acting. |
| 6.2 | Orchestrator | Poem plus a calculation | The model picks the route. |
| 7 | ChatAgent and Ask | Environment & risk | Where each agent reaches. |
| 7.1 | WikiAssistant | Read a trace; two models | Execution as a trace; comparing models. |

Exercises that need a workspace say so; the shared read-only instance uses the sample workspace,
which offers no agent that loads skills. Intro, Agent, Anatomy and lesson 6 have no exercise.
Security keeps its single **Show in live flow** link to the Security Lab.

### Navigation and reveals

Chapter navigation and lesson reveals are separate. **Previous/Next**, **Show complete diagram**
and **Restart** control the current lesson. There is no autoplay. Chapter changes through links,
browser history or reloads reset progress; opening a related concept preserves it. Restart preserves
selections such as a chosen purpose or outcome.

**Left/Right arrow keys** combine reveal and lesson navigation. Right advances one reveal; after the
last reveal it opens the next lesson at its first reveal. Left goes back one reveal; from the first
reveal it opens the previous lesson at its final reveal. Both directions visit all 25 lessons,
including subtopics. Agent and Security have no reveal controls and take one key press to leave.
The journey does not wrap. Lesson URLs change only when crossing a lesson boundary; reveal progress
is not saved in the URL.

The shortcuts work while reading or focusing ordinary buttons and links. Editable fields, selectors
and other controls with their own arrow-key behavior keep their native keys, as do modified arrows
such as Alt+Left/Right. Held-key repeats do not advance the guide. Stage changes focus the lesson
heading; hiding a focused reveal restores that focus.

The lesson and navigation scroll independently; navigation becomes a horizontal strip on narrow
screens. Reveal controls stay visible while scrolling. Unrevealed content is excluded from focus and
assistive technology; reduced motion disables effects, not manual progression. The guide reuses the
[Blazor design system](design-system.md) and makes no model, tool, discovery or deployment calls.

### Lessons

**Intro** has five reveals: **A chat application**, **Behind it: a model**, **The model has limits**,
**So applications give it something to use** and **From chat to agent**. Each has a static diagram:
User and Chat application; then the LLM; the LLM again, described as text in and text out; ChatGPT
with web search; and finally a **Harness** inside the application that contains web search, with the
user and LLM outside. Its takeaway reads: **Together, the harness and the model form the agent.**
These are simplified illustrations, not live integrations or a particular search provider.

**Data-driven lessons.** Eighteen lessons are drawn by one component from stories in
[GuideStories](../src/AgenticLab.Web/Learning/GuideStories.cs). Each reveal shows a title and one or
two sentences and adds to a figure made of a few block kinds: cards, a hub with items around a
centre, tables whose rows appear one by one, nested rings, stacked size bars, paths, a four-step
cycle and short notes. The newest item is outlined. Lesson chips link to the lesson that teaches a
term; 1.1 adds them in its last reveal to map each model limit to its lesson. Three lessons place
interactive content in the figure: 2.3 a worked example of one file read with six outcomes
(succeeds, denied, missing, cancelled, limit, no tool needed), 5.3 a purpose picker (Chat, Coding,
Office, Custom), and 7.1 a readiness picker (try, share, operate).

**Tool calls** has five steps on "Who is the king of Norway?": the harness describes `SearchWiki`;
the model answers from training; the model returns `SearchWiki(query: "King of Norway")` as text;
the harness runs the Wikipedia tool and keeps the result for the next request; tools that read and
tools that act. A collapsed worked example shows one call request by request, including the JSON
of both model requests.

**The agent loop** keeps its four nodes and eight generic steps. It defines turn and round first.
**Show example** adds what each step looks like in a real WikiAssistant run, kept apart from the
generic text. The last step adds **What the rounds are for**: gather, act, check, then you review.

**Context** builds one model request in request order (instructions, tool descriptions,
conversation history, task, tool results) and ends with three bars: each round sends the previous
request again plus the new tool call and result.

**Same pattern, different products** keeps the purpose picker and shared parts, adds four separate
choices (model, harness, role, where it runs) and one product's names for the levers, checked on
1 December 2026 against the VS Code documentation. Other products' names are not listed.

**Prompt, context, harness, loop, graph** draws five nested rings, innermost first, each linking to
its home lesson, followed by a table from symptom to layer.

**Where agents run** has six reveals: three parts in three places, what leaves your machine, four
operating models (with a collapsed list of vendors and stacks), as whom, started by what (the
guide's only trigger selector), and watched or not.

### Illustrative configurations

**Anatomy** defaults to the Chat configuration. It builds up standing
instruction text, registered tools, role instructions, selected tools, model choice, execution
controls, task and custom instructions, then optional skill-description and skill-body reveals.
Each reveal adds one node; tools, model and controls have separate steps.
Cards keep fixed grid positions: the system prompt sits beside the registered tools, followed by
role instructions, selected tools and a **Settings** card whose execution controls are revealed as
their own step. Unrevealed cards take no layout space. The full system-prompt text and the model-selection
considerations are shown inline. **Chat / Office / Coding / Custom** tabs change the
example, not the selected backend agent.
Reading a skill supplies instruction text, not permission or an executed workflow.
Neither model choice, persona, instructions nor skills grant permissions.

- Office contrasts a meeting assistant's confirmed communications with a read-only document reviewer.
- Coding offers Ask, Plan, Implement and Review. Only Implement includes writes and terminal use,
  with approval or allowlisting, resource limits and no production access.
- Chat researches questions; Custom reads equipment telemetry and manuals without controlling equipment.

Changing purpose selects its first mode without restarting reveals. Restart keeps the selection;
reentering Anatomy restores Chat. These are original teaching examples, not vendor prompts,
product replicas or claims about native connectors and enforcement. Anatomy moved from 2.4 to 5.2
with its content, component, state and styles unchanged.

**Hosting** separates the harness, model service, tools/data access and operational ownership.
Operating model and trigger selections are independent of each other and of reveal progress.
Restart keeps selections; chapter reentry resets them. A local harness can use a remote model, and
moving to cloud does not guarantee portability or tool access. The readiness levels moved to
**Run and improve**.

The expandable **Vendors and stacks** list links to official sources and distinguishes frameworks,
products and managed runtimes. Offerings can span categories. Sources were checked on
1 December 2026, except the OpenAI and Anthropic entries, last checked on 17 September 2026.
Preview, licensing and access caveats do not guarantee organizational availability.

## Authoring and verification

Each topic lives in [Concepts](../src/AgenticLab.Web/Concepts) as a `Concepts/<id>` folder containing:

```text
meta.json   { "title", "summary", "category", "links": [{ "label", "url" }] }
body.md     Markdown explanation
```

[ConceptCatalog](../src/AgenticLab.Web/Services/ConceptCatalog.cs) loads topics at startup and renders
Markdown with Markdig. Edit the files and restart Web. Categories are `core` and `product`; adding
a topic makes it available in the index, with an optional contextual `OpenConcept("<id>")` action.
Preserve existing concept IDs such as `harness` and `llm` and the stage IDs above.

Follow the [authoring rules](../src/AgenticLab.Web/Concepts/AUTHORING.md): summaries and general
explanations are product-agnostic. Summaries usually use one or two sentences, retaining concrete
examples and useful distinctions; longer explanations belong in the body and linked sources.
**Token** has its own vocabulary entry alongside **Tokenization & inference**.
Put Agentic Lab-specific details in one trailing
`In this application (Agentic Lab)` section. Product topics are the exception.

[AgentLearningJourney](../src/AgenticLab.Web/Learning/AgentLearningJourney.cs) owns lessons, their
order and hierarchy, related topics, the short tour and the live-flow exercises.
[GuideStories](../src/AgenticLab.Web/Learning/GuideStories.cs) and
[GuideStories.Systems](../src/AgenticLab.Web/Learning/GuideStories.Systems.cs) hold the data-driven
lessons, described by the block types in [GuideStory](../src/AgenticLab.Web/Learning/GuideStory.cs) and
drawn by [GuideLesson](../src/AgenticLab.Web/Components/Pages/LearningParts/GuideLesson.razor). Seven
lessons keep their own components: Intro (inline in `Learn.razor`), Agent and Anatomy
([FoundationLesson](../src/AgenticLab.Web/Components/Pages/LearningParts/FoundationLesson.razor) with
[FoundationStory](../src/AgenticLab.Web/Learning/FoundationStory.cs)), Tool calls
([ToolCallingLesson](../src/AgenticLab.Web/Components/Pages/LearningParts/ToolCallingLesson.razor) with
[ToolCallingStory](../src/AgenticLab.Web/Learning/ToolCallingStory.cs)), the agent loop
([AgentTurnLesson](../src/AgenticLab.Web/Components/Pages/LearningParts/AgentTurnLesson.razor) with
[AgentTurnStory](../src/AgenticLab.Web/Learning/AgentTurnStory.cs), which also holds the file-read
outcomes), Where agents run
([HostingLesson](../src/AgenticLab.Web/Components/Pages/LearningParts/HostingLesson.razor) with
[HostingStory](../src/AgenticLab.Web/Learning/HostingStory.cs)) and Security (inline). Keep
source-review dates aligned with the curated hosting list when rechecking it.

To add a data-driven lesson, add its stage to `AgentLearningJourney` and its story to `GuideStories`
(including the `All` list), in the same order. Tests require every reveal to add something to the
figure, every lesson link to resolve, and figures to keep drawable shapes.

Tests cover lesson URLs, order, hierarchy, numbering, the short tour, exercises, story structure,
reveal/reset behavior and topic references:

```sh
dotnet test tests/AgenticLab.Web.Tests/AgenticLab.Web.Tests.csproj
```

For backend-free desktop interaction and screenshot checks, run
`node tools/web-smoke.mjs --learn-only` against the standalone Web URL using the temporary
Playwright setup in [tools/README.md](../tools/README.md). It walks every lesson and reveal with the
keyboard and checks the Agent, Anatomy, tool-call and loop lessons without model or tool calls.
Browser checks remain deferred during fast Learn iteration.
