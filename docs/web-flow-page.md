# Web flow page (live agent run visualization)

Agentic Lab's Blazor workspace shows a conversation beside its live agent execution. Open the
**web** resource from the Aspire dashboard after [local setup](../README.md#run-locally), then choose
**Live flow**, or open `/flow` directly.
Captures show requests, responses and tool activity, not the model's private reasoning.
Live runs can send data to external services and incur model charges; use trusted inputs and
read the [security policy](../SECURITY.md).

## Front page and navigation

The [Home page](../src/AgenticLab.Web/Components/Pages/Home.razor) at `/` gives equal prominence to
**Live flow** (`/flow`) and **Agent guide** (`/learn`). Both links open in the same tab; wide layouts
place them side by side and narrow layouts stack them. The product mark in the shared header returns
Home, while the existing Flow and Guide links still connect those pages directly.

Home is static server-rendered content with local icons and fonts. It does not load catalogues,
start an interactive server circuit, write preferences or call models. It always shows both choices,
without a remembered destination or automatic redirect. A permanent purpose statement above the
destinations explains what Agentic Lab is for, independently of the rotating messages. The guide's
`/learn?stage=<id>` bookmarks are unchanged. Live execution still requires the configured AI service.

Below the destinations, three short messages introduce why agents matter, what an agent is and
why Agentic Lab exists. This copy belongs to Home, not the learning journey. A local browser-only
enhancement repeats the messages every seven seconds with a short fade, a position counter and
Pause/Play, Previous and Next controls in matching visual and tab order. The tallest message reserves the space, keeping the links
and controls steady as the text changes.

Manual navigation or focusing a control pauses rotation until Play is explicitly selected. Hover
and a hidden browser tab temporarily suspend it. Reduced motion disables default autoplay and
transitions; visitors can still browse manually or explicitly start timed changes. Inactive messages
are excluded from assistive technology, and automatic changes do not trigger live announcements.
While rotation is paused, the message panels use a polite live region for manual navigation;
resuming rotation turns announcements off. The position counter stays quiet to avoid duplication.
Without JavaScript, all three messages form a readable list with the inactive controls hidden.
Leaving Home clears the enhancement's timers and listeners. The guide itself remains manually paced.

## Live flow visualization

### Conversation and Settings

Choose **App** and **Agent** above the workspace, then send a message from **Conversation**.
The app (host) selects a representative prompt and available modes; the backend remains the startup-selected
[Azure OpenAI, OpenAI or Gemini provider](agents.md#model-providers). Host selection never changes keys.
Default is always available. Other hosts require enabled [example modules](examples.md#default-startup).
Unavailable saved hosts fall back to Default. Selectors are locked during a run.

Changing Host starts a new conversation, clears the transcript and captures, and selects that host's
default agent. The draft, workspace and view preferences survive. Changing only Agent, reselecting
the current host or restoring it at startup does not reset chat. If server cleanup fails, Blazor
reports it but keeps the new local conversation ID.

**Model** lists the [selectable models](agents.md#selectable-models) from `GET /models`, preselecting
the service default or the choice saved under `agenticlab-model`. The choice is sent with every
following message until changed. Changing it keeps the conversation, so different models can answer
in turn. Each answer is labelled with the model that produced it, plus its duration, model time
(excluding tools and stepping pauses, so it stays comparable in Manual mode), tokens (when the
provider reports them) and tool calls from the `final` event; hover for the full breakdown. Each
LLM response step also shows that round-trip's model time. Scripted agents (the Security Lab) show
their own model and lock the selector. The Model node, the anatomy Model line and Details > Settings
show the model the next run uses; Settings also lists the agent's **Declared model** and, for the
displayed exchange, the **Captured model** its request was sent to, which later selector changes
do not alter. Without `GET /models` (an older
service) the selector is hidden and runs keep each agent's model.

**Settings** contains tool toggles, breakpoints, workspace paths, skills and custom instructions.
Skills default on; instructions are opt-in. Workspace features appear for agents that support them;
see the [workspace guide](workspace.md). When the service runs the
[read-only sample mode](workspace.md#read-only-sample-mode), Settings shows the sample's name instead
of a path input and folder picker, and workspace agents can run without a path. Switching tabs preserves the chat log and draft.
**New conversation** is in the panel header and is disabled during a run. A waiting
[agent question](agents.md#asking-the-user-a-question-human-in-the-loop) gets its own answer input
near the composer. Current and earlier agent replies render Markdown headings, emphasis, lists,
inline and fenced code, tables and links. User messages, errors and status notes remain escaped text.
Replies are untrusted: raw HTML is shown literally; only absolute `http`, `https` and `mailto` links
are clickable and open separately with `noopener noreferrer`. Other link targets retain their labels
without navigation. Images become alt text and never load, including relative and data images.
Code blocks and wide tables scroll within the reply rather than widening the conversation.

The current stream delivers reply text in its `final` event. The same renderer also accepts partial
Markdown snapshots safely, without changing the stream protocol, run controls or scroll-following
behavior. Rendering is cached only for the component's latest text, not stored in conversation state.

When the service sets an [input limit](agents.md#input-limits), the composer and answer input stop at
it, a counter shows the characters used, and Send stays disabled over the limit. Every page shows the
"Data notice" banner below the header: Agentic Lab is educational, and only Open information may be
entered.

An empty conversation lists the selected agent's `suggestedPrompts` from `GET /agents` under **Try
asking** while the composer is empty. Clicking one replaces the draft and hides the list; nothing is
sent until the user presses Send. Agents without suggestions show only "No messages yet."

### Deep links

`/flow` accepts query parameters that prepare the page for one load. Everything is optional and
unknown values are ignored; the prompt is pre-filled, never sent. A deep link describes the whole
starting state, so it replaces the stored host preference for that load without overwriting it.

| Parameter | Values | Effect |
|-----------|--------|--------|
| `host` | catalogue key or legacy alias, e.g. `chatgpt` | Selects the App and its default agent. Not saved to `agenticlab-vendor`. |
| `agent` | an agent name offered by the selected host | Selects the Agent (resets per-agent toggles). |
| `view` | `basic` \| `technical` | Applies the diagram preset. |
| `harness` | `1` | Expands the harness anatomy (makes the view Custom). |
| `mode` | `auto` \| `manual` | Sets the stepping mode. |
| `breakpoints` | comma-separated kinds: `before-model`, `after-model`, `before-tool`, `after-tool` | Enables those breakpoints. |
| `tools` | comma-separated tool names; a leading `-` disables | Toggles the selected agent's tools for the run. |
| `prompt` | text | Pre-fills the composer, truncated to the service's input limit. |

Order of application is host, agent, view, run options, prompt, after both catalogues load.
`FlowDeepLink` in [Flow/FlowDeepLink.cs](../src/AgenticLab.Web/Flow/FlowDeepLink.cs) builds (`Href`),
parses and applies links; the [agent guide](learning.md#agent-guide) uses it for **Show in live flow**.
There is no workspace-path parameter.

### Run controls

The toolbar above live flow owns **Auto / Manual**, delay, Pause/Resume, Next and Stop. Auto advances
with a server-side delay; Manual waits for Next. This controls backend execution, not just animation.
At a breakpoint, Continue resumes Auto and Next releases the boundary in Manual. Unavailable actions
stay visible but disabled; the holding reason and control errors appear below the toolbar.

**Execution** beneath the diagram inspects captured stages without rerunning them. See
[Execution and breakpoints](execution-explorer.md) for control semantics, replay and retention.

### View options

The diagram separates **Harness** from **Model**: the harness manages execution; the model chooses
an answer or a tool request. **Agent** encloses both, while User is outside. Separate arrows show
requests and responses, and the loop counter counts model round-trips. Technical labels add
implementation details; branded model labels marked **simulated** are not vendor integrations.
See [model configuration](agents.md#per-agent-models) for declared versus execution deployments.

**Basic / Technical** apply complete display presets. **Custom** means the current options match
neither preset; it is not a third preset. **View options** exposes every option under all presets,
stays open while changing them, and closes on Escape or an outside click.

| Display option | Basic (initial) | Technical |
|---|---|---|
| Model and its arrows | Off | On |
| Loop counter | Off | On |
| Technical labels | Off | On |
| Tools | Off | On |
| Skills, MCP servers, A2A agents | Off | Off |
| Environment & risk, Agent / Harness boundaries | Off | Off |
| Expand harness, Prompt signature, Inference, Embeddings, Neural network | Off | Off |

Display changes never enable tools, filter captures, reset history or move the replay cursor.
Options last for the page lifetime. Reapplying a preset resets its options but preserves panel
interactions such as a pinned token. Hiding Model disables the loop-counter control without losing
its preference; teaching panels can stay visible independently.

**Tools** shows tool details and the active resource below the main row. **Skills**, **MCP servers**
and **A2A agents** independently show supported catalogues; the latter also shows
[remote agent flows](protocols.md#remote-a2a-agents). Skills appear before a run and highlight when
loaded through `ReadSkill`. Tool activity grows downward without recentering the main nodes.

### Inspect the harness

Enable **Expand harness** to see the anatomy: application guidance, agent persona, configured
tools/settings and user context. Contributor colours distinguish application (red), agent (yellow)
and user (green), independently of branding. Click a section heading to open its read-only **Details**.
Compact hosts show plain labels; collapsing the anatomy leaves an open Details selection intact.

[![Expanded harness anatomy with the configured system prompt open in the Details dock.](images/04-host-inspector.png)](images/04-host-inspector.png)

Captured locally on 2026-09-22; this image retains the former **Agentic AI** branding. The product
is **Agentic Lab**. Gray masks cover deployment identifiers. The ChatGPT-labelled host is an Azure
OpenAI-backed demo, not the ChatGPT product. Select the image for full size.

Details shows the selected section, not the whole request:

- **System prompt** is host guidance; **Agent persona** uses captured text or the agent description.
- **Settings** shows the declared model, not an inferred provider or execution controls. Force-default
  configuration can make the executing model differ from this label. **Tools** uses captured definitions
  when available, otherwise configured names. Skills/instructions show catalogue text and enablement.
- **User prompt** is the submitted message, never the draft. **Context** is captured conversation content.
- An **A2A agent** shows its description, protocol, delegation status and captured request/result.
  Remote system prompts, model settings and tools are unavailable through discovery.

Captured configuration must match the exchange's agent, host and workspace. Replay uses only data
available through the selected stage; missing or malformed captures are marked unavailable.
User prompt and Context retain their exchange provenance after configuration changes. Late catalogue
responses cannot replace newer selections. Details holds no separate capture archive.

Details and Learn have independent widths, scrolling and collapse controls and can stay open together.
Changing host, agent or workspace keeps the selected host section while updating its contents.
Selecting another section replaces it; closing Details clears its selection. A2A inspection requires
the expanded anatomy and does not select or invoke the remote agent. Inspection changes no draft,
execution option or replay cursor and triggers no extra file reads, model calls or discovery runs.
Close/Escape restores focus to the invoking heading, or View options if the anatomy was collapsed.

### Context and Prompt signature

**Context** previews user messages, tool results and replies, with retained earlier exchanges shown
separately. Its character estimate agrees with **Prompt signature**, which groups System, User,
Assistant and Tool result content. The calculation includes captured replies but excludes the static
tool catalogue and JSON structure; persona and tool-definition sizes have separate anatomy badges.

Prompt signature has three views:

- **Timeline** (default) shows one stacked column per retained model response.
  A numbered speech bubble under the first call of each exchange marks a user prompt. Hover or
  focus it for a short message preview. Follow-up calls have no bubble. Numbers match Execution,
  even after older exchanges expire. The prompt count covers retained exchanges with a response.
  Output sits above cached and uncached input (striped input when cache usage is unknown).
  The right axis shows cumulative estimated USD or, optionally, cumulative tokens, counting repeated
  context on every call. Both axes round up independently to five evenly spaced intervals.
  The cost view reserves extra space above the token bars and marks the latest cumulative USD
  estimate and periodic milestones. Only labels are rounded; totals and call details use the original
  values. Missing usage leaves a selectable `n/a` slot and suppresses the line;
  totals count only reported calls. Selecting a column highlights it and opens Execution at that
  response without hiding later columns or changing the totals. **Follow live** clears the pin.
  Hover or focus a column for the agent, model, UTC start, token split, estimated call and cumulative
  costs, time since the previous start and active model time. Escape dismisses the card.
  The aligned lower strip compares start-to-start gaps on a `log(1 + seconds)` scale relative to the
  longest retained gap. This includes tool execution, stepping and time between messages. The first
  call, missing and backwards timestamps have no bar. Gaps do not prove a cache expiry.
- **Comparison** compares the last captured request of adjacent conversation exchanges, not adjacent
  model round-trips. **Match** measures their identical prefix, not actual provider cache usage.
- **Delta** shows reused versus added character counts per exchange. This size-based growth split
  is separate from the prefix-match score.

In Comparison and Delta each exchange's character total has provider-reported tokens beneath it, as
`<input> in · <output> out tokens`; the tooltip gives the exact counts, their sum and what they cover.

- **Delivered exchange**: the sum over all its model calls, marked `· N calls` when there is more than
  one. This is the same total as the token count on the reply in the conversation. Every call sends the
  context so far again, so the input sum counts it once per call. Live shows this once the answer is
  delivered, as do the Delivery stage in replay and every earlier exchange.
- **Model turn**: while the run is in progress, or with the replay cursor on a stage of a model turn,
  the row shows that one call, marked `· turn N`, once the call has responded.

Categories stay in characters: providers report tokens per request, not per message. Input counts
cover whole requests, so they also include the tool catalogue and message framing that the character
total leaves out. These are reported counts, never an estimate from the characters. A reported zero is
shown; when the provider reports no usage, or only one of the two counts, the row keeps its character
total alone, as with scripted agents. A delivered exchange shows no sum if any of its calls lacks usage.

When the provider also reports cache usage, the input count names its cached part:
`<input> in (<cached> cached) · <output> out tokens`. This is the measured counterpart to **Match**,
and the two can disagree. Match compares text against the previous exchange; the cached count is what
the provider reused from any earlier request, including the previous model call of the same exchange.
Providers also cache only prompts above a minimum size (1,024 tokens for OpenAI models), so a short
prompt with a high match still reports `0 cached`. A delivered exchange sums the cached counts too.

Context, Comparison and Delta follow the replay cursor. Before an exchange's first captured request,
its size/signature is unavailable; later results do not appear early. **Live** restores the current
run. See [replay behavior and retention](execution-explorer.md#execution-panel).

#### Estimated cost

Web's [appsettings.json](../src/AgenticLab.Web/appsettings.json) sets illustrative `TokenPricing`
rates in USD per million tokens, not provider invoices. Set `TokenPricing:Models:<captured model id>`
with `Input`, `CachedInput` and `Output` for each deployment (see `gpt-4o`). Use the ID recorded on
the request, not the display name. Missing or unlisted IDs use `TokenPricing:Default` ($2, $0.50,
$8 respectively without configuration). Restart Web after editing. Rates must be non-negative.

For each call, multiply uncached input, cached input and output by their respective rates, add and
divide by one million. Unknown cache splits use regular input pricing. The breakdown, line and
totals cover retained calls only, not evicted history, remote agents' separate usage or other fees.

**Where the money went** shows each category's estimated USD and share, plus averages over
calls with usage. **Why the cache was written** explains the limit of the available data: providers
report cache reads, not writes or expiry reasons. Instead the panel splits known uncached input
cost into **Start** (first retained call), **Growth** (positive input increase from the previous
call with the same model ID, capped at uncached tokens), and **Other** (the remainder, including
model changes or missing prior usage). Unknown cache splits are excluded from this second panel.

### Model simulations

These optional panels are teaching aids, **not captured model internals**:

- **Inference** illustrates tokenization and answer generation, with an approximate character-based
  token count and fabricated candidate probabilities.
- **Embeddings** shows deterministic fake vectors and a two-dimensional map, not semantic embeddings
  returned by the configured model service.
- **Neural network** illustrates a forward pass and token choice, not the model's weights or architecture.

Tokenization and simulated embeddings are computed lazily when their views are requested, not as
part of every ordinary chat, context or execution update. Their caches refresh with captured state.

Click a prompt token, vector row or map point to pin it across panels; click again to unpin.
The network uses the same fabricated input. These interactions make no backend calls. Unlike Context
and Prompt signature, these panels stay on the live run during replay. Reduced motion suppresses
visual effects without changing execution pacing.

### Discovery and Learn

**Discovery** opens a modal without replacing the conversation, draft or execution history. Opening
it reads the last snapshot; re-discovery is explicit and disabled while the parent chat runs.
Closing cancels only Discovery's stream and restores focus. See the [protocol guide](protocols.md).

**Learn** opens the contextual topic dock; **Agent guide** opens the standalone lessons in a new tab.
They are independent of Details. See the [learning guide](learning.md).

### Layout and preferences

Conversation/Settings sits beside live flow, with Execution below and Details/Learn alongside.
Narrow layouts stack these regions without changing selections or run state. Drag splitters to
resize, or use arrow keys, Shift+arrows, Home and End. Conversation starts with adaptive sizing;
dragging saves a pixel width. **Reset layout** restores adaptive sizing without clearing the draft,
run, replay cursor or Details/Learn selections. Details sizing and Execution maximization are transient.

Collapse, expand, resize and Reset layout update the layout synchronously. Preferences are saved
after rendering, so a browser-storage wait does not keep the layout event open or trigger another
page render when saving completes. Layout-only changes update panel chrome without rebuilding
unchanged chat, diagram or captured-payload content. Conversation, Learn and Execution retain their
mounted contents after first opening; hidden content catches up with current state on expansion.
This preserves example-panel inputs and avoids repeated case fetches just to collapse and expand.

Desktop grid rows and scroll regions use the space allocated by the workspace rather than repeatedly
measuring the expanded diagram's intrinsic height. Stacked narrow layouts keep natural document sizing.

Browser preferences use `agenticlab-vendor`, `agenticlab-model`, `agenticlab-panels`, `agenticlab-workspace-bases` and
`agenticlab-workspace-recent`. Previous product-name keys are not migrated or deleted. Existing
six-field panel values are accepted; new values include the adaptive-width flag. Enabled host aliases
can restore older host selections, but cannot make a disabled module available.

### Environment and risk

**Environment & risk** adds location badges, a trust boundary and the agent's reported risk/guardrails
from `GET /agents`. These are descriptions, not enforcement. Coder reports High, read-only agents
Low, and ChatAgent None. Copilot365's Medium example uses simulated mail, not real delivery.
Prompted confirmation is not a host-enforced approval gate; workspace checks and the terminal
allowlist are [not a sandbox](workspace.md#workspace-scoped-tools-the-coder-agent).

## Example Panels

[Example modules](examples.md) may add a panel above the conversation. UI-required modes appear only
with a locally registered panel; panel-less modules can still provide branding and resource/risk
metadata. Domain state stays in the module and separate from captured replay. Web awaits module
cleanup before New conversation; raw `POST /chat/reset` clears chat history only.

## Corporate workbench

The [V8 mockup](../design/mockups/v8-corporate-workbench.html) is historical. Current presentation
follows the [Blazor design system](design-system.md); this heading preserves existing bookmarks.

## Running the web UI

With a model provider configured, start the app and open the automatically started **web** resource:

```sh
dotnet run --project src/AgenticLab.AppHost
```

For backend-free lessons, run only Web and visit `/learn`; see [learning](learning.md).
Use the [browser smoke guide](../tools/README.md) for no-model-call layout and accessibility checks.

## Implementation reference

[Flow.razor](../src/AgenticLab.Web/Components/Pages/Flow.razor) composes the page.
[FlowViewState](../src/AgenticLab.Web/Flow/FlowViewState.cs) owns selections/preferences;
[FlowRunController](../src/AgenticLab.Web/Flow/FlowRunController.cs) owns the run and captured data.
Their feature collaborators and pure builders live under [Flow](../src/AgenticLab.Web/Flow).
Shared presentation follows the [design system](design-system.md), not either state root.

[FlowTracer](../src/AgenticLab.AiService/Application/Flow/FlowTracer.cs) produces the
[SSE contract](execution-explorer.md#post-chatstream), consumed by
[AiServiceClient](../src/AgenticLab.Web/Services/AiServiceClient.cs).
Keep long pauses viable: chat streaming removes the shared resilience handlers, and AiService
disables Kestrel's minimum response data rate for the stream. Captured payloads can contain sensitive
content even though endpoint credentials are not deliberately rendered.
