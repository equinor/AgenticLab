## What is an agent?

**Agent = Harness + Model.** An agent is the system that uses a model to make
decisions and carry out actions, not the model alone.

The **harness** gathers and manages **context, instructions, tools, memory and
execution controls**.
The **model** reasons over the supplied context, plans and chooses a next step or final answer.

## Who does what?

1. The user sends a request to the harness.
2. The harness gathers context, loads instructions, selects relevant memory and exposes tool definitions.
3. The model returns a tool request or a final answer.
4. For a tool request, the harness checks permissions and execution controls, then executes it only if allowed.
5. The harness returns the result to the model as context for its next decision.
6. When the model returns a final answer, the harness delivers it to the user.

A tool request is not permission to act. The harness can reject it, require approval or stop
the run. An agent can also answer without using tools; a loop need not repeat indefinitely.

> **The model reasons. The harness acts. Together, they form an agent.**

## In this application (Agentic Lab)

Each agent has its own **persona** (its job and tone) layered on top of shared harness
instructions, plus a bounded **toolset**:

- **ChatAgent** — friendly conversation, no tools.
- **WikiAssistant** — concise research grounded in Wikipedia.
- **TimeKeeper** — tells the time with a tool from an MCP server.
- **Orchestrator** — delegates to remote agents over A2A and calculates locally.
- **Ask** and **Plan** — read a workspace to explain code or plan a change, without editing it.
- **Coder** — workspace-scoped coding agent that reads, writes and runs commands (local mode only).

The user sits **outside** the agent: you send a prompt and read the reply, but the
decision-execution-observation loop happens inside the agent. The dashed **Agent** boundary in the
diagram makes this explicit: it wraps the harness *and* the model together.
