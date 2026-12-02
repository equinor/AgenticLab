## What is prompt engineering?

A **prompt** is the text a model is given: standing instructions written in advance and the
message for this task. **Prompt engineering** is choosing those words:

- **Say what you want.** The goal, what to use and what a finished answer looks like.
- **Show it.** An example of the answer or its exact format.
- **Put it in the right place.** What always holds goes into the instructions; what holds once
  goes into the message.

Tool descriptions, skill descriptions and the task handed to another agent are prompts too.

## What wording cannot do

Wording cannot give the model a fact it lacks or let it act. "You always know the exact time" does
not make the time known; that takes context or a tool.

## Before you rewrite the words

Prompt engineering is the narrowest of three related layers: prompt, context and harness. When
results are poor, find the layer that fails before changing the words. A missing fact is a context
problem, and a missing capability or check is a harness problem; better wording fixes neither.

## In this application (Agentic Lab)

Send "Tell me about Oslo." and, in a new conversation, "Give Oslo's population and founding year
in a two-row table." to **ChatAgent**, then compare the answers and the requests in **Execution**.
