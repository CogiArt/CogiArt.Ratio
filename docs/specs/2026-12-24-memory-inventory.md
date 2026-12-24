# Ratio memory: what is there, what a search by meaning needs

Date: 2026-12-24. Read from `main` (496c827). **Text only: nothing was built, nothing was run.** What is said about the present state was
read in the code or in `AGENTS.md`; what is marked **proposal** is not decided. Sizes: S, M, L, a feeling and not a measurement.
The separate design of the vector memory was not at hand; where the two differ, that design wins and this list has to be compared.

## 0. In short

1. Most of the memory exists: tables, proposals, the owner's yes, origin mark, keyword selection, two prompt blocks, a memory page.
2. Missing are: a way to compute vectors, a place for them, synonyms per language, conclusions with several sources, a check of foreign
   text in code, and a forgetting that also holds against a new proposal.
3. **Two rules of `AGENTS.md` have to change first**: rule 6 names the guard "no `vector`, no `CREATE EXTENSION`"; rule 7 forbids
   language lists in memory code, while synonyms per installed language need one.
4. **pgvector does not run on a server today**: the scripts cannot create an extension (section 3.2).
5. At most 500 project and decision items can be active. So the first version can compare in the process, without pgvector (decision 1).

## 1. The five rules and how far they hold today

| Rule | Today | Gap |
| --- | --- | --- |
| Only the owner's own words count | Holds for the pass: it reads speech; pasted text is only a marker; the quote must stand in the newest message. Guards `MemoryPassInputGuardTests`, `MemorySelectionGuardTests` | Text pasted by the owner can become an item by an explicit command **and** a click; it is marked `PastedByCommand` and never reaches the pass. To confirm: does that stay? |
| Foreign text is checked | An instruction to the model (`ForeignTextInstruction`), the origin mark in both blocks, `MarkForeignContent` for an item of pasted origin | No code compares anything. The instruction was never measured with a real model |
| A conclusion only after the owner's yes | Holds: one method activates (`ActivateItemAsync`), two callers: the owner's route, and an explicit command in the owner's speech. Guard `MemoryActivationGuardTests` | There are no conclusions yet: a proposal comes from one sentence of the newest message |
| Neutral keywords with synonyms per installed language | One flat list of 1 to 8 keywords per item, in the language of the sentence and in English | No link between words of one meaning, no language on a word, no room for four languages |
| Logical forgetting | `Withdrawn` keeps the row and takes it out of every prompt | Section 2.3 |

## 2. What is there

### 2.1 Tables
`MemoryModelConfiguration`, two tables, both with the owner id, enums as text, an index on owner and status:

| Table | Holds |
| --- | --- |
| `memory_items` | kind (`Preference`, `Rule`, `Project`, `Decision`), text (300, English when the pass wrote it), the owner's sentence (1,000), origin (`Proposed`, `OwnerCommand`, `PastedByCommand`), status (`Active`, `Withdrawn`), dates of creation, change and review, the candidate, `keywords text[]` |
| `memory_candidates` | the proposed text, sentence, origin, status (`Waiting`, `Accepted`, `Changed`, `Rejected`, `Expired`), the item it replaces, the conversation it came from and the one it was offered in, expiry (90 days), keywords |

### 2.2 The way of a memory
1. After an answered run a background pass (`MemoryPassRunner`, task `memory-pass`) reads the owner's speech. At most 3 entries, strict
   JSON, each with an exact quote.
2. A proposal waits as a card, at most 2 per conversation. An explicit command in speech is stored at once and can be undone.
3. The owner keeps, changes or rejects, on the main page or the memory page.
4. Preferences and rules stand in every prompt (6,000 characters at most). Projects and decisions only when the owner's speech names one
   of their keywords (`MemorySelection`): at most 6 items and 3,600 characters, 500 active ones per owner.
5. The run shows which items were used and by which keywords.

Tests: about 20 classes under `CogiArt.Ratio.Tests/Memory`, four guards, UI specs. The golden set (44 sentences, 3 cases across languages,
9 retrieval cases) checks its structure always; with a real model it has never run.

### 2.3 Weak points found while reading
- **A withdrawn item can be proposed again.** `IsKnownTextAsync` compares with active items, waiting proposals and rejections, not with
  withdrawn items. What the owner made Ratio forget can come back as a card.
