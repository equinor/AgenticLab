## What is graph engineering?

When one agent is not enough, the work can be split into **nodes**, each of them code, a single
model call, a tool or a whole agent, connected by allowed **paths**: in sequence, as a branch, in
parallel and joined again, back to an earlier step, or through a person's approval.

**Graph engineering** decides those nodes and paths, and who picks the route:

- **An orchestrating agent** decides at run time which agent or tool comes next.
- **Code** fixes the route in advance, and agents work inside the steps.

## When to use which

- The steps are not known in advance: one agent with a real stop condition.
- The process is known and repeatable: a fixed route.
- One agent does not work yet: fix that first.

This graph orders work. It is not a knowledge graph, which stores facts and their relations.

## In this application (Agentic Lab)

The **Orchestrator** agent picks its route at run time: it can delegate part of a request to a
remote agent and do another part itself with its calculator.
