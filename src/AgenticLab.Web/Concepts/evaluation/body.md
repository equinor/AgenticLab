## What is an evaluation?

An **evaluation** (eval) runs an agent on a fixed set of tasks and checks each result: a test
passes, an answer matches, a rule holds, or a reviewer, sometimes another model, accepts it.
Because model output varies between runs, each task runs several times.

## Using evaluations

- **Compare versions.** Change one thing, such as the model, an instruction or a tool
  description, and run the same evaluation again.
- **Check the path, not only the answer.** Rounds, tool calls, cost and time matter as well as the
  final text. A cheaper model that needs more rounds can cost more per task.
- **Keep failures.** A task that once failed makes a good regression test.

A trace shows what happened in one run. An evaluation shows how well a version works across many.

## In this application (Agentic Lab)

There is no evaluation runner here. To compare by hand, send the same question with two models
from the **Model** selector and compare the figures under each reply: model calls, tool calls,
tokens and time.
