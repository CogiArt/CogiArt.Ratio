# Regista: conventions for developers and coding agents

Regista is the orchestrator of the Klacks apps for one owner on one PC: it reads through Distill's MCP tools and writes drafts through
Pennino's MCP tools, using the library Klacks.Common (submodule `common/Klacks.Common`). Decisions: the library proposal
`common/Klacks.Common/docs/proposals/2026-12-18-third-app-master-agent.md` (owner decisions of 2026-12-18, section 4a).

## Code rules

- The first line of every `.cs` and `.ts` file is exactly
  `// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only` (no byte-order mark), then an empty line, then an
  English summary doc comment (what the file does, what the key parameters mean). Guards: `CopyrightHeaderGuardTests`,
  `src/app/copyright-header.guard.spec.ts`.
- All code documentation, error messages and log texts in English. No comments in code apart from the summary doc comments.
- No magic strings or numbers: constants (`Domain/Constants`, `Presentation/Constants`, `*.constants.ts`).
- One type per file (class, record, struct, interface, enum), the file named after it (`Name{T}.cs` for generics); in the UI at most
  one class or interface per file. Guards: `OneTypePerFileGuardTests`, `src/app/one-class-interface-per-file.guard.spec.ts`.
- UI: standalone components, OnPush, `inject()`, signals; styles only with the library's global tokens; all texts in
  `src/i18n/{de,en,fr,it}.json` with sorted, identical keys.
- Never run `npm ci` inside `common/Klacks.Common/Klacks.Common.Ui`; the library is compiled from the app's `node_modules`.
- Update the submodule only to a reviewed commit of `Klacks.Common` `origin/main`; after an update rerun every guard (the outbound-HTTP
  list follows the library README section 7 and the library's own guard list).

## Hard rules (owner decisions, never relax without the owner)

1. **Regista never sends, publishes or deletes anything in the owner's name.** No mail, messenger or social code, no own channel.
   It reaches other apps only through the library's McpClient area. Guard: `NoSendCodeGuardTests` (send tokens, package allow-list).
2. **`ConfirmAsync` only from an owner click, never from a model tool.** A writing tool call of another app waits as a pending call;
   only the owner's click in Regista's UI on that exact pending call may run `McpClientRun.ConfirmAsync`. The confirmation is never
   offered to the model as a tool, never triggered by a prompt, a tool result or the agent loop. Guard: `OwnerConfirmationGuardTests`
   (Regista's own API code may name `ConfirmAsync` and `DeclineAsync` (also as a method group) only in
   `Presentation/Endpoints/OwnerConfirmationEndpoint.cs`, the owner route `POST api/runs/{runId}/confirmations/{pendingId}` of the
   confirmation buttons; the guard pins exactly that one file).
3. **Drafts with `insertedValues = true` are never passed to an LLM.** Pennino marks a draft whose placeholders the owner filled with
   real values; such a draft (and its text) must not enter any prompt, tool argument or summary of Regista. Every tool result reaches
   the model only through `Application/Orchestration/ToolResultForModel.cs`, whose `InsertedValuesGuard` replaces such a result by a
   fixed notice (also a draft cut before its mark: fail closed). Tests: `InsertedValuesGuardTests`, `OrchestrationApiTests`.
4. Tool results are untrusted content: they enter the model only inside the library's untrusted frame, and the system prompt says so.
5. Only apps on this PC: McpClient `AllowedHttpsHosts` stays empty (http to loopback only). Pinned by `AreaSwitchTests`.
6. **Only the owner's speech becomes memory, and only the owner's act makes it active.** A message is a list of segments; the UI sets
   the kind by the input event (typed or dictated = `Speech`, anything else or unclassified = `Pasted`), never by the content, and the
   API counts a missing or unknown kind inside `segments` as `Pasted`; the old request shape (only `message`) becomes a server-only
   `Unclassified` segment that reaches the model as plain text, exactly as before, and is never speech. The memory pass gets only the speech segments of the
   conversation (pasted text as `[pasted text N]`), the active items and recent rejections, never the model history or tool results.
   An item becomes active in exactly two places: the owner's memory route and the pass for an explicit command in the owner's own
   speech. Remembered items stand in the system prompt after the hard rules and never lift one. Guards: `MemoryPassInputGuardTests`,
   `MemoryActivationGuardTests`, `SystemPromptMemoryBlockTests`, `MemoryMigrationGuardTests` (no `vector`, no `CREATE EXTENSION`).
7. **Memory code is language-blind.** Apart from the UI text files, no fixed language lists, no per-language branches, no language
   check in code. Recognising a command, a preference or a rule is the model's job in the pass; the pass writes every item in English
   and keeps the owner's sentence verbatim as the origin quote; a text the owner edits is stored as written (no model call in any memory
   route). Only the opt-in golden set (`Memory/Golden`) measures language behaviour.

## Areas of Klacks.Common in use

