# Regista memory, stage 3: learned procedures, ways 1 and 3 (design proposal)

Date: 2026-12-20 (night of 19 to 20 December). Status: **proposal for the owner; nothing built; every open question carries a Night
proposal the owner confirms or overturns.** This is weaker than the stage-2 design on purpose: the owner was told that stage 3 is only
designed tonight. No plan is written and no code is changed until the owner has read this document.

Sources: the German draft of the PC 1 lead session (2026-12-19, kept in the private super repository), the private direction note
of 2026-12-19 (owner decision: "ways 1 and 3 first, way 2 later"), `AGENTS.md` at
`4ef3fce` (hard rules; "Memory, stage 1"; "Memory, stage 2"), the stage-1 design and the stage-2 design
(`docs/specs/2026-12-20-memory-projects-and-decisions-design.md`, built). Hard calls were checked with the advisor model. Statements
the draft marked as unsure stay marked **unverified** here.

## 1. Purpose and scope

The owner explains a way of working to Regista once and then calls it with one sentence. A **procedure** is a named way of working
that the owner confirmed and that Regista follows as guidance, usually over the MCP tools of several apps (Distill reads, Pennino
drafts).

Examples (the owner's words, German, as spoken):

1. "Merk dir das als Ablauf Wochenpost: Lies in Distill alles, was diese Woche aus der Spitex-Gruppe kam, fass es in höchstens fünf
   Punkten zusammen und lass Pennino eine kurze Antwort an die Gruppe entwerfen, per Du."
2. "Neuer Ablauf Anfrage: Such zuerst in Distill frühere Nachrichten derselben Person, dann lass Pennino einen förmlichen Entwurf mit
   Link auf die Doku schreiben. Namen setze ich am Schluss selbst."

The owner decided ways 1 and 3 (direction entry, 2026-12-19):

- **Way 1, a taught recipe:** a procedure is created only on the owner's explicit statement.
- **Way 3, refinement only by correction:** a procedure changes only through the owner's correction.

Not in stage 3: **way 2** (Regista proposes a procedure from an episode the owner confirmed; decided "later"), silent learning,
automatic improvement, procedures from tool results, vector search, the shared selection component in Klacks.Common, several users.

## 2. Rules

Fixed by the owner or by `AGENTS.md` (not open):

1. **Only the owner's speech creates or corrects a procedure** (hard rule 6). Pasted text, tool results, drafts, mails and Regista's
   answers never reach the passes that read for procedures.
2. **Hard rule 7:** recognising a procedure command or a correction is the model's job; no word list, no language branch. Matching a
   procedure to a request uses only data the owner has seen and kept, without language lists.
3. **Hard rules 1 to 5 stand above every procedure.** A procedure never widens what Regista may do (section 8).
4. **Way 3:** a procedure changes only by the owner's correction in speech (then a draft and a click) or by the owner's own text on
   the page (stored as written, no model).

**Night proposal P0 (from the lead session's draft, stricter than stage 1): a command creates only a draft; a procedure becomes active
only by the owner's click, in exactly one place (the owner's procedure route), pinned by its own guard
(`ProcedureActivationGuardTests`, after the pattern of `MemoryActivationGuardTests`). There is no direct command as in stage 1.**
Reason: a procedure is long, the model writes its steps, and the owner must see the result before it guides any run; a wrong step
costs work, not just prompt space. This is the lead session's choice, not an owner decision: owner question 1.

## 3. Data model

Two tables, the owner id on every row, enums as text, no `vector`, no extension:

- **`procedures`:** `Id`, `OwnerId`, `Name` (the owner's words), `Status` (`Active`, `Withdrawn`), `ActiveVersionId` (null while only a
  draft exists), `CreatedUtc`, `ChangedUtc`, `ReviewUtc`.
- **`procedure_versions`:** `Id`, `ProcedureId`, `OwnerId`, `Number`, `Purpose` (one English sentence), `Steps` (F-4), `Triggers`
  (F-3), `OriginQuote` (the owner's words the version rests on, F-2), `Origin` (`OwnerCommand`, `PastedByCommand`, `OwnerCorrection`,
  `OwnerEdit`), `Status` (`Draft`, `Active`, `Superseded`, `Rejected`, `Expired`), `ConversationId`, `BasedOnVersionId`,
  `CreatedUtc`, `DecidedUtc`, `ExpiresUtc`.
- **A step:** `Order`, `Instruction` (English, at most 300 characters), `Placeholders` (F-11); no tool reference in the first build
  (F-13).

**Versions.** Every correction is a new version (`Draft`, `BasedOnVersionId` = the active one). On the click it becomes `Active`, the
old one `Superseded`. If the active version changed between draft and click, the draft expires (`Expired`, `409`), like
`ReplacedItemChanged` in stage 1. Versions are never changed in place; deleting removes the procedure with all its versions.

**Language.** Purpose and steps in English (as memory items); name and triggers in the owner's words, because they are matched
against the owner's speech. The owner's own text stays as written.

**Limits** (`ProcedureLimits`, proposal): name at most 80 characters, at most 12 steps, at most 5 triggers (each with the stage-2
keyword shape: 2 to 40 runes, at least one token, cleaned by `MemoryKeywords.Clean`), at most 30 active procedures, procedure block at
most 4,000 characters, a draft expires after 90 days, review date after 180 days.

## 4. Flows

### 4.1 Creating

1. The owner says in speech that something shall become a procedure.
2. After an answered run the memory pass recognises the command and flags it (F-1). The procedure pass then reads the same input and
   returns one strictly validated entry: name, purpose, steps, triggers, the quote of the command sentence. Invalid output is
   discarded as a whole; the owner is told that the procedure could not be noted (like `commandDiscarded`).
3. The server stores the head and version 1 as `Draft` and shows it **at once** as a card under the run. It does not count toward the
   two offered proposals per conversation (like the pasted-command cards of stage 1).
4. The owner: **Accept**, **Change** (own text, then active) or **Reject**. The procedure applies from the next run on.
5. A name that already exists: F-14.

**Pasted content.** "Merk dir das als Ablauf:" plus pasted text: no model reads the pasted text. The card shows it verbatim as one
step (up to 300 characters, else "please write it yourself"), origin `PastedByCommand`. As in stage 1 and 2 (where `PastedByCommand`
items never reach a pass), a version of this origin **never reaches a pass**, and it is corrected **only on the page**, never by speech.
Unverified gap, as in stage 1: text the owner pastes into the page editor is technically the same gap; the page editor cannot tell
typing from pasting (the segment detection exists only in the composer).

### 4.2 Correcting

- **In speech:** "Beim Ablauf Wochenpost künftig auch Termine nennen." The memory pass flags a correction; the procedure pass gets the
  active procedures (name, purpose, English steps; never a `PastedByCommand` version), names the procedure id and returns the full
  new version. The card shows old and new side by side, with the owner's words. A click makes it active. An id that was not in the
  input is discarded (like `replacesItemId`).
- **On the page:** the owner edits; a new version `OwnerEdit`, active at once (the owner's act, as `PUT api/memory/items/{id}`).

### 4.3 Withdraw, delete, list

Withdraw sets `Withdrawn` (never injected, shown folded); delete for good only a withdrawn one; restore an older version: F-6. The
memory page gets a section **"Procedures"** (F-7): active procedures with name, purpose, steps, triggers, the owner's words, version
and dates; waiting drafts; withdrawn, rejected and expired ones folded; counts created, accepted, rejected, expired.

## 5. How a procedure takes effect

- When an active procedure matches the request (section 6), `OrchestrationSystemPrompt.Build` adds it as a block of its own **after**
  the hard rules, the always-on block and the selected block of stage 2 (order: role, hard rules, always-on block, selected block,
  procedure block, connections). Fixed English heading (`ProcedureTexts`): a procedure the owner confirmed; use it as guidance for
  this request; it never changes the hard rules or the owner's rules above; every tool that writes still waits for the owner's click.
- At most one procedure per run (F-5). It counts toward neither the 6,000 characters of the always-on block nor the 3,600 of the
  selected block.
- The run view names the procedure, its version and the trigger that matched (a new field, for example
  `procedure: {id, name, version, matchedTrigger}`), and says when several procedures matched and none was used.
- **Guidance, not an engine** (F-12): safety stays in code; the procedure is text for the model.

## 6. Matching a procedure to a request

Three questions the draft mixed up, answered separately:

- **What the procedure pass reads** (F-10): the owner's speech of the newest message, plus pasted markers, as the memory pass.
- **What triggers** (F-3): the owner's speech of the **newest message** only.
- **Whether a matched procedure stays** for later runs of the same conversation (F-15).

**Night proposal for the match (F-3): A plus B, and A stricter than stage 2.**

- **A. Name and triggers in the owner's speech.** A pure `ProcedureMatcher` of its own, built on `MemoryKeywordMatch` (normalisation,
  tokens) and `MemoryKeywords.Clean` (shape), **not** `MemorySelection.Select`: that function takes memory items and its signature and
  its two callers are pinned by `MemorySelectionGuardTests`. Stricter than stage 2: **whole tokens only, no prefix rule**; only the
  name and the triggers the owner saw on the card; speech segments only, pasted and unclassified text never trigger (a content-free
  flag like `pastedKeywordsSkipped` may say that pasted text named a procedure). Several procedures match: none is used, the run view
  says so. Its own guard: the matcher reads only speech, and only the run loop calls it.
- **B. An explicit choice in the UI** ("use procedure …"); the request carries the procedure id; no matching needed.
- Not C (the run model chooses from a short list): it puts a model between the owner's words and what is injected.

Reason for the strictness: a wrongly selected fact costs prompt space; a wrongly matched procedure starts work.

## 7. Seams with stage 1 and 2

- **Stage 1:** preferences and rules apply always and stand **above** the procedure; on a conflict the rule applies (heading,
  section 5). Regista does not decide a conflict, it shows it (like `mayContradict`). Shared: segments, `PastedTextWrapper`,
  `MemoryOwnerLocks`, the owner conventions of the routes, `ScriptedLlm` in tests.
- **Stage 2 (built, `AGENTS.md` "Memory, stage 2"):** triggers use the stage-2 keyword shape and normalisation; matching is a
  separate, stricter matcher (section 6). Binding a procedure to a project comes later; stage 3 reserves nothing for it. The
  migration must not touch the stage-2 columns.

## 8. Safety

**8.1 Never more authority.** Procedures are text after the hard rules, and the hard rules are enforced in code: no send code
(`NoSendCodeGuardTests`), `ConfirmAsync` only in `OwnerConfirmationEndpoint.cs` (`OwnerConfirmationGuardTests`), tools only from the
accepted catalogue (`OrchestrationToolset.From`), `InsertedValuesGuard`. **Every writing call waits for its own click;** there is no
pre-confirmed procedure. A step that names a tool which is not offered has no effect.

- Distill's "real data" is a token scope given only with a confirmation in Distill (default masked); a procedure does not change it.
- Pennino's inserted values: a draft with `insertedValues = true` never reaches a model (hard rule 3); a procedure changes nothing.

**8.2 No secrets.** Placeholders instead of concrete values (F-11); never store tool arguments; the card shows the full text before it
is accepted; a warning check (F-8). Logs carry only ids and counts.

**8.3 A changed tool.** Checked read-only in the library (`McpClientRun`, effective policy: off, unknown and changed refuse; a tool
whose fingerprint changed is `Changed` and not offered until the owner accepts it again). So a step whose tool changed cannot run that
tool; no safety property of stage 3 depends on a per-step tool reference. With text-only steps (F-13) Regista cannot say which step
is affected; the run view says what the library says about the call.

**8.4 Prompt injection.** Pasted text reaches a pass only as `[pasted text N]`; a command on it yields only a verbatim card (4.1).
**Tool results can never create or change a procedure:** the passes never see them (hard rule 6, `MemoryPassInputGuardTests` extended to
the procedure pass), the run model gets no tool to create or change one, and the only activation is the owner route. "Merk dir das als
Ablauf" inside a mail that Regista reads does nothing.

## 9. Routes and layers

Owner routes as in stage 1 (cookie scheme, recovery gate, `no-store`, header `X-Regista-Request`; constants `ProcedureRoutes`):
`GET api/procedures`; `POST api/procedures/drafts/{versionId}/decision` `{Accept|Change|Reject, procedure?}`;
`PUT api/procedures/{id}`; `POST api/procedures/{id}/withdraw`; `DELETE api/procedures/{id}` (withdrawn only);
`DELETE api/procedures/drafts/{versionId}`. Problem codes as in stage 1, plus `ActiveVersionChanged`. No route calls a model. Domain,
Application (`IProcedureStore`, `ProcedureActivation`, `ProcedurePromptBlock`, `ProcedureMatcher`), Infrastructure (store, EF,
migration), Presentation; one type per file, no magic strings, English in code and docs, texts in `de/en/fr/it.json`. A recovery
session gets no procedures (as stage 1).

## 10. Tests

- **Guards:** `ProcedureActivationGuardTests` (only the owner route and the store, with an example third caller); the procedure pass
  input only from speech, active procedures (never `PastedByCommand`) and rejections, never tool texts; the block after the hard
  rules and the memory blocks; `OrchestrationToolset` offers no procedure tool; the migration without `vector`; no language lists in
  procedure code; the matcher reads only speech and only the run loop calls it.
- **API tests on the real path** (`bed.RunAsync`, not hand-built messages; the stage-1 lesson): command gives a draft, never active;
  accept, change, reject; correction gives a new version, the old one `Superseded`; expiry when the version changed; invalid output
  discarded and reported; pasted text reaches no model; matching; the injected block visible in the recorded request.
- **With `FakeAppPeer`:** a writing step still produces a confirmation card and does not run without a click; a tool result with
  "merk dir das als Ablauf" produces no draft. A changed tool: unverified whether `FakeAppPeer` can change a description at run time;
  the test may need an extension.
- **Golden set** (opt-in, strong and weak model): commands, non-commands ("so mache ich das jeweils"), corrections in de, en, fr, it.

## 11. Stages of a later build

P1 domain, tables, migration, store, guards, read-only overview · P2 page section "Procedures" (show, edit, withdraw, delete) · P3
recognising, draft card, pasted content · P4 matching, injecting, run view · P5 correction in speech with side-by-side card · P6 golden
set, `AGENTS.md` "Memory, stage 3", knowledge entry. Each stage with an independent review against this design, including mutation
probes (the stage-1 and stage-2 lesson: green tests did not prove the rules).

## 12. Screen test for the owner (after a build)

1. "Merk dir das als Ablauf Wochenpost: …" gives a card with name, purpose, steps, the owner's words and the buttons; Accept shows
   *Wochenpost* v1 on the page.
2. New conversation, "Mach die Wochenpost." gives "procedure *Wochenpost* (v1) used, trigger: Wochenpost"; the Pennino draft waits as
   a confirmation card.
3. "Beim Ablauf Wochenpost künftig auch Termine nennen." gives a card v1 beside v2; Accept makes v2 active, v1 in the history.
4. Pasted text with "merk dir als Ablauf" gives a verbatim card; the same line inside a mail Regista reads gives no card.

## 13. Open questions with Night proposals

Each Night proposal is a recommendation the owner confirms or overturns; none is built.

- **F-1 Recognition.** Options: (a) a new entry kind in the memory pass; (b) a procedure pass of its own. **Night proposal: (b), started
  only when the memory pass flags a procedure command or correction.** The memory pass's strict parser discards the whole output on one
  bad shape, so a 12-step procedure would put the owner's rules and preferences of the same message at risk; 1,200 output tokens do not
  hold 12 steps; and `MemoryPass.cs` is one of the two places that activate memory items, so keeping procedures out of it keeps "a
  procedure is never active from speech" checkable by a guard. Cost: a second model call, only on a flagged message (owner question 5).
- **F-2 The owner's words.** (a) the server keeps the whole speech of the newest message verbatim (at most 4,000 characters); (b) the
  model copies sentences, checked as in stage 1. **Night proposal: both: the stage-1 quote check on the command sentence (so a
  command that the owner did not say is discarded), and the whole newest speech stored as `OriginQuote`.** Deterministic, and the owner
  sees everything the version rests on.
- **F-3 Matching.** **Night proposal: A plus B, A stricter than stage 2** (section 6): own `ProcedureMatcher`, whole tokens only, no
  prefix rule, only name and triggers seen on the card, the matched trigger in the run view; not C (owner question 3).
- **F-4 Steps.** (a) `jsonb` in the immutable version; (b) a table `procedure_steps`. **Night proposal: (a).** Steps are never queried
  on their own, versions never change, and one row per version keeps the version atomic.
- **F-5 Procedures per run.** **Night proposal: one.** Several procedures would compete as guidance; when several match, none is used
  and the run view says so (the owner names one, or chooses in the UI).
- **F-6 Restore an older version.** **Night proposal: a button that creates a new version `OwnerEdit` with the old content.**
  History stays append-only; restoring is the owner's act.
- **F-7 Where in the UI.** **Night proposal: a section of the memory page.** One place for what Regista keeps of the owner; a page
  of its own later if the section grows.
- **F-8 Secret check.** (a) none; (b) refuse; (c) warn only. **Night proposal: (c), a language-blind shape check** (long digit runs,
  mail addresses, URLs with query values, long random-looking tokens) that warns on the card; the owner decides. Refusing would block
  legitimate steps; no check at all would let a value slip into the prompt of every matching run.
- **F-9 A tool changed after acceptance.** **Night proposal: rely on the library's catalogue state** (8.3: a changed tool is refused and
  not offered). A per-step fingerprint needs a per-step tool reference (F-13) and a library field that is unverified; a wish for
  Klacks.Common if step binding comes.
