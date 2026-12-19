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

## Areas of Klacks.Common in use

| Area | State | Notes |
| --- | --- | --- |
| Preferences (theme, language) | on | UI languages de, en, fr, it |
| LLM | on | own keys (purpose `Klacks.Regista.Llm.Keys.v1`), tasks `orchestration` and `summary` |
| Auth (owner sign-in) | on | required by McpClient; local mode: password, authenticator optional |
| McpClient | on | purpose `Klacks.Regista.McpClient.Tokens.v1`, no https host |
| Speech, MCP server, Devices | off | pinned by `AreaSwitchTests` |
| Hosting | local mode | 127.0.0.1:5100 only, library host filter and Origin rule, plus Regista's request guard header `X-Regista-Request` |

## Running and testing

- API on `http://127.0.0.1:5100`, database `regista` on `localhost:5434` (`RegistaDatabaseName` refuses any other name). Health route:
  `GET /api/session` (anonymous).
- Tests use only `regista_test` (`TestDatabaseGuard`), a temporary key ring and a dynamic loopback port; they never reach the live
  Klacks.Stt (speech off) or a real MCP server (no stored connection).
- `scripts/start-regista.ps1` / `stop-regista.ps1` manage only Regista's own process (pid file with identity check); never stop
  Pennino (5090), Klacks.Stt (5095) or Distill.
- The machine has 16 GB RAM shared with other sessions: build with `-m:1`, no parallel heavy builds.

## Orchestration (S2, S2b)

- Runs work in the background. `POST api/runs` (`{message, continueRunId?}`) answers at once with the run's view (status `Working`);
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

## Wishes for Klacks.Common (PC 2 builds them; Regista does not change the library)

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
