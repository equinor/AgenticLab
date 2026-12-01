## What is a harness?

The **harness** is the software that manages an agent's run around the model. It is
not a particular machine, cloud provider or product.

**Harness = Context + Instructions + Tools + Memory + Execution controls.**

- **Context**: gathers the task, relevant information and tool results for the next model request.
- **Instructions**: loads operating guidance, the agent persona and applicable task guidance.
- **Tools**: exposes a bounded catalogue and dispatches permitted requests to actual implementations.
- **Memory**: retains conversation or other state outside the model and selects what to include in context.
- **Execution controls**: enforces permissions, approvals, limits, cancellation and other runtime checks.

The model proposes a next step; the harness checks it, executes an allowed action and returns
the result to the model. A final answer is delivered to the client. Instructions guide
behavior, but enforcement must happen outside the prompt. The harness can run locally or
remotely, independently of where model inference runs.

## In this application (Agentic Lab)

The **Harness** node represents the AI service, with the client outside its boundary.
Its expanded anatomy shows colour-coded layers: *application* (system prompt), *agent*
(persona, tools, settings) and *user* (the prompt and workspace guidance). The **Context**
bar grows as each round adds to what the model sees.

Conversation memory is retained in the service with a sliding inactivity expiry; it is not
permanent model memory. Workspace access and tool selection are enforced by application code.

> **Agent = Harness + Model.** The **Harness** boundary excludes the model;
> the **Agent** boundary includes both.
