## What is loop engineering?

The **agent loop** runs inside one turn: rounds of model calls and tool calls until the model
answers or a limit stops it. Some work does not fit in one turn or one context window. **Loop
engineering** designs the loop around the agent:

- **Plan first.** One role investigates and proposes; after a person agrees, a role that can act
  carries out the plan.
- **Progress outside the context.** A task list or notes file survives compaction and new sessions.
- **Start again.** Something restarts the agent until a check passes or a limit on turns, time or
  cost is reached.
- **An independent check.** A test, a rule or a second agent decides when the work is done, not the
  agent that did it.

It addresses agents that stop early, never stop, or say they are done when they are not.

## In this application (Agentic Lab)

There is no outer loop runner here. **Plan** investigates and proposes without changing files; in
local mode, **Coder** can carry out a plan.
