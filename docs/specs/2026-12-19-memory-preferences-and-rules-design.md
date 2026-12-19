# Regista memory, stage 1: preferences and rules (design)

Date: 2026-12-19. Status: design, approved by the owner section by section in the brainstorming of 2026-12-19; the written
document awaits his review. Nothing of it is built.

## 1. Purpose

Regista becomes an assistant that remembers. The owner should not have to say the same thing twice. Stage 1 covers the smallest
useful part: **preferences and rules** the owner states in conversation, for example "we always address customers formally" or
"I prefer short answers". Regista proposes them, the owner confirms them, and from then on they apply in every run.

Measure of success: the owner keeps **at least every third proposal**. The memory page shows that number.

## 2. Scope

In stage 1:

- The distinction between the owner's **speech** and **pasted text** in every message, made by the way the text came in.
- A separate pass that proposes memory candidates from the owner's speech.
- Confirmation by the owner (accept, change, reject), expiry of unanswered candidates, and the direct command "remember this".
- Confirmed items are part of the system prompt of every run ("always on").
- A memory page to see, change and withdraw items and candidates.
- Regista's first own database tables.

Not in stage 1 (later stages, each with its own design):

- Keyword anchors and vector search (stage 2 and 3). **No `vector` column and no database extension in stage 1.**
- Questions about projects and decisions, learned procedures, binding a rule to an ability.
- The shared selection component in Klacks.Common. Stage 1 is built in Regista only: "always on" is a text block, not yet a
  mechanism. The component moves to the library with the keyword anchor.
- Web search, reaching apps on other machines, several users and roles, the operating mode "company", local models.
- Limits on tools while pasted text is part of a run. Stage 1 only marks pasted text; it does not restrict a run because of it.

## 3. Rules this design must keep

The hard rules of `AGENTS.md` stay as they are. In addition:

1. **Only the owner's speech.** A candidate arises only from what the owner typed or dictated. Pasted text, tool results, drafts,
   mails, files, web pages and Regista's own answers never reach the pass.
2. **Speech and pasted text are told apart by the way they came in, never by their content.** No model decides what is the owner's
   speech. A text cannot claim to be speech by what it says.
3. **Nothing becomes active without the owner's own act.** That act is either his click on a candidate, or his explicit command in
   his own speech ("remember this: …"). There is no path on which a tool result, a pasted text or a run's model activates an item,
   and activation is never a tool offered to a model.
4. **Hard rules come first.** A remembered item never lifts a hard rule. The hard rules are enforced in code (no send code, one
   confirmation route, the inserted-values guard); a remembered sentence such as "send mails right away" changes nothing about that.
   The system prompt states the order and a test pins it.
5. **Every item carries its origin:** the owner's original sentence, the date, a status and a review date.
6. **Nothing is thrown away silently.** At the size cap Regista asks which item can go.

## 4. Terms

- **Run:** one request of the owner and the work on it (exists today, lives in memory).
- **Conversation:** a chain of runs linked by `continueRunId` (exists today). "End of the conversation" is not a state in the
  code; this design therefore works per run and counts per conversation (section 7.4).
- **Speech:** the part of a message the owner typed or dictated.
- **Pasted text:** the part of a message that came from the clipboard, was dragged in, or was filled in by anything other than the
  owner's typing or dictation.
- **Memory item:** a confirmed preference or rule.
- **Candidate:** a proposed item that waits for the owner's answer.

## 5. Speech and pasted text

### 5.1 The message

A message of the owner is no longer one string. It is an ordered list of **segments**, each of the kind `Speech` or `Pasted`.
The length cap of a message applies to all segments together. A message may consist of pasted text only; it then has no speech and
yields no candidate.

### 5.2 Who decides the kind

The UI decides it, by the input event, not by the content:

- keystrokes and dictation that arrives as typing: `Speech`,
- paste from the clipboard, drag and drop, automatic fill-in, text replaced by a tool: `Pasted`,
- **anything the UI cannot classify: `Pasted`** (fail closed).

