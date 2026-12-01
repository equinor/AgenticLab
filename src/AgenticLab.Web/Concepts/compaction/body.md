## What is compaction?

Every round sends the context again, and every tool result makes it longer. When a conversation
approaches the **context window**, the harness can **compact** it: replace older messages and
tool results with a summary, or trim long tool output.

## The trade-off

- It keeps the request within the window and lowers the cost of every later round.
- It loses detail. A summary keeps the gist, not every fact, so a long conversation is not a
  perfect record. Facts that must survive belong in a file or note outside the context.

Compaction is one of four common responses to a growing context, next to **selecting** only what
is relevant, **loading on demand** (for example skills or retrieval) and **isolating** a sub-task
in its own context.

## In this application (Agentic Lab)

The harness here does not compact or trim history: it sends each conversation's history in full.
Use **Prompt signature** to see how much of each request repeats the previous one and how its size
grows.
