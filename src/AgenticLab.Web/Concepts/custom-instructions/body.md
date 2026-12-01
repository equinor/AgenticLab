## What are custom instructions?

**Custom instructions** are project-specific rules that live with the project: coding style,
tone, preferred libraries, things to avoid. The harness adds their full text to the model's
context with **every** request, or with every request that involves matching files. Where a
*skill* is a playbook the model pulls in only when a task needs it (progressive disclosure),
custom instructions are pushed in up front.

They let a team write its conventions once instead of repeating them in each prompt. Because they
are paid for in every request, they are kept short and focused on durable rules rather than
one-off task steps.

## Included is not followed

An instruction in the context is guidance. The model usually follows it, but it can misread or
ignore it. A rule that must never be broken needs a check in the harness, not a sentence.

## In this application (Agentic Lab)

Any agent that runs with a workspace (Ask, Plan, Coder and workspace-defined agents) can use
custom instructions. They are **off by default**: select files in Settings, or send their names as
`enabledInstructions`, for each run.

Discovery reads `instructions/*.instructions.md` and `.github/instructions/*.instructions.md`,
plus whole-file `.github/copilot-instructions.md`, root `CLAUDE.md` and root `AGENTS.md`. A file
can have a `description` in its frontmatter; the name defaults to the file name:

```
instructions/code-style.instructions.md
---
description: Project coding conventions the agent must follow.
---
(the rules the agent should always follow)
```

1. For each enabled file, the harness injects its **full body** into the model's context inside
   a `<customInstructions>` block, with no tool call.
2. In the **Expand harness** anatomy view, a green **Custom Instructions** box lists the
   discovered files (set by the workspace). You can also see the injected `<customInstructions>`
   text by expanding the **llm-request** step.
