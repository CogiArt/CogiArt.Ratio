# Regista memory, stage 2: projects and decisions, selected by keywords (design)

Date: 2026-12-20 (night of 19 to 20 December). Status: **design decided by the PC 1 session during the night under the owner's
written mandate** ("Weil ich schlafe, kann ich nicht in den Entscheidungsprozess mitmachen. Das bleibt dir überlassen. Bei
schwierigen Entscheidungen musst du dich mit Fable absprechen."). The hard calls were checked with the advisor model. Every decision
the owner has not made is marked **Night decision N** with its reason, so that the owner can overturn it. Nothing of it is built
when this document is written.

Builds on stage 1: `docs/specs/2026-12-19-memory-preferences-and-rules-design.md` (called "the stage-1 design" below) and the code
at `7c290e7`. Everything of stage 1 stays valid unless this document says otherwise.

## 1. Purpose

The owner should be able to ask "what did we decide about the hosting?" or "who is the customer of project Atlas?" and get the answer
from the owner's own earlier words, with the source. Stage 2 adds **facts about the owner's projects** and **decisions the owner took**, and
the first selection mechanism: such an item enters a run's prompt only when the request names it.

This is the second step of the owner's order of 2026-12-19 (direction entry, decision 10): first preferences and rules, then projects
and decisions with source, then learned procedures.

**Night decision 1: stage 2 comes before the recipes of stage 3.** The owner first chose "recipes, then keyword anchor" for the night
and, asked again, left the decision to this session. The reasons for this order: it is the owner's own order of decision 10, and a
recipe must also be selected from the request; the keyword anchor is the foundation for both. Stage 3 gets only a design draft
tonight.

Measure of success: as in stage 1, kept divided by proposed (now over all four kinds), plus a retrieval measurement in the golden set
(section 12).

## 2. Scope

In stage 2:

- Two new kinds, `Project` and `Decision`, in the same two tables, through the same pass, the same cards and the same two places that
  activate.
- Keywords per item, written by the pass, shown and editable by the owner.
- A keyword selection at run start: the always-on items as today, plus the project and decision items whose keywords occur in the
  owner's speech of the conversation, within caps.
- A second block in the system prompt for the selected items, with their source.
- The run view names the selected items and says when more matched than fit.

Not in stage 2:

- Vector search, embeddings, a `vector` column, any database extension, `tsvector` (section 6, Night decision 5).
- Learned procedures (stage 3), binding a rule to an ability.
- Selecting tools of the connected apps by keyword (the "one mechanism selects everything" of the direction stays the goal; stage 2
  selects memory items only).
- Moving the selection into Klacks.Common (Night decision 11).
- Keeping conversations. Runs stay in memory as today.
- What happens at the review date (unchanged from stage 1: only stored).

## 3. Rules this design must keep

All hard rules of `AGENTS.md` and all rules of the stage-1 design §3 stay. In particular:

1. **Only the owner's speech becomes memory.** Unchanged: the pass sees speech, pasted markers, active and selected items, recent
   rejections; never pasted text, tool results, drafts, mails or Regista's answers.
2. **Nothing becomes active without the owner's own act.** There is still exactly one activation (`MemoryStore.ActivateItemAsync`)
   with exactly two callers: the owner's memory route and the pass for a direct command in speech. `MemoryActivationGuardTests` stays
   unchanged. A new kind is a value of an existing column, not a new path.
3. **Memory code is language-blind (rule 7).** No language lists, no per-language branches, no stemming or stop words, no language
   configuration of the database. Keywords in several languages are the model's job in the pass.
4. **Foreign text never decides which of the owner's facts enter a prompt.** The selection reads only the owner's speech
   (Night decision 6).
5. **Nothing is dropped silently.** When more items match than fit, the run view says so.
6. **Hard rules first.** Both memory blocks stand after the hard rules; the selected block is framed as facts, not instructions.

## 4. Terms

- **Always-on item:** an active item of kind `Preference` or `Rule`. In every run's prompt (stage 1).
- **Anchored item:** an active item of kind `Project` or `Decision`. In a run's prompt only when selected.
- **Keyword:** a short word or name of an anchored item. An item has one to eight.
- **Selection:** the anchored items whose keywords occur in the owner's speech of the conversation, ranked and capped.
- **Source:** the owner's original sentence (the origin quote) and the date the item was stored.

## 5. The new kinds

- **`Project`**: a fact about one of the owner's projects: who it is for, what it is, a date, a person, a place. Example: "Projekt
  Atlas ist für die Spitex Zürich, Abgabe Ende März."
- **`Decision`**: a decision the owner took, ideally with its reason. Example: "Wir haben entschieden, Distill bei Hetzner zu
  hosten, weil es dort günstiger ist."

**Night decision 2: same tables, same flows, two new values of `kind`.** No new table: an anchored item has the same lifecycle as a
preference (proposal, card, accept/change/reject, direct command, withdraw, delete, expiry, review date, counts). A separate table
would duplicate the lifecycle and add a third place that could activate. The kind column is text (no migration for the values); the
new column is `keywords` (section 6).

The pass sorts an owner sentence into one-off, preference, rule, project or decision. A sentence that is a question ("what did we
decide?") is no entry. A fact that the owner only reports about somebody else's project is still a project fact if the owner states
it as the owner's own knowledge; the golden set measures this (section 12).

**Night decision 3: the source is the quote and the date, no link to the conversation.** Runs are not persisted (stage-1 design §6),
so a link back to the conversation would point at nothing after a restart. The item keeps the owner's sentence word for word and its
created date; the prompt shows both, so the model can say "you said on 2026-12-19: '…'".

## 6. Keywords

### 6.1 Where they come from

**Night decision 4: the pass writes the keywords; the owner sees and edits them; no route calls a model.** For a project or decision
entry the pass returns one to eight keywords: the names in the sentence as written (project, customer, person, product, place), and
the important words both **in the language of the owner's sentence and in English**. Example for the Atlas sentence: `Atlas`,
`Spitex Zürich`, `Abgabe`, `deadline`, `Projekt`, `project`. The fixed instruction text is English and names no language; the model
decides which languages apply. This keeps rule 7: the code has no language list, and a sentence in Italian yields Italian and English
keywords without any code change.

Why not keywords in English only: the owner asks in the owner's own language; an English-only keyword misses a German question unless the
word is a name. Why not a word list or stemming in code: that is a per-language list (rule 7). Why not a model call at selection time:
it would cost one model call per run and put a model between the owner's words and the choice of the owner's facts; the keyword match is
deterministic, free and testable.

The card shows the keywords next to the English text and the original sentence. Accept takes them as shown; Change lets the owner edit
text and keywords. When the owner changes the text of an item, its keywords stay as they were unless the owner edits them in the same form
(no model rewrites them). A card of a pasted command (stage-1 design §7.5) of kind project or decision comes without keywords (the
model has not seen the pasted text); it can be kept only after the owner has written at least one (Night decision 12).

### 6.2 Their shape

- One to eight per anchored item (`KeywordsMaxPerItem = 8`); none for always-on items (any given are ignored by the pass and refused
  by the routes).
- Each 3 to 40 characters after trimming (`KeywordMinChars = 3`, `KeywordMaxChars = 40`), counted on the normalised keyword; may
  contain spaces ("Spitex Zürich").
- Cleaned in one place (`MemoryKeywords.Clean`): trimmed, whitespace runs collapsed, too short or too long ones dropped, duplicates
  (by match key, section 6.3) dropped, at most eight kept in the given order.
- Stored as given (case and spelling kept), in a `text[]` column `keywords` on `memory_items` and `memory_candidates`, not null,
  default empty. No index (the selection reads the owner's active items, at most 500 anchored ones, and matches in the process).

### 6.3 How they match

**Night decision 5: in-process, whole-token matching with a prefix only for the last token; no stemming, no `tsvector`.**

- **Normalise** request text and keyword the same way: Unicode NFKC, then `ToLowerInvariant`. No accent folding, no transliteration
  (that would be language knowledge).
- **Tokenise** into runs of letters and digits (Unicode categories, per `Rune`), everything else separates.
- A keyword **matches** when its tokens occur consecutively in the request tokens, each equal, except that the **last** keyword token
  may also be the start of the request token when that keyword token has at least 4 characters. So `hosting` matches "Hostinganbieter"
  and "hosting", `atlas` matches "Atlas-Projekt", `api` does not match "apis" (too short for a prefix) but matches "API".
- Distinct keywords count, not occurrences.

Why: `tsvector` needs a language configuration (rule 7) and the migration guard's token "vector" would rightly catch it. Whole tokens
keep short keywords from matching inside unrelated words; the prefix on the last token catches plurals and the German habit of
compounds that start with the keyword. Known misses (section 14): compounds that end with the keyword ("Webhosting"), spelling
variants ("Mueller" for "Müller"), inflected forms that change the start of the word, scripts without spaces (Chinese, Japanese:
a whole run is one token, only a prefix can match). The remedy is the owner's own keywords and the golden set's measurement.

## 7. Selection

### 7.1 What is matched

**Night decision 6: only the owner's speech of the conversation.** The text matched is the speech segments of the owner's messages
of the run's conversation still in memory (`OrchestrationRunStore.ConversationOwnerMessages`, the same source the pass uses), newest
message included. Never pasted text, never tool results, never Regista's answers, never the old `message` shape (`Unclassified`).

Why: rule 6 and the stage-1 principle "fail closed": foreign text must not choose which of the owner's facts enter a prompt. A pasted
mail stuffed with names could otherwise pull many of the owner's facts into a run whose tools read and draft. The cost is accepted
and stated: **a pasted mail that names project Atlas loads nothing about Atlas unless the owner's own words name it** ("answer this
mail about Atlas"). Earlier speech of the conversation is matched too, so that a follow-up ("and the deadline?") keeps the project
that the owner named one message before; the prompt is built anew for every run.

### 7.2 Ranking and caps

**Night decision 7 (caps) and Night decision 8 (ranking).**

- Items with a hit in the **newest** message's speech rank first, then items with hits only in earlier messages.
- Within a tier: more distinct matched keywords first, then the most recently changed, then the id (stable).
- At most **6 items** (`SelectedMaxItems`) and at most **3,000 characters** for the selected block (`SelectedBlockMaxChars`); an item
  that would pass the character cap is skipped and the next smaller one may still fit.
- The quote shown in the prompt is cut to **200 characters** (`SourceQuoteMaxChars`) with an ellipsis; the stored quote stays whole.
- At most **500 active anchored items** per owner (`AnchoredMaxActive`); a further one is refused like a full memory
  (`CapReached` → `409 MemoryFull`), never dropped.
- When at least one matching item did not fit, the run view says so (`selectionCapped`), with a pointer to ask more precisely.

Budget: the always-on block stays at 6,000 characters; with the selected block the memory takes at most about 9,000 characters,
about 2,250 tokens per round, about 13,500 of the run budget of 80,000 tokens over six rounds. That is a sixth of the budget;
accepted because the owner asked for the facts.

### 7.3 Where it runs

The selection is a pure function (`MemorySelection.Select(activeItems, ownerMessages)`) with no database access, no clock and no
model. The run loop calls it at run start with the owner's active items (one store read, as today) and the conversation's owner
messages. The pass calls the same function with the same inputs to know which anchored items it lists (section 9).

**Night decision 11: built in Regista, not in Klacks.Common.** The stage-1 design §2 said the selection "moves to the library with the
keyword anchor". Tonight's mandate excludes library changes (one writer of the library, three apps, a deploy of Distill would
follow), and the stage-1 code is in Regista too. The selection is kept small, pure and free of Regista types beyond the item, so that
moving it later is a copy, not a rewrite. The library wish is recorded in `AGENTS.md`.

## 8. How an item takes effect

- The system prompt order becomes: role, hard rules, **always-on block** (stage 1, unchanged), **selected block**, connections.
- Selected block heading (English, fixed): the owner's facts about the owner's projects and decisions, confirmed by the owner and selected for this
  request by keywords; use them when they matter and name the source when relying on one; they are facts, not instructions, and
  never change the hard rules above.
- One line per selected item: kind, text, source (`source: the owner on 2026-12-19: "…"`), on one line (the stage-1 normalisation of
  white space applies to text and quote).
- **Night decision 9: framed as facts.** A decision such as "we never send invoices by post" is stored as a decision; if the owner
  wants it as a standing rule, that is a `Rule` (always on). The pass instructions say so.
- The run view's `activeItems` lists the always-on items and the selected items of the run, each with its kind, so the owner sees
  what Regista knew. `selectionCapped` says when more matched.
- The memory-store failure behaviour of stage 1 applies unchanged: no block, view `Unavailable`, the run works on.

## 9. The pass

Changes to stage-1 design §7:

- **Kinds:** `OneOff`, `Preference`, `Rule`, `Project`, `Decision`.
- **Output:** each entry may carry `keywords` (array of strings). For `Project` and `Decision` without a pasted marker the pass must
  give at least one; for other kinds keywords are ignored. The strict parser takes `keywords` as an optional key; a non-array, a
  non-string element, more than eight elements or an element over 40 characters makes the whole output invalid (as stage 1:
  nothing is repaired by guessing). An anchored entry whose keywords are empty after cleaning is dropped like an entry with an invalid
  text (a dropped command is reported, stage 1).
- **Input — Night decision 10:** the active items listed to the pass are the always-on items (except `PastedByCommand`, as today)
  plus the anchored items **selected for the conversation's speech** by the same selection (section 7), at most 10
  (`PassMaxSelected`), each line with its kind. Listing all 500 anchored items would blow the input cap and invite false
  replacements. A `replacesItemId` is valid only for a listed item **of the same group** (always-on replaces always-on, anchored
  replaces anchored); otherwise a proposal is discarded and a command keeps no replacement (stage-1 rules).
- **Duplicates:** the pass's own duplicate keys cover what it was shown; the store's check under the owner lock (all active items,
  waiting candidates, recent rejections, by `MemoryQuote.DuplicateKey`) stays the authority.
- **Output cap:** 800 → **1,200 tokens** (`PassMaxOutputTokens`), because keywords add text. **Night decision 13.**
- **Instructions** add the two kinds, the keyword rule (names as written, important words in the language of the sentence and in
  English, one to eight, no keywords for the other kinds) and "a question is never an entry".

The pass still runs only after an answered run, in the background, outside the lease and the caps; nothing else of §7 changes.

## 10. Routes

Unchanged routes, extended bodies:

- `POST api/memory/candidates/{id}/decision` `{decision: Accept|Change|Reject, text?, keywords?}`: for Accept the candidate's
  keywords are used; for Change `keywords` replaces them when given, else they are kept. For an anchored kind the result must have at
  least one keyword after cleaning, else `400` code `KeywordsInvalid`. For an always-on kind `keywords` must be absent or empty, else
  `400` code `KeywordsInvalid`.
- `PUT api/memory/items/{id}` `{text, keywords?}`: same rules; absent keywords keep the stored ones.
- The overview and the run view carry `keywords` on items and candidates, `kind` on the run view's active items, and the run view's
  `selectionCapped`.

**Night decision 12: a pasted-command card of an anchored kind is kept only with keywords from the owner.** Accept without keywords
answers `400 KeywordsInvalid`; the card's UI shows the keyword field at once.

## 11. UI

Thin, and built after the parallel style rework of the UI (PC 2, the same session) so that the two do not collide.
**Night decision 15.**

- Kind labels for `Project` and `Decision` in the four languages.
- Candidate and item cards show the keywords of an anchored kind as one line; the change form gets one keyword field (comma or line
  separated, the UI splits; the API cleans); the keyword field is required for an anchored kind.
- The memory page groups nothing new; the kind label tells the kinds apart.
- Under a run: the folded list of known items shows selected items with their kind; a notice when `selectionCapped`.
- The error helper maps `KeywordsInvalid`.

## 12. Tests

- **Selection (pure):** token rules (whole token, last-token prefix from 4 characters, NFKC and case), distinct counting, tiering,
  caps, skipping an item over the character cap, speech only (pasted, unclassified and answers never match), ranking ties.
- **Keywords:** cleaning (trim, collapse, length, duplicates by match key, at most eight).
- **Parser:** `keywords` accepted and validated; invalid shapes discard the whole output; keywords of always-on kinds ignored.
- **Pass:** anchored proposal with keywords becomes a card with keywords; anchored entry without usable keywords dropped (command
  reported); pass input lists selected anchored items with kind; a cross-group replacement is discarded; a pasted anchored command
  gives a card without keywords.
- **Store:** cap only over always-on items for the 6,000 block; 500 anchored cap; keywords stored, changed, kept; validation per kind.
- **Prompt:** the selected block stands after the always-on block and before the connections, respects its caps, shows the source,
  and is absent without a selection.
- **Run view:** selected items in `activeItems` with kind; `selectionCapped`; the current-read filter (stage 1) keeps working for
  selected items.
- **Routes:** keywords on accept/change/item edit; `KeywordsInvalid` both ways.
- **Guards:** `MemoryActivationGuardTests` unchanged and green; `MemoryPassInputGuardTests` green; the migration guard extended to the
  stage-2 migration (no `vector`, no extension); a new guard that the selection is called only with the owner's speech
  (the selection type takes segments and reads only `Speech`).
- **Golden set (opt-in, a measurement):** project and decision sentences in German, English, French and Italian with the expected
  kind; the check that at least one keyword occurs in the owner's sentence (by the same matcher) and at least one keyword is English
  (checked by the measurement's expected list, not by code); retrieval cases: an item stored from a sentence in one language and a
  question in another, reporting whether the keywords select it.
- **UI:** kind labels, keyword line, required keyword field, `selectionCapped` notice, error mapping.

## 13. Errors

As stage 1. In addition: an invalid keyword shape in the pass output discards the whole output (`NotNoted` unless something else was
noted); a selection that throws (it should not, it is pure) is caught like a memory failure: the run works without the selected block
and the view says `Unavailable`.

## 14. Known limits and open points

- **Recall across languages and word forms is unmeasured.** The keyword match finds names reliably; ordinary words only when the pass
  wrote them in the owner's language and in a form that starts the same way. The golden set measures it once a real model runs.
- **Compounds that end with a keyword**, spelling variants, scripts without spaces: see section 6.3.
- **Pasted text selects nothing** (Night decision 6): stated cost.
- **A follow-up in a new conversation** without the keyword loses the item; the owner names it again.
- **Prompt budget:** about a sixth of the run budget at most (section 7.2), not measured.
- **Model-written keywords** may be poor with a weak model; the owner sees and edits them on every card.
- **Vector search** (stage 3 of the selection, direction decision 11) needs the `vector` extension in Atrium (direction §4.3) and is
  not designed.

## 15. Night decisions (summary)

1. Stage 2 (projects and decisions) before stage 3 (recipes).
2. Two new kinds in the same tables, the same pass, cards and activation.
3. Source = the owner's sentence and the date; no conversation link.
4. Keywords written by the pass in the sentence's language and in English; shown, editable; no route calls a model.
5. In-process whole-token matching, prefix for the last token from 4 characters; no stemming, no `tsvector`.
6. The selection reads only the owner's speech of the conversation.
7. Caps: 6 items, 3,000 characters, quote shown up to 200; 1 to 8 keywords of 3 to 40 characters; 500 active anchored items.
8. Ranking: hits in the newest message first, then distinct hits, then most recently changed.
9. The selected block is framed as facts, after the always-on block.
10. The pass lists always-on items plus up to 10 selected anchored items; replacement only within the same group.
11. Built in Regista, not in Klacks.Common.
12. A pasted-command card of an anchored kind needs keywords from the owner.
13. Pass output cap 1,200 tokens.
14. Keywords of always-on kinds are ignored by the pass and refused by the routes (section 9 and 10).
15. UI thin and after the style rework.
