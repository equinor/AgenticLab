## What is MCP?

The **Model Context Protocol** is an open standard that defines *how* an agent connects to
external tools and data sources. Rather than every app inventing its own way to expose a
database, an API or a file system to a model, MCP gives them a **common interface** — often
described as "a USB-C port for AI applications".

An **MCP server** publishes a set of tools (and resources/prompts); an **MCP client**
inside the harness discovers them and makes them callable by the model — the same
tool-call loop as for built-in tools, but the tools live in a separate process behind a
standard protocol.

Each tool a server adds is described in every request, so it costs context. Its descriptions
and results are written by the server's author and go straight into the model's context: treat a
server like any other third-party code.

## In this application (Agentic Lab)

The **TimeKeeper** agent's only tool, `GetCurrentTime`, comes from a separate MCP server. The
AI service is the MCP client: it connects at startup, lists the server's tools and offers them to
the model like its own. Switch on **MCP servers** in View options to see the server beside the
harness, and open **Discovery** to watch the client connect and list the tools. Other agents'
tools, such as `SearchWiki`, are plain local functions.
