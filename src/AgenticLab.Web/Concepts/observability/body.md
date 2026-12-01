## What is observability?

An agent's answer hides most of its work. **Observability** records the rest: every model request
and response, every tool call and result, tokens, time and errors. The record of one run is a
**trace**; each step in it is a **span**.

## What it is for

- **Debugging.** See which round went wrong: missing context, a poor tool description or a failed
  call.
- **Cost and speed.** See where tokens and time go.
- **Accountability.** Know what an agent did, with which identity, in which run.

Traces can contain prompts, files and tool results, so they need the same protection as that data.
A trace shows what happened; an evaluation shows how well it worked.

## In this application (Agentic Lab)

The **Execution** panel lists every captured request, tool call and result of a run and can replay
it without calling the model. The services also emit OpenTelemetry traces and metrics, which the
Aspire dashboard shows.