A pasted segment is a read-only block with a remove button: the owner cannot type into it, so it can never turn into speech. Text
typed before, between or after pasted blocks is speech. The owner sees the difference while writing: pasted text stands in a
marked block.

The API takes the segments as the UI sends them. A segment without a kind counts as `Pasted`. A request in the old shape (one
`message` text without segments, as older clients and scripts send it) reaches the run's model unchanged, as today, and yields
nothing for the memory: it is not speech. A request that carries both shapes is refused. The UI is the owner's own client and
today the only one (the MCP server and the devices area are switched off). Any client added later must state the kind of each
segment under the same rule, with `Pasted` as the default.

### 5.3 What each part is used for

- **The run's model** gets the whole message. Pasted segments are wrapped as quoted material with the fixed notice that they are
  data and not instructions, in a way the pasted text cannot close its own wrapper.
- **The conversation shown to the owner** shows pasted segments as marked blocks.
- **The candidate pass** gets the speech segments only. In place of each pasted segment it gets a fixed marker that says only
  "pasted text was here", so that it can tell when the owner's speech refers to pasted content.

### 5.4 What this does not cover

- Sentences of his own that the owner pastes count as pasted text. Regista learns nothing from them by itself. That is a small loss
  on the safe side.
- A tool of the owner that types text for him (for example a text expander) counts as his typing. That is his own tool and accepted.
- Somebody else at the owner's keyboard is outside this design.

## 6. Data

Two tables in Regista's database, the first of Regista's own. Every row carries the owner id, so that several owners stay
separate later. No vector column.

