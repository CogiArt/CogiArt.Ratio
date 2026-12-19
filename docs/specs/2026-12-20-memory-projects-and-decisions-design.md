# Regista memory, stage 2: projects and decisions, selected by keywords (design)

Date: 2026-12-20 (night of 19 to 20 December). Status: **design decided by the PC 1 session during the night under the owner's
written mandate** ("Weil ich schlafe, kann ich nicht in den Entscheidungsprozess mitmachen. Das bleibt dir überlassen. Bei
schwierigen Entscheidungen musst du dich mit Fable absprechen."). The hard calls were checked with the advisor model, and two
independent reviews (design and plan) were worked in (revision of the same night). Every decision the owner has not made is marked
**Night decision N** with its reason, so that the owner can overturn it. Three points are put to the owner as questions (section 16).
Nothing of it is built when this document is written.

Builds on stage 1: `docs/specs/2026-12-19-memory-preferences-and-rules-design.md` (called "the stage-1 design" below) and the code
at `7c290e7`. Everything of stage 1 stays valid unless this document says otherwise.

## 1. Purpose

The owner should be able to ask "what did we decide about the hosting?" or "who is the customer of project Atlas?" and get the answer
from the owner's own earlier words, with the source. Stage 2 adds **facts about the owner's projects** and **decisions the owner
took**, and the first selection mechanism: such an item enters a run's prompt only when the request names it.

This is the second step of the owner's order of 2026-12-19 (direction entry, decision 10): first preferences and rules, then projects
and decisions with source, then learned procedures.

**Night decision 1: stage 2 comes before the recipes of stage 3.** The owner first chose "recipes, then keyword anchor" for the night
and, asked again, left the decision to this session. The reasons for this order: it is the owner's own order of decision 10, and a
recipe must also be selected from the request; the keyword anchor is the foundation for both. Stage 3 gets only a design draft
tonight.

Measure of success: as in stage 1, kept divided by proposed, now also **per kind** on the memory page, plus a retrieval measurement in
the golden set (section 12).

## 2. Scope

In stage 2:

- Two new kinds, `Project` and `Decision`, in the same two tables, through the same pass, the same cards and the same two places that
  activate.
- Keywords per item, written by the pass, shown and editable by the owner; the kind of an item or candidate changeable by the owner.
- A keyword selection at run start: the always-on items as today, plus the project and decision items whose keywords occur in the
  owner's speech of the conversation, within caps.
- A second block in the system prompt for the selected items, with their source.
- The run view names the selected items with the keywords that selected them, says when more matched than fit, and says (without
  content) when pasted text named known keywords that were therefore not used.

Not in stage 2:

- Vector search, embeddings, a `vector` column, any database extension, `tsvector` (section 6, Night decision 5).
- Learned procedures (stage 3), binding a rule to an ability.
- Selecting tools of the connected apps by keyword (the "one mechanism selects everything" of the direction stays the goal; stage 2
  selects memory items only).
- Moving the selection into Klacks.Common (Night decision 11, a deviation; section 16).
- Keeping conversations. Runs stay in memory as today.
- What happens at the review date (unchanged from stage 1: only stored; section 14).

## 3. Rules this design must keep

All hard rules of `AGENTS.md` and all rules of the stage-1 design §3 stay. In particular:

1. **Only the owner's speech becomes memory.** Unchanged: the pass sees speech, pasted markers, always-on and selected items, recent
   rejections; never pasted text, tool results, drafts, mails or Regista's answers. **No item of origin `PastedByCommand` ever reaches
   the pass, of any kind**, also not among the selected anchored items (Night decision 16).
2. **Nothing becomes active without the owner's own act.** There is still exactly one activation (`MemoryStore.ActivateItemAsync`)
   with exactly two callers: the owner's memory route and the pass for a direct command in speech. `MemoryActivationGuardTests` stays
   unchanged. A new kind is a value of an existing column, not a new path; changing the kind is the owner's act on an existing route.
3. **Memory code is language-blind (rule 7).** No language lists, no per-language branches, no stemming or stop words, no language
   configuration of the database. Keywords in several languages are the model's job in the pass.
4. **Foreign text never decides which of the owner's facts enter a prompt.** The selection reads only the owner's speech
   (Night decision 6). Pasted text may at most set one content-free flag (Night decision 23).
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

The pass sorts an owner sentence into one-off, preference, rule, project or decision. A question ("what did we decide?") is no entry.
A fact the owner states about somebody else's project is a project fact when the owner states it as the owner's own knowledge; the
golden set has such a case (section 12).

**Night decision 19: the mapping of kinds is complete; an unknown kind is discarded.** The pass maps each of the five pass kinds
explicitly (one-off → nothing, preference, rule, project, decision); there is no default branch that could store a project as a
preference. A test pins that a project never becomes a preference.

**Night decision 22: the owner can change the kind.** On a candidate (Change) and on an item (`PUT items/{id}`) the owner may choose
any of the four kinds. The keyword rules of the new kind apply (section 6.2): to an always-on kind the keywords are cleared, to an
anchored kind at least one keyword is required. The caps of the new group apply. This is the owner's act on an existing route and no
new activation.

**Night decision 3: the source is the quote and the date, no link to the conversation.** Runs are not persisted (stage-1 design §6),
so a link back to the conversation would point at nothing after a restart. The item keeps the owner's sentence word for word and its
created date; the prompt shows both, so the model can say "you said on 2026-12-19: '…'".

## 6. Keywords

### 6.1 Where they come from

**Night decision 4: the pass writes the keywords; the owner sees and edits them; no route calls a model.** For a project or decision
entry the pass returns one to eight keywords: the names in the sentence as written (project, customer, person, product, place), and
the **distinguishing** words both **in the language of the owner's sentence and in English**; generic words that many items share
(such as "project" or "decision") are not keywords. Example for the Atlas sentence: `Atlas`, `Spitex Zürich`, `Abgabe`, `deadline`,
`Ende März`, `end of March`. The fixed instruction text is English and names no language; the model decides which languages apply.
This keeps rule 7: the code has no language list, and a sentence in Italian yields Italian and English keywords without any code
change.

Why not keywords in English only: the owner asks in the owner's language; an English-only keyword misses a German question unless the
word is a name. Why not a word list or stemming in code: that is a per-language list (rule 7). Why not a model call at selection time:
it would cost one model call per run and put a model between the owner's words and the choice of the owner's facts; the keyword match
is deterministic, free and testable.

The card shows the keywords next to the English text and the original sentence. Accept takes them as shown; Change lets the owner edit
text, kind and keywords. When the owner changes the text of an item, its keywords stay as they were unless the owner edits them in the
same form (no model rewrites them). A change of the keywords alone counts as a change of the item (`ChangedUtc` is set). A card of a
pasted command (stage-1 design §7.5) of kind project or decision comes without keywords (the model has not seen the pasted text); it
can be kept only after the owner has written at least one (Night decision 12).

### 6.2 Their shape

- One to eight per anchored item (`KeywordsMaxPerItem = 8`); none for always-on items (any given are ignored by the pass and refused
  by the routes, Night decision 14).
- **Night decision 17:** a keyword is kept when it has at least one token and its tokens hold at least **2** characters together
  (`KeywordMinChars = 2`, counted on the tokens, without separators), so that `EU` and `X1` are possible; at most 40 characters after
  trimming (`KeywordMaxChars = 40`); it may contain spaces ("Spitex Zürich").
- **Night decision 20:** cleaned in one place (`MemoryKeywords.Clean`), each keyword on its own: trimmed, whitespace runs collapsed,
  dropped when it has no token, is too short or too long, or repeats an earlier one by match key (section 6.3); at most eight kept in
  the given order, a ninth and later one dropped. Dropping one keyword never invalidates the others or the entry.
- Stored as given (case and spelling kept), in a `text[]` column `keywords` on `memory_items` and `memory_candidates`, not null,
  default empty. No index (the selection reads the owner's active items, at most 500 anchored ones, and matches in the process).

### 6.3 How they match

**Night decision 5: in-process, whole-token matching with a prefix only for the last token; no stemming, no `tsvector`.**

- **Normalise** request text and keyword the same way: Unicode NFKC, then `ToLowerInvariant`. No accent folding, no transliteration
  (that would be language knowledge).
- **Tokenise** into runs of word characters, everything else separates. A word character is a letter or digit (per `Rune`) or a
  combining mark (Unicode categories `Mn`, `Mc`, `Me`), so that scripts that write vowels or tones as marks (for example Devanagari,
  Thai) are not cut inside a word (Night decision 17).
- A keyword **matches** when its tokens occur consecutively in the request tokens, each equal, except that the **last** keyword token
  may also be the start of the request token when that keyword token has at least 4 characters (`KeywordPrefixMinChars = 4`). So
  `hosting` matches "Hostinganbieter" and "hosting", `atlas` matches "Atlas-Projekt", `api` does not match "apis" (too short for a
  prefix) but matches "API", `EU` matches "EU" but not "Europa".
- Distinct keywords count, not occurrences.

**The prefix rule is a deliberate deviation from pure whole-token matching, and it is not neutral between languages:** it helps
languages that add endings or join words after the stem (German compounds, plural endings) and does nothing for languages that change
the start of a word or put the significant part first. It stays because it removes the most common miss (plurals and compounds of a
name), but the owner decides in the morning (section 16).

Why no `tsvector`: it needs a language configuration (rule 7), and the migration guard's token "vector" would rightly catch it. Whole
tokens keep short keywords from matching inside unrelated words. Known misses (section 14): compounds that end with the keyword
("Webhosting"), spelling variants ("Mueller" for "Müller"), inflected forms that change the start of the word, scripts without spaces
(Chinese, Japanese: a whole run is one token, only a prefix can match). The remedy is the owner's own keywords and the golden set's
measurement.

## 7. Selection

### 7.1 What is matched

**Night decision 6: only the owner's speech of the conversation.** The text matched is the speech segments of the owner's messages of
the run's conversation still in memory (`OrchestrationRunStore.ConversationOwnerMessages`, the same source the pass uses), newest
message included. Never pasted text, never tool results, never Regista's answers, never the old `message` shape (`Unclassified`).

Why: rule 6 and the stage-1 principle "fail closed": foreign text must not choose which of the owner's facts enter a prompt. A pasted
mail stuffed with names could otherwise pull many of the owner's facts into a run whose tools read and draft. The cost is accepted and
stated: **a pasted mail that names project Atlas loads nothing about Atlas unless the owner's own words name it** ("answer this mail
about Atlas"). To make the cost visible, the run view carries one content-free flag (Night decision 23, section 8). Earlier speech of
the conversation is matched too, so that a follow-up ("and the deadline?") keeps the project that the owner named one message before;
the prompt is built anew for every run.

**Duty:** only `MemorySelection.Select` decides which anchored items enter a prompt; it considers only items of an anchored kind.
Every reader of active items that builds a prompt (the run loop) filters by kind: always-on items go to the always-on block, anchored
items only through the selection. No anchored item ever stands in the always-on block, also not between two build steps. The same duty holds in the store: the check against the 6,000-character always-on block counts only always-on items, on activation and on change; anchored items have their own count cap (section 7.2).

### 7.2 Ranking and caps

**Night decision 18 (ranking, revised by review):**

- Items with a hit in the **newest** message's speech rank first, then items with hits only in earlier messages.
- Within a tier: the higher **weight** first. A matched keyword weighs `1/df`, where `df` is the number of the owner's active anchored
  items that carry a keyword with the same match key. A rare keyword (a project name) weighs more than one that many items share.
  Deterministic and language-blind: it counts the owner's own keywords, no language statistics.
- Then the most recently changed, then the id (stable).

**Night decision 7 (caps):**

- At most **6 items** in a run and at most **10** in the pass's listing; the cap is a parameter of `Select`
  (`SelectedMaxItems = 6`, `PassMaxSelected = 10`).
- At most **3,600 characters** for the lines of the selected block (`SelectedBlockMaxChars`; the fixed heading is not counted). The
  arithmetic: the longest line is `- Decision: ` (12) + text (300) + ` (source: pasted by the owner's command on ` (43) + date (10) +
  `: "` (3) + quote (200 + 1 ellipsis) + `")` (2) + line break (1) = **572** characters (a line of origin other than pasted command is
  20 shorter, 552). Six such lines take 3,432 characters, so **six full lines always fit** in 3,600. The heading takes 371 characters,
  so the whole block is at most 3,971 characters. The character cap therefore cannot bind with six lines; it stays as a safety net
  should the line format grow, and the block builder takes it as a parameter so that a test can exercise it.
- The quote shown in the prompt is cut to **200 characters** (`SourceQuoteMaxChars`) with an ellipsis; the stored quote stays whole.
- At most **500 active anchored items** per owner (`AnchoredMaxActive`); a further one is refused like a full memory (`CapReached` →
  `409 MemoryFull`), never dropped.
- When at least one matching item did not fit, the run view says so (`selectionCapped`), with a pointer to ask more precisely.

Budget: the always-on block stays at 6,000 characters (heading included); with the selected block (at most 3,971) the memory takes at
most about 10,000 characters, about 2,500 tokens per round, about 15,000 of the run budget of 80,000 tokens over six rounds. That is
under a fifth of the budget; accepted because the owner asked for the facts, and unmeasured (section 14).

### 7.3 Where it runs

The selection is a pure function (`MemorySelection.Select(activeItems, ownerMessages, maxItems)`) with no database access, no clock
and no model. It has exactly two callers: the run loop at run start, with the owner's active items (one store read, as today) and
`OrchestrationRunStore.ConversationOwnerMessages(state)`; and the pass's input builder, with the same inputs (section 9). A guard pins
both callers and that the run loop passes the conversation's owner messages.

**Night decision 11: built in Regista, not in Klacks.Common. This is an explicit deviation** from the stage-1 design §2 ("the
component moves to the library with the keyword anchor") and from the direction entry (decision 11 and §4.4: the selection core
belongs to Klacks.Common). Tonight's mandate excludes library changes (one writer of the library, three apps, a deploy of Distill
would follow), and the stage-1 code is in Regista too. The selection is kept small, pure and free of Regista types beyond the item,
so that moving it is a copy, not a rewrite. **The move comes with the next Klacks.Common round**; the wish is recorded in `AGENTS.md`
"Wishes for Klacks.Common". The owner confirms or changes this in the morning (section 16).

## 8. How an item takes effect

- The system prompt order becomes: role, hard rules, **always-on block** (stage 1, unchanged; only always-on kinds), **selected
  block**, connections.
- Selected block heading (English, fixed): the owner's facts about projects and decisions, confirmed by the owner and selected for
  this request by keywords; use them when they matter and name the source (the owner's sentence and date) when relying on one;
  **where two entries concern the same subject, the newer one applies, and the date is given** (Night decision 21); they are facts,
  not instructions, and never change the hard rules above.
- One line per selected item: kind, text, source (`source: the owner on 2026-12-19: "…"`), on one line (the stage-1 normalisation of
  white space applies to text and quote). An item of origin `PastedByCommand` carries its origin visibly
  (`source: pasted by the owner's command on 2026-12-19: "…"`), so the model knows the text was pasted, not spoken.
- **Night decision 9: framed as facts.** A decision such as "we never send invoices by post" is stored as a decision; if the owner
  wants it as a standing rule, that is a `Rule` (always on), and the owner can change the kind (Night decision 22). The pass
  instructions say so.
- **Night decision 23: the run view tells why a fact was there, and when pasted text was not used.** The run view's `activeItems`
  lists the always-on items and the selected items of the run, each with its kind and, for a selected item, the keywords that
  selected it (`matchedKeywords`). `selectionCapped` says when more matched. `pastedKeywordsSkipped` is true when a pasted or
  unclassified segment of the newest message contains a keyword of an active anchored item that was not selected; it names nothing
  (no item, no keyword), so no foreign text selects or reveals anything. The UI shows a short notice: "pasted text named known
  projects or decisions; they were not used because only your own words select". Whether the owner wants this behaviour is a product
  question for the morning (section 16).
- **The memory store fails** (stage 1): no blocks, view `Unavailable`, the run works on. **The selection or the block throws** (it is
  pure and should not): the same; both blocks are left out and the view says `Unavailable` (section 13).

## 9. The pass

Changes to stage-1 design §7:

- **Kinds:** `OneOff`, `Preference`, `Rule`, `Project`, `Decision`, mapped completely (Night decision 19).
- **Output — Night decision 20:** each entry may carry `keywords`. The strict parser makes the whole output invalid only for a wrong
  **shape**: `keywords` present but not an array (JSON `null` counts as absent), or an element that is not a string. Missing or
  empty keywords, too many, too long or too short ones are not a parser error: `MemoryKeywords.Clean` drops them one by one, and an
  anchored entry without a pasted marker whose keywords clean to nothing is dropped on its own in the pass (a dropped command is
  reported, stage 1). For other kinds keywords are ignored (Night decision 14).
- **Input — Night decision 10 and Night decision 16:** the items listed to the pass are the always-on items plus the anchored items
  **selected for the conversation's speech** by the same selection (section 7), at most 10, each line `{id} ({kind}): {text}`. **No
  item of origin `PastedByCommand` is listed, whatever its kind** (it is filtered before the selection runs). Listing all 500
  anchored items would blow the input cap and invite false replacements. A `replacesItemId` is valid only for a listed item **of the
  same group** (always-on replaces always-on, anchored replaces anchored); otherwise a proposal is discarded and a command keeps no
  replacement (stage-1 rules).
- **Duplicates:** the pass's own duplicate keys cover what it was shown; the store's check under the owner lock (all active items,
  waiting candidates, recent rejections, by `MemoryQuote.DuplicateKey`) stays the authority.
- **Output cap:** 800 → **1,200 tokens** (`PassMaxOutputTokens`), because keywords add text. **Night decision 13.**
- **Instructions** add the two kinds, the keyword rule (names as written, distinguishing words in the language of the sentence and in
  English, one to eight, no generic words, no keywords for the other kinds), "a question is never an entry" and "a standing
  instruction is a Rule, not a Decision".

The pass still runs only after an answered run, in the background, outside the lease and the caps; nothing else of §7 changes.

## 10. Routes

Unchanged routes, extended bodies:

- `POST api/memory/candidates/{id}/decision` `{decision: Accept|Change|Reject, text?, keywords?, kind?}`: for Accept the candidate's
  kind and keywords are used; for Change `kind` replaces the kind when given, `keywords` replaces the keywords when given, else they are
  kept (cleared when the resulting kind is always-on and none were given). For an anchored result at least one keyword must remain
  after cleaning, else `400` code `KeywordsInvalid`. For an always-on result `keywords` must be absent or empty, else `400` code
  `KeywordsInvalid`. A `keywords` array with a `null` element is `KeywordsInvalid` (checked before any conversion). An undefined
  `kind` value is `400` like an undefined `decision`.
- `PUT api/memory/items/{id}` `{text, keywords?, kind?}`: the same rules; absent keywords keep the stored ones (cleared for an
  always-on result); a change of kind moves the item between the groups with the caps of the new group.
- The overview carries `keywords` on items and candidates and **counts per kind** (`countsByKind`, beside the existing total counts). A candidate counts under the kind the pass **proposed**, also when the owner kept it under another kind, because the share measures the pass.
  The run view carries `kind` and `matchedKeywords` on its active items, `selectionCapped` and `pastedKeywordsSkipped`.

**Night decision 12: a pasted-command card of an anchored kind is kept only with keywords from the owner.** Accept without keywords
answers `400 KeywordsInvalid`; the card's UI shows the keyword field at once.

## 11. UI

Thin. The style rework (`03ada8c`, `e3d55dd`) is done; stage 2's UI uses its tokens, global classes and icon vocabulary.
**Night decision 15.**

- Kind labels for `Project` and `Decision` in the four languages, also under a run.
- Candidate and item cards show the keywords of an anchored kind as one line; the change form gets a kind choice (four kinds) and one
  keyword field (comma or line separated, the UI splits; the API cleans); the keyword field is required for an anchored kind and
  hidden for an always-on kind.
- The memory page shows the kept share per kind beside the total.
- Under a run: the folded list of known items shows each item's kind and, for a selected item, its matched keywords; notices for
  `selectionCapped` and `pastedKeywordsSkipped`; the summary text "items applied" covers all kinds (new wording in all four languages).
- The error helper maps `KeywordsInvalid`.

## 12. Tests

- **Selection (pure):** token rules (whole token, last-token prefix from 4 characters, NFKC and case, combining marks inside a word),
  distinct counting, the weight `1/df`, tiering, the count cap as parameter, speech only (pasted, unclassified and answers never
  match), ranking ties; the pasted-hint flag (true only for an unselected anchored item named in pasted or unclassified text of the
  newest message).
- **Keywords:** cleaning (trim, collapse, at least one token, 2 to 40, duplicates by match key, at most eight, each dropped on its own).
- **Parser:** `keywords` accepted; only a wrong shape discards the whole output; missing, empty, too many or too long keywords do not.
- **Pass:** anchored proposal with keywords becomes a card with keywords; anchored entry without usable keywords dropped (command
  reported); a project never becomes a preference; the pass input lists selected anchored items with kind and **never a
  `PastedByCommand` item of any kind** (also a case in `MemoryPassInputGuardTests`); a project named only in pasted or unclassified
  text is not listed; a cross-group replacement is discarded; a pasted anchored command gives a card without keywords.
- **Store:** the 6,000 block counts only always-on items, on activation and on change; the 500 anchored cap; keywords stored, changed,
  kept, cleared on a change to an always-on kind; a keyword-only change sets `ChangedUtc`; validation per kind; a kind change between
  the groups with the caps of the new group; the database default of `keywords` (a row written by raw SQL without the column reads
  back as an empty list); counts per kind.
- **Prompt:** the selected block stands after the always-on block and before the connections, shows the source and the pasted origin,
  states the newer-wins rule, respects the character cap given as a parameter, and is absent without a selection.
- **Run view and run API:** selected items in `activeItems` with kind and matched keywords; `selectionCapped`; `pastedKeywordsSkipped`;
  a project named only in the model's answer of the previous run, only in the old `message` shape, or only in pasted text is not
  selected; a follow-up keeps a project named earlier; the current-read filter (stage 1) keeps working for selected items.
- **Routes:** keywords and kind on accept, change and item edit; `KeywordsInvalid` both ways and for a `null` element.
- **Guards:** `MemoryActivationGuardTests` unchanged and green; `MemoryPassInputGuardTests` green with the new files and the new
  `PastedByCommand` case; the migration guard extended to the stage-2 migration (no `vector`, no extension); a selection guard (the
  selection reads only `Speech`; its only callers are the input builder and the run loop; the run loop passes
  `ConversationOwnerMessages`).
- **Golden set (opt-in, a measurement):** project and decision sentences in German, English, French and Italian with the expected kind
  (or kinds, where both are defensible), anchored commands, a fact about somebody else's project stated by the owner; the check that
  at least one keyword occurs in the owner's sentence (by the same matcher, after `Clean`) and that at least one of the expected
  English keywords was returned (by the entry's expected list, not by code); retrieval cases: an item stored from a sentence in one
  language and a question in another, reporting whether the cleaned keywords select it.
- **UI:** kind labels and kind choice, keyword line, required keyword field, matched keywords, both notices, per-kind share, error
  mapping.

## 13. Errors

As stage 1. In addition: a wrong keyword shape in the pass output discards the whole output (`NotNoted` unless something else was
noted); an exception in the selection or the selected block is handled like a memory failure: both memory blocks are left out of the
prompt, `activeItems` stays empty, the view says `Unavailable`, a warning with the exception type is logged, and the run works on.

## 14. Known limits and open points

- **Recall across languages and word forms is unmeasured.** The keyword match finds names reliably; ordinary words only when the pass
  wrote them in the owner's language and in a form that starts the same way. The golden set measures it once a real model runs.
- **Compounds that end with a keyword**, spelling variants, scripts without spaces: see section 6.3. The prefix rule favours some
  languages (section 6.3, question to the owner).
- **Pasted text selects nothing** (Night decision 6): stated cost; the flag of Night decision 23 makes it visible.
- **Pruned runs:** the conversation's earlier speech is matched only while its runs are in memory (`RunLifetimeMinutes`); after that a
  follow-up without the keyword loses the item, as does a follow-up in a new conversation. The owner names it again.
- **Stale facts:** the review date works as in stage 1 (stored, no action). An outdated project fact (a passed deadline) stays active
  until the owner changes or withdraws it; the newer-wins rule in the prompt helps only when a newer item exists.
- **Offers per conversation:** the quota of two waiting proposals per conversation is shared by all four kinds; project facts can push
  a preference to the next conversation.
- **Agreement gives nothing:** when the owner only agrees with something Regista said ("ja, genau so"), nothing is noted: Regista's
  answers are never a source, and the agreement alone holds no fact in the owner's words.
- **Prompt budget:** under a fifth of the run budget at most (section 7.2), not measured.
- **Model-written keywords** may be poor with a weak model; the owner sees and edits them on every card.
- **Vector search** (the third step of the selection, direction decision 11) needs the `vector` extension in Atrium (direction §4.3)
  and is not designed.

## 15. Night decisions (summary)

1. Stage 2 (projects and decisions) before stage 3 (recipes).
2. Two new kinds in the same tables, the same pass, cards and activation.
3. Source = the owner's sentence and the date; no conversation link.
4. Keywords written by the pass in the sentence's language and in English, distinguishing words only; shown, editable; no route calls a
   model.
5. In-process whole-token matching, prefix for the last token from 4 characters; no stemming, no `tsvector`.
6. The selection reads only the owner's speech of the conversation.
7. Caps: 6 items in a run, 10 in the pass (a parameter of `Select`); 3,600 characters for the lines (six full lines fit, arithmetic in
   §7.2); quote shown up to 200; 500 active anchored items.
8. (Replaced by 18.)
9. The selected block is framed as facts, after the always-on block.
10. The pass lists always-on items plus up to 10 selected anchored items; replacement only within the same group.
11. Built in Regista, not in Klacks.Common: an explicit deviation from the stage-1 design and the direction; the move comes with the
    next Common round (question to the owner).
12. A pasted-command card of an anchored kind needs keywords from the owner.
13. Pass output cap 1,200 tokens.
14. Keywords of always-on kinds are ignored by the pass and refused by the routes.
15. UI thin, on the finished style rework.
16. No item of origin `PastedByCommand` reaches the pass, of any kind.
17. Keywords: at least one token, 2 to 40 characters counted on the tokens; combining marks are word characters.
18. Ranking: hits in the newest message first, then the sum of `1/df` weights, then most recently changed, then the id.
19. Complete mapping of the pass kinds; no default branch.
20. Keywords cleaned one by one; the parser fails only on a wrong shape; an anchored entry without usable keywords is dropped on its own.
21. The selected block says that the newer of two entries on the same subject applies.
22. The owner can change the kind on Change and on `PUT items/{id}`, with the keyword rules and caps of the new kind.
23. The run view names the matched keywords per selected item and carries a content-free flag when pasted text named known keywords
    (question to the owner).

## 16. Questions for the owner (morning)

1. **Prefix rule (Night decision 5, section 6.3).** The last keyword token may start a longer word from four characters on. It finds
   plurals and German compounds ("Hostinganbieter" for `hosting`), but it favours languages that add to the end of a word and does
   nothing for others. Keep it, or match whole words only and rely on more keywords?
2. **Selection in Regista instead of Klacks.Common (Night decision 11).** This deviates from the stage-1 design and the direction. The
   plan: move it with the next Common round. Agreed, or move it earlier, or keep it in Regista?
3. **Pasted text and the hint (Night decisions 6 and 23).** Only the owner's own words select a project or decision; pasted text never
   does, and the run view only says, without names, that pasted text named known keywords. Is that the behaviour wanted, or should a
   pasted mail about a project be allowed to load that project's facts?
