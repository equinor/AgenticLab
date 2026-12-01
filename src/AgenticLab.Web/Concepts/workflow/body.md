## What is a workflow?

In a **workflow**, your code decides the steps and their order: for example, search, then
summarize, then translate. A model may do the work inside a step, but it does not choose what
happens next. In an **agent**, the model chooses the next step and the harness carries it out,
round after round, until the model answers or a limit stops it.

## Chat application, workflow or agent

| | Chat application | Workflow | Agent |
| --- | --- | --- | --- |
| Who decides the next step | There is no next step | Your code | The model |
| Same steps every run | Yes | Yes | No |
| Something unexpected | Answers anyway | Only what the code foresaw | Can try another step |
| Model calls per task | One | Fixed | Varies |

Many useful AI features are workflows: they are predictable, cheaper and easier to test. Use an
agent when the steps cannot be known in advance.

Common workflow patterns include prompt chaining (one step's output is the next step's input),
routing (a classifier picks a branch), parallel steps, and an evaluator that sends work back for
another try.

## In this application (Agentic Lab)

The agents here are agents in this sense. **WikiAssistant** decides whether to search before it
answers: ask it "Hi!" and it answers without a tool; ask "Who is the king of Norway?" and it
usually searches first. No code fixes that order.
