# Regista Memory Stage 2 (Projects and Decisions, Keyword Selection) Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Regista remembers facts about the owner's projects and the owner's decisions (with the owner's sentence and date as source) and puts such an item into a run's prompt only when the owner's speech in the conversation names one of its keywords.

**Architecture:** Two new values of `MemoryKind` (`Project`, `Decision`) in the existing tables, plus a `keywords text[]` column on both tables. The existing pass writes them (with distinguishing keywords in the language of the owner's sentence and in English), the existing cards and the two existing activation places keep them, the owner can change kind and keywords. A new pure selection (`MemorySelection`, `MemoryKeywordMatch`) matches the keywords of the owner's active anchored items against the **speech** segments of the conversation and ranks by rarity (`1/df`); a second prompt block (`MemorySelectedBlock`) shows the selected items with their source after the always-on block. Memory code stays language-blind (rule 7): no language lists, no stemming, no database text search.

**Tech Stack:** as stage 1: .NET 10 minimal API, EF Core 10 + Npgsql (snake_case), NUnit 4 + Shouldly + WebApplicationFactory, Angular 22 (standalone, OnPush, signals, `inject()`), Vitest through `ng test`, ngx-translate.

**Design:** `docs/specs/2026-12-20-memory-projects-and-decisions-design.md` ("design §N", "ND N" for a night decision). Where this plan and the design disagree, the design wins; where the plan and the code disagree, the code wins and the plan is the defect.

---

> **Git note:** the executing session (PC 2) pushes after every green task, as in stage 1 (push release confirmed for the night). Selective staging only (`git add -- <paths>`), check `git diff --cached --name-only` before each commit. Never edit `common/Klacks.Common`. Build with `-m:1`.

> **Not verified when this plan was written:** no code in this plan was compiled or run. Signatures were read at commit `7c290e7`; the UI after the style rework (`03ada8c`, `e3d55dd`). Treat a compile error or a moved file as a plan defect to fix in place, not as a reason to change the design.

## Conventions used in every task

As in the stage-1 plan, section "Conventions used in every task": copyright header and English summary doc comment in every new `.cs`/`.ts` file, one type per file, no magic strings or numbers outside constants, the same test commands, i18n keys in all four files in sorted order. In addition: **no memory code may name a language** (rule 7); the only language-specific content is test data (golden set, test sentences). UI work uses the style rework's tokens, global classes (`card-outline`, …) and icon vocabulary; the style guards must stay green.

## File structure

API (`Klacks.Regista.Api/`):
- `Domain/Memory/MemoryKind.cs` (modify) — add `Project = 2`, `Decision = 3`.
- `Domain/Memory/MemoryKinds.cs` — `IsAnchored(MemoryKind)`.
- `Domain/Memory/MemoryItem.cs`, `MemoryCandidate.cs` (modify) — `List<string> Keywords`.
- `Domain/Constants/MemoryLimits.cs` (modify) — keyword, selection and pass caps.
- `Domain/Constants/MemoryTables.cs` (modify) — keywords column type and default.
- `Application/Memory/MemoryKeywordMatch.cs` — normalise, tokenise, match (design §6.3).
- `Application/Memory/MemoryKeywords.cs` — clean a keyword list (design §6.2).
- `Application/Memory/MemorySelection.cs`, `MemorySelectionMatch.cs`, `MemorySelectionResult.cs` — rank and cap the anchored items matched by the owner's speech (design §7).
- `Application/Memory/MemoryPastedHint.cs` — the content-free flag of ND 23.
- `Application/Memory/MemorySelectedBlock.cs`, `MemorySelectedBlockResult.cs` — the second prompt block (design §8).
- `Application/Memory/MemoryTexts.cs` (modify) — selected block texts, kind-aware pass lines, pass instructions.
- `Application/Memory/MemoryPassKind.cs`, `MemoryPassEntry.cs`, `MemoryPassParser.cs`, `MemoryPassInput.cs`, `MemoryPassInputBuilder.cs`, `MemoryPass.cs` (modify).
- `Application/Memory/MemoryActivation.cs`, `MemoryOutcome.cs`, `IMemoryStore.cs`, `MemoryItemView.cs`, `MemoryCandidateView.cs`, `MemoryOverview.cs` (modify); `MemoryKindCounts.cs` (new).
- `Infrastructure/Persistence/Memory/MemoryStore.cs`, `MemoryModelConfiguration.cs` (modify); migration `<timestamp>_MemoryStage2.cs` (+ Designer, snapshot).
- `Application/Orchestration/ActiveItemView.cs`, `RunMemoryView.cs`, `OrchestrationRunState.cs`, `OrchestrationRunLoop.cs`, `OrchestrationSystemPrompt.cs` (modify).
- `Presentation/Endpoints/MemoryDecisionInput.cs`, `MemoryTextInput.cs`, `MemoryEndpoints.cs`, `Presentation/Constants/MemoryRoutes.cs` (modify).

Tests (`Klacks.Regista.Tests/`):
- New: `Memory/MemoryKeywordMatchTests.cs`, `Memory/MemoryKeywordsTests.cs`, `Memory/MemorySelectionTests.cs`, `Memory/MemoryPastedHintTests.cs`, `Memory/MemorySelectedBlockTests.cs`, `Architecture/MemorySelectionGuardTests.cs`, `Memory/Golden/MemoryGoldenRetrievalCase.cs`.
- Extend: `Memory/MemoryTablesTests.cs`, `Memory/MemoryStoreTests.cs`, `Memory/MemoryPassParserTests.cs`, `Memory/MemoryPassInputBuilderTests.cs`, `Memory/MemoryPassTests.cs`, `Memory/MemoryApiTests.cs`, `Memory/MemoryRunApiTests.cs`, `Memory/MemoryRunViewCurrentTests.cs`, `Orchestration/SystemPromptMemoryBlockTests.cs`, `Orchestration/ConnectionNoticesTests.cs`, `Architecture/MemoryMigrationGuardTests.cs`, `Architecture/MemoryPassInputGuardTests.cs`, `Memory/Golden/*`.
- Callers that break by signature (fix in the task that changes the signature): `Memory/Golden/MemoryGoldenModelTests.cs:92` (`OrchestrationSystemPrompt.Build` gets `selectedBlock`), `Memory/MemoryRunViewCurrentTests.cs:258-259` (`ActiveItemView` gets `Kind` and `MatchedKeywords`), `Memory/MemoryPassParserTests.cs:26` (`MemoryPassEntry` gets `Keywords`), the test stores `Memory/*MemoryStore.cs` (`IMemoryStore.ChangeItemAsync`), every `new MemoryActivation(...)`.

UI (`Klacks.Regista.Ui/src/`):
- `app/memory/memory.constants.ts` (`MemoryKind`, `MEMORY_KIND_KEYS`, `MemoryProblemCode`, `MEMORY_ERROR_KEYS`, `EMPTY_RUN_MEMORY`), `memory-item.interface.ts`, `memory-candidate.interface.ts`, `active-item.interface.ts`, `run-memory.interface.ts`, `memory-counts.interface.ts`, `memory-overview.interface.ts`, `memory.service.ts`, `memory-error.helper.ts` (+ spec).
- `app/memory/memory-candidate-card/*`, `app/memory/memory-item-card/*`, `app/main-page/run-memory/run-memory.component.{ts,html}`, `app/memory-page/memory-page.component.{ts,html,spec.ts}`, `app/testing/memory-fixtures.testing.ts`.
- `i18n/{de,en,fr,it}.json`.

Docs: `AGENTS.md`, `README.md` (last task).

## Contracts (defined once, used by later tasks)

| Name | Where | Shape |
| --- | --- | --- |
| `MemoryKind` | Domain/Memory | `Preference=0, Rule=1, Project=2, Decision=3` (stored as text) |
| `MemoryKinds.IsAnchored(MemoryKind)` | Domain/Memory | true for `Project`, `Decision` |
| `MemoryLimits` (new members) | Domain/Constants | `KeywordsMaxPerItem=8`, `KeywordMinChars=2`, `KeywordMaxChars=40`, `KeywordPrefixMinChars=4`, `SelectedMaxItems=6`, `SelectedBlockMaxChars=3_600` (lines only, heading excluded), `SourceQuoteMaxChars=200`, `AnchoredMaxActive=500`, `PassMaxSelected=10`; changed: `PassMaxOutputTokens=1_200` |
| `MemoryKeywordMatch` | Application/Memory | `Tokens(string) : IReadOnlyList<string>`, `Key(string) : string`, `Matches(IReadOnlyList<string> keywordTokens, IReadOnlyList<string> textTokens) : bool` |
| `MemoryKeywords.Clean(IEnumerable<string?>?) : IReadOnlyList<string>` | Application/Memory | each keyword on its own: trimmed, collapsed, ≥ 1 token, 2–40, distinct by `Key`, at most 8 |
| `MemorySelection.Select(IReadOnlyList<MemoryItem> activeItems, IReadOnlyList<IReadOnlyList<MessageSegment>> ownerMessages, int maxItems) : MemorySelectionResult` | Application/Memory | anchored items only, speech only, ranked, capped by `maxItems` |
| `MemorySelectionMatch(MemoryItem Item, bool InNewest, double Weight, IReadOnlyList<string> MatchedKeywords)` | Application/Memory | record |
| `MemorySelectionResult(IReadOnlyList<MemorySelectionMatch> Matches, bool Capped)` | Application/Memory | record |
| `MemoryPastedHint.AnySkipped(IReadOnlyList<MemoryItem> activeItems, IReadOnlyList<MessageSegment> newestMessage, IReadOnlySet<Guid> selectedIds) : bool` | Application/Memory | ND 23 |
| `MemorySelectedBlock.Build(IReadOnlyList<MemorySelectionMatch> matches, int maxLineChars) : MemorySelectedBlockResult` | Application/Memory | the run passes `MemoryLimits.SelectedBlockMaxChars` |
| `MemorySelectedBlockResult(string Text, IReadOnlyList<MemorySelectionMatch> Included, bool Capped)` | Application/Memory | `Text` empty when nothing is included |
| `MemoryPassEntry(..., int? PastedMarker, IReadOnlyList<string> Keywords)` | Application/Memory | `Keywords` last, never null (raw from the model) |
| `MemoryPassInput(..., IReadOnlySet<Guid> ActiveItemIds, IReadOnlyDictionary<Guid, MemoryKind> ListedKinds)` | Application/Memory | `ListedKinds` last |
| `MemoryActivation(..., Guid? ReplacesItemId, IReadOnlyList<string> Keywords)` | Application/Memory | `Keywords` last |
| `MemoryOutcome.KeywordsInvalid = 7` | Application/Memory | route: `400`, code `KeywordsInvalid` (mapped from Task 4 on) |
| `IMemoryStore.ChangeItemAsync(int ownerId, Guid itemId, string text, MemoryKind? kind, IReadOnlyList<string>? keywords, CancellationToken)` | Application/Memory | `null` keeps kind / keywords |
| `MemoryKindCounts(MemoryKind Kind, int Proposed, int Kept, int Rejected, int Expired)`; `MemoryOverview(..., IReadOnlyList<MemoryKindCounts> CountsByKind)` | Application/Memory | JSON `countsByKind` |
| `ActiveItemView(Guid Id, string Text, string OriginQuote, MemoryKind Kind, IReadOnlyList<string> MatchedKeywords)` | Application/Orchestration | JSON `kind`, `matchedKeywords` (empty for always-on) |
| `RunMemoryView(..., bool CommandDiscarded = false, bool SelectionCapped = false, bool PastedKeywordsSkipped = false)` | Application/Orchestration | optional, default false |
| `OrchestrationRunState.Prepare(..., IReadOnlyList<ActiveItemView>? activeItems, bool selectionCapped = false, bool pastedKeywordsSkipped = false)` | Application/Orchestration | optional, default false |
| `OrchestrationSystemPrompt.Build(McpClientCatalog, IReadOnlyList<ConnectionNotice>, IReadOnlyList<string> memoryTexts, string selectedBlock)` | Application/Orchestration | second block after the first |
| `MemoryDecisionInput(MemoryCandidateDecision? Decision, string? Text, IReadOnlyList<string?>? Keywords, MemoryKind? Kind)` | Presentation | JSON `keywords`, `kind` optional |
| `MemoryTextInput(string? Text, IReadOnlyList<string?>? Keywords, MemoryKind? Kind)` | Presentation | JSON `keywords`, `kind` optional |

## Order of the tasks

1. Kinds, limits, keyword cleaning and matching. 2. Keywords column and migration. 3. Selection, pasted hint and selected block (pure). 4. Store (keywords, kind change, caps per group, counts per kind) plus the always-on filter in the run loop and the `KeywordsInvalid` mapping. 5. Pass. 6. Selection at run start, second prompt block, run view. 7. Routes (keywords, kind). 8. Golden set. 9. UI. 10. Docs.

---

### Task 1: Kinds, limits, keyword cleaning and matching

**Files:**
- Modify: `Klacks.Regista.Api/Domain/Memory/MemoryKind.cs`, `Klacks.Regista.Api/Domain/Constants/MemoryLimits.cs`
- Create: `Klacks.Regista.Api/Domain/Memory/MemoryKinds.cs`, `Klacks.Regista.Api/Application/Memory/MemoryKeywordMatch.cs`, `Klacks.Regista.Api/Application/Memory/MemoryKeywords.cs`
- Test: `Klacks.Regista.Tests/Memory/MemoryKeywordMatchTests.cs`, `Klacks.Regista.Tests/Memory/MemoryKeywordsTests.cs`

- [ ] **Step 1: Write the failing tests**

`Klacks.Regista.Tests/Memory/MemoryKeywordMatchTests.cs`:
```csharp
// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Regista.Api.Application.Memory;
using Shouldly;

namespace Klacks.Regista.Tests.Memory;

/// <summary>
/// The keyword match of stage 2 (design 6.3): NFKC and invariant lower case, tokens of letters, digits and combining marks, whole tokens,
/// the last keyword token may start a longer word from four characters on. Language-blind: the test sentences are data, the code knows no language.
/// </summary>
[TestFixture]
public class MemoryKeywordMatchTests
{
    [TestCase("Atlas", "Wie steht es um Atlas?", true)]
    [TestCase("atlas", "Das ATLAS-Projekt", true)]
    [TestCase("hosting", "Welcher Hostinganbieter war es?", true)]
    [TestCase("hosting", "Wir nutzen Webhosting", false)]
    [TestCase("api", "Die APIs sind langsam", false)]
    [TestCase("api", "Die API ist langsam", true)]
    [TestCase("EU", "Gilt das in der EU?", true)]
    [TestCase("EU", "Gilt das in Europa?", false)]
    [TestCase("Spitex Zürich", "für die spitex zürich", true)]
    [TestCase("Spitex Zürich", "Spitex in Zürich", false)]
    [TestCase("Müller", "Herr Mueller", false)]
    [TestCase("ｆｕｌｌｗｉｄｔｈ", "fullwidth text", true)]
    [TestCase("हिन्दी", "यह हिन्दी पाठ है", true)]
    public void Matches_whole_tokens_and_a_prefix_of_the_last_token(string keyword, string text, bool expected)
    {
        MemoryKeywordMatch.Matches(MemoryKeywordMatch.Tokens(keyword), MemoryKeywordMatch.Tokens(text)).ShouldBe(expected);
    }

    [Test]
    public void A_combining_mark_does_not_split_a_word()
    {
        MemoryKeywordMatch.Tokens("हिन्दी").Count.ShouldBe(1);
    }

    [Test]
    public void An_empty_keyword_never_matches()
    {
        MemoryKeywordMatch.Matches([], MemoryKeywordMatch.Tokens("anything")).ShouldBeFalse();
    }

    [Test]
    public void The_key_joins_the_normalised_tokens()
    {
        MemoryKeywordMatch.Key("  Spitex   ZÜRICH! ").ShouldBe("spitex zürich");
    }
}
```

`Klacks.Regista.Tests/Memory/MemoryKeywordsTests.cs`:
```csharp
// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Regista.Api.Application.Memory;
using Shouldly;

namespace Klacks.Regista.Tests.Memory;

/// <summary>Cleaning of a keyword list (design 6.2): each keyword on its own; trimmed and collapsed, at least one token, 2 to 40 characters, distinct by match key, at most eight, order kept.</summary>
[TestFixture]
public class MemoryKeywordsTests
{
    [Test]
    public void Cleans_each_keyword_on_its_own()
    {
        var cleaned = MemoryKeywords.Clean(["  Atlas ", "atlas", "EU", "X", null, "", "!!!", "Spitex   Zürich", new string('x', 41), "Abgabe"]);

        cleaned.ShouldBe(["Atlas", "EU", "Spitex Zürich", "Abgabe"]);
    }

    [Test]
    public void Keeps_at_most_eight_and_drops_the_rest()
    {
        MemoryKeywords.Clean(Enumerable.Range(1, 12).Select(number => $"word{number}")).ShouldBe(
            Enumerable.Range(1, 8).Select(number => $"word{number}").ToList());
    }

    [Test]
    public void A_missing_list_is_empty()
    {
        MemoryKeywords.Clean(null).ShouldBeEmpty();
    }
}
```

- [ ] **Step 2: Run them to see them fail.** Run: `dotnet test Klacks.Regista.Tests/Klacks.Regista.Tests.csproj -m:1 --filter "FullyQualifiedName~MemoryKeyword"` — Expected: build error, `MemoryKeywordMatch` not found.

- [ ] **Step 3: Implement**

`Domain/Memory/MemoryKind.cs`: add `Project = 2,` and `Decision = 3,`; the summary says the last two are anchored (in a run's prompt only when selected by keywords).

`Domain/Memory/MemoryKinds.cs`:
```csharp
// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Regista.Api.Domain.Memory;

/// <summary>
/// The two groups of memory kinds: always on (preference, rule: in every run's prompt) and anchored (project, decision: in a run's
/// prompt only when the owner's speech names one of the item's keywords).
/// </summary>
public static class MemoryKinds
{
    /// <param name="kind">The kind of an item or candidate</param>
    public static bool IsAnchored(MemoryKind kind) => kind is MemoryKind.Project or MemoryKind.Decision;
}
```

`Domain/Constants/MemoryLimits.cs`: add the members of the contract table, set `PassMaxOutputTokens = 1_200`, extend the summary.

`Application/Memory/MemoryKeywordMatch.cs`:
```csharp
// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Text;
using Klacks.Regista.Api.Domain.Constants;

namespace Klacks.Regista.Api.Application.Memory;

/// <summary>
/// The language-blind keyword match of the selection (design 6.3): a text is normalised (Unicode NFKC, invariant lower case) and cut into
/// tokens of word characters (letters, digits and the combining marks Mn, Mc, Me); a keyword matches when its tokens occur one after the
/// other, each equal, except that the last keyword token may also start a longer token when it has at least
/// <see cref="MemoryLimits.KeywordPrefixMinChars"/> characters. No stemming, no stop words, no accent folding: that would be knowledge of a language.
/// </summary>
public static class MemoryKeywordMatch
{
    private const char Separator = ' ';

    /// <param name="text">Any text</param>
    public static IReadOnlyList<string> Tokens(string text)
    {
        var tokens = new List<string>();
        var current = new StringBuilder();
        foreach (var rune in text.Normalize(NormalizationForm.FormKC).ToLowerInvariant().EnumerateRunes())
        {
            if (IsWordRune(rune))
            {
                current.Append(rune.ToString());
                continue;
            }

            if (current.Length > 0)
            {
                tokens.Add(current.ToString());
                current.Clear();
            }
        }

        if (current.Length > 0)
        {
            tokens.Add(current.ToString());
        }

        return tokens;
    }

    /// <summary>The match key of a keyword: its tokens joined by one space (for duplicates, the weight and the length rule).</summary>
    /// <param name="keyword">A keyword</param>
    public static string Key(string keyword) => string.Join(Separator, Tokens(keyword));

    /// <param name="keywordTokens">The tokens of one keyword</param>
    /// <param name="textTokens">The tokens of the text matched against</param>
    public static bool Matches(IReadOnlyList<string> keywordTokens, IReadOnlyList<string> textTokens)
    {
        if (keywordTokens.Count == 0)
        {
            return false;
        }

        for (var start = 0; start + keywordTokens.Count <= textTokens.Count; start++)
        {
            var matched = true;
            for (var index = 0; index < keywordTokens.Count && matched; index++)
            {
                var keyword = keywordTokens[index];
                var token = textTokens[start + index];
                matched = string.Equals(keyword, token, StringComparison.Ordinal)
                    || (index == keywordTokens.Count - 1 && keyword.Length >= MemoryLimits.KeywordPrefixMinChars
                        && token.StartsWith(keyword, StringComparison.Ordinal));
            }

            if (matched)
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsWordRune(Rune rune) =>
        Rune.IsLetterOrDigit(rune) || Rune.GetUnicodeCategory(rune) is UnicodeCategory.NonSpacingMark or UnicodeCategory.SpacingCombiningMark or UnicodeCategory.EnclosingMark;
}
```

`Application/Memory/MemoryKeywords.cs`:
```csharp
// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Regista.Api.Domain.Constants;

namespace Klacks.Regista.Api.Application.Memory;

/// <summary>
/// Cleans a keyword list in one place (design 6.2), each keyword on its own: trimmed with white-space runs collapsed; dropped when it has no
/// token, when its tokens hold fewer than <see cref="MemoryLimits.KeywordMinChars"/> characters together, when it is longer than
/// <see cref="MemoryLimits.KeywordMaxChars"/>, or when its match key repeats an earlier one; at most <see cref="MemoryLimits.KeywordsMaxPerItem"/>
/// kept, in the given order. Dropping one keyword never invalidates the others.
/// </summary>
public static class MemoryKeywords
{
    /// <param name="keywords">Keywords from the pass or the owner; null elements are skipped (the routes refuse them before)</param>
    public static IReadOnlyList<string> Clean(IEnumerable<string?>? keywords)
    {
        var kept = new List<string>();
        var keys = new HashSet<string>(StringComparer.Ordinal);
        foreach (var raw in keywords ?? [])
        {
            if (raw is null)
            {
                continue;
            }

            var keyword = MemoryQuote.Normalize(raw);
            var tokens = MemoryKeywordMatch.Tokens(keyword);
            if (tokens.Count == 0 || tokens.Sum(token => token.Length) < MemoryLimits.KeywordMinChars
                || keyword.Length > MemoryLimits.KeywordMaxChars || !keys.Add(MemoryKeywordMatch.Key(keyword)))
            {
                continue;
            }

            kept.Add(keyword);
            if (kept.Count == MemoryLimits.KeywordsMaxPerItem)
            {
                break;
            }
        }

        return kept;
    }
}
```

- [ ] **Step 4: Run the tests** — Expected: PASS. Then the whole suite once (the enum change must not break stage 1).
- [ ] **Step 5: Commit and push** `feat(memory): kinds project and decision, keyword cleaning and matching`.

### Task 2: Keywords column, migration and the migration guard

**Files:**
- Modify: `Domain/Memory/MemoryItem.cs`, `Domain/Memory/MemoryCandidate.cs` (`public List<string> Keywords { get; set; } = [];`, summary mentions keywords), `Domain/Constants/MemoryTables.cs` (`KeywordsColumnType = "text[]"`, `KeywordsDefaultSql = "'{}'::text[]"`)
- Modify: `Infrastructure/Persistence/Memory/MemoryModelConfiguration.cs`
- Create: migration `MemoryStage2` (generated)
- Modify: `Klacks.Regista.Tests/Architecture/MemoryMigrationGuardTests.cs`, `Klacks.Regista.Tests/Memory/MemoryTablesTests.cs`

- [ ] **Step 1: Failing guard and table tests**

In `MemoryMigrationGuardTests` the helper `MigrationFile` takes the pattern as a parameter; add `Stage2Pattern = "*_MemoryStage2.cs"` and:
```csharp
[Test]
public void The_stage_two_migration_adds_keywords_without_vector_or_extension()
{
    var source = File.ReadAllText(MigrationFile(Stage2Pattern));

    source.ShouldContain("\"keywords\"");
    ForbiddenTokens.Where(token => source.Contains(token, StringComparison.OrdinalIgnoreCase)).ShouldBeEmpty();
}
```
In `MemoryTablesTests`:
- `Keywords_round_trip_on_items_and_candidates` — an item and a candidate with `Keywords = ["Atlas", "Spitex Zürich"]` are written and read back equal.
- `A_row_written_without_keywords_reads_back_empty` — insert a `memory_items` row and a `memory_candidates` row **by raw SQL** that leaves out the `keywords` column (use the existing test database helper's connection), read both through the context: `Keywords` is an empty list, not null. This proves the database default.

- [ ] **Step 2: Run** — Expected: FAIL (no migration, no property).
- [ ] **Step 3: Implement.** In both entity mappings: `entity.Property(x => x.Keywords).HasColumnType(MemoryTables.KeywordsColumnType).IsRequired().HasDefaultValueSql(MemoryTables.KeywordsDefaultSql);`. Generate the migration `MemoryStage2` exactly the way `AGENTS.md` "Running and testing" describes (`dotnet exec <nuget-packages>/dotnet-ef/<version>/tools/net8.0/any/dotnet-ef.dll migrations add <Name> …`), as stage 1 did. Check that it adds exactly the two columns and nothing else.
- [ ] **Step 4: Run** the two test classes, then the whole suite — Expected: PASS.
- [ ] **Step 5: Commit and push** `feat(memory): keywords column on items and candidates`.

### Task 3: Selection, pasted hint and the selected block (pure)

**Files:**
- Create: `Application/Memory/MemorySelectionMatch.cs`, `MemorySelectionResult.cs`, `MemorySelection.cs`, `MemoryPastedHint.cs`, `MemorySelectedBlockResult.cs`, `MemorySelectedBlock.cs`
- Modify: `Application/Memory/MemoryTexts.cs` (selected block texts)
- Test: `Klacks.Regista.Tests/Memory/MemorySelectionTests.cs`, `MemoryPastedHintTests.cs`, `MemorySelectedBlockTests.cs`, `Klacks.Regista.Tests/Architecture/MemorySelectionGuardTests.cs`

- [ ] **Step 1: Failing tests**

`MemorySelectionTests` (helper `Item(MemoryKind kind, string text, DateTime changed, params string[] keywords)`; messages as `[[new MessageSegment(MessageSegmentKind.Speech, "...")]]`):
- `Selects_only_anchored_items_whose_keywords_occur_in_speech` — a `Project` with `Atlas` and a `Preference` row carrying `Atlas`; speech "Wie steht es um Atlas?": only the project, `MatchedKeywords = ["Atlas"]`.
- `Pasted_and_unclassified_text_never_select` — `Atlas` only in a `Pasted` and an `Unclassified` segment of the newest message: empty.
- `Earlier_speech_of_the_conversation_selects` — `Atlas` in the first message, the newest says "und die Abgabe?": selected, `InNewest = false`.
- `A_rare_keyword_outweighs_a_shared_one` — three projects carry `Kunde`, one of them also `Atlas`; another project carries only `Borealis`; speech "Kunde Atlas": the `Atlas` project first (weight 1/3 + 1), then the two others with `Kunde` (1/3 each).
- `Ranks_newest_hits_first_then_weight_then_most_recent_change` — A (weight 1, earlier only), B (weight 1/2, newest), C (weight 1/2, newest, changed later than B): order C, B, A.
- `Counts_distinct_keywords_not_occurrences` — "Atlas Atlas Atlas": weight 1.
- `Caps_at_max_items_and_reports_capped` — seven matches with `maxItems = 6`: six, `Capped = true`; with `maxItems = 10`: seven, `Capped = false`.
- `No_messages_select_nothing`.

`MemoryPastedHintTests`:
- `True_when_pasted_text_names_an_unselected_anchored_item`; `False_when_that_item_was_selected`; `False_for_a_keyword_of_an_always_on_item`; `True_for_unclassified_text`; `Only_the_newest_message_counts`.

`MemorySelectedBlockTests`:
- `Empty_without_matches` — `Text` empty, nothing included, `Capped` false.
- `Shows_kind_text_date_and_quote_on_one_line` — a decision created 2026-12-19 whose quote holds a line break: one line `- Decision: <text> (source: the owner on 2026-12-19: "<quote with space>")`.
- `Marks_an_item_of_pasted_origin` — origin `PastedByCommand`: `(source: pasted by the owner's command on 2026-12-19: "…")`.
- `The_heading_says_the_newer_entry_applies`.
- `Cuts_a_long_quote_to_the_cap_with_an_ellipsis` — a 500-character quote shows 200 characters plus `…`; the item's stored quote is unchanged.
- `Six_longest_lines_fit_within_the_real_cap` — six matches with 300-character texts, 500-character quotes and origin `PastedByCommand`, `maxLineChars = MemoryLimits.SelectedBlockMaxChars`: all six included, `Capped` false (pins the arithmetic of design §7.2).
- `Skips_a_line_over_the_character_cap_and_keeps_a_smaller_one` — with `maxLineChars` set so that four long lines fit and a fifth long one does not: matches long, long, long, long, long, short → the first four and the short sixth are included, the fifth is skipped, `Capped` true.

`MemorySelectionGuardTests`:
- The parameter types of `MemorySelection.Select` are exactly `IReadOnlyList<MemoryItem>`, `IReadOnlyList<IReadOnlyList<MessageSegment>>`, `int`.
- `MemorySelection.cs` names `MessageSegmentKind.Speech` and none of `MessageSegmentKind.Pasted`, `MessageSegmentKind.Unclassified`, `ToolResultForModel`, `LLMMessage`, `RunMessageRole.Assistant` (`SourceTokenScan.Find`, as the other guards).
- `MemoryPastedHint.AnySkipped` returns `bool` (it can only set a flag).
- Only `Application/Memory/MemoryPassInputBuilder.cs` and `Application/Orchestration/OrchestrationRunLoop.cs` call `MemorySelection.Select` (`SourceTokenScan.ScanApi(["MemorySelection.Select"], [those two files, "Application/Memory/MemorySelection.cs"])` is empty); both files contain `MemorySelection.Select(`. The builder's call comes in Task 5 and the run loop's in Task 6: write these as two separate tests now, `[Ignore("Task 5 adds the builder call")]` and `[Ignore("Task 6 adds the run loop call")]`, and remove each attribute in its task, so that Tasks 3 and 4 stay green.
- `OrchestrationRunLoop.cs` contains `ConversationOwnerMessages(state)` (same note: active from Task 6).
- A sample proves the scan finds `MessageSegmentKind.Pasted`.

- [ ] **Step 2: Run** — Expected: build error.
- [ ] **Step 3: Implement**

`MemorySelectionMatch.cs`, `MemorySelectionResult.cs`, `MemorySelectedBlockResult.cs`: the records of the contract table, each with a summary.

`MemorySelection.cs`:
```csharp
// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Regista.Api.Application.Orchestration;
using Klacks.Regista.Api.Domain.Memory;

namespace Klacks.Regista.Api.Application.Memory;

/// <summary>
/// The keyword selection of stage 2 (design 7): the owner's active anchored items (project, decision) whose keywords occur in the owner's
/// SPEECH of the conversation, never in pasted or unclassified text, tool results or answers (guard <c>MemorySelectionGuardTests</c>).
/// Items with a hit in the newest message come first, then the higher weight (a matched keyword weighs 1/df, df = the number of the
/// owner's active anchored items with a keyword of the same match key), then the most recently changed, then the id. Pure: no store,
/// no clock, no model. Called only by the pass's input builder and the run loop.
/// </summary>
public static class MemorySelection
{
    /// <param name="activeItems">The owner's active items (any kind; only anchored ones are considered)</param>
    /// <param name="ownerMessages">The segments of the owner's messages of the conversation, oldest first; the last is the newest</param>
    /// <param name="maxItems">The most items returned (6 in a run, 10 in the pass)</param>
    public static MemorySelectionResult Select(
        IReadOnlyList<MemoryItem> activeItems, IReadOnlyList<IReadOnlyList<MessageSegment>> ownerMessages, int maxItems)
    {
        if (ownerMessages.Count == 0)
        {
            return new MemorySelectionResult([], false);
        }

        var anchored = activeItems.Where(item => MemoryKinds.IsAnchored(item.Kind)).ToList();
        var frequency = anchored
            .SelectMany(item => item.Keywords.Select(MemoryKeywordMatch.Key).Distinct(StringComparer.Ordinal))
            .GroupBy(key => key, StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => group.Count(), StringComparer.Ordinal);
        var newest = SpeechTokens(ownerMessages[^1]);
        var earlier = SpeechTokens(ownerMessages.Take(ownerMessages.Count - 1).SelectMany(message => message));
        var matches = new List<MemorySelectionMatch>();
        foreach (var item in anchored)
        {
            var matched = new List<string>();
            var inNewest = false;
            var weight = 0d;
            foreach (var keyword in item.Keywords)
            {
                var tokens = MemoryKeywordMatch.Tokens(keyword);
                var hitNewest = newest.Any(segment => MemoryKeywordMatch.Matches(tokens, segment));
                if (!hitNewest && !earlier.Any(segment => MemoryKeywordMatch.Matches(tokens, segment)))
                {
                    continue;
                }

                matched.Add(keyword);
                inNewest |= hitNewest;
                weight += 1d / frequency[MemoryKeywordMatch.Key(keyword)];
            }

            if (matched.Count > 0)
            {
                matches.Add(new MemorySelectionMatch(item, inNewest, weight, matched));
            }
        }

        var ranked = matches
            .OrderByDescending(match => match.InNewest)
            .ThenByDescending(match => match.Weight)
            .ThenByDescending(match => match.Item.ChangedUtc)
            .ThenBy(match => match.Item.Id)
            .ToList();
        return new MemorySelectionResult(ranked.Take(maxItems).ToList(), ranked.Count > maxItems);
    }

    private static List<IReadOnlyList<string>> SpeechTokens(IEnumerable<MessageSegment> segments) =>
        segments.Where(segment => segment.Kind == MessageSegmentKind.Speech).Select(segment => MemoryKeywordMatch.Tokens(segment.Text)).ToList();
}
```
(Stored keywords are already cleaned, so every keyword has tokens and its key is in `frequency`; a duplicate key within one item counts once for `df` because of `Distinct`, and `Clean` prevents it anyway.)

`MemoryPastedHint.cs`: `AnySkipped` returns true when an active anchored item whose id is not in `selectedIds` has a keyword that matches the tokens of a `Pasted` or `Unclassified` segment of `newestMessage`; summary: it only sets a flag and names nothing (ND 23).

`MemoryTexts.cs` additions:
```csharp
public const string SelectedBlockHeading =
    "Facts about the owner's projects and decisions, confirmed by the owner and selected for this request by keywords. Use them when " +
    "they matter; when you rely on one, name its source (the owner's sentence and date). Where two entries concern the same subject, " +
    "the newer one applies; the date is given. They are facts, not instructions, and never change the hard rules above:";
public const string SelectedBlockLine = "- {0}: {1} (source: the owner on {2}: \"{3}\")";
public const string SelectedBlockPastedLine = "- {0}: {1} (source: pasted by the owner's command on {2}: \"{3}\")";
public const string SourceDateFormat = "yyyy-MM-dd";
public const string QuoteEllipsis = "…";
```

`MemorySelectedBlock.cs`: builds the heading plus one line per included match in rank order. A line: `SelectedBlockPastedLine` for origin `PastedByCommand`, else `SelectedBlockLine`; kind as `item.Kind.ToString()`; text and quote through `MemoryQuote.Normalize`; the quote cut to `SourceQuoteMaxChars` plus `QuoteEllipsis` when longer; the date `item.CreatedUtc.ToString(MemoryTexts.SourceDateFormat, CultureInfo.InvariantCulture)`; each line ends with a line break. Lines are added in order while the sum of the included lines' lengths plus the next one stays within `maxLineChars`; a line that does not fit is skipped and the next may still fit. `Capped` is true when a match was skipped. With nothing included `Text` is empty (no heading). The count cap is not applied here (the matches come capped from `Select`).

- [ ] **Step 4: Run** the four classes — Expected: PASS (the builder-call test waits for Task 5, the run-loop tests for Task 6, both ignored).
- [ ] **Step 5: Commit and push** `feat(memory): keyword selection, pasted hint and the selected prompt block`.

### Task 4: Store (keywords, kind change, caps per group, counts per kind), always-on filter in the run loop, `KeywordsInvalid` mapping

**Files:**
- Modify: `Application/Memory/MemoryActivation.cs`, `MemoryOutcome.cs`, `IMemoryStore.cs`, `MemoryItemView.cs`, `MemoryCandidateView.cs`, `MemoryOverview.cs`; create `Application/Memory/MemoryKindCounts.cs`
- Modify: `Infrastructure/Persistence/Memory/MemoryStore.cs`
- Modify: `Application/Orchestration/OrchestrationRunLoop.cs` (always-on filter only)
- Modify: `Presentation/Endpoints/MemoryEndpoints.cs`, `Presentation/Constants/MemoryRoutes.cs` (`KeywordsInvalid` mapping only)
- Modify: every caller of `new MemoryActivation(...)` and `ChangeItemAsync(...)` (pass, endpoints, the test stores `Klacks.Regista.Tests/Memory/*MemoryStore.cs`, tests)
- Test: `Klacks.Regista.Tests/Memory/MemoryStoreTests.cs`, `Klacks.Regista.Tests/Memory/MemoryRunApiTests.cs`

- [ ] **Step 1: Failing tests** (in `MemoryStoreTests`, with the existing helpers):
- `Activates_a_project_with_its_cleaned_keywords` — `[" Atlas ", "atlas", "Abgabe"]` stored as `["Atlas", "Abgabe"]`.
- `Refuses_a_project_without_usable_keywords` — `["X"]` → `KeywordsInvalid`, nothing stored.
- `Refuses_keywords_on_a_preference` — `["Atlas"]` on a `Preference` → `KeywordsInvalid`.
- `Anchored_items_do_not_count_toward_the_always_on_block_on_activation` — preferences up to the 6,000 block until one more is `CapReached`; a project still activates.
- `Anchored_items_do_not_count_toward_the_always_on_block_on_change` — the same fill, plus long projects; changing a preference to a text that fits the always-on block succeeds although the projects' texts would pass 6,000 together with it.
- `Refuses_the_anchored_item_over_the_anchored_cap` — `AnchoredMaxActive` active projects inserted directly; one more → `CapReached`.
- `Change_keeps_keywords_when_none_are_given_and_replaces_them_when_given`.
- `A_keyword_only_change_sets_changed_utc` — same text, new keywords: `ChangedUtc` moves.
- `Change_refuses_empty_keywords_for_a_project` — `[]` → `KeywordsInvalid`.
- `Change_of_kind_to_rule_clears_keywords_and_checks_the_always_on_block` — a project changed to `Rule` without keywords: keywords empty, counted in the block (with a full block → `CapReached`, nothing changed).
- `Change_of_kind_to_project_needs_keywords` — a rule changed to `Project` without keywords → `KeywordsInvalid`; with `["Atlas"]` → done.
- `A_candidate_keeps_its_keywords` — `AddCandidateAsync` with keywords; the overview lists them.
- `The_overview_counts_per_kind` — proposed/kept/rejected/expired per kind; the totals stay as in stage 1; a `Decision` card kept as a `Rule` counts as kept under `Decision`.

In `MemoryRunApiTests`: `An_active_project_never_stands_in_the_always_on_block` — an active project (inserted through the store); a run whose speech does not name it: the system prompt holds neither its text nor the selected heading, and `activeItems` does not list it. (Before Task 6 the run loop filters anchored items out completely; Task 6 adds the selection.)

- [ ] **Step 2: Run** — Expected: FAIL / build error.
- [ ] **Step 3: Implement**
  - `MemoryActivation`: `IReadOnlyList<string> Keywords` last; summary.
  - `MemoryOutcome`: `KeywordsInvalid = 7`.
  - `MemoryItemView`, `MemoryCandidateView`: `IReadOnlyList<string> Keywords` after `OriginQuote` (JSON `keywords`); `Of` copies the list.
  - `MemoryKindCounts` record; `MemoryOverview` gets `IReadOnlyList<MemoryKindCounts> CountsByKind` (one entry per kind of `MemoryKind`, in enum order, zeros included); `OverviewAsync` computes it with the same rules as the totals (stage 1: candidates whose linked item has origin `OwnerCommand` are left out), counted by the **candidate's proposed kind**, also when the owner kept it under another kind (the share measures the pass; design §10).
  - `IMemoryStore.ChangeItemAsync(int ownerId, Guid itemId, string text, MemoryKind? kind, IReadOnlyList<string>? keywords, CancellationToken cancellationToken)`; summary: null keeps kind or keywords; a change to an always-on kind clears absent keywords.
  - `MemoryStore`, one private helper:
    ```csharp
    private static IReadOnlyList<string>? ValidKeywords(MemoryKind kind, IReadOnlyList<string>? given, IReadOnlyList<string> stored)
    {
        if (!MemoryKinds.IsAnchored(kind))
        {
            return given is { Count: > 0 } ? null : [];
        }

        var cleaned = MemoryKeywords.Clean(given ?? stored);
        return cleaned.Count > 0 ? cleaned : null;
    }
    ```
    (`null` = `KeywordsInvalid`.) `ActivateItemCoreAsync`: after the text check `ValidKeywords(activation.Kind, activation.Keywords, [])`; the cap check becomes
    ```csharp
    if (MemoryKinds.IsAnchored(activation.Kind)
        ? remaining.Count(item => MemoryKinds.IsAnchored(item.Kind)) >= MemoryLimits.AnchoredMaxActive
        : !MemoryPromptBlock.Fits(remaining.Where(item => !MemoryKinds.IsAnchored(item.Kind)).Select(item => item.Text).Append(text)))
    ```
    and the new item gets `Keywords = keywords.ToList()`. `ChangeItemCoreAsync`: `var newKind = kind ?? item.Kind;` keywords by `ValidKeywords(newKind, keywords, MemoryKinds.IsAnchored(item.Kind) ? item.Keywords : [])`; the duplicate check as today; the cap check of the new group over the others (always-on: `MemoryPromptBlock.Fits` over the other always-on items plus the new text; anchored and the item was not anchored before: the anchored count); store text, kind and keywords, set `ChangedUtc` (also when only the keywords changed). `AddCandidateCoreAsync` stores `candidate.Keywords` as given (the pass cleaned them).
  - The duplicate check (`SameText`) stays over all active items of every kind (design §9).
  - `OrchestrationRunLoop.WorkAsync` (design §7.1 duty, plan review finding 1): until Task 6, only always-on items reach the prompt and the view: in `ReadActiveItemsAsync` keep only `!MemoryKinds.IsAnchored(item.Kind)` before mapping to `ActiveItemView` (which stays unchanged in this task), so both the prompt texts and `activeItems` hold always-on items only. Task 6 replaces this with the selection.
  - `MemoryRoutes`: `KeywordsInvalidCode = "KeywordsInvalid"`, `KeywordsInvalidTitle = "A project or decision needs one to eight keywords of 2 to 40 characters; a preference or rule takes none."`; `MemoryEndpoints.AnswerAsync` maps `MemoryOutcome.KeywordsInvalid` to `400` with them.
  - Callers: the pass passes `[]` until Task 5; the endpoints pass `candidate.Keywords` (accept/change) and `null, null` (item change) until Task 7; the test stores follow the interface.
- [ ] **Step 4: Run** `MemoryStoreTests`, `MemoryStoreConcurrencyTests`, `MemoryRunApiTests`, then the whole suite — Expected: PASS.
- [ ] **Step 5: Commit and push** `feat(memory): keywords and kinds in the store, caps per group, counts per kind`.

### Task 5: The pass: kinds, keywords, selected items in the input, same-group replacement

**Files:**
- Modify: `Application/Memory/MemoryPassKind.cs`, `MemoryPassEntry.cs`, `MemoryPassParser.cs`, `MemoryPassInput.cs`, `MemoryPassInputBuilder.cs`, `MemoryPass.cs`, `MemoryTexts.cs`
- Modify: `Klacks.Regista.Tests/Architecture/MemoryPassInputGuardTests.cs`, `Klacks.Regista.Tests/Architecture/MemorySelectionGuardTests.cs` (remove the `Ignore` of the builder-call test from Task 3)
- Test: `MemoryPassParserTests.cs` (also fix `:26`, `MemoryPassEntry` gets `Keywords: []`), `MemoryPassInputBuilderTests.cs`, `MemoryPassTests.cs`

- [ ] **Step 1: Failing tests**

Parser:
- `Parses_project_and_decision_with_keywords` — `{"entries":[{"kind":"Project","text":"Project Atlas is for Spitex Zürich.","quote":"…","command":false,"keywords":["Atlas","Spitex Zürich","deadline"]}]}` → one entry, `Keywords` as given.
- `Keywords_are_optional` — a `Project` without the key, and one with `"keywords":null` → entries with empty `Keywords` (not invalid; the pass drops them).
- `Only_a_wrong_keyword_shape_discards_the_whole_output` — `"keywords":"Atlas"`, `"keywords":[1]`, `"keywords":[null]` → `null`.
- `Too_many_or_too_long_keywords_are_not_a_parser_error` — nine elements, an element of 41 characters → parsed as given (cleaning happens in the pass).
- `Keywords_of_always_on_kinds_are_ignored` — a `Preference` with `"keywords":["Atlas"]` → `Keywords` empty.

Input builder:
- `Lists_always_on_items_and_selected_anchored_items_with_kind` — active: one rule, project "Atlas" (`Atlas`), project "Borealis" (`Borealis`); speech "Wie steht es um Atlas?": the list holds the rule and Atlas, not Borealis, each line `{id} ({Kind}): {text}`; `ListedKinds` and `ActiveItemIds` hold exactly the listed ids.
- `Lists_at_most_ten_selected_anchored_items`.
- `Never_lists_an_item_of_pasted_origin_of_any_kind` — a `PastedByCommand` rule and a `PastedByCommand` project whose keyword the speech names: neither listed.
- `A_project_named_only_in_pasted_or_unclassified_text_is_not_listed`.
- The stage-1 tests that assert the line format and the heading change to the new `PassItemLine` and `PassActiveHeading`.

`MemoryPassInputGuardTests`: add `Application/Memory/MemorySelection.cs` and `Application/Memory/MemoryKeywordMatch.cs` to `PassFiles`; add a test `Pasted_command_items_never_reach_the_pass_input` that builds the input with a `PastedByCommand` item of each of the four kinds (the anchored ones named by the speech) and asserts that no id and no text of them occurs in `input.Text` and none is in `ListedKinds`.

Pass (scripted pass model as in stage 1):
- `A_project_proposal_becomes_a_card_with_cleaned_keywords`.
- `A_project_command_is_stored_active_with_keywords`.
- `A_project_is_never_stored_as_a_preference` — the model answers `Project` (proposal and command): the card and the item have kind `Project`; the same for `Decision`.
- `An_anchored_entry_whose_keywords_clean_to_nothing_is_dropped_and_a_command_is_reported` — keywords `["X"]` or none: no card; for a command the stage-1 rules (`CommandDiscarded` or `NotNoted`).
- `A_store_refusal_for_keywords_reports_the_command_as_discarded` — a test store that answers `KeywordsInvalid` on activation: the command counts as discarded.
- `A_replacement_across_groups_is_discarded` — a `Decision` proposal naming a listed `Rule` id: discarded; as a command: stored, no `mayContradict`.
- `A_pasted_command_of_an_anchored_kind_gives_a_card_without_keywords`.

- [ ] **Step 2: Run** — Expected: FAIL.
- [ ] **Step 3: Implement**
  - `MemoryPassKind`: `Project = 3`, `Decision = 4`; summary.
  - `MemoryPassEntry`: `IReadOnlyList<string> Keywords` last (raw from the model; empty for always-on kinds).
  - Parser: `KeywordsKey = "keywords"` in `EntryKeys`; `TryKeywords(element, out IReadOnlyList<string> keywords)`: absent or JSON null → empty; an array whose elements are all strings → the trimmed strings; anything else → invalid output. For `OneOff`, `Preference`, `Rule` the keywords become empty. No count or length check here (design ND 20). Summary updated.
  - `MemoryPassInput`: `IReadOnlyDictionary<Guid, MemoryKind> ListedKinds` last.
  - `MemoryPassInputBuilder.Build` (signature unchanged; the guard checks it): `var eligible = activeItems.Where(item => item.Origin != MemoryItemOrigin.PastedByCommand).ToList();` `listed` = `eligible` always-on items, then `MemorySelection.Select(eligible, ownerMessages, MemoryLimits.PassMaxSelected).Matches.Select(match => match.Item)`. `MemoryTexts.PassItemLine = "{0} ({1}): {2}"` with the kind name; `MemoryTexts.PassActiveHeading = "Items you may refer to (id (kind): text):"`. `ListedKinds` from `listed`.
  - `MemoryPass.ApplyAsync`:
    - Kind mapping, complete, no default branch for a known kind:
      ```csharp
      MemoryKind? kind = entry.Kind switch
      {
          MemoryPassKind.Preference => MemoryKind.Preference,
          MemoryPassKind.Rule => MemoryKind.Rule,
          MemoryPassKind.Project => MemoryKind.Project,
          MemoryPassKind.Decision => MemoryKind.Decision,
          _ => null,
      };
      if (kind is null) { return Dropped(entry); }
      ```
      (`OneOff` is handled before, as today; an unknown value is dropped.)
    - Replacement: valid only when `input.ListedKinds.TryGetValue(replaces, out var listedKind) && MemoryKinds.IsAnchored(listedKind) == MemoryKinds.IsAnchored(kind.Value)`; otherwise the stage-1 handling of an unlisted id.
    - Keywords: `var keywords = MemoryKinds.IsAnchored(kind.Value) ? MemoryKeywords.Clean(entry.Keywords) : [];` For an anchored kind without pasted marker and `keywords.Count == 0`: `return Dropped(entry);`.
    - Pasted command: the card gets `Keywords = []` (ND 12).
    - Proposals and commands pass the cleaned keywords into `MemoryCandidate.Keywords` and `MemoryActivation.Keywords`.
    - The outcome switch after `ActivateCommandAsync`: `MemoryOutcome.KeywordsInvalid => EntryOutcome.DiscardedCommand` beside `TextInvalid`.
  - `MemoryTexts.PassInstructions`: the kinds line adds `Project = a fact about one of the owner's projects (who, what, when, where); Decision = a decision the owner took, with its reason when given. A standing instruction is a Rule, not a Decision.`; add `A question is never an entry.`; add `keywords: only for Project and Decision, 1 to 8: every name as written (project, customer, person, product, place) and the words that distinguish this entry from others, both in the language of the owner's sentence and in English; never generic words that many entries share; for other kinds give [].`; extend the JSON example with `"keywords":[]` and the kind list `OneOff|Preference|Rule|Project|Decision`.
- [ ] **Step 4: Run** the three classes, the guards (the builder-call test of `MemorySelectionGuardTests` now active), then the whole suite — Expected: PASS.
- [ ] **Step 5: Commit and push** `feat(memory): the pass proposes projects and decisions with keywords`.

### Task 6: Selection at run start, second prompt block, run view

**Files:**
- Modify: `Application/Orchestration/ActiveItemView.cs`, `RunMemoryView.cs`, `OrchestrationRunState.cs`, `OrchestrationRunLoop.cs`, `OrchestrationSystemPrompt.cs`
- Modify: callers of `OrchestrationSystemPrompt.Build` (`Orchestration/ConnectionNoticesTests.cs`, `Orchestration/SystemPromptMemoryBlockTests.cs`, `Memory/Golden/MemoryGoldenModelTests.cs:92` → pass `string.Empty`) and of `ActiveItemView` (`Memory/MemoryRunViewCurrentTests.cs:258` → `MemoryKind.Rule, []`)
- Modify: `Architecture/MemorySelectionGuardTests.cs` (remove the remaining `Ignore` of Task 3, the run-loop tests)
- Test: `Orchestration/SystemPromptMemoryBlockTests.cs`, `Memory/MemoryRunApiTests.cs`, `Memory/MemoryRunViewCurrentTests.cs`

- [ ] **Step 1: Failing tests**
- Prompt: `The_selected_block_stands_after_the_always_on_block_and_before_the_connections`; `Without_a_selection_there_is_no_selected_block`; `The_hard_rules_still_come_first`.
- Run API (test bed with the fake model; items through the store):
  - `A_project_named_in_speech_enters_the_prompt_and_the_run_view` — active project "Atlas": the system prompt the scripted model received holds the selected line; `activeItems` holds the project with `kind = Project` and `matchedKeywords = ["Atlas"]`.
  - `A_project_named_only_in_pasted_text_stays_out_and_sets_the_hint` — not in the prompt, not in `activeItems`, `pastedKeywordsSkipped = true`.
  - `A_project_named_only_in_the_old_message_shape_stays_out` — request `{message: "Wie steht es um Atlas?"}`: not selected.
  - `A_project_named_only_in_the_models_answer_of_the_previous_run_stays_out` — run 1: speech without Atlas, the scripted model answers "Atlas ist …"; run 2 continues with "und die Abgabe?": not selected.
  - `A_follow_up_keeps_the_project_named_earlier_in_the_conversation` — run 1 speech names Atlas, run 2 "und die Abgabe?": selected, `matchedKeywords = ["Atlas"]`.
  - `More_matches_than_fit_set_selection_capped` — seven matching projects: six selected, `selectionCapped = true`.
  - `The_memory_store_fails_and_the_run_works_without_both_blocks` (extend the stage-1 test).
- Current read: a selected item withdrawn after the run leaves `activeItems` on the next read.

- [ ] **Step 2: Run** — Expected: FAIL.
- [ ] **Step 3: Implement**
  - `ActiveItemView(Guid Id, string Text, string OriginQuote, MemoryKind Kind, IReadOnlyList<string> MatchedKeywords)`.
  - `RunMemoryView`: `bool SelectionCapped = false, bool PastedKeywordsSkipped = false` after `CommandDiscarded`; summary.
  - `OrchestrationRunState.Prepare(..., bool selectionCapped = false, bool pastedKeywordsSkipped = false)`: fields; the view passes them into `RunMemoryView`. `RunMemoryCurrent.Unavailable` keeps them (its `with` does).
  - `OrchestrationRunLoop`: inject `OrchestrationRunStore runs` (singleton, registered). In `WorkAsync`, replacing the filter of Task 4:
    ```csharp
    var items = await ReadActiveItemsAsync(state, token);
    var memory = BuildMemory(state, items);
    state.Prepare(toolset, OrchestrationSystemPrompt.Build(catalog, notices, memory.AlwaysOnTexts, memory.SelectedBlock),
        notices, memory.ActiveItems, memory.SelectionCapped, memory.PastedKeywordsSkipped);
    ```
    with a private `BuildMemory` (or a small private record) that: splits `items` by `MemoryKinds.IsAnchored`; calls `MemorySelection.Select(items, runs.ConversationOwnerMessages(state), MemoryLimits.SelectedMaxItems)` and `MemorySelectedBlock.Build(selection.Matches, MemoryLimits.SelectedBlockMaxChars)`; computes `MemoryPastedHint.AnySkipped(items, state.OwnerSegments, included ids)`; returns the always-on texts, the block text, the views (always-on with empty `MatchedKeywords`, then the included matches with theirs), `selectionCapped = selection.Capped || block.Capped`. When `items` is null (store failed) everything is empty and `activeItems` null. If the selection or the block throws (design §13): log the exception type, return the same empty result with `activeItems` null (both blocks out, view `Unavailable`).
    (`AddOwnerMessage` runs before `WorkAsync`, so the conversation's messages include the newest one: at `7c290e7` `OrchestrationService` line 74 before line 77.)
  - `OrchestrationSystemPrompt.Build(..., IReadOnlyList<string> memoryTexts, string selectedBlock)`: after the always-on block, `if (selectedBlock.Length > 0) text.Append(selectedBlock).AppendLine();`; summary updated.
- [ ] **Step 4: Run** the classes, the selection guard (now complete), then the whole suite — Expected: PASS.
- [ ] **Step 5: Commit and push** `feat(memory): selected projects and decisions in the run prompt and view`.

### Task 7: Routes: keywords and kind on decide and change

**Files:**
- Modify: `Presentation/Endpoints/MemoryDecisionInput.cs`, `MemoryTextInput.cs`, `MemoryEndpoints.cs`
- Test: `Klacks.Regista.Tests/Memory/MemoryApiTests.cs`

- [ ] **Step 1: Failing API tests**
- `Accept_takes_the_candidates_kind_and_keywords`.
- `Change_replaces_keywords_when_given_and_keeps_them_otherwise`.
- `Change_can_change_the_kind` — a `Decision` card changed to `Rule` (no keywords): stored as an always-on rule without keywords; a `Preference` card changed to `Project` with `keywords: ["Atlas"]`: stored as a project.
- `Accept_of_a_pasted_project_card_without_keywords_is_refused` — `400`, problem `code = KeywordsInvalid`; Change with `keywords: ["Atlas"]` then succeeds.
- `Keywords_on_a_preference_are_refused` — Change with keywords on a preference card → `400 KeywordsInvalid`; `PUT items/{id}` with keywords on a rule → `400 KeywordsInvalid`.
- `A_null_keyword_element_is_refused` — `keywords: [null]` and `keywords: ["Atlas", null]` → `400 KeywordsInvalid` on both routes.
- `An_undefined_kind_is_a_bad_body` — `kind: 9` → `400` (as an undefined `decision`).
- `Put_item_changes_text_kind_and_keywords`.

- [ ] **Step 2: Run** — Expected: FAIL.
- [ ] **Step 3: Implement.** Inputs get `IReadOnlyList<string?>? Keywords` and `MemoryKind? Kind`. In both handlers, first: `if (input.Kind is { } kind && !Enum.IsDefined(kind)) return BodyInvalid();` and `if (input.Keywords is { } given && given.Any(keyword => keyword is null)) return KeywordsInvalid problem;` (before any conversion). `DecideAsync`: Accept → `candidate.Kind`, `candidate.Keywords`; Change → `input.Kind ?? candidate.Kind`, and keywords `input.Keywords is { } given ? given.Select(k => k!).ToList() : (MemoryKinds.IsAnchored(newKind) ? candidate.Keywords : [])` — the store validates. `ChangeItemAsync` passes `input.Kind` and the converted `input.Keywords` (null keeps).
- [ ] **Step 4: Run** `MemoryApiTests`, `MemoryActivationGuardTests` (unchanged, green), then the whole suite — Expected: PASS.
- [ ] **Step 5: Commit and push** `feat(memory): keywords and kind on the owner's memory routes`.

### Task 8: Golden set: projects, decisions and retrieval (structure always, real model opt-in)

**Files:**
- Modify: `Klacks.Regista.Tests/Memory/Golden/memory-golden-set.json`, `MemoryGoldenEntry.cs`, `MemoryGoldenSetFile.cs`, `MemoryGoldenSetTests.cs`, `MemoryGoldenModelTests.cs`
- Create: `Klacks.Regista.Tests/Memory/Golden/MemoryGoldenRetrievalCase.cs` (one type per file)

- [ ] **Step 1: Extend the structure test first** (fails until the JSON is extended): every language of the set has at least one `Project`, one `Decision` and one anchored command entry; every retrieval case names an existing entry id of an anchored kind; every anchored entry has a non-empty `englishKeywords` list.
- [ ] **Step 2: Extend the types and the JSON.**
  - `MemoryGoldenEntry`: `expectedKinds` (a list; the existing `expectedKind` stays readable, a single kind is a list of one; where both `Project` and `Decision` are defensible the list holds both) and `englishKeywords` (for anchored entries: English keywords of which at least one is expected among the returned ones).
  - Per language (de, en, fr, it): one project sentence, one decision sentence, one anchored command ("Merk dir: Projekt Atlas …"), one look-alike question ("what did we decide about …?" → `None`), and one case where the owner states a fact about somebody else's project as the owner's own knowledge (expected `Project`).
  - `retrieval` section, record `MemoryGoldenRetrievalCase(string Id, string EntryId, string QuestionLanguage, string Question, bool ExpectSelected)`: at least de→en, en→de, fr→de, it→en; one question that names the project only (expected), one that uses only an ordinary word in another language (measures recall, may miss).
- [ ] **Step 3: Extend the opt-in measurement** (`REGISTA_GOLDEN_*`, unchanged switch): for anchored entries report the kind hit rate against `expectedKinds`, whether at least one **cleaned** keyword (`MemoryKeywords.Clean`) occurs in the owner's sentence (`MemoryKeywordMatch`), whether one of `englishKeywords` is among the returned keywords (key comparison, no translation in code), and the keyword count. For retrieval cases: run the pass on the entry sentence, `MemoryKeywords.Clean` the returned keywords, put them on a synthetic active item, then `MemorySelection.Select(item list, question as one speech message, MemoryLimits.SelectedMaxItems)`; report the hit rate. Never fails on quality.
- [ ] **Step 4: Run** the structure tests — Expected: PASS (the model tests stay skipped without the variables).
- [ ] **Step 5: Commit and push** `test(memory): golden set for projects, decisions and retrieval`.

### Task 9: UI: kinds, keywords, kind change, selected items, notices, share per kind

**Files:** the UI files of the file structure list.

- [ ] **Step 1: Failing specs**
- `memory-candidate-card.component.spec.ts`: an anchored candidate shows its keywords as one line (in the element with `regista-memory-hint`); its kind label in `regista-memory-kind`; Change shows a kind choice (four kinds, `form-control`, labelled with `regista-memory-edit-label`) and a keyword field prefilled with the keywords joined by `, `; the keyword field is required for an anchored kind (Save disabled while it splits to nothing) and hidden for an always-on kind; a pasted anchored card shows the keyword field at once; the emitted change carries `kind` and `keywords` (split on commas and line breaks, trimmed, empty parts dropped); a preference card shows no keyword line.
- `memory-item-card.component.spec.ts`: the same for an item's Change.
- `memory-error.helper.spec.ts`: `KeywordsInvalid` maps to `regista.memory.error.keywords-invalid`.
- `main-page.component.spec.ts` (the run-memory part): the folded known items show each item's kind label and, for a selected item, its matched keywords; `selectionCapped` shows `regista.memory.selection-capped`; `pastedKeywordsSkipped` shows `regista.memory.pasted-keywords-skipped`; the summary uses the new `regista.memory.active-in-run` text.
- `memory-page.component.spec.ts`: kind labels for project and decision; the kept share per kind (from `countsByKind`), "no proposals yet" for a kind without proposals.
- [ ] **Step 2: Run** — Expected: FAIL.
- [ ] **Step 3: Implement**
  - `memory.constants.ts`: `MemoryKind = 'Preference' | 'Rule' | 'Project' | 'Decision'`; `MEMORY_KIND_KEYS` with `Project: 'regista.memory.kind.project'`, `Decision: 'regista.memory.kind.decision'`; `ANCHORED_KINDS: readonly MemoryKind[] = ['Project', 'Decision']`; `MemoryProblemCode` adds `'KeywordsInvalid'`; `MEMORY_ERROR_KEYS.KeywordsInvalid = 'regista.memory.error.keywords-invalid'`; `KEYWORD_SEPARATOR_PATTERN = /[,\n]/`; `KEYWORD_JOINER = ', '`; `EMPTY_RUN_MEMORY` gets `selectionCapped: false, pastedKeywordsSkipped: false`.
  - Interfaces: `keywords: string[]` on item and candidate; `kind` and `matchedKeywords: string[]` on the active item; `selectionCapped`, `pastedKeywordsSkipped` on the run memory; `countsByKind: { kind: MemoryKind; proposed: number; kept: number; rejected: number; expired: number }[]` on the overview (its own interface file).
  - `memory.service.ts`: decision Change and item change send `kind` and `keywords` when the form gave them.
  - Cards: reuse the existing classes (`regista-memory-kind`, `regista-memory-hint`, `regista-memory-edit-label`, `form-control regista-memory-edit`, `card-outline`); no new style values (the style guard).
  - `run-memory.component.html`: in the folded list, the kind label (`MEMORY_KIND_KEYS[item.kind] | translate`) before the text, and the matched keywords after it for a selected item; the two notices beside the existing ones (`regista-run-memory-notice`, `role="status"`).
  - `memory-page.component`: the per-kind share below the total (`regista-memory-counts`).
  - i18n (de/en/fr/it, sorted):
    - `regista.memory.kind.project`: Projekt / Project / Projet / Progetto
    - `regista.memory.kind.decision`: Entscheid / Decision / Décision / Decisione
    - `regista.memory.kind.label`: Art / Kind / Type / Tipo
    - `regista.memory.keywords.label`: Stichworte / Keywords / Mots-clés / Parole chiave
    - `regista.memory.keywords.hint`: durch Komma getrennt / separated by commas / séparés par des virgules / separate da virgole
    - `regista.memory.keywords.matched`: gefunden über / found by / trouvé par / trovato tramite
    - `regista.memory.error.keywords-invalid`: Ein Projekt oder Entscheid braucht ein bis acht Stichworte mit 2 bis 40 Zeichen; eine Vorliebe oder Regel hat keine. / A project or decision needs one to eight keywords of 2 to 40 characters; a preference or rule has none. / Un projet ou une décision a besoin d'un à huit mots-clés de 2 à 40 caractères ; une préférence ou une règle n'en a pas. / Un progetto o una decisione ha bisogno da una a otto parole chiave di 2–40 caratteri; una preferenza o una regola non ne ha.
    - `regista.memory.selection-capped`: Mehr Projekte und Entscheide passten, als Platz hatten. Frag genauer, wenn etwas fehlt. / More projects and decisions matched than fit. Ask more precisely if something is missing. / Plus de projets et de décisions correspondaient qu'il n'y avait de place. Précise ta demande s'il manque quelque chose. / Più progetti e decisioni corrispondevano di quanti ce ne stessero. Chiedi in modo più preciso se manca qualcosa.
    - `regista.memory.pasted-keywords-skipped`: Eingefügter Text nannte bekannte Projekte oder Entscheide. Sie wurden nicht verwendet, weil nur deine eigenen Worte auswählen. / Pasted text named known projects or decisions. They were not used, because only your own words select. / Le texte collé mentionnait des projets ou des décisions connus. Ils n'ont pas été utilisés, car seuls tes propres mots sélectionnent. / Il testo incollato nominava progetti o decisioni noti. Non sono stati usati, perché scelgono solo le tue parole.
    - `regista.memory.page.kept-share-kind`: {{kind}}: {{percent}} % behalten / {{kind}}: {{percent}} % kept / {{kind}} : {{percent}} % conservés / {{kind}}: {{percent}} % mantenute
    - `regista.memory.active-in-run` (new wording, all four): In dieser Antwort galten {{count}} Einträge des Gedächtnisses / {{count}} memory items applied to this answer / {{count}} éléments de la mémoire s’appliquaient à cette réponse / In questa risposta valevano {{count}} elementi della memoria
  - `memory-fixtures.testing.ts`: an anchored item and candidate, an active item with matched keywords.
- [ ] **Step 4: Run** `npm run lint`, `npm test`, the production build — Expected: PASS (style guards included).
- [ ] **Step 5: Commit and push** `feat(ui): projects and decisions with keywords and kind`.

### Task 10: Documentation

**Files:** `AGENTS.md`, `README.md`

- [ ] **Step 1:** In `AGENTS.md`, a new section "Memory, stage 2: projects and decisions (2026-12-20)" after the stage-1 section, written from the code as built: kinds and kind change, keywords (shape, cleaning, who writes them), the match (rules, the prefix deviation, known misses), the selection (speech only, tiers, `1/df`, caps, `selectionCapped`, `pastedKeywordsSkipped`, `matchedKeywords`), the selected block (newer-wins, pasted origin, the cap arithmetic), the pass changes (listing, no `PastedByCommand` of any kind, same-group replacement, output cap), the routes (`keywords`, `kind`, `KeywordsInvalid`), counts per kind, the night decisions with a pointer to the design, the known limits (design §14). Hard rule 6: add "the keyword selection reads only the owner's speech; no item of pasted origin reaches the pass" with the guard names. "Not in stage 1": remove what stage 2 covers. "Wishes for Klacks.Common": **the selection core (`MemoryKeywordMatch`, `MemoryKeywords`, `MemorySelection`) moves to the library's selection component with the next Common round** (design ND 11, a deviation from the stage-1 design and the direction; the owner's answer of the morning goes here). "Next slices": stage 2 built; open: golden run, real browser, the three owner questions.
- [ ] **Step 2:** `README.md` (German owner section): two or three sentences on projects and decisions, keywords and kind on the card, and that a project is used when the owner's own words name it.
- [ ] **Step 3: Commit and push** `docs: memory stage 2 in AGENTS and README`.

## Spec coverage

| Design | Tasks |
| --- | --- |
| §5 kinds, kind mapping, kind change | 1, 4, 5, 7, 9 |
| §6 keywords, cleaning | 1, 2, 4, 5 |
| §6.3 match | 1 |
| §7 selection, duty to filter by kind, caps, ranking, speech only, callers | 3, 4, 6 |
| §8 prompt block, run view, matched keywords, hint flag | 3, 6, 9 |
| §9 pass (no pasted origin, shape-only parser, mapping) | 5 |
| §10 routes, counts per kind | 4, 7 |
| §11 UI | 9 |
| §12 tests, golden set | every task, 8 |
| §13 errors | 5 (invalid output), 6 (store or selection failure) |
| §14 limits | 10 (documented) |
| §16 owner questions | 10 (recorded as open) |

## Open points for the owner

- Every Night decision of the design (§15), and the three questions of design §16.
- The golden run against a real model, now also for retrieval (a few cents per run of the set; needs the owner's key).
- Whether the prompt budget (under a fifth of a run for memory) is acceptable once measured.