- **Only the newest 20 rejections count** in the same check, while the type's summary says a rejected text is never proposed again.
- **A replaced item does not say what replaced it.** It becomes `Withdrawn`, as if the owner had taken it back.
- **"Delete for good" removes the row** of a withdrawn item and its candidate. That is no logical forgetting (decision 4).
- **The review date is stored and never used.**
- **Speech is matched only while its run is in memory.** After a restart or in a new conversation the owner has to name the project again.

## 3. What a search by meaning needs

### 3.1 Vectors
CogiArt.Common has no interface for embeddings. Its model list even filters such models out (`NonChatModelPatterns`). Needed:
- a call "texts in, vectors out" in the LLM area, with a task of its own, so the owner chooses the model as for the other tasks;
- a model that covers many languages, because the item is English and the question is not;
- the model's name and the number of dimensions with every vector: vectors of two models must never be compared;
- **an answer to where the text goes.** With a provider on the internet, every question of the owner would be sent there once more, and
  every item once (decision 2).

### 3.2 pgvector: what stands in the way
| Place | State |
| --- | --- |
| Server scripts (Common, `deploy/server/README.md`, known limits) | An extension the app's role may not create does not work: migration, nightly backup and every upgrade fail. Named way: a key `DB_EXTENSIONS`, creation as `postgres` in every new database, restore with `--no-comments` |
| Server package | pgvector is a package of its own beside PostgreSQL; setup does not install it |
| CI on Linux | The database image already has pgvector |
| CI on Windows | Uses the PostgreSQL of the runner image; **whether it has pgvector was not checked**. Without it every database test there fails as soon as a migration needs it |
| CI server rehearsals | They use the runner's own PostgreSQL, so the same question |
| A PC | A plain PostgreSQL for Windows has no pgvector; the shared runtime must bring it |
| Guards | `MemoryMigrationGuardTests` forbids the word in the first two migrations (may stay) and in the model snapshot (must change) |

### 3.3 Storage (proposal)
A table of its own, `memory_vectors`: item, owner, model, dimensions, hash of the text, vector. Not a column of `memory_items`, because
- a new model or a lost vector then never touches what the owner confirmed;
- everything in it can be computed again, so a backup without it loses nothing;
- withdrawing deletes the vector in the same save, while the item's row stays.

### 3.4 Selection (proposal)
- Keywords first, as today. The meaning only **adds** items the keywords missed; it never pushes out a keyword hit.
- The question is only the owner's speech, through `ConversationOwnerMessages`, as the guard demands today.
- A search by meaning always finds a nearest item. A minimum similarity is needed, one per model, taken from a measurement.
- The caps stay: 6 items, 3,600 characters. The run says "found by meaning" beside "found by keyword", so a wrong hit is visible.
- **Items of pasted origin get no vector** at first. Otherwise a pasted text could be worded so that it is close to many questions.
- No model, no answer in time, no vector: the run goes on with keywords alone and says so. The memory never blocks a run.
- Preferences and rules are not searched; they stand in every prompt anyway.
- Vectors are computed in the background after the owner's yes, never in a route (no route calls a model) and never under the owner lock.

### 3.5 Synonyms per language (proposal)
A table `memory_terms`: item, a neutral English concept, language tag, word. The pass writes the words for all installed languages; the
owner sees and edits them on the card.
- **The list of languages comes in as data.** The API has one: `RatioUiLanguages.All`. Memory code gets it as a parameter and has no
  branch per language. Rule 7 then reads: no language named in memory code, the list only from the installation.
- **Weight per concept, not per word.** Today every matched keyword adds its weight; with four languages one item would win by its synonyms.
- The caps of today do not fit: 8 keywords per item, 1,200 output tokens for 3 entries.
- A new language later: existing items lack its words. They are added in the background, or the search by meaning covers the gap.
- `keywords` is taken over as terms without a language; no word the owner wrote is lost.

### 3.6 Conclusions (proposal)
A conclusion rests on several sentences, a candidate has room for one. Needed: a table of sources (candidate or item, sentence, date), an
origin of its own (`Concluded`), and a card that shows **all** sources. Such an entry never takes the way of the direct command: only a
click makes it active. Conversations are not kept, so the sources can only be sentences already stored with items or read in this run.

### 3.7 Check of foreign text in code (proposal)
Before an item of pasted origin becomes active, compare it with what the owner confirmed: same subject, other statement. The result is a
**hint on the card**, never a decision and never a silent refusal. It needs vectors to find the same subject; without them, keywords.