- **F-10 What the procedure pass reads.** **Night proposal: the newest message's speech** (plus pasted markers), not the whole
  conversation. A procedure command is a deliberate statement in one message; older speech would invite steps the owner did not
  mean for this procedure.
- **F-11 Placeholders.** **Night proposal: the model replaces concrete values by placeholders, visible on the card** (for example
  `{person}`, `{group}`, `{this week}`); the owner corrects them before accepting. Concrete values make a procedure good for one use
  only and are a secret risk.
- **F-12 Guidance or engine.** **Night proposal: guidance in the prompt.** The hard rules are enforced in code either way; an engine
  with enforced steps needs a step-to-tool binding (F-13) and a second control flow beside the run loop. The direction entry names the
  Klacks recipe taxonomy as the model, and a Klacks recipe is an engine: owner question 2.
- **F-13 A step's tool reference.** (a) none, text only; (b) the owner binds a step to an accepted tool after acceptance (server and
  tool name; two connections with the same server name need the connection id); (c) the pass gets the names of accepted tools.
  **Night proposal: (a) first; (b) later as an optional owner act.** (c) is out: tool names and descriptions are other apps' text and
  would enter a pass. No safety property depends on binding (8.3). Per-step binding would also make teaching a procedure more tedious,
  which is the known risk of way 1 (an empty collection): owner question 4.