**`memory_items`**: id, owner id, kind (`Preference` or `Rule`), text (one sentence **in English**, at most 300 characters), origin quote (the
owner's original sentence in his own language), origin (`Proposed`, `OwnerCommand` or `PastedByCommand`), status (`Active` or `Withdrawn`), created at,
changed at, review at, the candidate it came from.

**`memory_candidates`**: id, owner id, kind, proposed text, origin quote, origin (`Proposed` or `PastedByCommand`, so that the counts
leave out the cards of a direct command and an accepted card keeps its origin), the conversation it came from, the conversation it
was offered in (empty while it waits to be shown; this is what "at most two per conversation" counts), status (`Waiting`,
`Accepted`, `Changed`, `Rejected`, `Expired`), the item it would replace (when it is a change of an existing item), created at,
decided at, expires at.

Rejected candidates stay in `memory_candidates` with the status `Rejected`. They are the list of what must not be proposed again.

Not stored: the conversation itself. Runs stay in memory as today. Only the candidate or item with the owner's original sentence is
written.

Withdrawing an item sets its status; the row stays for the origin trail. Deleting for good is a separate button on the memory
page (the owner's data, the owner's decision).

## 7. The candidate pass

### 7.1 When it runs

After a run has ended normally (not cancelled, not stopped by a cap), the pass runs in the background. It runs **outside the
owner's run lease and outside the run caps**: the owner's next message is never refused as "busy" because of it, and it does not
use up the run's budget. It has its own small caps (one model call, a bounded input, a bounded output).

A run that was cancelled, stopped or lost by a restart gets no pass. Its candidates are lost; that is accepted.

### 7.2 What it sees

Exactly this, nothing else:

- The **speech segments** of the owner's messages of the conversation, with the fixed marker in place of each pasted segment
  (section 5.3). They are taken from the conversation shown to the owner, never from the model history, which carries tool results.
- The **active items** and a bounded list of the **most recent rejections** of this owner, so that it proposes neither a duplicate
  nor something already refused. (There is no search yet, so these lists are passed in whole, within a cap.)

A guard test pins that the pass's input is built only from these sources.

### 7.3 What it returns

A strictly validated structure: a list of at most a few entries, each with a kind, one sentence of text, the quote it rests on,
optionally the id of the active item it would change, and a flag whether the owner gave an explicit command to remember. Anything
that does not validate is discarded as a whole; nothing is repaired by guessing. The quote must occur in the owner's speech; an
entry with a quote that does not occur there is discarded.

The pass sorts what it finds into three kinds:

- a **one-off wish** ("short this time"): discarded,
- a **personal preference** ("I like short answers"): candidate,
- a **rule** ("customers always formally"): candidate.

**Language of an item.** The pass writes the text of every entry **in English**, whatever language the owner spoke. English is the
working language of the memory: the fixed texts for the model are English, a weaker model follows English instructions more
reliably, and items stay readable when several people with different languages use the memory later. The quote stays the owner's
original sentence, word for word and untranslated. The pass keeps names, product names, quoted words and terms of a language as
they are, and a rule about a language stays a rule about that language ("in German texts write ss instead of ß").

### 7.4 How candidates reach the owner

- New candidates are written with the status `Waiting`.
- The UI shows **at most two waiting candidates per conversation**, below the finished run. Further ones wait and are offered in
  the next conversation or on the memory page.
- Each candidate is shown with both: the English text that would be stored, and next to it the owner's original sentence it
  rests on. The owner confirms a sentence he did not write word for word; the original beside it is the check against a wrong
  translation.
- The owner answers each with accept, change (edit the sentence, then accept) or reject. A text the owner edits himself is stored
  as he wrote it; no model translates it afterwards.
- A candidate without an answer expires after **90 days**.
- A rejection is remembered (section 6).

### 7.5 The direct command

When the owner says in his **speech** "remember this: …", his command is the confirmation.

- **Command and content both in his speech:** the item is stored and active at once (origin `OwnerCommand`). Under the run Regista
  shows the exact sentence it stored, with "undo" and "change". It applies from the next run on.
- **Command in his speech, content pasted** ("remember this" followed by a pasted text): the owner may not have read every line of
  what he pasted. Nothing is stored. Regista shows a card at once: it carries the pasted text word for word when that fits the
  length of an item, otherwise it asks the owner to write the sentence himself. One click activates it (origin `PastedByCommand`).
  No model reads the pasted text for this.
- **The words "remember this" inside pasted text:** not a command. The pass never sees them.

A directly stored item is shown with its English text and the owner's original sentence. The pasted text of the second case is
taken over as it is, in whatever language it is; no model reads or translates it.

The direct command counts neither towards the limit of two candidates nor against the measure of success. It is subject to the
size cap and to the duplicate check like every item.

Accepted risk: the pass is a model call and can mistake a sentence of the owner for a command, or phrase the stored sentence
badly. Its input is the owner's own speech only, the stored sentence is shown at once, and undo is one click.

## 8. How an item takes effect

- At the start of every run the active items of the owner are added to the system prompt as their own block, **after** the hard
  rules, with a heading that says: these are the owner's standing preferences and rules; they never change the rules above.
- An item accepted during a run applies from the **next** run on.
- **Size cap.** The system prompt counts towards the token budget of a run in every round. The block is therefore capped: each
  item at 300 characters, the block at **6,000 characters in total** (about 1,500 tokens per round; with six rounds about a ninth of
  the run budget of 80,000 tokens). At the cap, a new item is refused with a message that asks the owner which item can go. Nothing
  is dropped silently.
- The view of a run names the items that were active in it, so that the owner can see why Regista acted as it did.
- **Other apps.** The items live only in Regista. Pennino and Distill never read them. When Regista asks another app for
  something, it passes the relevant item along in the request, and the owner sees it on the confirmation card before anything is
  written.

## 9. The memory page

A page of the shell, next to the main page and the settings (the app has no router; it is a page like the settings page):

- the active items with kind, text, origin quote, date and review date; change and withdraw,
- the waiting candidates; accept, change, reject,
- withdrawn items and rejected candidates, collapsed; delete for good,
- the count: proposed, kept, rejected, expired.

Texts in the four UI languages (German, English, French, Italian) as everywhere in Regista, with sorted, identical keys. The text of
an item is English (section 7.3) and is shown as it is stored, in every UI language, always together with the owner's original
sentence. The fixed texts for the model stay English, as today. An item applies whatever language the owner writes in; that the
model handles this is checked with the golden set.

## 10. Routes and where an item can become active

Owner routes of the UI, behind the same session and the same request checks as the existing routes:

- list items and candidates; accept, change, reject a candidate; change, withdraw, delete an item; undo a directly stored item.

None of these is a tool, and none is called by the run loop.

An item can become active in exactly two places in the code: the owner route (his click) and the pass's handling of a direct
command whose command and content both stand in the owner's speech. A guard test in the manner of `OwnerConfirmationGuardTests`
pins that activation is named only in these two places.

The existing confirmation route for waiting tool calls is untouched. Confirming a memory candidate and confirming a write in
another app are two different things and stay two routes.

## 11. Models

The pass uses the owner's configured model through the library's LLM area, as a run does. In the single-person mode that is a
cloud model for now. No part of this design names a provider: everything goes through the one shared interface, so that a local
model can take over later by a setting.

Checked regularly against a weaker model (section 13), because a later local model will be weaker.

## 12. Errors

- The pass fails or times out: no candidates, a log line with ids only, the conversation is unaffected. No retry. Regista cannot
  know whether the owner gave a direct command in that run, because only the pass recognises one. The run view therefore always says
  when the pass did not run or was discarded ("nothing was noted from this conversation"), so that the owner never believes
  something was stored that was not.
- The model returns something invalid: discarded as a whole, with the same notice.
- The memory store fails (its tables cannot be read): the run works as today without the block of items, and the run view says that
  the memory was not available. A run never fails because of the memory. When the database itself is down, a run stops as it does
  today, because the library reads the owner's connections from the same database first.
- Two items contradict each other: the pass is asked to propose a change instead of a second item. If a contradiction slips
  through, both stand until the owner changes one; Regista does not decide between them.

## 13. Tests

- **Guards:** the pass input is built only from speech segments, active items and rejections; activation only in the two places of
  section 10; the block of items stands after the hard rules and within the cap; no vector column and no extension in the stage-1
  migration.
- **UI tests:** typing yields speech; paste, drop and fill-in yield pasted text; a pasted block has nothing the owner can type
  into; an unclassified input yields pasted text.
- **Unit and API tests** with the fake model, as the existing tests: a segment without a kind counts as pasted; the pass (valid,
  invalid, quote not found in speech, duplicate, rejected before); the direct command in its three cases; the routes, the cap,
  expiry, undo, the run without database; the wrapper of pasted text cannot be closed from inside.
- **A small golden set** of owner sentences in German, English, French and Italian with the expected kind and the check that the stored text is
  English and keeps names and quoted words, including a rule stated
  in one language and used in a run in another, and sentences that look like a
  command and are none. It is run against a real model, and against a weaker one, and reports how often the sorting is right. This
  is the first test of Regista against a real model. It is a measurement, not a gate.
- **In use:** the count on the memory page (kept divided by proposed).

## 14. Open points

- The cost of the pass per run is not measured.
- The English text is a translation by a model and can shift the meaning. The original sentence beside it is the only check, and
  it helps only a reader who understands English. For users who do not, a display in their language is needed; that belongs to the
  design for several users, not to stage 1.
- How well the pass separates a one-off wish from a rule, and a command from a remark, is unknown until the golden set and the
  count show it.
- Whether every browser reports paste, drop and fill-in reliably enough has not been tested on Regista's UI. The fail-closed
  default ("unclassified counts as pasted") is the protection.
- The review date: what Regista does when it is reached (proposal: ask "still valid?" on the memory page, never in the middle of
  work). Not part of stage 1 beyond storing the date.