## 4. Tests

**Without a real model (always)**
1. Owner's words: pasted, unclassified and foreign segments never reach the vector call, neither as question nor as item. Guard on the
   callers, like `MemorySelectionGuardTests`.
2. A fake vector source with fixed values: order, minimum similarity, ties, caps; keyword hits stay in front.
3. Vectors of another model or another length are never compared; a changed text makes the old vector void.
4. Source missing, slow, wrong length, not a number: the run answers with keywords, the view says so.
5. Withdrawn, replaced and deleted items: gone from the search in the same save, also when a computation was under way.
6. A withdrawn or rejected text is not proposed again, also as number 21.
7. Two owners: no item, term or vector of the other one.
8. Terms: one concept matched in three languages weighs once; a language unknown to the code works from the list alone.
9. Conclusion: never active without a click, also with a command in the same message; all sources on the card.
10. No text, question or vector in the log.
11. Activation still has exactly two callers (`MemoryActivationGuardTests` unchanged).

**With a database**
12. Migration over existing items: nothing lost, keywords become terms, old items get their vector later.
13. Backup and restore, with the extension if there is one; a restore without vectors computes them again.
14. A server without the extension: a clear message before the migration, not after it.

**Only with a real model (opt-in, a measurement)**
15. The golden set of today, for the first time: it is the base line without vectors.
16. New cases: a question without any shared word, in the four languages; questions that must find **nothing**; compounds that end with
    the keyword. The minimum similarity comes from these.

## 5. Packages

| # | Package | Where | Needs | Size |
| --- | --- | --- | --- | --- |
| A | Forgetting that holds: withdrawn texts and all rejections count, "replaced by", the delete rule | Ratio | decision 4 | S |
| B | Golden set with a real model, new cases of test 16 | Ratio | a key of the owner | S |
| C | Terms per language: table, pass, weight per concept, card, memory page | Ratio | rule 7 changed, decision 3 | M |
| D | Embedding call, task and model choice | Common | decision 2 | M |
| E | Vectors: table, background computation, delete with the item | Ratio | D, decision 1 | M |
| F | Search: joined with the keywords, minimum similarity, view "found by meaning" | Ratio | E, B for the value | M |
| G | Conclusions with several sources | Ratio | A | M |
| H | Check of pasted text against confirmed items | Ratio | F, or C with keywords only | S |
| I | Extension on servers, in CI and on a PC | Common, runtime | only if decision 1 says pgvector | M |

- **Can start apart:** A, B, C and D. A, C, E and G each change the tables: one after the other, because they share the model snapshot.
- **Proposed order:** A, B, C, D, E, F, H, G. B comes early: without its numbers nobody can say whether F is better than C.
- The pure parts of F can be written before D and E, against the fake vector source.
- C, E, F and G touch the pass or the run loop. Other work on the run loop has to be settled first.

## 6. Decisions needed

1. **pgvector now or later?** Proposal: later. The vectors go into an ordinary `real[]` column and are compared in the process, behind an
   interface. With at most 500 items that is a small list; no extension, no change of the server scripts, no question about Windows.
   pgvector pays once whole conversations or documents are searched. *Against it:* the table changes once more then. If pgvector is
   wanted from the start, package I comes before E.
2. **Where are vectors computed?** (a) At a provider the owner chose: simple, but the text of every question leaves the machine once more.
   (b) A model on the machine: nothing leaves it, but there is a file to ship and memory to spend. Proposal: the interface allows both,
   nothing is sent before the owner has chosen. Which local model fits was not examined.
3. **Who writes the synonyms?** Proposal: the pass, and the owner sees them before the yes. They then count as confirmed with the card.
4. **"Delete for good": does it stay?** Proposal: yes, as a second, separate step after withdrawing, because the owner must be able to
   remove a sentence really. Backups still hold it until they expire. The other reading: rows are never deleted.
5. **Pasted text by explicit command and click:** stay as today, or never an item?
6. The three open questions of the stage-2 design (section 16) touch C and F: the prefix rule, the place of the selection core, and
   whether pasted text may load the facts of a project.

## 7. Not looked at

Sizes in the running system, cost per run, quality of any embedding model, the shared runtime on a PC, the learned procedures (stage 3, a
draft in `docs/specs`).