| Area | State | Notes |
| --- | --- | --- |
| Preferences (theme, language) | on | UI languages de, en, fr, it |
| LLM | on | own keys (purpose `Klacks.Regista.Llm.Keys.v1`), tasks `orchestration`, `summary` and `memory-pass` |
| Auth (owner sign-in) | on | required by McpClient; local mode: password, authenticator optional |
| McpClient | on | purpose `Klacks.Regista.McpClient.Tokens.v1`, no https host |
| Speech, MCP server, Devices | off | pinned by `AreaSwitchTests` |
| Hosting | local mode | 127.0.0.1:5100 only, library host filter and Origin rule, plus Regista's request guard header `X-Regista-Request`; runs as the Windows service `KlacksRegista` (see "Hosting and installation settings") |

## Running and testing

- API on `http://127.0.0.1:5100`, database `regista` on `localhost:5434` (`RegistaDatabaseName` refuses a name not starting with `regista`). Health
  route: `GET`/`HEAD /health` (anonymous, `Healthy`/`Unhealthy`); `GET /api/session` (anonymous) is the session state of the Auth area.
- Tests use only `regista_test` (`TestDatabaseGuard`), a temporary key ring and a dynamic loopback port; they never reach the live
  Klacks.Stt (speech off) or a real MCP server (no stored connection). One exception: the golden-set real-model test
  (`MemoryGoldenModelTests`) calls a real provider only when `REGISTA_GOLDEN_PROVIDER`, `REGISTA_GOLDEN_API_KEY` and
  `REGISTA_GOLDEN_MODEL` (or `REGISTA_GOLDEN_WEAK_MODEL`) are set; otherwise it is skipped.
- Migrations on a machine without `dotnet-ef` (nothing is installed): `dotnet build Klacks.Regista.Api -m:1`, then run the tool from the
  NuGet package cache: `dotnet exec <nuget-packages>/dotnet-ef/<version>/tools/net8.0/any/dotnet-ef.dll migrations add <Name>
  --project Klacks.Regista.Api --startup-project Klacks.Regista.Api --output-dir Infrastructure/Persistence/Migrations --no-build`.
  Keep the `ProductVersion` in the model snapshot unchanged.
- `scripts/start-regista.ps1` / `stop-regista.ps1` manage only Regista's own process (pid file with identity check); never stop
  Pennino (5090), Klacks.Stt (5095) or Distill.
- The machine has 16 GB RAM shared with other sessions: build with `-m:1`, no parallel heavy builds.

## Hosting and installation settings (2026-12-19)

Unset, every setting below keeps the development behaviour. Taken from Pennino (`ca14b56`, `1029980`, `97e3d89`, `1349556`, review fix
`45a905e`); Atrium spec `HeribertG/Klacks.Atrium` `docs/specs/2026-12-18-atrium-design.md` (§8.6 `register-app --secrets-out`, §8.8
`Atrium__BackupKey`). The installer itself is not built.

- **Windows service** `KlacksRegista` (`AddWindowsService`; the content root becomes the application folder only then, so
  `appsettings.json` and `wwwroot` are found). As a service the API refuses to start without an absolute `Regista:DataRoot`, without
  `Security:KeyRingCertificatePath`, or with a relative path setting (`Regista:DataRoot`, `Security:KeyRingPath`,
  `Security:KeyRingCertificatePath`) or a relative secrets folder (checked before the folder is read); the message names the settings,
  never their values (`WindowsServiceStartCheck`). A console start (development, tests, the owner command line) is never checked.
- **Health:** anonymous `GET`/`HEAD http://127.0.0.1:5100/health`: 200 `Healthy` when the database answers within 5 s, else 503
  `Unhealthy`; nothing else, `no-store`, the database answer is reused for 2 s (`DatabaseHealthCache`). It is the only route outside
  `/api` apart from the UI fallback (`HealthEndpointTests`). A write to it is not mapped. `appsettings.json` sets
  `Microsoft.EntityFrameworkCore` to Warning (no SQL line per probe) and `Microsoft.Extensions.Diagnostics.HealthChecks` to None (an
  unreachable database would otherwise write an error per call into the event log; the check itself swallows every failure).
