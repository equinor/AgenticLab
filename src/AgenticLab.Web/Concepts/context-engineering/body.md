## What is context engineering?

The model can use only what is in its context. **Context engineering** decides what goes in, from
where, and what stays out:

- **Sources.** The product, the person, the harness and the model through its tools each add parts.
- **Size.** The context window is finite, every token is paid for, and irrelevant text crowds out
  what matters.
- **Lifetimes.** Conversation history, saved notes and instruction files decide what survives from
  one request or conversation to the next.

Its aim is the smallest set of text that lets the model do the task. Common moves are to select
what is relevant, compress older parts, load on demand and isolate sub-tasks.

## How it relates to its neighbours

Prompt engineering chooses the words of one instruction. Context engineering chooses everything
around them. Harness engineering decides what the agent can do and what it may do.

## In this application (Agentic Lab)

Enable **Expand harness** to see the parts of a request, and **Prompt signature** to see how much of
each request repeats the previous one and how it grows.
