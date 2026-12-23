# Hand-off 2026-12-23: plain confirmation card, lines about calls, quieter memory

## Behaviour
- Under a run no memory line stands while the pass runs, when it noted nothing (also after a cancel or failure) or when it is late.
  A discarded command is still told, also when nothing else was noted. The full-memory, unavailable and selection notices and the
  folded list of applied items stay.
- One quiet line per app for a successful read, one plain sentence for every failed call without a call notice (`CallLines`).
  A successful write gets no line. The known app names are the owner's labels.
- The card of Dictor's `create_draft` and `revise_draft` is in plain words, the technical part under "Details". Every other call
  shows as before. The confirm request and what the server sends to the app are unchanged.

## Limits
- The sentences about Dictor (nothing is sent, a new version from a revision deletes the files of the waiting draft, verbatim uses no AI model)
  come from reading Dictor's tool catalogue at `e360400`, not from running it. A later Dictor that changes a tool's meaning while
  keeping its argument names is not detected.
- "Dictor" is recognised by the MCP server name, which any server can report; the owner decides what to connect.
- Lines and card were checked in headless Edge against a stub API (390 and 1280 px, light and dark, German), not against a running
  Dictor, not in Ianus, and not in French or Italian by eye.
- Call notices of writes keep their earlier sentences, which still name the technical tool.