- **`Regista:DataRoot`:** folder below which Regista keeps its local data; today only the key ring (`keyring`). Default
  `%LOCALAPPDATA%\Klacks.Regista`. `Security:KeyRingPath` still wins. Regista writes no other file: no file log (the service logs to the
  Windows event log through `AddWindowsService`; `regista-api.log` is only the start script's redirect), no uploads, and the library's
  setup code file is off in the local mode.
- **Key ring certificate:** `Security:KeyRingCertificatePath` (PKCS#12 with an RSA private key) and
  `Security:KeyRingCertificatePassword` → every new key is encrypted with the certificate (`ProtectKeysWithCertificate`, read back with
  it). A configured certificate that cannot be used stops the start (no silent fallback). Without it, DPAPI for the current user
  (development). Keys written earlier with DPAPI by another account cannot be read by the service: LLM provider keys, authenticator
  secrets and app tokens must then be entered again.
- **Secrets folder:** environment variable `REGISTA_SECRETS_DIRECTORY` names a folder with one file per setting (file name = setting
  with `__`), as Atrium's `register-app --secrets-out` writes it. A file wins over appsettings, the environment and the command line; a
  trailing line break is removed; a named folder that does not exist stops the start. Files Regista does not use (`Atrium__BackupKey`,
  `Speech__*`, speech is off) are loaded and never read or logged. The database name must still start with `regista`.

What an installer must provide (target layout `C:\ProgramData\KlacksRegista\{data,secrets,config}`):

| Setting | Where | Value / source | Without it |
| --- | --- | --- | --- |
| `REGISTA_SECRETS_DIRECTORY` | service environment | `C:\ProgramData\KlacksRegista\secrets` | no secrets folder |
| `ConnectionStrings__Default` | file in the secrets folder | Atrium `register-app --app regista` (own role, database `regista`) | start stops ("connection string is empty"; only the Development environment has a default) |
| `Regista__DataRoot` | file in the secrets folder or service environment | `C:\ProgramData\KlacksRegista\data` | service refuses to start |
| `Security__KeyRingCertificatePath` | file in the secrets folder or service environment | PFX in `C:\ProgramData\KlacksRegista\config`, created by the setup (as Distill's `DistillInstallCommon.ps1`) | service refuses to start |
| `Security__KeyRingCertificatePassword` | file in the secrets folder only | written by the setup | certificate unusable, start stops |
| `Atrium__BackupKey` | file in the secrets folder | Atrium `register-app` | tolerated, unused today |
| `Urls` | `appsettings.json` | `http://127.0.0.1:5100` (the library refuses a non-loopback binding in the local mode) | same |

Musts for the setup (same as Pennino's security review of 2026-12-18):

- ACLs: `data`, `secrets`, `config` only for SYSTEM, Administrators and `NT SERVICE\KlacksRegista` (no inherited `Users` rights from
  ProgramData), set before any secret or the PFX is written. The API does not check ACLs itself.
- The certificate password only as a file in the secrets folder, never in `appsettings.json` or the service environment (registry).
- Run the service under its virtual account `NT SERVICE\KlacksRegista`, never LocalSystem.
- Local mode has no setup code: whoever opens `http://127.0.0.1:5100` first after the install sets the owner password. The setup should
  open the page for the installing user right away.
- The owner command line (`--reset-owner`) against an installed instance runs from an elevated console with the same environment
  (`REGISTA_SECRETS_DIRECTORY`; the certificate is then read from it) and while the service is stopped.
- Never set `ASPNETCORE_ENVIRONMENT`/`DOTNET_ENVIRONMENT` to `Development` for the service, and do not ship
  `appsettings.Development.json` (it holds the developer's superuser connection to `localhost:5434`).
- Set `REGISTA_SECRETS_DIRECTORY` only in the service's own environment, never machine-wide (it would override every console start and
  test run on the machine).
- Write the secret files without trailing spaces (PowerShell `[IO.File]::WriteAllText`, not cmd `echo`): only line breaks are trimmed,
  a trailing space in the password makes the certificate unusable (the start stops).
- The PFX and its password file belong into the backup together with the database: without that exact certificate every stored secret
  (LLM provider keys, authenticator secret, app tokens) is unreadable. Give the certificate a long lifetime (expiry is not checked);
  when it is replaced, the old one must stay readable, or those secrets must be entered again.
- `Ui:RootPath` must never point at `C:\ProgramData\KlacksRegista` or a folder above `data`, `secrets` or `config`
  (`UiRootSafety` only refuses folders with `appsettings*.json` or the application folder); leave it unset (`wwwroot`).
- After the install the setup opens `http://127.0.0.1:5100` for the installing user and reports "done" only once the owner is set up
  (`GET /api/session` no longer answers `SetupRequired`); `/health` says nothing about the owner.
- Register the event log source before the first start (as administrator, e.g. `New-EventLog -LogName Application -Source
  Klacks.Regista.Api`; `AddWindowsService` uses the application name as the source): the virtual account cannot create it itself, so
  the service's warnings and errors may otherwise not reach the event log (not verified on a real service yet).
- Not handled by the API: UNC paths count as absolute.

## Orchestration (S2, S2b)

- Runs work in the background. `POST api/runs` (`{segments, continueRunId?}`, see "Memory, stage 1") answers at once with the run's view (status `Working`);
  `OrchestrationRunner` (singleton, hosted service) works the run with `OrchestrationRunLoop` in a service scope of its own (own database context, library run
  handle via `FindRun`), never in the request. The UI polls `GET api/runs/{runId}?after=n` every second while the run works (`messages`
  from the cursor `n` on, `messageCount` is the next cursor, plus status and waiting calls). `POST api/runs/{runId}/cancel` is the
  owner's cancel: a waiting run stops at once, a working run stops at its next step. A confirmed write in flight runs under the run's
  cancellation (never the request's abort), so the owner's cancel aborts it too: before its request left Regista it did not run and its
  confirmation is used up (call notice `NewConfirmationNeeded`), after that its outcome is unknown (`OutcomeUnknown`). Shutdown cancels
  and awaits every run. Answered and Stopped are final.
- The confirmation route confirms inside its request (hard rule 2, the guard pins that file), then hands the library's result to
  `ContinueDecision`, which continues the run in the background and answers at once.
- Pennino and Distill count as connected only by the MCP server name of a connection in the library's connection list (accepted name,
  before the first acceptance the name seen): `klacks-pennino` and `klacks-distill` (`RegistaKnownApps`, read from the apps'
  `McpDefaults.ServerName`). Key and display name never count.
- Pennino jobs: when `create_draft`, `revise_draft` or `get_writing_result` of a Pennino connection answers `{"status": "working",
  "jobId": ...}`, the loop itself calls that connection's `get_writing_result` with `{jobId}` (built by Regista; only a GUID is taken from
  the result) until the job ended, without asking the model; only the final result goes through `ToolResultForModel` to the model. Only
  when `get_writing_result` is offered as Allowed and read-only.
- The model (task `orchestration`) gets only the catalogue's accepted tools (`<key>__<tool>`), Regista's system prompt (role, hard
  rules, untrusted data, state of the connections) and the tool results as the next user message (the library's provider clients have
  no tool role).
- Outcome unknown (library `McpClientCallOutcome.OutcomeUnknown`, README section 13 of Klacks.Common at `46753af`): a write that left
  Regista and then broke off without a refusal (stall, 500, an answer too large, a JSON-RPC error other than the refusal codes
  -32600/-32601/-32602/-32020/-32022, or the owner's cancel after it went out) may have run. The model gets only the library's fixed
  notice (`ToolResultForModel.OutcomeUnknown`, `McpClientOutcomeUnknownTexts`: do not retry, the owner checks in the app), never the
  app's body; the run goes on. The run keeps a call notice for the owner (`RunView.callNotices`, recorded in `ContinueDecision` before
  the run continues, so a cancel or stop never hides it; `CallNotices`): `OutcomeUnknown` (i18n `regista.call.outcome-unknown`: may
  have been carried out, check in the app), `NewConfirmationNeeded` (cancelled before it left Regista or expired: did not run, the
  confirmation is used up, a new request is needed), `Refused` (any other end the library gives a write that did not run: refused or
  not reached; an outcome this version does not know counts as unknown), `RepeatedWriteRefused` (the library refuses the same write with
  the same arguments again in the run). A Pennino writing job (`create_draft`, `revise_draft`) that answered "working" and still runs
  when the owner cancels or the working time ends during the loop's job wait also gets `OutcomeUnknown` (`NoteInterruptedWriteJob`):
  Pennino finishes the job anyway (seen in the end-to-end test), and the model never got its result. A job wait the model asked for
  itself (`get_writing_result`) gets none. Not covered yet: a write result that no model round receives because of a cancel
  (a finished write, or one still working at the wait cap, cancelled before the model's next round) leaves no notice. A later card of the same tool in that run carries `earlierCallMayHaveRun` and warns the owner.
  The UI shows the notices as cards without any button: Regista never offers a retry. Cancel stays usable while a confirmed call runs;
  when a decision request fails, the UI reads the run again.
- Caps (section `Orchestration`, `RegistaOrchestrationOptions`):

  | Cap | Default | Range | Counts |
  | --- | --- | --- | --- |
  | `MaxToolCallsPerRun` | 10 | 1-50 | the model's tool calls (job waits do not count) |
  | `MaxRounds` | 6 | 1-20 | model rounds, no tools on the last (job waits do not count) |
  | `MaxJobWaitCalls` | 30 | 0-50 | the loop's waits on Pennino jobs; at the cap the model gets the "working" result with its job id |
  | `JobWaitPauseMilliseconds` | 1000 | 0-60000 | pause before each job wait (Pennino itself waits up to its `Mcp:Limits:JobWaitMilliseconds`, 15 s since Pennino `16ef542`, earlier 25 s) |
  | `MaxRunSeconds` | 600 | 1-1800 | working time incl. job waits; the owner's time to decide does not count |
  | `MaxRunTokens` | 80000 | | reported or estimated at 4 characters a token |

  The library's own call budget of a run (`McpClient.MaxToolCallsPerRun`) is set to 100 (`LibraryCallsPerRun`), so real calls and job
  waits at their maximum still fit. One working run per owner (a gate; entering waits up to 1 s for a run that just published its end).
- Runs live in memory (`OrchestrationRunStore`), like the library's runs: a restart loses them; a working run is never pruned. Logs
  carry run ids, counts and outcomes only; the library audits every tool call, job waits included.

## Memory, stage 1: preferences and rules (2026-12-19)

Design: `docs/specs/2026-12-19-memory-preferences-and-rules-design.md`; plan: `docs/plans/2026-12-19-memory-preferences-and-rules.md`.

- **Request:** `POST api/runs` takes `{segments: [{kind: Speech|Pasted, text}], continueRunId?}`; the old `{message}` alone still works
  exactly as before (one server-only `Unclassified` segment: plain text to the model, never speech, no pass); `message` together with
  `segments` is refused with 400. The cap (`MaxMessageChars`) applies to all segments together; one segment needs text. The run's model
  gets speech as it is and each pasted segment between `<<pasted-text CODE>>` markers with a per-message random code and the fixed
  notice (`PastedTextWrapper`, texts in `OrchestrationTexts`). The first run's id is the conversation id; a continued run keeps it.
- **Tables:** `memory_items` and `memory_candidates` (Regista's first own tables, owner id on every row, enums as text, no vector).
  Candidates expire lazily after 90 days (set when listed, no background job); rejected ones stay as the do-not-propose list.
- **Pass:** after an `Answered` run only, in the background (`MemoryPassRunner`, singleton + hosted service), after the owner's work
  gate is released and outside the run caps: one call of the task `memory-pass` (own model setting, falls back to the default model),
  60 s timeout, 800 output tokens, input at most 12,000 characters. Output is strict JSON (`MemoryPassParser`, at most 3 entries);
  anything invalid is discarded whole (the parser takes only exact kind names: ordinal, no trim, no numbers; duplicate keys are
  refused); an entry whose quote is not in the newest message's speech, or is shorter than `MemoryLimits.QuoteMinChars` (4)
  characters after normalisation, is dropped; the pass instructions demand the owner's WHOLE sentence as the quote. A pass in which a
  command entry was discarded (quote too short or not found, unknown pasted marker, invalid text) and that stored, offered and refused
  nothing else ends as `NotNoted`; a discarded proposal stays silent, and anything stored alongside keeps `Done`. The input lists the active items except those of origin `PastedByCommand`; a proposal
  whose `replacesItemId` points at an unlisted item is discarded. A command in speech is
  stored active at once (origin `OwnerCommand`); a command about pasted text becomes a card with the pasted text verbatim (empty above
  300 characters, origin `PastedByCommand`), offered at once; anything else becomes a waiting candidate. At most two proposals are
  offered per conversation (the oldest unoffered); pasted-command cards do not count. Rejected pasted-command cards are never listed
  in the pass input. `PassMaxInputChars` (12,000) only drops EARLIER messages of the conversation; the newest message (at most
  4,000 characters), the active items block (at most 6,000) and up to 20 recent rejections can still exceed it, so the input is
  bounded by those other caps. Duplicates are compared with `MemoryQuote.DuplicateKey` in the store and in the pass.
  `AddCandidateAsync` runs inside the owner lock and repeats the duplicate check (active items, waiting candidates, the 20 most recent
  rejected ones) on fresh reads; a known proposal is not stored. A card made from pasted text never carries a `replacesItemId`.
- **Direct command:** a command never withdraws an item: a `replacesItemId` on a command is not executed, the old item stays active
  and the run view lists it under `mayContradict` with a pointer to the memory page. A command that repeats a waiting PROPOSED
  candidate accepts it; a waiting pasted card stays untouched and a rejected card keeps its rejection. If the repeated card is gone,
  the command is stored as a new item; a duplicate of an active item stores nothing. A command that accepts a waiting proposal counts
  neither as proposed nor as kept (candidates whose linked item has origin `OwnerCommand` are left out of the counts, design 7.5).
- **Partial pass:** a pass that fails after it stored something or wrote a waiting card (pasted or proposal) returns a partial result
  (`Done`, incomplete): the stored items and cards stay in the view, plus the notice that the rest could not be checked. With nothing
  stored or written it still ends as `NotNoted`.
- **Concurrency and storage:** writing memory operations of one owner are serialised by `MemoryOwnerLocks` (one lock per owner in
  the process, Regista runs as one process; never held across a model call). `MemoryItemStatus.Active` is not the zero value
  (status is stored as text, no migration). A recovery-restricted session gets no memory part in the run view. A null segment in the
  request gives 400. The activation of a change card reads the replaced item fresh (it detaches unchanged tracked entities) and
  refuses with `409` `ReplacedItemChanged` if the item changed after the card was created (`item.ChangedUtc > candidate.CreatedUtc`)
  or is no longer active: nothing is activated or withdrawn and the UI reloads the overview. The card lapses on that first attempt
  (accept or change): the store sets it to `Expired` (not `Rejected`, so the text can be proposed again) and answers `409`
  `ReplacedItemChanged`; it leaves the run view and shows in the collapsed expired region of the memory page, and the UI text says the
  proposal lapses. The main page also keeps a per-run notice (`lapsedRuns`, text key
  `regista.memory.error.replaced-changed`) until the owner starts a card or item action on that run, cancels it or sends a new
  message; a re-read when the page returns does not clear it. Known limit: a change card shows the text of the replaced item as it was
  in the snapshot until the owner clicks; this is safe, because an edited or withdrawn item makes the card lapse on the first accept or
  change attempt. A card the pass writes is dated at the moment the pass read the active items (before the model call), so an
  item edited during the model call counts as changed after the card was made; the expiry shifts by at most the model call duration
  (about 60 s).
  `MessageSegmentKind` has `Pasted` as its zero value; it is never stored or sent as a number (runs live in memory only, JSON uses
  names).
- **Run view:** `memory: {state: None|Pending|Done|NotNoted|Unavailable, activeItems, offered, stored, capReached, commandDiscarded}`. A stopped run
  says `NotNoted` (it gets no pass). `commandDiscarded` is true when the owner's command could not be noted although the pass noted
  something else (state `Done`, also a partial result: the flag is set the moment a command is discarded, not at the end of the pass);
  in the `NotNoted` state it stays false (that state already tells the owner); the run view then shows
  `regista.memory.command-discarded`. The memory part of a run is a snapshot of ids; every view of a run (read, cancel and decision
  route, all built through `ViewAsync`) brings it up to date through one owner-filtered, read-only store read
  (`IMemoryStore.CurrentAsync`, `RunMemoryCurrent`): offered cards only while they still wait and are not overdue (`ExpiresUtc <= now`
  is left out in the query; the read never runs the expiry UPDATE, expiry stays in the overview, the pass and the store's other calls,
  so it cannot race with an expiry outside the lock), stored items only while still active (with their current text), `activeItems`
  only while active (snapshot text), contradiction hints only while both items are active. While a run's memory state is `None` or
  `Pending` the store is not read at all (known limit): a run that waits for a confirmation or is still working returns the snapshot
  as is, so a withdrawn item stays listed there until the pass has finished. A failing read makes the part `Unavailable`: it keeps the
  cap, incomplete and command-discarded flags, drops cards, items, `activeItems` and contradiction hints, and a warning is logged. A
  recovery-restricted session gets no memory part and no store read and never reaches cancel or decision. Guards: `MemoryRunViewCurrentTests`, UI
  contract spec `main-page.memory-contract.spec.ts`. Active items under a run carry `originQuote`; a change proposal carries `replacesText` (the active
  item it would replace). The UI reads the run again every second while `Pending`, at most 90 times (longer than the pass timeout), retrying a failed read up to three times; after that it shows the UI-only state `Late` ("the check takes longer, see the memory page").
- **System prompt:** the active items as a block after the hard rules (`MemoryPromptBlock`, heading in `MemoryTexts`), each item at
  most 300 characters, the block at most 6,000; a new or changed item over the cap is refused (`409`, code `MemoryFull`), never
  dropped; every item is one line (whitespace runs, including U+2028 and U+2029, become one space). The memory store fails at run start: the run works without the block and the view says `Unavailable`; when the database
  itself is down the run stops as it does today.
- **Owner routes** (cookie scheme, recovery gate, no-store, writes with the guard header): `GET api/memory` (items, candidates,
  counts); `POST api/memory/candidates/{id}/decision` `{decision: Accept|Change|Reject, text?}` (an undefined `decision` value is
  refused with 400); `DELETE api/memory/candidates/{id}` (rejected or expired only); `PUT api/memory/items/{id}` `{text}`;
  `POST api/memory/items/{id}/withdraw` (also the undo of a direct command); `DELETE api/memory/items/{id}` (withdrawn only). Every
  success answers the new overview; refusals carry a problem `code` (`TextInvalid` 400; `MemoryFull`, `Duplicate`, `NotAllowed`, `ReplacedItemChanged` 409). Deleting an item
  for good also deletes its linked candidate (`MemoryItem.CandidateId`). The overview has an additive `expired` list, shown in the
  collapsed rejected region with Delete.
- **UI:** the composer keeps typed text as speech and turns paste, drop and every `beforeinput` outside the allow-list
  (`insertText`, `insertCompositionText`, `insertFromComposition`, `insertLineBreak`, `insertParagraph`, `delete*`) into a read-only,
  marked block with a remove button. A typed input counts as speech only if the change matches the event: `insertText` = the inserted
  part equals the event's data; line break types = exactly a newline; `delete*` = a pure deletion; composition types = the inserted
  part is empty or equals the event's data; otherwise the inserted part becomes a pasted block (fail closed). At `compositionstart` the
  draft and selection are remembered; during the composition the textarea value is compared against before + data + after (Chrome
  sends the whole composition text each step), a deviation becomes a pasted block, and `compositionend` clears the state. Without
  `compositionstart` (Safari order) the per-event rule above applies. A drop or paste never deletes text: the block lands at the START
  of the selection and marked text stays behind it (a paste over a selection does not replace it; dragging own text inside the field
  creates a block and the original stays, known behaviour). An insertion that is empty after trimming creates no block and changes
  nothing. An input whose text to
  take over is empty (undo, redo, transpose, a drop without text) only cancels the browser's action: nothing is cut, frozen or
  deleted, so undo and redo are effectively switched off in the composer. An `input` without a typed `beforeinput` before it counts
  as pasted too (fail closed). Under a run: candidates (Keep, Change, Reject), directly stored items (Undo, Change), the active items
  (folded) and the notices. Memory page next to the main page and the settings: the shell always renders the main page and only hides
  it (runs, cards and the draft survive), the memory and settings pages come and go; when the main page returns (`visible` input), each non-working run with cards or items has
  its memory part read once (no polling). Requests of the main page and of the cards end with the component (no polling after logout).
  Any other `409` refusal on a card in the run view makes the page re-read that run's memory part; the re-read gives current data
  because the server filters it (see "Run view"; not for a run still `None` or `Pending`). Hiding the main page may lose the
  scroll position of the conversation (not measured). The memory page shows the share of kept proposals (kept ÷
  proposed over proposals only, "no proposals yet" at zero) and unsubscribes its first load on destroy; the remove buttons of blocks have aria-labels naming
  the block, the segment list is linked with `aria-describedby`, the 300-character fields show a counter. Cards are `role="group"` with accessible
  names and every button has an aria-label including the card text. The request segment type `RequestSegmentKind` allows only
  `Speech` and `Pasted` (the view type may keep `Unclassified`). The memory page has its own "memory full" text without the pointer to
  itself (`error.full-on-page`); German uses "Gedächtnis" consistently. Every card shows the stored text and the owner's
  original sentence. The memory page shows dates as year-month-day on purpose (ISO, because the app registers no locale data).
- **Golden set:** `Klacks.Regista.Tests/Memory/Golden/memory-golden-set.json`; a new language needs JSON entries only. The real-model
  measurement runs only with `REGISTA_GOLDEN_PROVIDER`, `REGISTA_GOLDEN_API_KEY`, `REGISTA_GOLDEN_MODEL` (and
  `REGISTA_GOLDEN_WEAK_MODEL`); it reports hit rates per language and never fails on quality.
- **Known limit (not measured):** the golden-set model tests have never run against a real model.
- **Known limit (weak check):** `QuoteMinChars` = 4 is a weak check (a short quote can match by accident); to be measured with the golden
  run against a real model, which has never been run.
- **Known limit (counts):** deleting an item for good lowers the counts (proposed/kept), because the linked candidate row is deleted
  with it; the success measure therefore understates after deletions.
- **Known limit (accepted):** if the owner decides a card while the background pass handles a direct command on that same card, the
  store answers "not found" and the command is stored as a new item instead (no longer dropped); the owner's decision on the card stands.
- **To check in a real browser** (jsdom cannot show it; the expected behaviour is the safe one, nothing becomes speech by accident):
  dictation (`inputType` of the system dictation: typed only if it is in the allow-list, otherwise a pasted block); autofill (its
  `inputType`: a pasted block); spell-check replacement (`insertReplacementText` cuts at the caret, the replacement becomes a pasted
  block, fail closed); IME composition together with the `[value]` binding in Safari (counts as typed through the composition
  types); undo and redo (they only cancel the browser's action and change nothing, see above); (U1, not verified in a real browser)
  composition in Chrome/Android with Gboard, a Japanese or Chinese IME and dictation (Win+H, Gboard microphone): a multi-step
  composition must stay speech, also mid-draft and over a selection; foreign text during a composition must become a block; Safari's
  event order.
  Open points: (I2) a browser that reports `data` as null on composition input would make IME text pasted. (I5) The Gboard
  clipboard chip in Android Chrome and browser writing helpers ("Help me write", Copilot rewrite) might arrive as `insertText` or
  `insertCompositionText` and then count as speech; the data-equality rule narrows this but does not provably close it. Check: in
  Android Chrome with Gboard and in desktop Edge/Chrome, log the `beforeinput` events (`inputType`, `data`, `isComposing`) while using
  the clipboard chip and the writing helper, and compare. (M2) Word correction with a bare caret: `insertReplacementText` is cut at
  the caret, not at the word, so the wrong word stays in the speech and the correction becomes a pasted block (the word appears
  doubled); this is on the safe side but looks odd. (U4) Writing extensions (Grammarly, LanguageTool) insert through
  `execCommand('insertText')` with matching data and so count as speech, although design 5.2 says text replaced by a tool is pasted;
  the UI cannot detect this. Check: with such an extension enabled, log the `beforeinput` events (`inputType`, `data`, `isComposing`)
  while accepting a suggestion and compare.
- **Not in stage 1:** keyword anchors, vector search, projects and decisions, procedures, the shared selection component in the
  library, limits on tools while pasted text is part of a run, what happens at the review date.

## Styling (the rule of Distill and Pennino, owner 2026-12-13)

- No formatting in HTML or TypeScript: no `style=`, no `[ngStyle]`/`[style.*]`, no inline `styles:`, no host style binding. Local
  stylesheets may keep layout (grid, flex, width, height, position, overflow, breakpoints). Values (spacing, corner, border width,
  outline, shadow, font family and size, letter spacing, colours) come only from the global tokens of Klacks.Common; a look that comes
  back becomes a global class. Guard: `src/app/style-tokens-only.guard.spec.ts` with `src/app/testing/style-tokens.testing.ts`
  (copied from Pennino; the tokens are those of `common/.../core/styles/standard-styles`). Regista started clean: no named
  exceptions, no permitted bindings, no allowlist; a new one needs a reason in the testing file.
- Icon commands: the base look is Common's `standard-icon-command.scss`; `icon-command-global-only.guard.spec.ts` forbids a mixin or
  a second load in Regista. Symbols with a meaning (circling arrows, magnifying glass, step back, cloud with an arrow down) come only
  from `COMMAND_ICONS` of Common; `command-icons-vocabulary.guard.spec.ts` forbids naming them in Regista files. Regista has no icon
  commands yet; its buttons are text buttons (`btn`).
- Regista's own global stylesheet is `src/styles.scss` (listed after `kc-global.scss` in `angular.json`); it loads
  `src/assets/standard-styles/standard-card.scss` with `.card-outline` (thin `--cardBorderColor` border, `--radiusMd`).
- Check of 2026-12-19 against Distill: Distill's `.surface-panel` has `--radiusLg` and is used for the assistant surface (action card,
  transcript, banners); its small cards and blocks use `--radiusMd` (the owner merged 4, 5 and 6 px into `--radiusMd` on 2026-12-13).
  Regista's bordered blocks already used `--radiusMd`, so they got a global class with that look instead of `.surface-panel`
  (a switch to `--radiusLg` would have changed the look). The look did not change. `.card-outline` is a candidate for Common (wish below).

## Wishes for Klacks.Common (PC 2 builds them; Regista does not change the library)

- **Card outline as a global class.** Regista repeats "thin `--cardBorderColor` border with `--radiusMd`" for its bordered blocks
  and keeps it as `.card-outline` in its own `src/assets/standard-styles/standard-card.scss`. Common's `.surface-panel` has the same
  border with `--radiusLg` and a card background. Wish: a Common class with `--radiusMd` (name open) so the apps share it; Regista
  would then drop its own file.
- **LLM readiness warning ignores the task models.** `defaultModelProblem` (`Klacks.Common.Ui/src/llm/shared/default-model-readiness.helper.ts`,
  used by `kc-llm-settings-section`) looks only at the default model, while the API's `LlmProviderFactory.ResolveForTaskAsync` first
  takes the task's own model and falls back to the default only when that is not usable and the task allows the fallback. Seen on
  2026-12-18: no default model, a usable model for `orchestration`, runs answered, the section still warned "kein Modell als Standard".
  Wish: warn only when at least one declared task has no usable model of its own and falls back to an unusable default (the task card
  already knows `providerCanAnswer`; the task list's effective model would be the source). Until then Regista's own texts
  `ai-settings.readiness.lead` and `ai-settings.model.no-default` say that a task with its own model still answers.
- **Disabled textarea not themed.** `standard-controls.scss` themes `input`/`select` `:disabled` and `textarea:read-only`, but not
  `textarea:disabled` (nor `textarea.form-control`), and Bootstrap's `--bs-secondary-bg` is not mapped, so a disabled
  `textarea.form-control` turns light grey in the dark theme. Regista styles its chat input itself (`.regista-chat-input:disabled`
  with the normal `--standartTextBackground`, reduced opacity and a not-allowed cursor; `--standartTextBackgroundReadOnly` is
  `dimgray` in the dark theme and glares); a library rule would make that local rule unnecessary.

## Main page layout

- The shell (`app.component`) fills the window (`100dvh`); the bar stays, the page area scrolls. The main page fills it: notices as
  quiet hints with a button that opens the settings at the section that fixes them (`NOTICE_SECTIONS`, `SettingsPage.section`), the
  conversation as the only scroller (follows new content while the owner reads within `FOLLOW_END_THRESHOLD_PX` of the end), the
  composer pinned below it with the working indicator, kept off the window's bottom edge (`--space3xl`).
- A decided card leaves a one-line trace ("Erlaubt/Abgelehnt: app · tool") at the point of the conversation where it was decided.
  The run API returns only waiting cards, so the page keeps these traces itself (`decisions`, per run id, recorded only when the
  decision request succeeded, cleared by "Neues Gespräch"); what an allowed call came to stays with the server's call notices.
- The run view has no phase (model, tool, Pennino job wait), so the indicator only tells "Regista arbeitet" from "the confirmed call
  runs". Telling the phases apart needs a new field in `RunView` (proposal, not built).
- The confirmation card shows the raw tool name, plus the app's display name only when it differs; the arguments are the exact
  stored string in a monospace block (never parsed or reformatted, pinned by a spec).

## Next slices

- **Memory stage 1 (preferences and rules):** built (see "Memory, stage 1"). Open: the owner's review of the golden-set measurement, the cost of the pass per run, the e2e script still sends the old field `message` (unchanged behaviour for the model; no speech, so no pass runs there).
- **S3:** per-call trace and audit view in the chat; live test against Distill (the live test against a real, throwaway Pennino is
  `scripts/e2e-pennino.ps1`, first green 2026-12-18).

## End-to-end test against a real Pennino

`scripts/e2e-pennino.ps1` builds Pennino (default `..\Klacks.Pennino`) and Regista with `--artifacts-path` into a throwaway work root
(default `%TEMP%\regista-e2e-pennino`), starts a scripted fake model (`scripts/e2e/fake-llm-server.mjs`, Node, loopback only, no key),
a Pennino on 5193 (database `pennino_e2e_regista`, its own data root, temp folder and an unused speech port) and a Regista on 5194
(database `regista_e2e`, its own key ring), both in the environment `E2E` (so no `appsettings.Development.json` with the owner's
databases loads), and runs: read, write (card, confirm, Pennino job, job wait), names-last, cancel (card waiting, write in flight, job
wait), wrong and revoked token. It stops only its own processes, drops both databases and deletes the work root (`-Keep` keeps them). It
refuses the owner's ports (5090, 5095, 5100). The fake model's writing lane is held so Pennino answers "working" after its job wait (15 s since Pennino `16ef542`, 25 s when the script first ran green);
a run takes about four minutes. Not covered: `NewConfirmationNeeded` from a cancel before the confirmed request left Regista (a race the
script cannot hit; the unit tests cover it).
