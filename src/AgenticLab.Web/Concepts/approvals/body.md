## What is an approval?

Before running an action, the harness can stop and ask a person to **approve** or **deny** it. On
deny, the model receives the refusal as the tool result and continues from there: it can try
another way or explain that it could not finish.

## Three separate questions

1. **Is the tool offered?** Its description is in the request, so the model can ask for it.
2. **May this call run?** The harness decides: allow it, ask a person, or block it by a rule.
3. **Did it succeed?** The tool returns a result or an error.

Products let you choose how often to ask, from every time to never, and name these levels
differently. Tools that only read often run without asking; actions that change something
usually ask.

## Limits of approvals

- An approval decides whether an action runs. The **environment**, for example a sandbox, decides
  what a running action can reach.
- People approve quickly when they are asked often. What must never happen needs a rule in code
  and narrow permissions, not a prompt.
- An unattended run cannot wait for an approval.

## In this application (Agentic Lab)

The live flow has no approve or deny button. A **before-tool breakpoint** pauses each run after the
model's tool call and before the tool runs: **Continue** lets it run, and **Stop** ends the run
without running it.
