## What is retrieval?

A model can use a fact only if it is in the context. **Retrieval** finds the relevant pieces in a
larger source, such as a code base, a document store or the web, and adds them to the request.

## Three ways to find the right piece

- **Keyword search** finds exact words, such as a function name.
- **Search by meaning** uses an index of embeddings to find text that means something similar,
  even with different words. Adding such results to a request is often called
  retrieval-augmented generation (RAG).
- **Agentic search** lets the agent list, open and follow references round by round with its
  tools, the way a person explores a project.

## Pushed or pulled

The harness can retrieve before it calls the model and **push** the results into the request, or
the model can **pull** what it needs with a tool. Pushed context is paid for in every request;
pulled context costs a round and arrives only if the model asks for it.

## In this application (Agentic Lab)

There is no embedding index here. **WikiAssistant** retrieves with tools: `SearchWiki` finds pages
by keyword and `GetWikiPage` reads one. The workspace agents explore with `ListFiles` and
`ReadFile`.
