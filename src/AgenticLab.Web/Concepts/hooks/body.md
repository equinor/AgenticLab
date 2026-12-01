## What is a hook?

A **hook** is code that the harness runs at a configured point of the loop: when a session
starts, before a tool runs, after a file is edited, or before the final answer. The model does not
request it and cannot skip it.

Typical uses:

- **Block** a tool call, for example a command that is not allowed.
- **Add context**, for example the current branch or ticket.
- **Run** a formatter or a test after an edit.
- **Record** what happened, for an audit trail.

## Text guides, rules enforce

An instruction such as "run the formatter after editing" can be ignored. A post-edit hook runs the
formatter whether or not the model remembers. A hook runs with the harness's own access, so it
needs the same review as any other code.

## In this application (Agentic Lab)

There are no user-defined hooks here. The same idea is built into the harness: the file tools
reject paths outside the workspace, the terminal tool accepts only allowlisted commands, and tools
switched off for a run are never offered.
