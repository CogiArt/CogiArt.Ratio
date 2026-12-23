# Hand-off 2026-12-23: start page "Conversations"

## Behaviour
- The start page lists the conversations as note cards; a click opens one. Header: search, filter, bell, sign-out; on settings and
  profile search and filter keep their place but are invisible. Rail: conversations and memory, profile and settings at the foot.
- New route `GET api/conversations`. Run state now keeps its start time and whether it asked to write.
- Profile has "Vorlieben" (preferences from the memory, read only). Settings list the connected apps first.
- CogiArt.Common pinned at `20f88d3` (needed for `searchHidden`/`filterHidden`; `0e39ef9` did not have them). The cookie-only
  session guard allows the one `sessionStorage` use of the library's reload after an update, and pins it to its marks key.

## Not there, and what it would need
- **History.** Conversations live in memory, are pruned after 30 minutes without use and are lost on restart; a closed one is not
  listed. A lasting list needs stored messages: a database migration and a change of privacy behaviour (today nothing of a
  conversation is stored). Owner decision.
- **"Question" chip and filter.** Nothing tells a question from a task. A classification would need a model call or an owner choice.
- **"Read" state of the bell.** Not kept.
- The click model is not in any repository; the task text was the reference.

## Limits
- Checked with specs, and once in headless Edge (1280 and 420 px, German) against a real API on a scratch database with invented
  conversation, run, memory and readiness answers. Not against a running app, not in Ianus, not in French or Italian by eye.
- The design of a card under a run (compact memory card, confirmation card) is unchanged.