- **F-14 The name exists already.** **Night proposal: treat it as a correction of that procedure** (a draft of a new version, shown
  side by side). A second procedure with the same name would make matching ambiguous.
- **F-15 Later runs of the same conversation.** **Night proposal: the procedure stays injected for the following runs of the same
  conversation until another procedure matches or a new conversation starts; the run view keeps naming it.** A follow-up such as "und
  schick's an Anna" belongs to the same procedure; matching only the newest message would drop the guidance mid-way. The owner ends it
  with a new conversation.
- **F-16 What happens at the review date** (also open in stage 1 and 2). **Night proposal: a "still valid?" notice on the page, no
  automatic effect.** Nothing the owner kept disappears without the owner's act.

## 14. Questions for the owner (morning)

1. **Draft, then click (P0):** may a procedure command in speech only create a draft, unlike the stage-1 direct command that is
   active at once?
2. **Guidance or engine (F-12):** is a procedure guidance for the model, or should Regista enforce its steps like a Klacks recipe?
3. **How strict the match is (F-3):** whole tokens only and only name and triggers, plus an explicit choice in the UI; is that
   enough, or should the stage-2 prefix rule apply too?
4. **Tool binding (F-13):** text-only steps first, binding to a tool later as an optional owner act; or binding from the start?
5. **A second model call (F-1):** a separate procedure pass, started only when the memory pass flags a procedure command or a
   correction; is that cost acceptable?
