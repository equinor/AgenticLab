## What is harness engineering?

The **harness** is everything around the model: context, instructions, tools, memory and execution
controls. **Harness engineering** decides:

- **What the agent can do.** Which tools and tool servers it is offered.
- **What it may do.** Approvals, rules, hooks and limits on rounds, time and cost.
- **What it knows and keeps.** Instructions, skills, history and notes.
- **How you see it work.** Traces and a record of each action.

Someone who builds an agent writes the harness. Someone who uses one configures it with
instructions, skills, custom agents, tools and hooks.

## Text guides, tools enable, rules enforce

Text in the context guides the model, a tool makes an action possible, and a rule in the harness
makes an action impossible. Problems that wording cannot solve, such as a missing capability or an
action that must never happen, are harness problems.

## In this application (Agentic Lab)

The AI service is the harness. Each agent's tool selection, risk level and guardrails come from its
definition; Settings switches tools, skills and instructions per run; breakpoints pause the loop.
