## What is a sub-agent?

A **sub-agent** is an agent that another agent starts for one part of the work. The calling agent
requests it like a tool, with a name and a task. The sub-agent runs its own loop, with its own
instructions, tools and context, and returns a result.

## Why use one

- **A specialist.** It has tools or knowledge the caller lacks.
- **A smaller context.** The sub-agent's rounds stay on its side; only the result enters the
  caller's context.
- **Parallel work.** Independent parts can run at the same time.

It costs more model calls, and the caller sees only the result, not how it was reached.

## Sub-agent or remote agent

A sub-agent usually runs inside the same application. A **remote agent** runs in another service,
possibly owned by another team, and is reached over a protocol such as A2A. Trust then crosses a
boundary.

## In this application (Agentic Lab)

The **Orchestrator** agent delegates to remote agents on the A2A server, such as a research agent
and a poet, through its `DelegateToAgent` tool. Switch on **A2A agents** in View options to see
them beside the harness.
