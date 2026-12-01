## What is memory?

A model keeps nothing between requests. What an agent remembers is text that the **harness**
stores and puts back into a later request:

- **Conversation history.** The messages and tool results of this conversation, sent again with
  every request.
- **Saved notes.** Facts the harness stores and adds to later conversations.
- **Instruction files.** Standing facts and rules that a person wrote, loaded every time.

A new conversation starts with an empty history. Whatever the agent changed outside itself, such
as a file it wrote, is still there. The agent no longer knows it did that, but it can look.

## What memory is not

Memory does not change the model. Nothing is learned into its training: delete a note and the
agent no longer knows its content.

| Kept in | Holds | Lasts |
| --- | --- | --- |
| Training | What the model learned | Until a new model version |
| Context | Everything in one request | One round |
| Conversation history | Messages and tool results | Until the conversation ends or expires |
| Instruction files | Facts and rules a person wrote | Until someone edits them |
| Saved notes | Facts the harness saved | Until edited or deleted |

## Risks

Notes can be stale or wrong and can hold private data. Good harnesses let people read, edit and
delete what is stored.

## In this application (Agentic Lab)

Each conversation's history is stored in the AI service and sent again with every request. It
expires after a period of inactivity and is not shared between conversations; **New
conversation** starts with an empty history. There are no saved notes across conversations, and
workspace instruction files can be enabled per run.
