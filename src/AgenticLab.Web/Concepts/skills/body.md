## What is a skill?

A **skill** is a small, named playbook, usually a folder with a `SKILL.md` file: a name, a
one-line description and a body of instructions, sometimes with scripts, templates or examples.
It is loaded **on demand**, in three levels:

1. **Description.** The harness lists each skill's name and description in the context.
2. **Body.** When a task matches a description, the model asks for the skill and the harness
   returns its instructions. A person can also ask for a skill by name.
3. **Other files.** The body can point to more files, which the model reads or runs with the
   tools it already has, only when the body says so.

This is called **progressive disclosure**: keep the default context small and expand it just in
time.

## What to keep in mind

- **The description decides.** If it does not say what the skill does and when to use it, the
  model will not load it.
- **Guidance, not permission.** A skill adds no tools, and nothing enforces its steps. A script in
  a skill runs with the agent's own access, so use skills you trust.
- **Instructions or skill?** Rules that always apply belong in custom instructions. A procedure
  for one kind of task belongs in a skill.

## In this application (Agentic Lab)

Skills are discovered in five places in the workspace: `skills/*/SKILL.md`,
`.github/skills/*/SKILL.md` and `.claude/skills/*/SKILL.md`, plus the flat playbooks
`.github/prompts/*.prompt.md` and `.claude/commands/*.md`. For example:

```
skills/get-date/SKILL.md
---
name: get-date
description: Get the current date and time on Windows, macOS or Linux using the terminal.
---
(body with the steps the agent should follow)
```

1. Before a run, the harness injects the **catalogue** (names and descriptions) into the
   model's context.
2. When a listed skill fits the task, the model calls the `ReadSkill` tool to load its
   **full body**.
3. In the diagram's **Skills** box each skill shows as a chip; it **lights up** the moment
   the model loads it.

The **Coder** agent and workspace-defined agents with the `ReadSkill` tool can load skills.
Skills are on by default and can be unchecked in Settings. In the read-only sample mode, skills
that need more than read-only tools are hidden.
