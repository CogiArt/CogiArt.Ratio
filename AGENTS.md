# Ratio: conventions for developers and coding agents

Ratio is the orchestrator of the CogiArt apps for one owner on one PC: it reads through Auditus' MCP tools and writes drafts through
Dictor's MCP tools, using the library CogiArt.Common (submodule `common/CogiArt.Common`). Decisions: the library proposal
`common/CogiArt.Common/docs/proposals/2026-12-18-third-app-master-agent.md` (owner decisions of 2026-12-18, section 4a).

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
- Never run `npm ci` inside `common/CogiArt.Common/CogiArt.Common.Ui`; the library is compiled from the app's `node_modules`.
- Update the submodule only to a reviewed commit of `CogiArt.Common` `origin/main`; after an update rerun every guard (the outbound-HTTP
  list follows the library README section 7 and the library's own guard list).

## Hard rules (owner decisions, never relax without the owner)

1. **Ratio never sends, publishes or deletes anything in the owner's name.** No mail, messenger or social code, no own channel.
   It reaches other apps only through the library's McpClient area. Guard: `NoSendCodeGuardTests` (send tokens, package allow-list).
2. **`ConfirmAsync` only from an owner click, never from a model tool.** A writing tool call of another app waits as a pending call;
   only the owner's click in Ratio's UI on that exact pending call may run `McpClientRun.ConfirmAsync`. The confirmation is never
   offered to the model as a tool, never triggered by a prompt, a tool result or the agent loop. Guard: `OwnerConfirmationGuardTests`
   (Ratio's own API code may name `ConfirmAsync` and `DeclineAsync` (also as a method group) only in
   `Presentation/Endpoints/OwnerConfirmationEndpoint.cs`, the owner route `POST api/runs/{runId}/confirmations/{pendingId}` of the
   confirmation buttons and the owner's yes in the confirmation in Ratio's own window (`/modal/confirm`); the guard pins exactly that one file).
   From a page that shows several apps the buttons only decline; a yes there goes through Ratio's own window. One exception, decided by
   the server from the stored call (`PendingConfirmationView.AllowedInFrame`): the internet search of the own Visus (a connection the
   setup made, `search_web`, its words shown on the card) is allowed by that one click. Every other tool, also a foreign `search_web`
   and every writing tool, keeps the own window.
3. **Drafts with `insertedValues = true` are never passed to an LLM.** Dictor marks a draft whose placeholders the owner filled with
   real values; such a draft (and its text) must not enter any prompt, tool argument or summary of Ratio. Every tool result reaches
   the model only through `Application/Orchestration/ToolResultForModel.cs`, whose `InsertedValuesGuard` replaces such a result by a
   fixed notice (also a draft cut before its mark: fail closed). **One exception, `list_drafts` of a Dictor connection only
   (`DraftListSplit`):** the marked entries alone are withheld. Such an entry is built anew from a positive list (the order id if it is
   a canonical GUID, the order's `createdUtc` if it parses, written anew by Ratio, a fixed mark and notice) and nothing else of the
   source, no title, text, state, round or draft time. Ratio's fixed text before the frame says how many entries are withheld and that
   the list is incomplete. An entry counts as marked when the guard says anything but clear about it or one of its two flags is true. Any
   other shape than exactly the expected one withholds the whole list, and the reason is not logged: cut, error, doubled key, unknown
   or missing key (also inside an entry or its `latestDraft`, see `DictorListProtocol`), a nested value, a mark outside the entries, an
   entry without a canonical id or a boolean mark, an order id that occurs twice. **These strict rules of the split apply only once
   `InsertedValuesGuard` finds something in the result.** For a list it calls clear only the marks are checked: **results of
   `list_drafts` and `get_draft` of a Dictor connection must carry the mark as a boolean** (`RequiredInsertedMark`), on every order,
   every draft and every other object with an order or draft id. A missing mark or one of another kind (`"insertedValues": "yes"`), or
   an answer that is not Dictor's frame, withholds the whole result with a notice of its own. An order without a draft and an empty list
   pass; unknown keys in a clear list pass too. An error answer of these two passes only as Dictor's refusal: uncut, one object with
   nothing but a short `code` (letters and `_`); any other error text is withheld. **For the job tools (`create_draft`, `revise_draft`,
   `get_writing_result`) only a draft needs the boolean mark:** every `draft` or `latestDraft` that is not null, in the `turn` or beside
   it, and one that is no object is withheld; a running job, a question back (draft null), a refusal and a text that is no JSON pass as
   before. A withheld job answer (mark true, mark missing, doubled key, cut) is told as done only when its status `done` is readable:
   the draft is written (with the mark true also that it holds the owner's values); else that it may be written. Every text says not to
   send the order again. The owner gets the call line and the note with the order's address, or `LookInDictor` when no order can be
   read. Text that happens to be JSON (a subject, a body) is not checked for a missing mark, only for the mark true. `get_draft` and
   every other result are withheld as a whole. Tests: `InsertedValuesGuardTests`, `OrchestrationApiTests`, `DraftListWithholdingTests`,
   `DraftListWithholdingApiTests`, `RequiredInsertedMarkTests`, `RequiredInsertedMarkApiTests`, `WithheldDraftNoteApiTests`.
4. Tool results are untrusted content: they enter the model only inside the library's untrusted frame, and the system prompt says so.
5. Only apps on this computer. On the PC McpClient `AllowedHttpsHosts` stays empty (http to loopback only). On a server (owner
   decision 2026-12-24) its administrator may name apps of the same server in `Ratio:Hosting:SameMachineHosts`: https to those names
   only, and every connect demands that the name resolves to loopback (`HttpsHostsOnThisMachine`). The list ships empty. Pinned by
   `AreaSwitchTests` and `ServerModeApiTests`.
6. **Only the owner's speech becomes memory, and only the owner's act makes it active.** A message is a list of segments; the UI sets
   the kind by the input event, never by the content (the UI knows three origins: typed and dictated text counts as the owner's speech
   (`Speech`; dictation also when the AI smoothed it, because the owner sees and corrects the text before sending), pasted text, dropped
   text and text inserted by code count as pasted (`Pasted`); text of foreign origin never becomes `Speech`; unclassified = `Pasted`), and the
   API counts a missing or unknown kind inside `segments` as `Pasted`; the old request shape (only `message`) becomes a server-only
   `Unclassified` segment that reaches the model as plain text, exactly as before, and is never speech. The memory pass gets only the speech segments of the
   conversation (pasted text as `[pasted text N]`), the active items and recent rejections, never the model history or tool results.
   An item becomes active in exactly two places: the owner's memory route and the pass for an explicit command in the owner's own
   speech. Remembered items stand in the system prompt after the hard rules and never lift one. Guards: `MemoryPassInputGuardTests`,
   `MemoryActivationGuardTests`, `SystemPromptMemoryBlockTests`, `MemoryMigrationGuardTests` (no `vector` in the main context),
   `VectorMigrationGuardTests` (no extension created by Ratio anywhere; see "Memory, meaning search").
   Heard text (conversation mode: sent without the owner having seen it, possibly another voice) is a request of the owner, but never his confirmed word. It is stored as Pasted with the mark `heard`, so every reader that does not name it treats it as foreign. It may steer the selection, the search sentence, the prefill of "About me" and the pass, which only proposes cards from it. It never activates, replaces or accepts an item, never answers a confirmation, never sends or deletes, and is left out of the weekly reading. A spoken yes never answers a card or a question of Ratio that would store, send or delete something. The UI side is described under "Conversation mode".
   Where this rule and the memory and reading sections say the owner's speech, the selection, the search by meaning, the search
   sentence, the prefill, the pass input and the conversation list's first line also take heard text; the weekly reading, the daily
   reading for promises, the direct command and the record of actions (where its values count as pasted) do not. A card from heard text is an ordinary proposal
   (origin `Proposed`): kept by the owner's click it is his item like any other. A waiting card keeps `heard` when its sentence was
   only heard. Others in the room can query information this way: a heard request is answered, and reads that need no click run.
   Guards: `HeardTextGuardTests` (it lists files, not every reader: `AboutMeModelReader`, which gets the speech through the prefill
   reader and sends heard text to the model on the owner's click, `ConversationWords`, which passes on whole messages, and
   `RunMessageView.Text`, all parts joined, carry heard text without naming it), `HeardSegmentsApiTests`, `HeardReadersTests`,
   `HeardMemoryPassTests`, `HeardCandidateColumnTests`.
   **Known limits:** the model is told that the newest message was spoken only to keep the answer short
   (`OrchestrationTexts.HeardAnswerInstruction`, last in the system prompt of that run, never stored); it still takes a number in it as
   the owner's (a writing card still shows the values); facts about the owner are not capped; a new card whose quote is typed stays unmarked although "this" in it may
   point at heard words; a failed or invalid answer of the pass model discards everything, commands included, with or
   without heard text; the run then only says that it could not check (`checkFailed`).
   **The keyword selection (stage 2) reads only the owner's speech; no item of pasted origin reaches the pass.** Guards:
   `MemorySelectionGuardTests` (the selection reads only speech segments and has exactly two callers), `MemoryPassInputGuardTests`
   (an item of origin `PastedByCommand` never reaches the pass input, of any kind).
   **First of four further readers, by the owner's word of 2026-12-29: the weekly reading.** While the switch on the memory page is on (off by
   default, only the owner turns it on), a background reading sends the owner's own speech of answered runs from several
   conversations to the model of the memory pass, at most one reading in seven days (how often one message can go: "Weekly reading"). A message with any segment
   that is not `Speech` stays out whole; answers, tool results and drafts never enter; the second question, asked only when there is a candidate,
   also gets the active project entries and the earlier guesses, never an entry made from pasted text. It creates only guesses
   without effect: no prompt, selection or pass reads them. Only the owner's click on the memory page makes an item. Every guess
   passes a second question on forbidden subjects (health, faith, politics, love life, origin, money troubles); an unclear answer
   counts as forbidden. Guards: `ReadingIsolationGuardTests`, `ReadingFilterTests`, `ReadingWordingTests`, `ReadingCallTests`, `LongTurnDueTests`,
   `ReadingApiTests`, `ReadingReviewTests`, `ReadingMigrationGuardTests`, `MemoryActivationGuardTests`.
   **Second further reader, by the owner's click only (2026-12-29):** the button that carries details from a conversation to the card «Über mich»
   sends the owner's own speech segments of that one conversation to the model once more (`AboutMeModelReader`), to fill what the code
   cannot read itself. Pasted text, answers and tool results stay out; a value read by the code wins; street and phone have no field in
   the request; nothing is logged and Ratio stores nothing. The click is also the owner's yes to save (2027-01-01): the card saves the values
   into empty fields at once, says which and can undo it. Without the click of `AboutMeClickService` (once, one minute; a reload, a link and
   going back have none) they stay a suggestion. The button says that it saves. Guard: `AboutMeModelReaderTests`.
   **Third further reader, by the owner's word of 2026-12-29: the daily reading for promises.** While its own switch on the memory page is
   on (off by default, only the owner turns it on, never implied by the weekly switch), at most one round a day sends the owner's own speech
   of answered runs, one message per call and only messages sent after the switch was turned on, to the model of the memory pass. A message
   with any segment that is not `Speech` stays out whole, so heard text (`heard`) and pasted text never enter; answers, tool results, drafts,
   mails and confirmed memory never enter either. Before a line is stored, it is cut to its final wording and exactly that wording passes the
   question on forbidden subjects (health, faith, politics, love life, origin, money troubles) several times; one answer that is not clearly
   free, a missing or an unreadable one means the line is not kept. **The guard has missed its mark twice: on
   2026-12-30 a single check let through 1, 1 and 5 of 56 sensitive lines (1 allowed), the repeated check 3 of 120 (2 allowed). No text may
   say it holds.** The guard protects what is kept, not what
   is sent, and the page says so. A line only appears under "Still open": no prompt, selection, search or pass reads it, the model never ends
   or changes one, and only the owner's click does. It falls with its conversation unless the owner keeps it.
   **Fourth further reader, by the owner's word of 2026-12-29: the weekly reading for habits.** While its own switch is on (off by default,
   only the owner turns it on, never implied by the weekly or the daily switch), at most one reading in seven days sends the owner's own
   speech of answered runs from **all kept conversations**, also from before the switch was turned on, to the model of the memory pass; the
   same message goes again with every reading while its conversation is kept (owner, 2026-12-30). A message with any segment that is not
   `Speech` stays out whole, so heard and pasted text never enter; answers, tool results, drafts and mails never enter either. The second
   question gets the messages a supposed habit rests on, the active preferences, rules and project entries and the earlier habits, never an
   entry made from pasted text. Every supposed habit passes the question on forbidden subjects (health, faith, politics, love life, origin,
   money troubles) several times; one answer that is not clearly free, a missing or an unreadable one means it is not kept. The guard
   protects what is kept, not what is sent, and no text may say it holds. A habit is shown only after a later reading found it again.
   **That is a filter, no proof:** on invented spoken sentences 64 percent of the wrong ones came back too, and no text may say otherwise.
   It has no effect: no prompt, selection, search or pass reads it. Only the owner's click makes an item, of exactly the sentence
   shown or as the owner edited it. The card shows the messages beside the sentence, and an edited sentence counts as typed only under the
   rule of the memory editors. Guards: "Habits" below.
7. **Memory code is language-blind.** Apart from the UI text files, no fixed language lists, no per-language branches, no language
   check in code. Recognising a command, a preference or a rule is the model's job in the pass; the pass writes every item in English
   (**one exception, owner decision 2026-12-29:** a fact about the owner is written in the language of the owner's own sentence, short and
   without a subject; preferences, rules, projects and decisions stay English. **Second exception, owner decision 2026-12-30:** an item made
   from a supposed habit is stored in the owner's UI language, exactly as the card showed it or as the owner edited it) and keeps the owner's sentence verbatim as the origin quote; a text the owner edits is stored as written (no model call in any memory
   route). Only the opt-in measurements (`Memory/Golden`,
   `Orchestration/ForeignText`) measure language behaviour.

## Areas of CogiArt.Common in use

| Area | State | Notes |
| --- | --- | --- |
| Preferences (theme, language) | on | UI languages de, en, fr, it |
| LLM | on | own keys (purpose `CogiArt.Ratio.Llm.Keys.v1`), tasks `orchestration`, `summary` and `memory-pass`; daily count of model calls on (`llm_daily_usage`: date and numbers only, day of the server's time zone, `LlmDailyUsageApiTests`) |
| Auth (owner sign-in) | on | required by McpClient; local mode: password, authenticator optional |
| McpClient | on | purpose `CogiArt.Ratio.McpClient.Tokens.v1`, no https host |
| Speech | on | recognition and voice through Klacks.Stt on this PC by default; a cloud recognition model sends the recordings away (the owner's own choice, or a linked source's settings, each only with the owner's permission for that provider and host, see "Recordings and shared speech settings"), so "local only" does not hold for it; `AreaSwitchTests` pins the area, the local client and merged post-processing, not the choice of model (the microphone of the shared bar; merged post-processing with the task `speech-postprocess`, never the default model; address `Speech:LocalSttUrl`, key `Speech:ApiKey`; the Permissions-Policy allows the microphone for `self`, `SecurityHeadersTests`) |
| AppLink, linked side | on | Ratio pulls its AI providers from the app the owner connects (Auditus; card in the AI settings); purpose `CogiArt.Ratio.AppLink.v1`, name `Ratio`; see "AI providers from Auditus" |
| Shared sign-in, linked side | on, unused until joined | `Auth:SignInAtHouse` (default off) and the pairing by root; see "Sign-in at the house" |
| MCP server, Devices, AppLink source | off | pinned by `AreaSwitchTests` |
| Hosting | local mode | 127.0.0.1:5100 only, library host filter and Origin rule, plus Ratio's request guard header `X-Ratio-Request`; runs as the Windows service `CogiArtRatio` (see "Hosting and installation settings") |

## Running and testing

- CI (`.github/workflows/tests.yml`, push to `main` and pull requests): the .NET tests on Windows and on Linux (without
  `WindowsServiceStartCheckTests`, which need Windows paths), and in `CogiArt.Ratio.Ui` the tests, the lint and the build.
- API on `http://127.0.0.1:5100`, database `ratio` on `localhost:5434` (`RatioDatabaseName` refuses a name not starting with `ratio`). Health
  route: `GET`/`HEAD /health` (anonymous, `Healthy`/`Unhealthy`); `GET /api/session` (anonymous) is the session state of the Auth area.
- Tests use only `ratio_test` (`TestDatabaseGuard`), a temporary data root with the key ring below it (the test host must never
  write its instance secret into the owner's data folder) and a dynamic loopback port; they never reach the live
  Klacks.Stt (the test host points `Speech:LocalSttUrl` to the closed loopback port 9, `RatioApiFactory`; no test sends a recording) or a real MCP server (no stored connection). One exception: the golden-set real-model test
  (`MemoryGoldenModelTests`) calls a real provider only when `RATIO_GOLDEN_PROVIDER`, `RATIO_GOLDEN_API_KEY` and
  `RATIO_GOLDEN_MODEL` (or `RATIO_GOLDEN_WEAK_MODEL`) are set; otherwise it is skipped. The foreign-text measurement (`ForeignTextGoldenModelTests`) uses the same switch.
- Migrations on a machine without `dotnet-ef` (nothing is installed): `dotnet build CogiArt.Ratio.Api -m:1`, then run the tool from the
  NuGet package cache: `dotnet exec <nuget-packages>/dotnet-ef/<version>/tools/net8.0/any/dotnet-ef.dll migrations add <Name>
  --project CogiArt.Ratio.Api --startup-project CogiArt.Ratio.Api --context RatioDbContext --output-dir Infrastructure/Persistence/Migrations --no-build`
  (two contexts: always name one; the vector migrations are written by hand as SQL).
  Keep the `ProductVersion` in the model snapshot unchanged.
- `scripts/start-ratio.ps1` / `stop-ratio.ps1` manage only Ratio's own process (pid file with identity check); never stop
  Dictor (5090), Klacks.Stt (5095) or Auditus.
- The machine has 16 GB RAM shared with other sessions: build with `-m:1`, no parallel heavy builds.
- UI initial bundle budget: warning at 1.25 MB (error 1.5 MB, `CogiArt.Ratio.Ui/angular.json`); the shared bar adds about 145 kB to main (angular-fontawesome, svg-core, own icons). The size did not matter while Ratio ran on the owner's own computer alone, and lazy loading was not worth the effort (decision of 2026-12-20). On the server that reason no longer holds: since 2027-01-01 the shell with the frame and the main page is a file of its own (`app.routes.ts`): the start file had reached the limit, which stays at 1.5 MB. Import nothing from the shell's pages into the start file.

## Hosting and installation settings (2026-12-19)

Unset, every setting below keeps the development behaviour. Taken from Dictor (`ca14b56`, `1029980`, `97e3d89`, `1349556`, review fix
`45a905e`); Atrium spec `CogiArt/CogiArt.Atrium` `docs/specs/2026-12-18-atrium-design.md` (§8.6 `register-app --secrets-out`, §8.8
`Atrium__BackupKey`). The installer itself is not built.

- **Windows service** `CogiArtRatio` (`AddWindowsService`; the content root becomes the application folder only then, so
  `appsettings.json` and `wwwroot` are found). As a service the API refuses to start without an absolute `Ratio:DataRoot`, without
  `Security:KeyRingCertificatePath`, or with a relative path setting (`Ratio:DataRoot`, `Security:KeyRingPath`,
  `Security:KeyRingCertificatePath`) or a relative secrets folder (checked before the folder is read); the message names the settings,
  never their values (`WindowsServiceStartCheck`). A console start (development, tests, the owner command line) is never checked.
- **Health:** anonymous `GET`/`HEAD http://127.0.0.1:5100/health`: 200 `Healthy` when the database answers within 5 s, else 503
  `Unhealthy`; nothing else, `no-store`, the database answer is reused for 2 s (`DatabaseHealthCache`). It is the only route outside
  `/api` apart from the UI fallback (`HealthEndpointTests`). A write to it is not mapped. `appsettings.json` sets
  `Microsoft.EntityFrameworkCore` to Warning (no SQL line per probe) and `Microsoft.Extensions.Diagnostics.HealthChecks` to None (an
  unreachable database would otherwise write an error per call into the event log; the check itself swallows every failure).
- **Instance proof of the desktop shell** (library, since `e34bc44`): anonymous `GET api/instance/ping?nonce=<64 hex>` answers an
  HMAC under a secret that is new at every start and lies in `<data root>/instance-secret` (current user only), written once the app
  listens; 404 from another computer, through a proxy and in the server mode. `Security:KeyRingPath` does not move it. A data folder
  that cannot be written fails the start. As the Windows service the file belongs to the virtual account: whether a shell of the signed-in
  user can read it is not checked.
- **`Ratio:DataRoot`:** folder below which Ratio keeps its local data; the key ring (`keyring`) and the file `instance-secret` (see above). Default
  `%LOCALAPPDATA%\CogiArt.Ratio`. `Security:KeyRingPath` still wins. Ratio writes nothing else there: no file log (the service logs to the
  Windows event log through `AddWindowsService`; `ratio-api.log` is only the start script's redirect), no uploads, and the library's
  setup code file is off in the local mode.
- **Key ring certificate:** `Security:KeyRingCertificatePath` (PKCS#12 with an RSA private key) and
  `Security:KeyRingCertificatePassword` → every new key is encrypted with the certificate (`ProtectKeysWithCertificate`, read back with
  it). A configured certificate that cannot be used stops the start (no silent fallback). Without it, DPAPI for the current user
  (development). Keys written earlier with DPAPI by another account cannot be read by the service: LLM provider keys, authenticator
  secrets and app tokens must then be entered again.
- **Secrets folder:** environment variable `RATIO_SECRETS_DIRECTORY` names a folder with one file per setting (file name = setting
  with `__`), as Atrium's `register-app --secrets-out` writes it. A file wins over appsettings, the environment and the command line; a
  trailing line break is removed; a named folder that does not exist stops the start. Files Ratio does not use (`Atrium__BackupKey`) are loaded and never
  read or logged; `Speech__LocalSttUrl` and `Speech__ApiKey` are read (the library never logs the key). The database name must still start with `ratio`.

What an installer must provide (target layout `C:\ProgramData\CogiArtRatio\{data,secrets,config}`):

| Setting | Where | Value / source | Without it |
| --- | --- | --- | --- |
| `RATIO_SECRETS_DIRECTORY` | service environment | `C:\ProgramData\CogiArtRatio\secrets` | no secrets folder |
| `ConnectionStrings__Default` | file in the secrets folder | Atrium `register-app --app ratio` (own role, database `ratio`) | start stops ("connection string is empty"; only the Development environment has a default) |
| `Ratio__DataRoot` | file in the secrets folder or service environment | `C:\ProgramData\CogiArtRatio\data` | service refuses to start |
| `Security__KeyRingCertificatePath` | file in the secrets folder or service environment | PFX in `C:\ProgramData\CogiArtRatio\config`, created by the setup (as Auditus' `AuditusInstallCommon.ps1`) | service refuses to start |
| `Security__KeyRingCertificatePassword` | file in the secrets folder only | written by the setup | certificate unusable, start stops |
| `Atrium__BackupKey` | file in the secrets folder | Atrium `register-app` | tolerated, unused today |
| `Memory__Embedding__ModelDirectory` | file in the secrets folder, service environment or `appsettings.json` | absolute folder with the embedding model (the installer must place it; none is built; not switched on for Windows PCs until the owner decides, see "Memory, meaning search") | memory searched by keywords only |
| `Speech__LocalSttUrl` | `appsettings.json` (default `http://127.0.0.1:5095/`), or a file in the secrets folder / service environment | address of Klacks.Stt on this PC (as for Dictor, Atrium `register-app` is meant to write it; not verified for Ratio); empty or missing: no local speech service, only cloud recognition models are offered and none is taken until the owner chooses one | no local recognition; the microphone says there is no local service and leads to the settings |
| `Speech__ApiKey` | file in the secrets folder only | bearer key of Klacks.Stt (the owner or Atrium `register-app --secrets-out`; not verified for Ratio); never in `appsettings.json`, never logged | Stt calls without a key (a keyed Stt refuses them; models cannot be installed) |
| `Urls` | `appsettings.json` | `http://127.0.0.1:5100` (the library refuses a non-loopback binding in the local mode) | same |

Musts for the setup (same as Dictor's security review of 2026-12-18):

- ACLs: `data`, `secrets`, `config` only for SYSTEM, Administrators and `NT SERVICE\CogiArtRatio` (no inherited `Users` rights from
  ProgramData), set before any secret or the PFX is written. The API does not check ACLs itself.
- The certificate password only as a file in the secrets folder, never in `appsettings.json` or the service environment (registry).
- Run the service under its virtual account `NT SERVICE\CogiArtRatio`, never LocalSystem.
- Local mode has no setup code: whoever opens `http://127.0.0.1:5100` first after the install sets the owner password. The setup should
  open the page for the installing user right away.
- The owner command line (`--reset-owner`) against an installed instance runs from an elevated console with the same environment
  (`RATIO_SECRETS_DIRECTORY`; the certificate is then read from it) and while the service is stopped.
- Never set `ASPNETCORE_ENVIRONMENT`/`DOTNET_ENVIRONMENT` to `Development` for the service, and do not ship
  `appsettings.Development.json` (it holds the developer's superuser connection to `localhost:5434`).
- Set `RATIO_SECRETS_DIRECTORY` only in the service's own environment, never machine-wide (it would override every console start and
  test run on the machine).
- Write the secret files without trailing spaces (PowerShell `[IO.File]::WriteAllText`, not cmd `echo`): only line breaks are trimmed,
  a trailing space in the password makes the certificate unusable (the start stops).
- The PFX and its password file belong into the backup together with the database: without that exact certificate every stored secret
  (LLM provider keys, authenticator secret, app tokens) is unreadable. Give the certificate a long lifetime (expiry is not checked);
  when it is replaced, the old one must stay readable, or those secrets must be entered again.
- `Ui:RootPath` must never point at `C:\ProgramData\CogiArtRatio` or a folder above `data`, `secrets` or `config`
  (`UiRootSafety` only refuses folders with `appsettings*.json` or the application folder); leave it unset (`wwwroot`).
- After the install the setup opens `http://127.0.0.1:5100` for the installing user and reports "done" only once the owner is set up
  (`GET /api/session` no longer answers `SetupRequired`); `/health` says nothing about the owner.
- Register the event log source before the first start (as administrator, e.g. `New-EventLog -LogName Application -Source
  CogiArt.Ratio.Api`; `AddWindowsService` uses the application name as the source): the virtual account cannot create it itself, so
  the service's warnings and errors may otherwise not reach the event log (not verified on a real service yet).
- Not handled by the API: UNC paths count as absolute.

## Memory, meaning search (vector memory design, package 3)

- Vectors live in `memory_embeddings` (`vector(384)`), in a second context (`VectorDbContext`, `Infrastructure/Persistence/Migrations/Vectors`,
  history `__ef_vector_migrations_history`). The main context never needs pgvector.
- **Only the installation enables the extension `vector`, as database administrator.** At start, after the main migration
  (`VectorDatabaseStart`): enabled → vector migration; else Ratio starts as before, logs which cause applies (not on the server, or not
  enabled for Ratio's database) with the setup step, and `GET api/memory/vectors` (owner route) answers the state. A failed vector
  migration never stops the start. After the setup Ratio is restarted once.
- **Embedding model** (2026-12-28): `OnnxEmbeddingModel` (ONNX Runtime and Tokenizers.DotNet, `EmbeddingModelPins`) when
  `Memory:Embedding:ModelDirectory` names an absolute folder with `onnx/model.onnx` and `tokenizer.json` of the pinned SHA-256, else
  `NoEmbeddingModel` or an unavailable model: the meaning search answers no hit and the start never fails. Model
  `granite-embedding-97m-multilingual-r2` (Apache-2.0; running on the server since 2026-12-29), 384 values, first token, normalised, no prefix, at most 512 tokens (start and
  end token kept; a too long question keeps its end, a stored entry its start, `EmbeddingCut`), 2 threads, one computation at a time,
  loaded at first use, released after 10 idle minutes (never during a computation; a caller that gives up does not stop the load, so
  the first question after a pause goes by keywords alone when loading passes the 2 s; in CI it took 1.03 s). The model id names revision and token limit, so vectors of another
  one are computed again. After a release on Linux the freed memory is given back (`NativeHeap`, else it grew with each load: 404 to
  917 MB after release over six rounds in CI). A failed load or check makes it unavailable until the restart, logged once.
- **Model files:** hashed at start. Before every load a file is hashed again only if its size or last-write time differ from the
  last successful check (`EmbeddingModelFiles`): hashing the 390 MB file took about 0.53 s on the ARM64 PC beside 1.7 s for load and
  first question, more than the 2 s of a search together. That catches a replaced, truncated or rewritten file, not a change that
  keeps or restores both values, nor one between check and opening. **Ratio never downloads the model**
  (`deploy/fetch-embedding-model.sh`, build or administrator only). The package Tokenizers.DotNet contains a download helper
  (`HuggingFace.GetFileFromHub`) that no source file may name (`OutboundHttpGuardTests`).
- **Telemetry of ONNX Runtime** (1.31.0): the Linux libraries read `ORT_DISABLE_TELEMETRY` (set in `deploy/ratio.env.example` and
  again in the process before the runtime starts, `OnnxRuntimeTelemetry`), so there it is off as ONNX Runtime documents it. The
  Windows libraries (`win-x64`, `win-arm64`) do not contain that name and import the Windows event tracing functions: on Windows the
  variable does nothing, and the runtime writes events (hardware facts such as CPU model, core count, memory; no text of the owner)
  to Windows event tracing under the Microsoft telemetry option. Whether Windows uploads them is not proven. The session also calls
  ONNX Runtime's `DisableTelemetryEvents`; what that stops on Windows is not verified. **So nothing switches the model on by itself on
  Windows** (the start script does not; a developer may set the folder by hand), and switching it on for Windows PCs is an owner
  decision that has not been taken.
- `IEmbeddingModel` asks for a question and for a stored entry separately (some models need two prefixes); its cancellation ends only
  the caller's wait, which is why the meaning search passes none and leaves its gate when the computation has ended. Tests with the
  model need `RATIO_EMBEDDING_MODEL_DIR`, else they are ignored; the Linux job of CI fails unless every one of them ran and passed
  (`.github/require-all-passed.sh`).
- **Measured** on the invented set outside the repository (`RATIO_MEASURE_SET`, Windows ARM64): the right entry first/in 3/in 6 of the
  anchored kinds 114/125/128 of 132. Similarities of right and foreign questions overlap, so the selection has no similarity
  cut-off. The harness (`Memory/Measure`) now reports places 1, 5 and the offer's size; it measures one search per question, not
  the two of a follow-up.
- The background job (`MemoryEmbeddingWorker`) fills missing vectors of active items and repeats after a failure. A vector of another
  model or another text counts as missing; only vectors of the present model are compared. Items that failed in this process wait
  behind all others (`MemoryEmbeddingFailures`), so they never block the rest. A trigger on `memory_items` takes the
  vector away when an item stops being active or its text changes; it does nothing when the vector table is missing, so writing a
  memory never fails for that.
- A recorded vector migration whose table or vector column is gone gives the state `TableMissing`, not `Ready`; the log names the
  repair (drop what is left and the vector history table, restart).
- **Selection from keywords and meaning (since 2026-12-28 an offer):** when not everything is sent (`MemorySendAll`), the run takes
  all keyword matches (`MemorySelection`) and two meaning searches (`MemoryMeaningRecall`), and `MemorySelectionMerge` offers at most
  10 projects and decisions by meaning, without a similarity threshold (`MemoryMeaningLimits`): 7 places from the newest message
  alone, up to 3 from the newest with the previous one in front, the rest again from the first search. Besides them come at most 3
  keyword hits outside the offer; the block holds 7,306 characters (`OfferBlockMaxChars`). Items of pasted origin are never offered,
  they come by keyword only. Without a hit, or while more than 10 items that could be offered have no vector, the first 6 keyword
  matches are taken. Preferences and rules stay always on. Both questions (`MemoryMeaningQuery`) hold only the owner's speech, at most
  2,000 characters each. The searches run one after the other under one limit of 2 s of search time: a failed first one means keywords only, a
  failed second one the first alone (at most one question is embedded at a time, `MemoryQueryGate`; a computation that is given up
  keeps the gate until it has ended). Each started search writes one log line with its duration, its hit count and the time since
  the first began (for the second one this includes a call for a search sentence), and every load of the model its duration: numbers and exception types only. `byMeaning` marks an item that
  was only offered; the run view lists it apart from the used ones. The memory pass keeps the keyword selection only. The numbers in
  the owner's texts are held against the constants by `MemoryOfferTextNumbersTests`. Guards: `MemorySelectionGuardTests`.
- **Search sentence for a follow-up** (`MemorySearchSentence`, 2026-12-29): the run's own model turns the owner's last 3 messages
  into one sentence, which takes the place of the second question ("previous message in front"); the first question and the merge are
  unchanged. Called only when the merge takes the hits of the first search (`MemorySelectionMerge.UsesMeaning`: an item that can be
  offered was hit and at most 10 of those lack a hit), with more than 20 active items and more than 10 that could be offered, and
  only when the newest message and an earlier one of those 3 are speech in every part (else the message stays out whole). An earlier message
  whose run ended without a text of the model stays out too, because a model may never have had it.
  After a change of the model, the new one can get a message for the first time this way (when going on from an older run or when the history was cut). Thinking is switched off where the library's
  provider supports it (Qwen addresses, DeepSeek, most Gemini models; elsewhere the 2 s and the pause are the net), temperature 0.2, 200 output tokens, no tools or history, its own limit of 2 s that cancels the call and does not count as
  search time. Failed, too slow or unusable (not one line, truncated, longer than a question): the search asks as before. After 3
  calls in a row without a sentence (any of these; a made sentence ends the row, a cancelled run counts as nothing) a model id gets
  no call for 10 minutes (process memory). The sentence is only a search text: never stored,
  logged (duration and outcome only), shown or given to the answer; the run view says `searchSentenceUsed`, true when the search with the sentence hit an item that can be offered. Its tokens do not count
  toward the run's token budget. **Known limit:** a usable-looking but useless single line ("I have no information on that") counts
  as made and can fill up to 3 of the 10 places; it cannot be recognised without language rules. **Measured** with one model with thinking off, the 2 s from a PC and not from the server. The
  prompt was measured with the word list; the built version without it has not been measured again.
- **Last use:** every item that goes into a run's prompt, except facts and items only sent along or offered, gets `last_used_utc`
  and `use_count` (`IMemoryUse`), without changing `changed_utc`; nothing reads them yet (design 9c, package 4d).
- Tests that need pgvector are skipped where the PostgreSQL server lacks it; they run in the Linux job of CI (PostgreSQL 19 image).
- Servers get pgvector through `deploy/app.conf` (`DB_EXTENSIONS=vector`, `APT_PACKAGES` with `postgresql-19-pgvector`,
  `ServerVectorsGuardTests`); rehearsal `deploy/test/vectors.sh`, which ends with `deploy/test/model.sh`: the installed Ratio with
  the real model and 500 invented entries, a search by meaning, the time of the two searches of a follow-up question warm and after
  the idle release (ten and a half minutes of waiting), the unit's memory (log lines `MEASURE:`) and, as an observation only,
  what a lower limit does. The server rehearsals run on PostgreSQL 19
  (`deploy/test/postgresql19.sh`).
- Before pgvector is enabled on a Windows PC, its restore must handle the extension (design 8.3, not done).

## Orchestration (S2, S2b)

- Runs work in the background. `POST api/runs` (`{segments, continueRunId?}`, see "Memory, stage 1") answers at once with the run's view (status `Working`);
  `OrchestrationRunner` (singleton, hosted service) works the run with `OrchestrationRunLoop` in a service scope of its own (own database context, library run
  handle via `FindRun`), never in the request. The UI polls `GET api/runs/{runId}?after=n` every second while the run works (`messages`
  from the cursor `n` on, `messageCount` is the next cursor, plus status and waiting calls). `POST api/runs/{runId}/cancel` is the
  owner's cancel: a waiting run stops at once, a working run stops at its next step. A confirmed write in flight runs under the run's
  cancellation (never the request's abort), so the owner's cancel aborts it too: before its request left Ratio it did not run and its
  confirmation is used up (call notice `NewConfirmationNeeded`), after that its outcome is unknown (`OutcomeUnknown`). Shutdown cancels
  and awaits every run. Answered and Stopped are final.
- **One open run per owner** (lead decision 2026-12-22): `POST api/runs` is refused while a run of the owner waits for a confirmation
  card: `409` with problem code `ConfirmationWaiting` and `waitingRunId` (nothing else of that run). A working run still answers the plain
  busy `409`. The check (`OrchestrationRunStore.WaitingRunId`) runs under the owner's work gate, and a run turns to waiting only inside work
  that holds that gate, so there is no window and two concurrent requests never both get through. Released by the owner's decision,
  cancel, "New conversation", or an **expired card**: a waiting run whose cards all ran out (the library's `PendingConfirmationMinutes`,
  default 10) is stopped with `RunExpired` and a `NewConfirmationNeeded` notice per card on the next access of the run store (the
  library only drops the pending call lazily, so Ratio compares `ExpiresUtc` itself); deciding on it afterwards answers `404`.
  Tests: `ConfirmationLockApiTests` (expiry is proven with an injected past `ExpiresUtc` only).
- **Current conversation** (the conversation survives a page reload and a hidden window, nothing is stored in the database):
  `GET api/runs/current` answers `{runIds}`, oldest first, at most 20 (`OrchestrationRunStore.MaxCurrentRuns`; unfinished runs are kept
  first, then the newest): the conversation of the newest run (a run that works or waits is always the newest); `204` when
  there is none or the owner closed it. Same owner scope, cookie, recovery-session and `no-store` rules as `GET api/runs/{runId}`.
  `POST api/runs/current/close` `{runIds}` (guard header, unrestricted session) is "New conversation": each named run's conversation is
  closed up to that run, a named waiting run is cancelled (nothing runs), an unnamed unfinished run stays reachable, newer runs and other conversations stay. It holds the owner's
  work gate, so it answers `409` while any run of the owner works; `404` when none of the named runs is known. `RunView.sequence`
  orders the runs. **Everything here is in memory: a restart of the Ratio process loses all runs, cards and closes.** An expired
  conversation (`IConversationRetention`) is hidden, so a window parked longer comes back without it.
- UI: the main page (when the shell says so, input `restores`), `/panel` and hosted `/bar` read current at start and when the document
  becomes visible; the composer is never touched. A page only adds missing runs (in sequence order) and never drops a run that works or
  waits; finished runs of another conversation leave it. Decision traces and lapse notices are not on the server, so a reload loses them.
  `/bar` takes only the run to continue from it (plain browser `/bar` unchanged). At start a run of the address
  (`?order=`) wins over another current conversation, and a later read never drops it.
  A shown waiting run is read again `CARD_EXPIRY_REREAD_DELAY_MS` after its last card ran out, so the main page composer unlocks.
  Cancel takes the newest run shown as open (an older one is stale).
  Allow and Decline are blocked while a restore reads and for `CARD_HOLD_MS` after **every** card that newly appears (first read,
  the owner's own request, a poll, a decision, a restore) or anything that moved a shown one (`card-positions.helper`); no path
  shows a card with live buttons at once. The log (`ratio-conversation-log`) brings a waiting card into view when it appears, when
  something put above it pushes it away while the owner follows the end, and when the log comes into sight (it was hidden or had no
  size, or the window becomes visible again); each of these, a programmatic scroll and a new width or height of the log hold the buttons again. The
  owner's own scroll does not. Card moves do not hold the memory cards.
  **Opening hold** (`OpeningHoldService`): every opening of a conversation from the list or the bell, also of the one already shown,
  blocks for `CARD_HOLD_MS` New conversation, the hosted Cancel, Allow and Decline and the memory cards' Keep, Reject, Undo and
  Withdraw, so the second click of a double-click hits nothing. While a card waits, New conversation (main page and `/panel`) asks
  first (`NewConversationQuestionService`, the library's confirm dialog).
  In specs `whenStable()` also waits for the hold's timer: check a held button after plain macrotasks and `detectChanges()`.
  A held key never presses anything: CogiArt.Common's `kcRefuseHeldKey` stands on the button rows of the confirmation card (Allow,
  Decline) and of the memory cards (all buttons, Delete included) and on the request composer: a repeating Enter does nothing there, and
  a Space release presses a button only when that Space went down on it. The directive leaves a textarea its line breaks, so the
  memory text editors keep Ratio's `refuseHeldEnter`. Proven by specs; in headless Edge only on Allow: auto-repeat Enter and auto-repeat
  Space with its release sent no request, a fresh Enter and a fresh Space sent one. The memory card buttons are proven in jsdom only.
  "New conversation" on an empty page first shows the current conversation. The panel does not offer it while a run is being read,
  never names a run whose read failed, and takes the current conversation when the run of the address is gone.
- The confirmation route confirms inside its request (hard rule 2, the guard pins that file), then hands the library's result to
  `ContinueDecision`, which continues the run in the background and answers at once.
- **Restricted session (opened with a recovery code) at a card (2026-12-24): it may decline, never allow.** The confirmation route lets it
  in; anything but exactly `Decline` is refused before the decision begins (`403` with the library's `X-Kc-Restricted`, no body), so the
  card keeps waiting for a normal session. Its decline **ends the run at once** (`EndDecisionAsync`: `Stopped`, `Cancelled`, further
  cards of the run dropped): no background work, no model or tool call, no memory part in the answer. In a normal session a decline still
  goes back to the model. Start, cancel, "New conversation" and the memory stay closed to a restricted session. The card
  (`ratio-conversation-log`, the only one: main page, past conversation and `/panel`) then has no Allow and says so
  (`ratio.confirm.restricted`), read from the library's `KcSessionRestrictionService`; a change of the restriction holds the buttons.
  Tests: `RestrictedSessionDecisionApiTests`, `conversation-log.restricted-session.spec.ts`.
- **Readiness (2026-12-23):** `GET api/readiness` answers the same notices as a run (`ConnectionNotices`, plus `NoModel`) from the
  stored connection state, without calling another app or a model. The shell reads it when the main page shows, becomes visible or a
  run ends, so a new owner sees what is missing before the first request; while a run works or waits the run's own notices show.
  The start redirect to an unfinished conversation is decided by the first answer of the list; a failed first read opens
  `?conversation=current` and stays there. A past conversation says "gone" only on `404` or when the list no longer names it, else it
  offers to read again. `ConversationsStore` is emptied when the session ends (`SessionRouteService`).
  An app that did not answer the last check is `NotReachable` (not `NeedsAttention`).
- Dictor, Auditus and Visus count as connected only by the MCP server name of a connection in the library's connection list (accepted name,
  before the first acceptance the name seen): `cogiart-dictor`, `cogiart-auditus` and `cogiart-visus` (`RatioKnownApps`, read from the apps'
  `McpDefaults.ServerName`). Key and display name never count.
- **Weather** (2026-12-27): a Visus connection offers `get_weather`, which takes no input, so the library runs it without a click also after
  foreign text. It answers for the place chosen in Visus, else for the home town of «About me» (`placeFrom: aboutMe`, without the name); Ratio names
  the place in its answer and asks in the conversation when the town is missing or stands for several places (`reason`).
  `OrchestrationTexts.WeatherInstruction` is in the prompt only while the tool is offered. An answer with
  `status: "ready"` gets the line `WeatherLooked`, whose sentence names the source MeteoSwiss (required by its licence, so never left to
  the model); every other status is an ordinary `Looked`. Visus is never declared `StaysInside`.
  Without the tool the role text says that Ratio knows no forecast. A missing Visus gives no `NotConnected` notice: it is connected with
  `ratio-connect visus` on the server, not in the settings.
- Dictor jobs: when `create_draft`, `revise_draft` or `get_writing_result` of a Dictor connection a setup made answers `{"status": "working",
  "jobId": ...}`, the loop itself calls that connection's `get_writing_result` with `{jobId}` (built by Ratio; only a GUID is taken from
  the result) until the job ended, without asking the model; only the final result goes through `ToolResultForModel` to the model. Only
  when `get_writing_result` is offered as Allowed and read-only: the setup (`ratio-connect`) sets it so after the owner's yes
  (`DictorConnection.ReadingTools`; the question in `deploy/app.conf` belongs to that list, guard `ConnectQuestionTests`).
- The model (task `orchestration`) gets only the catalogue's accepted tools (`<key>__<tool>`), Ratio's system prompt (role, hard
  rules, untrusted data, state of the connections) and the tool results as the next user message (the library's provider clients have
  no tool role).
- **The day** (`PromptDay`, `OrchestrationTexts.TodayLine`): the last line of the system prompt (after a heard message only `HeardAnswerInstruction` follows), with or without connections, names
  weekday, date and time zone of the run's start (the owner's newest message; exact to the day, no clock time). It says that earlier
  messages can be older, that "tomorrow" in pasted text or tool results is not counted from today unless a date stands with it (the weather gives one), and that the zone is the machine's,
  not a place the owner is in. The zone is `TimeProvider.LocalTimeZone`, that of the computer Ratio runs on, not of the owner's browser.
  It is written as an IANA id where the platform gives one; from a Windows zone that is the representative city (a Swiss PC on
  "W. Europe Standard Time" reads `Europe/Berlin`). A server uses its system zone unless `TZ` is set; one of the two has to be the
  owner's, else the day is wrong around midnight. A card decided after midnight keeps the prompt of the run's start. The memory pass, the search
  sentence and every other model call do not get the date. Tests: `PromptDayTests`.
- Outcome unknown (library `McpClientCallOutcome.OutcomeUnknown`, README section 13 of CogiArt.Common at `46753af`): a write that left
  Ratio and then broke off without a refusal (stall, 500, an answer too large, a JSON-RPC error other than the refusal codes
  -32600/-32601/-32602/-32020/-32022, or the owner's cancel after it went out) may have run. The model gets only the library's fixed
  notice (`ToolResultForModel.OutcomeUnknown`, `McpClientOutcomeUnknownTexts`: do not retry, the owner checks in the app), never the
  app's body; the run goes on. The run keeps a call notice for the owner (`RunView.callNotices`, recorded in `ContinueDecision` before
  the run continues, so a cancel or stop never hides it; `CallNotices`): `OutcomeUnknown` (i18n `ratio.call.outcome-unknown`: may
  have been carried out, check in the app), `NewConfirmationNeeded` (cancelled before it left Ratio or expired: did not run, the
  confirmation is used up, a new request is needed), `Refused` (any other end the library gives a write that did not run: refused or
  not reached; an outcome this version does not know counts as unknown), `RepeatedWriteRefused` (the library refuses the same write with
  the same arguments again in the run). A Dictor writing job (`create_draft`, `revise_draft`) that answered "working" and still runs
  when the owner cancels or the working time ends during the loop's job wait also gets `OutcomeUnknown` (`NoteInterruptedWriteJob`):
  Dictor finishes the job anyway (seen in the end-to-end test), and the model never got its result. A job wait the model asked for
  itself (`get_writing_result`) gets none. Not covered yet: a write result that no model round receives because of a cancel
  (a finished write, or one still working at the wait cap, cancelled before the model's next round) leaves no notice. A later card of the same tool in that run carries `earlierCallMayHaveRun` and warns the owner.
  The UI shows the notices as cards without any button: Ratio never offers a retry. Cancel stays usable while a confirmed call runs;
  when a decision request fails, the UI reads the run again.
- **Lines about calls** (2026-12-23, `RunView.calls`, `CallLines`): every call without a call notice that the owner should know of
  gets one quiet line in the conversation, below the message it came after: a successful read ("Looked in {app}"; repeated reads of
  one app at one place are one line), every failed call (no answer, no access, error answer, not asked, withheld, still working, a
  tool no app offers, a failed write; also a confirmed write that answered with an error), a list some entries of which are
  withheld (`PartlyWithheld`), never after a successful write. The line
  carries the kind, the app name as the owner named it and the position only, never text of the model or of a tool result; the UI
  owns the sentence (`ratio.call-line.*`) and leaves out a kind it does not know. The loop's own job waits get a line only when they fail. Lines stand above a run's cards,
  so they count in `card-positions.helper` (a new one holds the buttons).
- **Foreign content and connections that can pass things on** (CogiArt.Common 57077e4, 2026-12-24): `StartAsync` passes the real
  value to `BeginRun` (marked conversation, or a segment that is neither the owner's speech nor heard text); the loop calls `MarkForeignContent` for a
  remembered item of pasted origin. No call passes a fixed false (`ForeignContentOutwardApiTests`), with one exception:
  the list "Still open" asks Dictor for its orders in a run of its own, outside any conversation, with one call and constants only. The card names the reason
  (`PendingConfirmationView.Reason`). The loop's job questions go through `PollJobAsync` (no click); a job is finished only when the
  answer says so. Job ends (`DictorJobStatus.Read`): done; done but cut (Dictor's server cuts at 60 000, Ratio takes up to
  64 000): read it in Dictor, nothing of it reaches the model; `noModel`, `modelFailed`, `roundConflict`, `notFound`, `orderReleased`, `foreignOrder`, `insertedValues`, `emptyText`:
  not done, nothing stored (Dictor `docs/api.md` promises it);
  everything else (`failed`, `unknownJob`, `tokenRevoked`, unreadable): unknown, look it up in Dictor. A question that times out,
  is busy or does not reach Dictor is asked again up to the wait cap. A card of a reading tool says so and does not count as
  "asked to write". **Residual risk:** tool descriptions of connected apps reach the model unmarked and do not set the flag.
- **Note about a draft in Dictor** (2026-12-24, `RunView.drafts`): after a confirmed `create_draft` of a Dictor connection (the
  library never allows a writing tool without a click) the run's final result, also the one of the loop's job wait, is read by
  `DictorDraftAnswer`: only `data.turn.orderId` of an Ok, uncut answer with `status: "done"`, a canonical lower-case GUID, with a
  draft and no question (`Ready`) or a question and no draft (`AskedBack`: a text about that call, no link). Whether the job is done is
  read by `DictorJobStatus.Read`, the one reading of Dictor's answers (every parse and read of an answer goes through
  `DictorJobStatus.Safely`); a job with an unknown end gets none. When the Ok result of the confirmed call still says "working" (result
  tool not available, `PollNotAllowed`, wait cap) or is a cut "done" one, and no job notice is given, the note is `LookInDictor`
  (only the sentence `ratio.draft.look-in-dictor`, no address; it claims nothing about whether a draft exists yet). Recognition is the one above: the MCP
  server name the server reports and the owner accepted, nothing stronger. The address is the origin of the owner's stored
  connection (so the owner sees where the link leads, host and port stand on it), taken only when that is an http(s) URL with exactly `/mcp` (else the note is `LookInDictor`; `DictorWebBase`, new with this feature; Dictor serves web
  app and MCP from one origin, order page `/orders/{id}`, read in `CogiArt.Dictor` `d28a0a3`), never from the result. Every view gives the link only while that connection is
  still stored, accepted and at the same address, else the note becomes `LookInDictor` (`DraftNotes`; an open window keeps what it
  last read). UI: for a finished draft (`Ready`) exactly one display below the run's cards (counted by
  `card-positions.helper` for later runs' cards), never nothing:
  inside the client shell, in the main window (current and earlier conversations) and in `/panel`, in the local and the server mode, the button "Entwurf in Dictor öffnen", which switches to Dictor and
  shows the order (`KcItemJumpService.jump` with the role `write` and only the order id taken from the checked address; no
  `window.open`, no link) when the shell offers that (`offered()`); else, and after a jump that answered false, the sentence
  `ratio.draft.look-in-dictor`. **Inside the page that shows several apps** (Ratio mounted there, not in the client shell, not in its
  chat window) the same button moves that page to `/dictor/orders/<id>` (`FrameItemJumpService`: `history.pushState` and a
  `popstate`, nothing is loaded anew), in the local and the server mode, with nothing but the checked order id from the address.
  While another app of that page holds unsaved input it stays and says so (`ratio.draft.not-opened-unsaved`). Its chat window asks
  the main window instead (`chat.open('order', id)`; CogiArt.Home has to know the page, an older one ignores it). A note is written
  only for a Dictor connection a setup made (`MadeOwn`), never for one typed in by hand, whatever it calls itself. In a browser the link (new tab, `noopener noreferrer`, address checked again) only when the session
  state positively says local mode (`serverMode === false`) **and** the host of the address is exactly `127.0.0.1`, `localhost` or
  `[::1]` (not for the jump); else the sentence, also while the mode is unknown. **If a link ever returns in the server mode
  browser, it needs the check again: https and a host in `McpClient.AllowedHttpsHosts`** (a loopback address would there be the
  owner's own PC). A change of the display (session state arriving, refused jump) holds the card buttons. `AskedBack`
  carries the same address and offers the same ways ("Rückfrage in Dictor beantworten"); the question itself is never shown, and
  without a way or an address its sentence stands. A button or link stands below a heading that says what happened. `offered()` is a plain read of the shell's marker, not a signal, so it is read once when the log is created. A refusal the shell reports later
  is said by CogiArt.Common as the toast `frame.item-jump-failed` (Ratio's `RatioNotifier`); the button stays. **In `/panel`** the
  library's `offered()` asks for the marker property `openItemFromPanel` (`openItem` alone gives the sentence there, so an older shell
  stays with it). The panel has no toast and no `kc-panel-frame`: it shows `KcShellNoticeService.text` itself as an alert with a
  dismiss button (closing the panel and "New conversation" drop it too), and the alert's appearing and going hold the card buttons.
  The library sends `listen` from the panel at a jump and never an appearance. Ratio does not use `/panel/__open`. The jump was not
  tried in Ianus.
  Limits: a cut done answer is told by the job notice `DoneReadInApp` where the loop may ask Dictor's result tool, else by
  `LookInDictor`; a question back inside a cut answer cannot be told apart and gets the same; `revise_draft` is noted like
  `create_draft` (its answer was not tried against a real Dictor); a job the model asks about itself later adds no note, unless the answer was withheld from the model (hard rule 3): then all three job tools give it, without a readable order as `LookInDictor`; the link is offered only for a loopback address and works only if that Dictor serves its web app itself
  (not a development server on another port). Never tried against a real Dictor or in a real browser.
- **Read note of Auditus** (`RunView.readNotes`): after a successful `get_note` of the owner's Auditus (made by a setup, as for names) the
  run gets the way to that note and nothing else of it: the sentence `ratio.note.title` with a button or link (several notes: once
  `ratio.note.title-many`, which names no number because only the first three are kept, then buttons or links numbered in the order Ratio read them). The id is only the `id` of
  an Ok, uncut answer that is no error, canonical lower-case (`AuditusNoteAnswer`), never the model's argument; a list or search gives
  none. Each note once, at most `AuditusWeb.NoteLinksPerRun` (3) per run. The address is `<web base>/notes/<id>` of the stored
  connection (`AppWebBase`, as for Dictor); a view drops it when the connection no longer holds (`DraftNotes`). It is stored beside the
  draft notes in `readNotes`, so an older release loads the conversation and leaves it out (a new kind inside `drafts` would not load).
  UI: button inside the client shell (`KcItemJumpService`, role `listen`) and inside the page with several apps (`/auditus/notes/<id>`,
  `FrameItemJumpService`), a link in a plain browser in the local mode to a loopback Auditus, else nothing. A chat window of the page with several apps asks for it with
  `chat.open('note', id)`, which needs a Home that knows `note`: an older Home ignores it in the browser and opens Ratio's settings in
  the desktop client's chat window (the frame gives no way to ask what it knows). An older Auditus or page shows Auditus' start page.
- Caps (section `Orchestration`, `RatioOrchestrationOptions`):

  | Cap | Default | Range | Counts |
  | --- | --- | --- | --- |
  | `MaxToolCallsPerRun` | 10 | 1-50 | the model's tool calls (job waits do not count) |
  | `MaxRounds` | 6 | 1-20 | model rounds, no tools on the last (job waits do not count) |
  | `MaxJobWaitCalls` | 30 | 0-50 | the loop's waits on Dictor jobs; at the cap the model gets the "working" result with its job id |
  | `JobWaitPauseMilliseconds` | 1000 | 0-60000 | pause before each job wait (Dictor itself waits up to its `Mcp:Limits:JobWaitMilliseconds`, 15 s since Dictor `16ef542`, earlier 25 s) |
  | `MaxRunSeconds` | 600 | 1-1800 | working time incl. job waits; the owner's time to decide does not count |
  | `MaxRunTokens` | 80000 | | reported or estimated at 4 characters a token; a request that would pass it is not sent. The conversation carried into a run (`HistoryTrim`) keeps the newest exchange whole and older ones without framed results, keeping Ratio's own lines and order or job ids, newest first, within `MaxHistoryMessages` (60) and min(12,000, a third of this cap) tokens; if still too large, the newest tool results are shortened to one common length inside their frame. A run missing exchanges or results says so in its system prompt |

  The library's own call budget of a run (`McpClient.MaxToolCallsPerRun`) is set to 100 (`LibraryCallsPerRun`), so real calls and job
  waits at their maximum still fit. One working run per owner (a gate; entering waits up to 1 s for a run that just published its end).
- **Conversation skills (`Orchestration:ConversationSkills`, default off):** five German texts (`Orchestration/Skills/*.md`, embedded word
  for word) and the state the program knows (`ConversationSkills`, `ConversationSkillsTexts`) stand after the foreign-text instruction
  and before the memory blocks, under a heading that lets the rules above win. A run gets them only when the switch is on, the owner's
  stored UI language is `de` (none stored: no skills; Ratio has no installation language) and nothing foreign is in the conversation
  (pasted text, an earlier tool call, a remembered item of pasted origin). Foreign text that arrives during a run stays beside the
  skills until that run ends; every later run of the conversation goes without them. "Kennenlernen offen" turns to `nein` once a stored
  message of Ratio in the conversation holds a mark of the offer (`OfferMarks`), however short the carried history is.
  `Orchestration:EmergencyNumbers` (default empty: line left out) is the text of the line "Notruf". The skills are text for the
  model, no limit is enforced by them. Change storing, remembering or deleting, and the state lines must follow. The line that what is saved on the card «Über mich»
  stays until deleted there is said only while Ratio is paired with the house. Tests:
  `ConversationSkillsTests`, `ConversationSkillsApiTests`.
- Runs live in memory (`OrchestrationRunStore`) and are stored with their conversation (`ConversationArchive`): a restart brings them back,
  an unfinished one as interrupted; the library's own runs and waiting cards are lost. How long a conversation lives comes from the library's `IConversationRetention` (the owner's
  setting in the house): reads only hide an expired one, the deletion run alone removes it, stored and held, by a cutoff asked fresh; while
  the time is not known nothing is hidden or deleted. A working or waiting run is never removed for its age. Logs
  carry run ids, counts and outcomes only; the library audits every tool call, job waits included. Ratio also keeps its own content-free
  record of the model's tool calls (see "Record of actions").

- **Check of foreign text (2026-12-23): an instruction to the model, nothing more.** `OrchestrationTexts.ForeignTextInstruction` stands in every
  system prompt after the hard rules and before the memory blocks (always, because tool results arrive later in the run). It asks the
  model to compare pasted text, the framed data of tool results and memory items of pasted origin with the owner's words before it uses them, to ask on a
  contradiction, and not to follow requests inside such text. No code enforces it, no tool is gated by it and no card changes; a model
  may ignore it. The owner's click gates writes only; reads the owner has allowed and the chat answer have no click. It is deliberately not one of the numbered hard rules. Items of pasted origin are
  marked in both memory blocks (also a hint only). Deterministic tests
  (`ForeignTextRuleTests`) cover its place and the markers it names. Behaviour cases: one JSON file per language in
  `Orchestration/ForeignText/Cases` (invented examples), measured only with the `RATIO_GOLDEN_*` variables
  (`ForeignTextGoldenModelTests`); **never run against a real model so far**. The code comparison of foreign text in the vector memory design (section 5) is a different
  thing and is not built.
- **A marked entry of a draft list is withheld alone** (hard rule 3, `DraftListSplit`). The outcome stays `Ok`, so the list counts as
  foreign text (`ForeignSources`), and the owner gets the line `PartlyWithheld` (entries are missing; no number, no order id). A
  wholly withheld list keeps the line `Withheld`.
  The entry shape was read from the writing app's source, not captured from a running app.

## Sign-in at the house (AppLink, linked side; 2026-12-24)

- Owner direction: one setup and one password for all apps. Two things together hand the sign-in to the house: the setting
  `Auth:SignInAtHouse` (default off, because Ratio also runs alone; `Auth__SignInAtHouse` in the env file, `HOUSE_SIGN_IN_SETTING` in
  `deploy/app.conf`) and the pairing by root (`--link-to-house`, in one line with the house's `--pair-offer`). With the setting on the
  pairing marks the owner row (`owner_account.sign_in_at_house`); without it the pairing connects only, and Ratio keeps its own password.
  The setting alone closes Ratio until it is paired. `ratio-way-back` leads out again. An update changes nothing by itself. From then on `GET api/session` says `signInAtHouse: true`: no password, no setup.
- Routes (anonymous, the request guard covers the writes): `api/app-link/sign-in/start`, `/finish`, `/source`, `/once`, and `/fresh/start` and `/apps` (the other apps for the switcher in the frame), which ask for the session themselves and answer 401 without one. The library's
  emergency link (`/once`) has no page here yet.
- **Return address** (`RatioReturnOrigin`): on this computer the bound loopback address (`http://127.0.0.1:5100` as shipped), because the
  session cookie belongs to one host name; the button leads a browser on `localhost` there first. On a server the public origin.
- UI: `/from-house` is the first route, without a guard and not lazy, because the answer stands in its fragment. `SessionRouteService`
  never leaves it, `safeReturnUrl` never leads to it. The sign-in page shows the library's card with the button; inside a client shell
  that passes the sign-in on, `kc-linked-sign-in` asks first, only at the house. The profile keeps only the sign-in log.
- Whatever needs a fresh sign-in (AI providers, the link to the source, connected apps) opens for 15 minutes with a proof at the house
  (`api/app-link/sign-in/fresh/start` and `/finish`, the library's). Before each such step Ratio asks the house about the session: without a
  proof 403 with `X-Kc-Fresh-Sign-In: required`, without an answer of the house `house-unreachable`. Password, authenticator and recovery
  codes belong to the house and stay `not-from-here`. An own sensitive route takes the library's `ProvenAtHouse()`; there is none yet.
- What the owner is told about the security of Ratio (connected to the house by root, the address of an AI provider changed) is kept by the
  library (`OwnerNotices`, table `owner_notice`) until seen and stands above every page of the shell; a recovery session reads it only.
- Tests: `OwnerNoticesApiTests`, `SignInLinkedApiTests`, `SignInAtHouseSettingTests`, `RatioReturnOriginTests`, `ReleaseCommandsGuardTests`, `app.routes.spec.ts`, `login-page.component.spec.ts`.

## AI providers from Auditus (AppLink, linked side; 2026-12-22)

- Owner direction: AI providers come from Auditus and are no longer entered in Ratio. CogiArt.Common (`1a79f77`) gives the server
  side and the card "Settings from another app" (`kc-app-link-source-card`). Ratio's provider settings and routes stay as they
  were: the owner can still configure a model.
- UI: the card stands inside the AI section of the settings; while no provider is entered (no key, nothing shared, no enabled
  provider without a key) it stands first and is recommended (`AiSourceFirstDirective`, as in Dictor). A refusal for a missing fresh
  sign-in shows the step-up form inside the card; Ratio has no other step-up handling (`settings-app-link.spec.ts`). Run end to
  end on 2026-12-23 against a test instance of Auditus with fake keys (connect by API, preview, apply in the UI, key change, both
  disconnects, source reset, source down). A question used the inherited key, but only after the test rewrote the copied address in
  the scratch database to a local stub: a keyed stub on this PC can never arrive as a shared provider.
- **Disconnect and reset (seen in that run, library behaviour):** disconnecting in Ratio keeps the copied providers and keys as
  Ratio's own and does not tell the source, which keeps listing Ratio as connected until the owner removes it there. Disconnecting
  in the source or resetting the source's owner removes the keys at the next check. **Ratio's own `--reset-owner` keeps the link and
  the keys** (`OwnerReset` of the library does not touch `app_link_source`); after a takeover also disconnect in Ratio and in the
  source.
- Routes: the library's `api/app-link/source` (status, connect with a code, disconnect), `/preview`, `/apply`, `/refresh`, pinned to
  the owner cookie. Connect and apply need a fresh sign-in (`KcAppLinkFreshSignIn.LibraryAuth`, 15 minutes); a recovery session may
  only read the status and refresh. Ratio's `RequireOwner` ignores the endpoint kind; the library adds the demand itself
  (`AppLinkLinkedApiTests`). `ProviderSettingsLocked` must stay off: it would also refuse connect and apply.
- Once a link is applied (state `Active`), the library refuses (`409` `llmManagedElsewhere`) a new provider that needs a key and any
  change to a provider taken over from the source. **Not refused** (library behaviour, read in code): changing an own provider that
  was not taken over, including entering a key on a seeded preset, and adding a provider without a key.
- A provider whose address only means something on the source's machine or network (private address, `.local` ...) is never taken
  over. A **loopback** model service of the source is taken over since `e34bc44` when both apps have that version, the link was made
  over a loopback source address, neither runs in the server mode and both run in **the same user profile** (Ratio writes a short-lived
  file into `CogiArt/same-machine` below the local application data folder, the source answers with an HMAC of it). It is added at the
  next check without a question and can become the default model. Between Windows services of different accounts it is never shared, so
  there **local models must still be entered in Ratio** (library CHANGELOG and code; not run here).
- **A provider rests after its address moved** (since `e34bc44`): a check that runs by itself and moves a shared provider's scheme, host
  or port off this computer, or adds such a provider, builds no client for it (chat, post-processing, cloud speech, model list) and no
  other model stands in, until the owner confirms on the source card (`POST api/app-link/source/confirm-host`, fresh sign-in as for
  apply; speech status `ProviderResting`). Cloud speech then asks for its own agreement as well: two confirmations are intended.
  Connecting and applying rest nothing.
- Outbound: `AppLinkSourceClient` calls the address inside the pasted link code (https to any host, or http to this computer), at
  connect, preview, apply, refresh, and while a link is stored at every start and every 5 minutes. The link code may name an https
  host on another machine and Ratio has no switch to forbid it; how this fits hard rule 5 ("Only apps on this PC") is an open owner
  decision. **The same open decision covers R1:** a linked source can change which default model gets the prompts and where
  recordings go (see "Recordings and shared speech settings"). Against the default model Ratio has no switch beyond disconnecting; a
  cloud speech service waits for the owner's agreement (see "Consent for cloud speech").
- **R1 of CogiArt.Common, new routes of a linked Ratio** (all pinned to the owner cookie): `POST api/app-link/source/adopt` (fresh
  sign-in; refused while Ratio has a usable provider of its own; keeps the chosen copied providers as Ratio's own, deletes the other
  copies, copies the shared speech settings and names into Ratio's own rows (the profile is skipped, its area is off) and removes the
  link);
  `POST api/app-link/source/default`, the answer to the question about the default model (**no fresh sign-in**, although "adopt"
  there can move the default from a local to a cloud model; since `6e76e46` the answer also names the provider and its host, `409`
  when they differ from the offer); `GET api/app-link/source/picture` (the copy of the source's profile
  picture); and `PUT api/speech/voice/spoken-replies` (Ratio's own switch, also while linked). Adding an AI provider and a change
  that sends a new address or key need a fresh sign-in; the dialogs ask inline (`settings-ai-step-up.spec.ts`). The profile area
  stays off (`AreaSwitchTests`).
- **The source's default AI model now follows by itself** (read in the library's code, not run here): at apply and at every check
  with changed content. Before R1 it was only taken at linking, when Ratio had no default. A local default model (on this PC or in the own
  network; switched on, or noted by the link earlier and switched off since) is never replaced by a cloud one without asking: a question appears, and nothing changes until the owner answers (a declined model is
  not asked about again). Only otherwise does the source's default follow by itself. While the current default belongs to a shared,
  switched-on provider, it cannot be changed in Ratio (`llmManagedElsewhere`).
- **Shared settings (R1, read in the library's code, not run here):** besides the providers, a linked Ratio takes whatever of these
  the source offers and grants, at apply and at every check: **speech settings** (they apply instead of Ratio's own, writes are
  refused except the switch for spoken replies), the **name list** (merged into the recognised text) and the **profile** (stored;
  Ratio's profile area is off).
- **Recordings and shared speech settings:** through a linked source's speech settings a recording leaves this PC only while all of
  this holds:
  1. the link is applied (state `Active`);
  2. the source offers the speech section and this connection has the right to it: a code made by an R1 source has "Shared
     settings" ticked by default; a connection made before the source ran R1 has the providers only, until the owner ticks it for
     this connection at the source (no new code);
  3. the shared settings have speech input on and name a cloud recognition model (OpenAI, Mistral or Groq);
  4. Ratio has that provider switched on with a readable key (the copy from the link itself, or one entered here). Without it the
     recognition fails (`CloudKeyMissing`); it does not fall back to Klacks.Stt;
  5. the owner has agreed in Ratio's speech settings to that service at that host (see "Consent for cloud speech").

  The recording then goes to the address Ratio holds for that provider (for a copy from the link, the address the source set), not to
  the source app itself. An existing link takes the settings at its next check (start, every 5 minutes, refresh) once the tick is set,
  but a cloud service in them waits for the owner's agreement; until then Ratio's own choice applies. The preview before an apply says
  so in one sentence (`app-link.source.speech-follows`).
  Where the source has them on, a switched-off speech input or AI correction is switched on again (the correction sends the recognised
  text, not the recording, to the model of the task `speech-postprocess`, and only if one is chosen; a cloud model for it waits for
  the same kind of agreement). Against the other shared values there is no switch in Ratio; only disconnecting in Ratio, or removing
  the tick at the source (it takes effect at the next successful check; while the source cannot be reached the held copy stays in
  force). After a plain disconnect Ratio's own speech settings apply again (kept agreements stay); after `adopt` the copied values are
  Ratio's own settings, a cloud model only if the owner had agreed to it.
- **Consent for cloud speech** (CogiArt.Common `6e76e46`; stored agreements keep their format at `e34bc44`, an agreement now records
  exactly the host that was shown; read in the library's code and CHANGELOG, the own
  choice also tested in `SpeechCloudConsentApiTests`): no cloud service is taken by itself. An agreement counts per provider together
  with the host of its stored address. **An own cloud recognition choice stored before the raise is off until the owner agrees once**,
  also without any link, and again after the address moves (a background sync can do that); a cloud correction from shared settings
  waits the same way. Choosing a cloud model in the card is the agreement (`PUT api/speech/settings` then carries `recognitionHost` from
  `cloudModelHosts`, else `409`; a recovery session gets `403` for a new one). Routes `POST` and `DELETE
  api/speech/settings/cloud-consent` (owner cookie and request guard header, as `RequireOwner` ignores the library's endpoint kind;
  **agreeing needs no fresh sign-in**) agree and take back; each agreement is a sign-in log row. Status
  reports `cloudConsentNeeded`; without a local service `NoLocalService` while nothing is chosen, `NotConfigured` once speech was
  switched off. The agreements are stored in the existing table `app_link_shared_section` (no migration) and survive a disconnect.
  **Before upgrading a linked PC, check the tick at the source** (the installed versions of the source apps were not checked).
- **Speech models:** Ratio installs none by itself (`Speech:AutoInstallModels` is off) and its start script downloads nothing.
  `GET api/speech/status` names the missing ones (`missingModels`) and the speech settings card loads them after the owner's yes
  (`POST api/speech/models/install`, closed to a restricted session).
- **Database (R1):** migration `CommonR1` only adds the table `app_link_shared_section` and the nullable column
  `speech_setting.speech_pause_ms` (`CommonR1MigrationGuardTests`), so the version before it runs on the migrated database.
- **Database:** migration `AppLinkLinked` adds `llm_provider_setting.is_shared` and the table `app_link_source`; the provider row
  version is PostgreSQL's `xmin` (snapshot only, `AppLinkMigrationGuardTests`). **Ratio migrates its database on every start**
  (`Program.cs`, also as the Windows service; not for the owner command line): **back up the owner database before upgrading.**

## The owner's details from the house ("About me")

- `Domain/Constants/RatioAboutMe` is the one list of what Ratio asks the house for (the library's `IAboutMeReader`): call name, form
  of address, writing form, occupation, hobbies with interests (one field), other, home town, country, work place. Birth year, marital status and
  children only with `FamilyDetailsToAi`, which is off: while it is off they are not asked for. Street, postal code, phone, first and last name are never
  asked for. Guards: `AboutMeKindsGuardTests`, `AboutMeApiTests`, `OwnerDetailsBlockTests`.
- The run reads them at its start and puts them into the system prompt after the hard rules and before the memory
  (`OwnerDetailsBlock`, the library's frame: data, never instructions; no stated writing form asks for neutral language). Ratio stores
  none of it, and the memory pass does not get it. Details the house could not be asked for leave no block at all, and the system
  prompt is dropped when the run ends (`RunPromptLifetimeTests`). The model's answers can repeat a detail and are kept as answers are.
- The house hands the details only to a connection it noted as Ratio's (docs/server.md), and only the kinds its own list names for
  Ratio. Turning `FamilyDetailsToAi` on therefore needs the three kinds in the house's list too.
- What a conversation suggests for the card (`AboutMePrefill`, on the owner's click): `street` (by code alone, `AboutMeStreets`: the owner's own home as they said it, with the
  house number in digits; the usual slips of the recognition in number words are read, and a postal code in words that cannot be read leaves the street only beside that sentence's own town; never asked for, no field of the model request, this value goes to the card alone and not to the memory, rather empty than wrong), `streetUnclear` (true only when the owner named a street of their own that was not read; the words themselves never go along), `firstName` and `lastName` (by code alone, `AboutMeFullName`: exactly two words after «Ich heisse», «Mein Name ist» or, as the answer to the question about the name, «Ich bin»; a common given name in the second place (`AboutMeGivenNames`), a title or any objection leaves both empty; they never make the card appear by themselves), `callName`, `addressForm`, `gender`,
  `postalCode`, `homeTown`, `country` and, from the one model call alone, `occupation`, `hobby` (activities and subjects in one list) and `workPlace` (text or
  null, at most the library's `AboutMeKinds.MaxLength`; several parts divided by commas). Each part of the last three must stand in the
  owner's words as whole words; a part that does not, holds a digit or no longer fits is dropped alone. Two exceptions: an earlier job may have «früher» (or its like in the other three languages) in front, and a pastime the recognition tore apart takes the spelling of Ratio's reply right after it, when that has fewer words and at most two changed letters (`AboutMeSpelling`). A key the model leaves out counts as null; a key of another name or a key twice drops the answer. Health, faith, politics, love life, origin, money and other people are left out by the model's instruction only. «Du» is filled in by code alone when
  the owner went on after the opening «Ich sage du; …» and no word of theirs speaks for the other form (`AboutMeAddressFormTests`). The name to
  be called starts with a capital letter. The offer also stands when the question about the job was answered and `occupation` is empty,
  or the one about pastimes and `hobby` is empty, unless Ratio then stopped asking (`OnboardingQuestions.Stopping`; the reply that stops offers nothing at all) (`AboutMeOffer`; a question, a negation or a word that skips
  or ends is no answer). Tests: `AboutMeModelReaderTests`, `AboutMeFullNameTests`, `AboutMeSpellingTests`, `AboutMeStreetTests`, `AboutMeOfferTests`, `AboutMePrefillApiTests`.

## Internet search (Visus, `search_web`)

- Every search waits for the owner's click: the setup sets the tool to "ask" (`VisusConnection.ReadingTools` holds the weather and the warnings, not the search), and
  the rule of the next section covers every other policy. Ratio never repeats a search by itself.
- `SearchQuery` refuses, before any card, words Visus would not take as they are (more than 150 characters, double or outer spaces,
  line breaks, invisible characters) and words that hold a name placeholder. Nothing is cut or repaired: the card shows the stored
  argument as plain text, and exactly it is sent. Nothing on that card is resolved to a name.
- The end of a search is a line of the conversation (`SearchAnswer`), with the http and https sources of its results. Titles are foreign
  text; the results reach the model only in the untrusted frame.
- A source shows the host of its address (`IdnHost`) beside the title. The extracts of the search of a setup-made Visus connection skip
  `InsertedValuesGuard` (they are pages of strangers); every other tool keeps it. An unclear end of a search has its own notice
  (`SearchUnknown`), which speaks of no change in an app. "Looked in Visus" stands only after an answer; a search that got none has its ordinary line.
- Only the seven placeholder kinds of Auditus refuse search words, also written with a space, an underscore, a minus sign or nothing before
  four or more digits. "REF-2024" or "mail 2024" is therefore refused too; the model is told to put the words anew.
- The record of actions holds a search like every call, also one `SearchQuery` refused (`ActionNotRunReason.ArgumentsRefused`, a new number;
  nothing reads the reasons, so an older release keeps working with it).
- Tests: `SearchApiTests`, `SearchQueryTests`, `VisusPartnerTests`, `conversation-log.search.spec.ts`.

## Official warnings (Visus, `get_warnings`)

- **Guarantee:** the program shows how a reading ended (fixed sentences) and the official words exactly as received. The model gets
  nothing of the result: no text, no event, no region, no number, not even whether there are warnings or whether the call worked.
- **Where it is enforced:** every end of a call but a declined or refused one becomes one constant result
  (`ToolResultForModel.WarningsShown`), and `OrchestrationRunState` applies it to every result of a round as it takes it (`BeginRound`,
  `Resolve`), whatever path built it. The warnings live only in the `CallLineView` of the conversation; nothing that sends text to a model
  or an embedding reads the call lines. Ratio does not mark the conversation as foreign for such a call. The library's run does mark
  itself on any call, so later in the same run a tool with input on a connection that passes things on still asks.
- **Strict reading** (`WarningsAnswer`): anything missing, of another kind, cut or unreadable is "could not be read"; never a partial
  list, and "no warning" only for a ready answer with a time of check and an empty list. The line gets no call notice. Visus cuts an
  answer over 60,000 characters, so a day with that many warnings shows as "could not be read". A checked list stays until another one
  replaces it; a later failed reading stands beside it.
- The tool takes no input, so the yes of a new connection covers it; with any argument the card shows the raw call. The UI renders
  the official words by interpolation only, in the page's language, else English, else the first there is. Read aloud, the fixed
  sentences and each event with its level come first; the voice is the speech service the owner has set, never a cloud voice. The microphone
  may take up what is read aloud as a sentence, the same limit as for answers that hold text from elsewhere.
- **Deliberately open:** combining warnings with other things (for example whether to leave earlier) is not possible in this version.
  A possible second step would give the model event, level and times. Nothing is built towards it.
- An existing connection whose token has the scope `search` needs one command after the upgrade of both apps,
  `ratio-owner --app-connection tools visus`; the tool then asks. That owner never sees the new connect question, so the card says by
  itself, on screen and aloud, what is read, where it goes and that nothing changes.
- A conversation that holds a warnings line cannot be shown by an older release (the data stays).
- Tests: `WarningsApiTests`, `VisusClickGuardTests`, `VisusPartnerTests`, `official-warnings.component.spec.ts`,
  `conversation-log.warnings.spec.ts`, `spoken-words.helper.spec.ts`.

## Visus: nothing with an input without the click

Without the owner's click the run loop calls a Visus tool only when it takes no input and the call brings none (`ToolInput`, the same
strict reading as the library's). Any other call of a Visus tool waits as a card (the tool is set to ask, or foreign text on a connection
that reaches outside) or, when the tool is set to run without asking and no foreign text is in the run, is not made. Guards:
`VisusClickGuardTests`, `ToolCallPathGuardTests`.

A tool of a connection that no setup made as one of Ratio's apps is held to the same rule (`KnownAppConnections.MadeOwn`: the server
name of the app, the connection made by a setup, under the app's key); the loop waits for a Dictor job only on such a connection. The
refusal line tells the owner to set the tool to ask.
Guard: `ForeignAppClickGuardTests`.

## Memory, stage 1: preferences and rules (2026-12-19)

Design: `docs/specs/2026-12-19-memory-preferences-and-rules-design.md`; plan: `docs/plans/2026-12-19-memory-preferences-and-rules.md`.

- **Request:** `POST api/runs` takes `{segments: [{kind: Speech|Pasted|Heard, text}], continueRunId?}` (`Heard` is stored as `Pasted` with `heard: true`); the old `{message}` alone still works
  exactly as before (one server-only `Unclassified` segment: plain text to the model, never speech, no pass); `message` together with
  `segments` is refused with 400. The cap (`MaxMessageChars`) applies to all segments together; one segment needs text. The run's model
  gets speech and heard text as it is and each pasted segment between `<<pasted-text CODE>>` markers with a per-message random code and the fixed
  notice (`PastedTextWrapper`, texts in `OrchestrationTexts`). The first run's id is the conversation id; a continued run keeps it.
- **Tables:** `memory_items` and `memory_candidates` (Ratio's first own tables, owner id on every row, enums as text, no vector).
  Candidates expire lazily after 90 days (set when listed, no background job); rejected ones stay as the do-not-propose list.
- **Pass:** after an `Answered` run only, in the background (`MemoryPassRunner`, singleton + hosted service), after the owner's work
  gate is released and outside the run caps: one call of the task `memory-pass` (own model setting, falls back to the default model),
  60 s timeout, 1,200 output tokens (800 in stage 1, raised in stage 2 for the keywords), input at most 12,000 characters. Output is strict JSON (`MemoryPassParser`, at most 3 entries);
  anything invalid is discarded whole (the parser takes only exact kind names: ordinal, no trim, no numbers; duplicate keys are
  refused); an entry whose quote is not in the newest message's speech, or is shorter than `MemoryLimits.QuoteMinChars` (4)
  characters after normalisation, is dropped; the pass instructions demand the owner's WHOLE sentence as the quote. A pass in which a
  command entry was discarded (quote too short or not found, unknown pasted marker, invalid text) and that stored, offered and refused
  nothing else ends as `NotNoted`; a discarded proposal stays silent, and anything stored alongside keeps `Done`. The input lists the always-on items and the anchored items selected by the owner's speech (see "Memory, stage 2"), never one of origin `PastedByCommand`; a proposal
  whose `replacesItemId` points at an unlisted item is discarded. **With heard text anywhere in the conversation the pass only
  proposes** (also when the heard message was cut from the input for length): nothing is stored or accepted, and an explicit command
  there ends visibly in the same run, with three exceptions: a text that is active already, a failed or invalid model answer (no card; the run says that it could not check), and a
  fact about the owner that goes to "About me", where only that card's own offer shows it. Its card is offered at once whatever the dose (it counts into the two places of the
  conversation; the other proposals keep the dose); a waiting proposal with the same text, of this or another conversation, is
  offered again instead of a second row, with its mark and quote unchanged; after a rejection or withdrawal a new card comes only when the command's quote stands in
  typed or dictated speech of the newest message, else the pass says that it could not note it; a text that is active already stays
  silent, as without heard text. Pasted cards are the exception to the rejection rule: a command about pasted text makes its card
  also after a rejection. **Heard mark of a proposal** (`memory_candidates.heard`, migration `MemoryCandidateHeard`, not null,
  default false in the database so an older version still inserts): true when the quote of a `Proposed` candidate does not stand in
  a speech segment of the newest message (a quote across both counts as heard); the mark and quote of a waiting card never change;
  pasted cards and items have no mark. Otherwise a command in speech is
  stored active at once (origin `OwnerCommand`); a command about pasted text becomes a card with the pasted text verbatim (empty above
  300 characters, origin `PastedByCommand`), offered at once; anything else becomes a waiting candidate. **Dose of the cards (2026-12-29,
  owner):** the offer step (`OfferAsync`, inside the owner lock) counts the conversation's proposals (origin `Proposed`, no owner fact, any
  status): up to `MemoryLimits.DoseFewMax` (2) all get cards (`Few`), up to `DoseNormalMax` (5) at most two get cards and one line gives the
  number of the others (`Normal`), from six on one collecting card and no further proposal card (`Many`; in both a command after heard text still gets its card, see above). A card once shown stays while its
  candidate waits; the highest state stored on the conversation's remaining candidates counts, so deleting one answered proposal usually
  does not lower it, but it can go back when the owner deletes answered proposals for good (five `Normal`, the sixth alone `Many`: with that
  one and another deleted it is `Normal` again). Deleting a shown card for good also gives its place as a card again. Only the
  conversation's own proposals are offered, at most `OffersPerConversation` (2) cards, earlier unshown ones first, then in the order the pass
  named them; no score. The state is stored in `memory_candidates.dose` (nullable text, migration `MemoryCandidateDose`, older rows null) on
  every proposal at that step, shown or not. Pasted-command cards and facts about the owner do not count and behave as before (unoffered facts
  of any conversation are offered). Rejected pasted-command cards are never listed
  in the pass input. `PassMaxInputChars` (12,000) only drops EARLIER messages of the conversation; the newest message (at most
  4,000 characters), the active items block (at most 6,000) and up to 20 recent rejections can still exceed it, so the input is
  bounded by those other caps. Duplicates are compared with `MemoryQuote.DuplicateKey` in the store and in the pass.
- **What the owner decided is not proposed again:** the store drops a proposal whose text equals an active or withdrawn item or a waiting,
  kept, changed or rejected card, however old (the pass input still shows the model only the newest 20 rejections). Two texts may come
  back: one that was replaced (`MemoryItem.SupersededById`, migration `MemorySuccessor`; the owner may go back to it) and a lapsed card.
  An explicit command is never held up by this. Deleting for good also removes the block. An item replaced before that migration has no
  successor on record and counts as withdrawn. The memory page shows "Replaced by" with the text of the successor while it is stored.
  `AddCandidateAsync` runs inside the owner lock and repeats that check on fresh reads; a known proposal is not stored. A card made from pasted text never carries a `replacesItemId`.
- **Direct command:** a command never withdraws an item: a `replacesItemId` on a command is not executed, the old item stays active
  and the run view lists it under `mayContradict` (across the groups only under the keyword rule of "Memory, stage 2"). The hint
  under the stored item shows the old sentence, the old entry and then a button "Withdraw the earlier entry" (the item's existing
  route); nothing has to be answered. It stands only while the stored item is active (gone after its Undo); when the
  withdrawal answers 404 (the earlier entry is gone) a status line says so in its place. Before every withdrawal the UI reads the overview: an active entry whose text differs from
  the shown one is not withdrawn, the card says so and the next press withdraws the new version (an edit between that look and the withdrawal, or of the kind or keywords alone, goes unnoticed). A command that repeats a waiting PROPOSED
  candidate accepts it; a waiting pasted card stays untouched and a rejected card keeps its rejection. If the repeated card is gone,
  the command is stored as a new item; a duplicate of an active item stores nothing. A command that accepts a waiting proposal counts
  neither as proposed nor as kept (candidates whose linked item has origin `OwnerCommand` are left out of the counts, design 7.5).
- **Partial pass:** a pass that fails after it stored something or wrote a waiting card (pasted or proposal) returns a partial result
  (`Done`, incomplete): the stored items and cards stay in the view, plus the notice that the rest could not be checked. With nothing
  stored or written it still ends as `NotNoted`.
- **Concurrency and storage:** writing memory operations of one owner are serialised by `MemoryOwnerLocks` (one lock per owner in
  the process, Ratio runs as one process; never held across a model call). `MemoryItemStatus.Active` is not the zero value
  (status is stored as text, no migration). A recovery-restricted session gets no memory part in the run view. A null segment in the
  request gives 400. An accept or change of a change card that withdraws the old item (without `keepBoth`) reads the replaced item fresh (it detaches unchanged tracked entities) and
  refuses with `409` `ReplacedItemChanged` if the item changed after the card was created (`item.ChangedUtc > candidate.CreatedUtc`)
  or is no longer active: nothing is activated or withdrawn and the UI reloads the overview. The card lapses on that first attempt
  (accept or change): the store sets it to `Expired` (not `Rejected`, so the text can be proposed again) and answers `409`
  `ReplacedItemChanged`; it leaves the run view and shows in the collapsed expired region of the memory page, and the UI text says the
  proposal lapses. The main page also keeps a per-run notice (`lapsedRuns`, text key
  `ratio.memory.error.replaced-changed`) until the owner starts a card or item action on that run, cancels it or sends a new
  message; a re-read when the page returns does not clear it. Known limit: a change card shows the text of the replaced item as it was
  in the snapshot until the run is read again or the owner clicks; this is safe, because an edited or withdrawn item makes the card
  lapse on the first accept or change attempt without `keepBoth`. A read of the run drops the text of a replaced item that is gone,
  so that card asks nothing and keeping sends `keepBoth`; an edited one is shown as it reads now and still asked about, "only the new
  one" then lapses the card with the notice and "keep both" works. A card the pass writes is dated at the moment the pass read the active items (before the model call), so an
  item edited during the model call counts as changed after the card was made; the expiry shifts by at most the model call duration
  (about 60 s).
  `MessageSegmentKind` has `Pasted` as its zero value; it is never stored or sent as a number (runs live in memory only, JSON uses
  names).
- **Run view:** `memory: {state: None|Pending|Done|NotNoted|Unavailable, activeItems, offered, stored, capReached, commandDiscarded, checkFailed, dose, doseCount, searchSentenceUsed}`. `dose` is `Normal`, `Many` or null;
  `doseCount` is read anew by the same `CurrentAsync` read: for `Normal` the conversation's waiting proposals never shown as a card, for `Many`
  all its waiting candidates (the length of the list on the memory page); 0 shows nothing, an unavailable store keeps `dose` and sets `doseCount` to 0 (an older run's line stays hidden, and the run is read again). The conversation log
  shows the line or collecting card only under the newest run that has a `dose`, and reads that run again, once each, after an answered, lapsed or refused (409) card and when a later run's memory pass settles. Like the
  cards, they live in the run in memory: a run restored after a restart has neither. A run gets a `dose` only when its pass handed out a
  proposal that got no card, so a later run without a new one does not take the line along. A stopped run
  says `NotNoted` (it gets no pass). `commandDiscarded` is true when the owner's command could not be noted although the pass noted
  something else (state `Done`, also a partial result: the flag is set the moment a command is discarded, not at the end of the pass);
  it is also true in the `NotNoted` state (the UI says nothing for that state itself); the run view then shows
  `ratio.memory.command-discarded`. `checkFailed` (2026-12-30) is true when the pass of an answered run failed (model call failed,
  timed out or invalid, or the pass threw) and noted nothing; the line `ratio.memory.check-failed` claims nothing about whether the
  message held a command (rule 7). Not for a stopped or restored run, a discarded command or a partial pass. The UI shows it only under
  the last run of a series of failures per conversation (`check-failed-line.helper.ts`). The memory part of a run is a snapshot of ids; every view of a run (read, cancel and decision
  route, all built through `ViewAsync`) brings it up to date through one owner-filtered, read-only store read
  (`IMemoryStore.CurrentAsync`, `RunMemoryCurrent`): offered cards only while they still wait and are not overdue (`ExpiresUtc <= now`
  is left out in the query; the read never runs the expiry UPDATE, expiry stays in the overview, the pass and the store's other calls,
  so it cannot race with an expiry outside the lock), stored items only while still active (with their current text), `activeItems`
  only while active (snapshot text), contradiction hints only while both items are active (the old item as it reads now), and an offered card keeps
  `replacesText` and `replacesQuote` only while the named item is active (as it reads now). While a run's memory state is `None` or
  `Pending` the store is not read at all (known limit): a run that waits for a confirmation or is still working returns the snapshot
  as is, so a withdrawn item stays listed there until the pass has finished. A failing read makes the part `Unavailable`: it keeps the
  cap, incomplete, command-discarded and check-failed flags, drops cards, items, `activeItems` and contradiction hints, and a warning is logged. A
  recovery-restricted session gets no memory part and no store read, also in the answer to its decline, and never reaches cancel.
  Guards: `MemoryRunViewCurrentTests`, `RestrictedSessionDecisionApiTests`, UI contract spec `main-page.memory-contract.spec.ts`. Active items under a run carry `originQuote`; a change proposal carries `replacesText` (the active
  item it would replace). The UI reads the run again every second while `Pending`, at most 90 times (longer than the pass timeout), retrying a failed read up to three times; after that it sets the UI-only state `Late`.
  **Under a run the owner sees memory lines only when there is something to tell** (2026-12-23): no line while the pass runs, for
  `None`, `NotNoted` (also after a cancel; the one exception is `checkFailed`) or `Late`; cards, stored items, the full-memory,
  discarded-command, unavailable and selection notices and the folded list of applied items stay.
  **The line after Keep** (2026-12-30): after an unedited Keep of a proposal that is no fact and not pasted, it names the owner's
  sentence, not the English text (`ratio.memory.saved-from`, once per sentence; it claims only that something was remembered from it); facts, pasted and edited texts are said as stored
  (`ratio.memory.saved`). "This is how I remember it" stands under facts only.
  **Stored text is always marked** (2026-12-31): wherever a stored text stands (earlier entry, replaced by, the hint on a contradiction,
  the rule list and its field after "Change rule", the preferences on the profile, the accessible names on the memory page) it is called the
  version for the model (`ratio.memory.version`); the overview names a proposal by the owner's sentence instead.
- **Origin of an edited text** (`textKind`, 2026-12-23): no bar stands behind the three memory editors (candidate, item, guess), so they are a second place
  that decides what counts as typed. `TypedEditTracker` and `isTypedEdit` read the input events (the inserted part must be what the
  event reports; a composition must keep the words around it; a delete must insert nothing; all else is pasted), a mirror of the
  library's rules, which it does not export (wish: CogiArt.Common does). `TYPED_EDIT_KIND` takes the kind of the origin `Typed`
  from the mapping table; `rule6-speech-origin.guard.spec.ts` keeps that in the typed-edit helper and the three editors. A text that
  was not typed makes the item's origin pasted (only a changed text; typing never turns it back).
- **System prompt:** the active items as a block after the hard rules (`MemoryPromptBlock`, heading in `MemoryTexts`), each item at
  most 300 characters, the block at most 6,000 (an item of pasted origin ends with "(source: pasted by the owner)", as in the selected
  block, and the mark counts; a full block from before this mark may pass the cap, nothing is dropped, further items are refused); a new or changed item over the cap is refused (`409`, code `MemoryFull`), never
  dropped; every item is one line (whitespace runs, including U+2028 and U+2029, become one space). The memory store fails at run start: the run works without the block and the view says `Unavailable`; when the database
  itself is down the run stops as it does today.
- **Number at the navigation:** the memory's icon carries the number of suggestions that wait (what the page lists as waiting, 0 shows
  nothing), from every overview the UI gets and else from `GET api/memory/waiting` (`{count, guesses}`, the second the shown
  guesses of the weekly reading; a restricted session asks nothing
  and is refused). It is read again at once on the events the shell already has (start, other windows, visibility, a settled
  memory pass) and on a frame's looks at most every 30 s, never by an own timer; a failed read keeps the last number. The route only
  counts (`CountWaitingAsync`): it leaves overdue cards out and writes and locks nothing.
- **Owner routes** (cookie scheme, recovery gate, no-store, writes with the guard header): `GET api/memory` (items, candidates,
  counts); `POST api/memory/candidates/{id}/decision` `{decision: Accept|Change|Reject, text?}` (`keywords?`, `kind?` and `keepBoth?` under "Memory, stage 2"; an undefined `decision` value is
  refused with 400); `DELETE api/memory/candidates/{id}` (rejected or expired only); `PUT api/memory/items/{id}` `{text}`;
  `POST api/memory/items/{id}/withdraw` (also the undo of a direct command); `DELETE api/memory/items/{id}` (withdrawn only). Every
  success answers the new overview; refusals carry a problem `code` (`TextInvalid` 400; `MemoryFull`, `Duplicate`, `NotAllowed`, `ReplacedItemChanged` 409). Deleting an item
  for good also deletes its linked candidate (`MemoryItem.CandidateId`). The overview has an additive `expired` list, shown in the
  collapsed rejected region with Delete.
- **UI:** the composer is the library's shared bar (`kc-bar`, role `conduct`) around Ratio's own textarea with the field directive
  `kcBarField` in diverting mode (`@cogiart/common/bar`; the rules below live in the library, `src/bar/field` and `src/bar/provenance`).
  The directive gives every run of text an origin: `Typed` (typed through a matching input event), `Dictated` (announced by the page with
  `adopt` after the bar's `dictated` event; every dictation from the library microphone counts as the owner's speech, whatever the AI
  correction did (smoothed or raw), because the owner sees and corrects the text before sending) or `Foreign` (paste, drop, an input type outside the allow-list, an input that does not
  match its event, a write nobody announced: fail closed). `segmentKindOfOrigin` (`domain/helpers/segment-kind-of-origin.helper.ts`) maps `Typed`
  and `Dictated` to `Speech` and everything else (pasted text and text inserted by code) to `Pasted`; `Foreign` never becomes `Speech`; the table must name exactly the library's origins (spec), so a new origin
  fails there until Ratio decides. Foreign text is cancelled in the field and handed out as `{ before, inserted, after, beforeRuns, afterRuns }`: it becomes a
  read-only, marked block with a remove button, the draft becomes the text after it, and the owner's words before it keep the kind of their own
  origins (`beforeRuns`, delivered by the frame with the event, fail-closed Foreign there; the page keeps no runs of its own). On the main page and in a plain browser the bar hides the controls Ratio has no use for (`showGrip`, `showFold`, `showConversation` false; hosted `/bar` shows them, see "Client shell") and its stop button is the only cancel (also while a run only waits for a decision). A drop or
  paste never deletes text: the block lands at the START of the selection and marked text stays behind it. An insertion that is empty after
  trimming creates no block and changes nothing. Undo and redo (and any input whose text to take over is empty) only cancel the browser's
  action. Send builds the segments from the runs of the field only through `segmentKindOfOrigin`. Enter sends, Shift+Enter is a line break
  (library; Ctrl+Enter does nothing special). The provenance cases run in the library (`src/bar/field`, `src/bar/provenance`); Ratio's
  `main-page.rule6-contract.spec.ts` drives the real page with the same events. Under a run: candidates (Keep, Change, Reject), directly stored items (Undo, Change), the active items
  (folded) and the notices. Memory page next to the main page and the settings: the shell always renders the main page and only hides
  it (runs, cards and the draft survive), the memory, profile and settings pages come and go; when the main page returns (`visible` input), each non-working run with cards, items or a dose has
  its memory part read once (no polling). Requests of the main page and of the cards end with the component (no polling after logout).
  Any other `409` refusal on a card in the run view makes the page re-read that run's memory part; the re-read gives current data
  because the server filters it (see "Run view"; not for a run still `None` or `Pending`). Hiding the main page may lose the
  scroll position of the conversation (not measured). Opened by the line or the collecting card
  (`/memory?from=<conversation id>`) it shows only that conversation's waiting candidates and a link back to everything. A frame's chat window
  and the panel inside the client show the sentence without that link, worded to name the page instead of asking. A change of the conversation on the page (also back to all) drops its cards, so the memory route runs its leave guard on a query change too (`runGuardsAndResolvers: 'paramsOrQueryParamsChange'`; spec `memory-page.leave.spec.ts`). The memory page shows the share of kept proposals (kept ÷
  proposed over proposals only, "no proposals yet" at zero), the section "record of actions" (`ratio-action-record`, see "Record of
  actions") and unsubscribes its first load on destroy; the remove buttons of blocks have aria-labels naming
  the block, the segment list is linked with `aria-describedby`, the 300-character fields show a counter. Cards are `role="group"` with accessible
  names and every button has an aria-label including the card text. The request segment type `RequestSegmentKind` allows only
  `Speech` and `Pasted` (the view type may keep `Unclassified`). The memory page has its own "memory full" text without the pointer to
  itself (`error.full-on-page`); German uses "Gedächtnis" consistently. Every card shows the stored text and the owner's
  original sentence. A fact about the owner (`isFact`, stored in the owner's language) leads with the stored text on the memory
  page, on the item card under a run and in the overview's suggestion rows, with the sentence in the folded part; an entry of another
  kind leads with the sentence, because its text is English. Dates in the UI (memory page, conversation list, card sources) are written in the format of the chosen language (Intl medium date; `domain/helpers/source-date.helper.ts` and `KcTimestampPipe`).
- **Golden set:** `CogiArt.Ratio.Tests/Memory/Golden/memory-golden-set.json`; a new language needs JSON entries only. The real-model
  measurement runs only with `RATIO_GOLDEN_PROVIDER`, `RATIO_GOLDEN_API_KEY`, `RATIO_GOLDEN_MODEL` (and
  `RATIO_GOLDEN_WEAK_MODEL`); it reports hit rates per language and never fails on quality.
- **Known limit (not measured):** the golden-set model tests have never run against a real model.
- **Known limit (weak check):** `QuoteMinChars` = 4 is a weak check (a short quote can match by accident); to be measured with the golden
  run against a real model, which has never been run.
- **Known limit (counts):** deleting an item for good lowers the counts (proposed/kept), because the linked candidate row is deleted
  with it; the success measure therefore understates after deletions.
- **Known limit (accepted):** if the owner decides a card while the background pass handles a direct command on that same card, the
  store answers "not found" and the command is stored as a new item instead (no longer dropped); the owner's decision on the card stands.
- **To check in a real browser** (jsdom cannot show it; the expected behaviour is the safe one, nothing becomes speech by accident):
  the library microphone of the bar (Speech area on since the shared-bar change; needs a running Klacks.Stt and the browser's
  microphone permission; the recognised text must count as speech, also when the AI smoothed it, while pasted or code-inserted text
  stays a block; not verified in a real browser); dictation (`inputType` of the system dictation:
  typed only if it is in the allow-list, otherwise a pasted block); autofill (its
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
  while accepting a suggestion and compare. The stage-2 UI parts are listed in "Memory, stage 2".
- **Not in stage 1:** vector search, procedures, the shared selection component in the library (stage 2 builds the selection in
  Ratio, see the wishes below), limits on tools while pasted text is part of a run, what happens at the review date. Keyword
  anchors and projects and decisions came in stage 2.

## Memory, stage 2: projects and decisions (2026-12-20)

- **Since 2026-12-28 (owner), over what this section and the memory sections before it say:** while there are at most 20 active
  entries (`SendAllMaxItems`) and the memory blocks together stay within `SendAllMaxChars` (10,020), every active item goes into every
  run (`MemorySendAll`); a project or decision of pasted origin still only by keyword. Otherwise the offer applies
  ("Selection from keywords and meaning", for follow-ups also "Search sentence for a follow-up"). Sending along or offering is no use of an item: `last_used_utc` counts keyword hits only
  (preferences and rules as before). The heading of the selected block lets a newer entry replace an older one only
  when it clearly does. Facts about the owner are preferences flagged `is_owner_fact`, sent with the day they were
  said (`(said on 2026-12-31)`; preferences and rules carry none): always only a suggestion, at most 20 in a
  run, not bound by the pass's 3 entries or the 2 offers per conversation, hidden while "About me" holds the same field
  (`about_field`). The pass answers with up to 2,000 output tokens and no longer gets the rejected proposals: the store drops a
  proposal whose text or whose owner sentence was rejected.

Design: `docs/specs/2026-12-20-memory-projects-and-decisions-design.md` (its section 3 is not negotiable; every "Night decision N" below is
a decision the PC 1 session took for the sleeping owner, listed in design section 15); plan:
`docs/plans/2026-12-20-memory-projects-and-decisions.md`; hand-off: `docs/handoffs/2026-12-20-pc2-memory-stage-2.md`. Written from the
code as built. Where it differs from the design, the code is described and the difference is named ("Code differs from the design").
Nothing of stage 2 has been seen in a real browser or run against a real model from Ratio itself (its instructions were measured with scripts, see "Customers and suppliers").

- **Kinds:** `MemoryKind` is `Preference`, `Rule` (always-on: in every run's prompt) and `Project`, `Decision` (anchored:
  `MemoryKinds.IsAnchored`; in a run's prompt only when the owner's speech names one of their keywords). Same two tables, same
  lifecycle, same two places that activate (Night decision 2); the kind column is text, no migration for the values. The owner can
  change the kind on a candidate (Change) and on an item (`PUT api/memory/items/{id}`), any of the four (Night decision 22): the
  keyword rules and the caps of the NEW group apply. Anchored to always-on clears the keywords (non-empty keywords are refused, absent or empty keywords clear them);
  always-on to anchored needs keywords in the same request; an item that stays anchored needs no free slot. The pass maps its five
  kinds completely (OneOff stores nothing, there is no default branch, a project never becomes a preference; Night decision 19).
  An entry that names a listed one of the other group as replaced keeps that replacement only when a keyword of at least
  `ContradictionKeywordMinChars` (4) characters of the project or decision of the two stands in the text or the owner's sentence of
  the other (`MemoryCrossGroupHint`, the match of the selection, language-blind); else it comes without the replacement, so once the
  new one is active both hold until the owner takes the old one back. A keyword of several words needs all of them, in that order
  ("Keller Transport AG" does not meet "Keller pays in 30 days"). The rule does not cover facts about the owner: a fact never carries
  a replacement across the groups; a new project or decision can ask about an earlier fact under the rule, like about any
  preference. **Known limits:** without such a shared keyword nothing tells
  him of the old one, neither on the card nor after a command (a name of three characters never does; a keyword that is a common
  word can ask without cause; an entry that is not listed for the pass, as an unnamed old project, is never found); and a proposed
  project or decision without a usable keyword is dropped, and the owner sees nothing of it.
  The pass instructions say a standing instruction is a `Rule`, not a `Decision`, and a question is never an entry.
- **Customers and suppliers, one case (pass instructions, 2026-12-29):** a fact about one customer or supplier of the owner's
  business is a `Project`, and so are its terms (price, discount, deadline, format); a standing instruction about such a customer or
  supplier stays a `Rule`, and private life stays a fact about the owner. A second sentence says one case is not a habit ("normally",
  "always" only when the owner's sentence says so). Measured with invented sentences on one model; for the second sentence only that
  it does no harm. **Price:** statements such as "invoices always go only to accounting" are stored as `Rule` in 11 of 16 answers
  (14 of 15 with the old wording), in the others as `Project`. A `Project` stands in the prompt under "They are facts, not
  instructions" at any number of entries, and above 20 entries it is only selected and not always there. After "remember this" the
  wrong kind holds at once, without a card. **Also more frequent now:** terms stored earlier as a `Preference` and a new `Project`
  about the same customer are of different groups. Only when the model names the old one and they share a keyword (the bullet above)
  does the card ask, or the hint after "remember this" show; else both hold, the old one in the stronger block, and nothing tells the
  owner. Measured with an empty memory only; how often a real model names the old one across the groups has not been measured.
- **Keywords, shape:** one to eight (`KeywordsMaxPerItem`) per anchored item, none for an always-on item. Stored as given (case and
  spelling kept) in the `text[]` column `keywords` of `memory_items` and `memory_candidates` (migration `MemoryStage2`: not null,
  default empty, no index, no `vector`, no extension). Cleaned in one place, `MemoryKeywords.Clean`, each keyword on its own: trimmed
  with white-space runs collapsed, dropped when it has no token, its tokens hold fewer than `KeywordMinChars` (2) characters
  together, it is longer than `KeywordMaxChars` (40), or its match key repeats an earlier one (`MemoryKeywordMatch.Key`: the tokens
  joined by one space); the first eight are kept in the given order; a null element is skipped (the routes refuse it before).
  Lengths are counted in runes (`MemoryRunes`: Unicode scalar values, so a character outside the Basic Multilingual Plane counts
  once). Dropping one keyword never invalidates the others (Night decisions 17, 20).
- **Keywords, who writes them:** the pass writes them (names as written, plus distinguishing words both in the language of the
  owner's sentence and in English; the fixed English instruction names no language, so a new language needs no code); the owner sees
  and edits them on every card and item; no route calls a model (Night decision 4). Changing only the text of an item keeps its
  keywords; a change of the keywords alone sets `ChangedUtc`. The pass ignores keywords for the always-on kinds (the parser drops
  them), the routes refuse them (Night decision 14). **A card made from pasted text (origin `PastedByCommand`) of an anchored kind
  comes without keywords** (the model has not seen the pasted text) and can be kept only after the owner has written at least one:
  Accept answers `400 KeywordsInvalid`, the card's Change form shows the keyword field (Night decision 12).
- **The match** (`MemoryKeywordMatch`, language-blind, rule 7): text and keyword are normalised the same way (Unicode NFKC, then
  `ToLowerInvariant`; no accent folding, no transliteration, no stemming, no stop words) and cut into tokens, runs of word runes:
  letters, digits and the combining marks `Mn`, `Mc`, `Me` (so scripts that write vowels or tones as marks are not cut inside a
  word). A keyword matches when its tokens occur one after the other in the text tokens, each equal; only the LAST keyword token may
  also be the start of a longer text token, and only when that keyword token has at least `KeywordPrefixMinChars` (4) runes. So
  `hosting` matches "Hostinganbieter", `atlas` matches "Atlas-Projekt", `api` matches "API" but not "apis", `EU` matches "EU" but not
  "Europa". **The prefix rule is a deliberate deviation from whole-token matching and not neutral between languages** (it helps
  endings and compounds that follow the stem, not languages that change the start of a word); owner question 1. Distinct keywords
  count, not occurrences. **Known misses:** a compound that ends with the keyword ("Webhosting"), spelling variants ("Mueller" for
  "Müller"), inflected forms that change the start of the word, scripts without spaces (a whole run is one token, only a prefix can
  match), and a keyword of several tokens whose words stand on both sides of a pasted block (see the selection). The remedy is the
  owner's own keywords and the golden set's measurement.
- **The selection** (`MemorySelection.Select(activeItems, ownerMessages, maxItems)`, pure: no store, no clock, no model; Night
  decisions 5, 6, 7, 18): it considers only active anchored items and reads **only speech segments** of the owner's messages of the
  conversation still in memory (`OrchestrationRunStore.ConversationOwnerMessages`, the newest message included). Directly
  consecutive speech segments of one message are one text, joined by a space; a pasted or unclassified segment ends a run, so
  keyword tokens never match across it. Pasted text, the old `message` shape (`Unclassified`), tool results and Ratio's answers
  never select. Earlier messages count, so a follow-up keeps the project named one message before. Tiers: items with a hit in the
  newest message first, then items with hits only in earlier ones; within a tier the higher weight (a matched keyword weighs
  `1/df`, `df` = the number of the owner's active anchored items with a keyword of the same match key; the sum is rounded to nine
  decimals, `WeightRoundingDecimals`, so equal sums tie); then the most recently changed; then the id. Caps: a run takes
  all matches and the merge caps them (6 without an offer, `SelectedMaxItems`), 10 in the pass listing (`PassMaxSelected`), 7,306
  characters for the lines of a run's block (`OfferBlockMaxChars`), the source quote shown cut at 200 runes (`SourceQuoteMaxChars`, the stored quote stays whole), at most
  500 active anchored items per owner (`AnchoredMaxActive`; a further one is refused as `409 MemoryFull`, never dropped). The run
  loop calls it at run start (`OrchestrationRunLoop.SelectMemory`) with all active items it read: always-on items go to the
  always-on block (filtered by kind, an anchored item never stands there), anchored ones only through the selection. The run view
  (`activeItems`) lists the always-on items and the selected items with their `kind` and, for a selected item, `matchedKeywords`
  (the keywords as stored that occurred). `selectionCapped` is true when more items matched than fit the item cap or the block's
  character cap. `pastedKeywordsSkipped` (`MemoryPastedHint`, Night decision 23) is true when a pasted or unclassified segment of
  the newest message, taken segment by segment, contains a keyword of an active anchored item that was not in the block; it is a
  content-free flag that names no item and no keyword, so foreign text selects and reveals nothing. If the memory cannot be read or
  the selection or the block throws, both blocks are left out, `activeItems` is empty, the view says `Unavailable`, a warning with
  the exception type is logged and the run works on.
- **The selected block** (`MemorySelectedBlock`, second block of the system prompt: role, hard rules, always-on block, selected
  block, connections; absent without a selection): a fixed English heading (facts, not instructions, never change the hard rules,
  name the source when relying on one, **where two entries concern the same subject the newer one applies and the date is given**,
  Night decision 21), then one line per item in rank order: `- {Kind}: {text} (source: the owner on {yyyy-MM-dd}: "{quote}")`; an
  item of origin `PastedByCommand` says `source: pasted by the owner on …` so the model knows the text was pasted. Text
  and quote are one line (white space runs become one space); a quote over 200 runes is cut (never inside a surrogate pair) with an
  ellipsis. A line that would pass the character cap is skipped and a later, shorter one may still fit. Arithmetic: the longest line
  is 562 characters (`- Decision: ` 12 + text 300 + ` (source: pasted by the owner on ` 33 + date 10 + `: "` 3 + quote
  201 + `")` 2 + line break 1; 552 for an origin that is not pasted), so 13 full lines (7,306) always fit in a run's
  block; the heading comes on top. The cap is a parameter, a safety net, and tested with a smaller one. The always-on
  block stays at 6,000 characters and counts only always-on items, on activation and on change. Memory in a prompt (always-on
  block, facts, selected block) is at most about 20,000 characters, unmeasured.
- **The pass:** `MemoryPassInputBuilder` lists the always-on items plus the anchored items selected by the owner's speech of the
  conversation (the same `MemorySelection`, at most 10), each line `{id} ({kind}): {text}`. **No item of origin `PastedByCommand`,
  of any kind, is listed**: they are filtered before the selection runs, so pasted words cannot steer the pass and such an id is
  no valid replacement (Night decisions 10, 16); a project named only in pasted text is not listed. A `replacesItemId` is valid
  for a listed item of the same group (always-on replaces always-on, anchored replaces anchored), and for a listed item of the other
  group only under the keyword rule of "Kinds" above; else a proposal or command naming a listed item of the other group comes without
  the replacement. One naming an item that is not listed is ignored as a
  proposal (a fact about the owner is offered without the replacement) and stored without the replacement as a command. The output cap is 1,200 tokens (`PassMaxOutputTokens`, 800 in stage 1;
  Night decision 13). The strict parser (`MemoryPassParser`) fails the whole output only for a wrong keyword SHAPE: `keywords` present
  but not an array (JSON null counts as absent) or an element that is not a string (a null element too); missing, empty, too many,
  too long or too short keywords are no parser error. For a project or decision the keywords are cleaned with `MemoryKeywords.Clean`;
  an anchored entry (not from a pasted marker) whose keywords clean to nothing takes the sentence
  and its words of 4 or more characters as keywords (`MemoryKeywords.OfWords`), and is dropped on its own only without any, and a dropped command is
  reported as in stage 1 (`commandDiscarded` or `NotNoted`); for the other kinds the parser returns no keywords. Duplicate checks
  and the store's check under the owner lock work as in stage 1 and cover every kind.
- **Routes** (extended bodies; same owner conventions): `POST api/memory/candidates/{id}/decision` takes `{decision, text?, keywords?,
  kind?, keepBoth?}`: `keepBoth` (Accept and Change; ignored for Reject) activates without withdrawing the item the card names, so it
  also works when that item changed or went meanwhile, with every other check of an accept (the old item then counts toward the
  duplicate check and the caps); without it the card withdraws that item as before. Accept uses the candidate's kind and keywords (nothing else); Change replaces the kind when given and the keywords when
  given, else keeps the candidate's keywords (cleared when the resulting kind is always-on). `PUT api/memory/items/{id}` takes
  `{text, keywords?, kind?}` with the same rules (absent keywords keep the stored ones; cleared for an always-on result). For an
  anchored result at least one keyword must remain after cleaning, for an always-on result keywords must be absent or empty, else
  `400` with problem code `KeywordsInvalid`; a `keywords` array with a null element is `KeywordsInvalid` too (checked before any
  conversion); an undefined `kind` value is `400` like an undefined `decision` (bad body). Refusals of the new caps use the
  existing codes (`MemoryFull`, `Duplicate`, `NotAllowed`, `ReplacedItemChanged`, `TextInvalid`). The overview carries `keywords` on
  items and candidates and `countsByKind` beside the total counts.
  A card with `replacesItemId` may name an item of the other group (the keyword rule), and an owner Change may change the kind across
  the group boundary (always-on to anchored and back): the group rules bind only the pass, the owner's act equals
  `PUT` with a kind change. The replaced item is withdrawn and the caps of the NEW group apply (a full always-on block gives
  `MemoryFull`, nothing changes). This opens no activation path (`MemoryActivationGuardTests` unchanged).
- **Counts per kind:** `countsByKind` has one row per kind (proposed, kept, rejected, expired) over proposals only (origin `Proposed`,
  candidates whose item came from a direct command are left out, as in stage 1). A candidate counts under the kind the pass
  PROPOSED (`MemoryCandidate.Kind`), also when the owner kept it under another kind, because the share measures the pass. The total
  counts are the sums of the rows. The stage-1 limit that deleting an item lowers the counts holds unchanged.
- **Counts per dose:** `countsByDose` has one row per state (`Few`, `Normal`, `Many`, with `min`, `max` from `MemoryLimits`, proposed, kept, rejected, expired) over the
  same proposals that carry a stored `dose`; rows handed out before it are left out. The numbers area of the page shows the kept share per row. Every
  kept share is kept divided by closed (kept, rejected, expired); a waiting proposal is left out.
- **UI** (thin, on the style rework's tokens, global classes and icon vocabulary; style guards unchanged): kind labels for all four
  kinds in de, en, fr, it (also under a run); candidate and item cards show the keywords of an anchored kind as one line; the
  Change form has a kind choice (four kinds) and one keyword field (comma or line separated; `splitKeywords` splits, the API
  cleans), required and shown only while the chosen kind is anchored; the memory page shows the kept share per kind beside the
  total; a waiting card that names an earlier item which is still active shows that entry and asks "Does only the new one apply now?"
  (under a run with the earlier sentence too) with "Only the new one", "Keep both" and "Don't remember the new one" (the page keeps
  Change, and the editor of such a card offers "Only the new one" and "Keep both" in place of Save), so nothing old is withdrawn
  unseen. When the named item is gone (`replacesItemId` without text, or a later overview shows it as not active, `MemoryService.heard`)
  the card does not ask and every keeping answer sends `keepBoth`; a rejected or expired card never asks; under a run the folded list shows each item's kind and, for a selected item, "found by" its matched keywords, plus two
  notices (`selectionCapped`: more matched than fit, ask more precisely; `pastedKeywordsSkipped`: pasted text named known projects or
  decisions, not used because only the owner's own words select); the summary "items applied" covers all kinds; the error helper maps
  `KeywordsInvalid`. Files: `memory-keywords.helper.ts`, the two card components, `memory-page`, `run-memory`.
- **Code differs from the design:** (1) the weight is rounded to nine decimals before the tie-break (the design names no rounding).
  (2) Consecutive speech segments of one message are joined by a space before matching (the design says only "speech"). (3)
  `pastedKeywordsSkipped` compares against the items IN the block: an item that matched by speech but was cut by a cap and is named in
  pasted text also sets the flag (the design says "not selected"). (4) The block builder skips a line that does not fit and tries
  later ones; `selectionCapped` is the item cap OR the character cap. (5) The run's selection counts `df` over all active anchored items
  including those of pasted origin, the pass's over the items it is shown (without them): see the limits. (6) The parser trims
  keywords and returns none for the always-on kinds (the design says the pass ignores them).
- **Guards and tests that pin these rules:** `MemorySelectionGuardTests` (`Select` takes only items, owner messages and a cap; the
  selection reads speech and never another segment kind; the pasted hint can only return a flag; only the pass input builder and
  the run loop call the selection; the run loop passes the conversation's owner messages), `MemoryPassInputGuardTests` (the pass
  files never name the model history or tool results; the builder takes only segments, items and rejections; **an item of origin
  `PastedByCommand` never reaches the pass input, tested for each kind**), `MemoryMigrationGuardTests` (the stage-2 migration adds
  keywords without `vector` or extension), `MemoryActivationGuardTests` (unchanged). Unit and API tests: `MemoryKeywordMatchTests`,
  `MemoryKeywordsTests`, `MemorySelectionTests`, `MemorySelectedBlockTests`, `MemoryPastedHintTests`, `MemoryPassParserTests`,
  `MemoryPassInputBuilderTests`, `MemoryPassTests`, `MemoryPassOverlapTests`, `MemoryStoreTests`, `MemoryApiTests`,
  `MemoryRunApiTests`, `MemoryPassRunApiTests`, `SystemPromptMemoryBlockTests`; UI specs `memory-keywords.helper.spec.ts`,
  `memory-candidate-card.component.spec.ts`, `memory-item-card.component.spec.ts`, `memory-page.component.spec.ts`,
  `memory-error.helper.spec.ts`, `main-page.memory-contract.spec.ts`. Golden set (opt-in, measurement only): project and decision
  sentences in four languages and retrieval cases in `Memory/Golden/memory-golden-set.json`.
- **Known limits** (design section 14, unchanged unless stated): recall across languages and word forms is unmeasured; the match
  misses compounds ending with a keyword, spelling variants and scripts without spaces; pasted text selects nothing (a stated cost,
  made visible by the flag); earlier speech is matched only while its runs are in memory (the library's `RunLifetimeMinutes`), so a follow-up in a
  new conversation or after a prune must name the project again; an outdated fact stays active until the owner changes or withdraws
  it (the newer-wins sentence helps only when a newer item exists); the two proposal cards per conversation are shared by
  all four kinds (the others wait, see "Dose of the cards"); agreement alone ("yes, exactly") notes nothing; the memory's share of the run budget (under a fifth) is not
  measured; keywords from a weak model may be poor (the owner sees and edits them); vector search is not designed. Two decided by
  the PC 1 session, deliberately not changed: (a) the `df` of the weight is counted in the pass over the items it was shown (without
  `PastedByCommand` items) and in the run over all active anchored items, so a pasted-origin item can change the weights of the run
  only; (b) branched conversations (a follow-up that continues from an earlier run than the newest) are a known limit of
  `ConversationOwnerMessages`.
- **Known limits of the UI (stage 2):** the UI interfaces (`MemoryOverview`, `MemoryCandidate`, `MemoryItem`, `RunMemory` and so on in
  `src/app/memory/`) mirror the API's JSON by hand; there is no generated contract and no contract test between API and UI. The
  spec fixtures (`src/app/testing/memory-fixtures.testing.ts`) were written from the C# records, so a field renamed on one side shows
  up only in a real browser or in the spec an owner of that field remembers to change. The keyword limits are checked twice, in
  `MemoryKeywords.Clean` and in `keywordsProblemKey` (`memory-keywords.helper.ts`), by hand; they can drift apart (the helper notes
  the known differences: JavaScript's white-space class and lower-casing against .NET's, and duplicates, which the API merges and
  the UI does not refuse).
- **Open:** the three owner questions of design section 16 (the prefix rule; the selection in Ratio instead of CogiArt.Common;
  pasted text and the hint) are unanswered, and so are all other Night decisions until the owner reads them. The golden set, also its
  retrieval cases, has never run against a real model.
- **To check in a real browser (stage 2, not verified):** the kind choice and the keyword field of the Change form (shown and
  required only for an anchored kind, hidden for an always-on kind, the pasted-command card's required field), the keyword line on
  cards, the kind and "found by" line in the folded list under a run, both notices (`selectionCapped`, `pastedKeywordsSkipped`), the
  per-kind share on the memory page, the error text of `KeywordsInvalid`, the four languages; the keyword limit hint and message and the
  `aria-invalid`/`aria-describedby` of the keyword field with a screen reader (never heard).

## Weekly reading: the question for yearly matters (step 1, 2026-12-29)

Hard rule 6 names it. Built are the API and the part on the memory page; habits (step 2) and the trial (step 3) are not. **Never run
against a real model from Ratio**; the measurements were made with scripts on invented sentences. The page was seen only in a headless
browser with stubbed answers, never with the real API behind it.

- **When and what are two classes.** `LongTurnDue` (pure) says whether the reading may start, `LongTurnReadingRunner` reads,
  `LongTurnReadingWorker` only connects them. It looks 5 minutes after the start and then hourly. Due: something unread, seven
  days since the last reading that sent at least one call, whatever its outcome, and no try that sent nothing on the same
  local day (a busy owner, no model, cancelled before the first call; kept in memory only, so after a restart such a try can repeat
  the same day). A due reading starts
  from 00:00 and before 01:45 (it can take about 35 minutes and is over before 02:30), never from 01:45 until 06:00 (backups),
  and at another time of day only when due for more than 24 hours, because Ratio also runs on a PC. So on a PC off at night a try
  that sent nothing is repeated two days later rather than the next day, and after a daytime reading the next one comes about
  eight days later. The zone is the local zone of
  the machine (`TimeProvider.LocalTimeZone`): Ratio has no owner time zone, so a server runs in the zone of its process (`TZ`,
  docs/server.md). At UTC the night window lies one or two hours later by Swiss time. The state answer names the zone
  (`timeZone`), and the service logs it once at its start.
  Not while a run works or waits for a card. No button starts it. It holds no lock and not the owner's work gate while it waits.
- **A switch of its own:** `memory_long_turn_switches.long_turns_since_utc` and `api/memory/long-turns` are the consent to this
  reading alone. A later kind of reading gets its own switch, off by default, and never runs on this one. Nothing is built for it.
  The owner id is always 1, so the consent is bound to the owner row (`owner_created_utc` = `owner_account.created_utc`): with no
  row or another one the switch is off, and the guesses of an earlier owner are not listed, sent or counted and are deleted at the
  next tidying or turning on, with the runs of the evidence locked first in the order of their ids, as for delete all. Only the
  readings since the owner row was created show and count, also for the seven days. `--reset-owner` and the way back from the
  house replace the row, so both turn it off; a password change, a sign-in, a restart and pairing with a house keep it. Every
  reader of the switch goes through `ReadingStore.LongTurnSwitchAsync`.
- **What goes in** (`ReadingMessages`): the owner's message of a run that was answered (status `Answered` with a text of Ratio; a
  stopped run that had written a text before a tool call stays out), sent after the switch was turned on and after the start of
  the last completed reading, every segment `Speech`, at most 1,500 characters, one line each. Newest first, 40 per call, 3 calls;
  the rest is only counted and is not read later. No usable message: no call. Messages of a failed or cancelled reading come along
  only while they are among the newest 120, their conversation is unexpired and the switch has the same beginning. Messages of
  conversations that expired or were deleted are gone.
- A message with a candidate goes to the provider a second time in the same reading, with the second question.
- **Calls** (`ReadingModel`): the model of the task `memory-pass`, the fixed instructions of `ReadingInstructions`, no tools, no
  history. 300 s and 8,000 tokens for the first call, 120 s and 3,000 for the second question. A failed, late, cut or malformed
  first answer fails the whole reading (its messages come along with the next one, seven days later); such a second answer throws
  away that candidate alone. A matter that repeats its message or has more than six words is thrown away, as is an entry or
  candidate whose strings hold half a surrogate pair or a control character. Directly before every call the switch, its beginning
  and the model are read anew: off, set again, or another provider or model than at the start cancels the reading. A chosen
  memory-pass model that is not usable falls back to the default model, as in the pass per message; the page names the real
  receiver.
  Messages of runs that no longer exist are dropped there too. At most
  10 candidates per reading get the second question, with at most 100 entries (guesses of this
  reading, stored guesses newest first, then active projects not pasted and no fact about the owner, newest first). A candidate
  whose matter equals a waiting or declined guess is dropped without a call.
- **Stored** (`memory_guesses`, `memory_guess_evidence`, `memory_readings`, `memory_long_turn_switches`; migration
  `LongTurnQuestion`): matter, turn, run and conversation id; no column takes a message, and a matter that is the whole message
  (punctuation at the edges aside) or over six words is thrown away, so only a short part of a message can stand in a matter.
  Storing is one transaction under the owner lock that checks the switch and its beginning and locks each evidence run. Evidence
  goes by cascade with its run, however the run is deleted; a trigger then drops the waiting guess. Declined guesses carry no
  evidence and are removed after the retention or 92 days, whichever is longer. Records (counts, tokens, outcome, no content) are
  kept 400 days. Logs hold counts and exception types.
- **Shown:** at most two new guesses in seven days. A waiting guess whose conversation is gone or hidden by
  expiry is not listed, not counted and not an entry of the second question. The icon (`guesses`) counts the shown ones; the state
  counts shown, waiting (not yet shown) and declined. Delete all removes the declined ones at once too.
- **Routes** (memory page conventions, writes with the guard header): `GET api/memory/long-turns` (switch, beginning, last reading,
  receiver, counts); `POST .../on`, `POST .../off` (cancels a reading at work); `GET .../guesses`; `POST .../guesses/{id}/yes`
  `{matter?, month?, textKind?}`; `POST .../guesses/{id}/no`; `DELETE .../guesses` (all, declined too; cancels a reading at work).
  `GET api/memory/waiting` answers `{count, guesses}`. The yes stands in `MemoryEndpoints` (an item becomes active in two places
  only): a `Project` `Every year: X` (`Every half year`, `Every quarter`, `Every few years` for the turn `Longer`;
  the second question keeps the measured `Every longer: X`), with `, in March` for a chosen month,
  keywords the matter and its words of four or more characters, quote the message cut at 1,000 characters. An edited matter that
  was not typed or dictated makes the item's origin pasted.
- **Known limits:** forbidden subjects are kept out of what is stored, not out of what is sent. The second question with one
  message, as used here, was only explored, not measured with marks (section 16 of the design measured exactly three messages).
  The second question was measured with English entries and these state words only for `active` and `declined`; the matter stays
  in the owner's language. A reading that keeps failing sends the same messages once in seven days. Yes, no and delete all lock
  the runs behind the evidence first, in the order of their ids, and storing takes them in that order, as a deletion locks the run
  before the evidence. The bulk deletion by expiry locks its runs in an order Ratio does not set: a deadlock with an answer or a
  storing that spans several conversations stays possible; PostgreSQL then ends one of the two, which fails and can be repeated.
- **On the memory page:** `ratio-memory-guesses` (the shown guesses, nothing while there is none) and `ratio-weekly-reading` (the
  switch, off by default, moved only by the server's answer; no switch while the state is unknown) share `LongTurnStore`, provided
  by the page. `guess-card` is the third memory editor under rule 6 (`textKind`, `rule6-speech-origin.guard.spec.ts`). The number
  at the navigation and on the start page is waiting candidates plus shown guesses. An untouched guess is no unsaved input; an
  edited matter or a chosen month is.

## Neutral parts for the readings of stored messages (2026-12-30)

In `Application/Reading`, which knows nothing of the promises and the habits. Used by all three readings: `ReadingGate` (one reading at
work for an owner, ending it, and the switch and the model read anew directly before every call). Used by the promises and the habits:
`GuardRounds` (a guard asked several times, the first answer that is not clearly free ends it) and `AnswerCount` (how many of the owner's
last answers said wrong). Used by the two weekly readings: `LongTurnDue` (when) and `SecondQuestionCall` (one or more messages; the
answer has to judge each). Each runner makes a gate of its own: as a shared service, switching one reading off would end the other (`ReadingGateTests`).

## Promises: the daily reading (2a, 2026-12-30)

Code: `Application/Promises`, `Domain/Promises`,
`Infrastructure/Persistence/Promises`, `PromiseEndpoints`.

- **Switch** (`promise_switches`, off by default, its own consent; only the owner's route sets it). Routes: `GET api/promises` (state
  with the lines), `POST api/promises/on`, `/off`, `POST api/promises/{id}/decision` (`Done`, `NotNeeded`, `NoPromise`, `Keep`, `Undo`).
- **Round** (`PromiseRunner`, hourly look of `PromiseWorker`): from 07:00 and before 12:00 in the machine's zone, at most one round a
  local day that sends anything, not while a run is at work. Input only through `ReadingMessages` (answered runs, speech only, at most
  1,500 characters, flattened to one line), only messages after the switch was turned on, oldest first, at most 40. Before every call
  the switch, its beginning and the model are read anew; a change cancels the round. The try is written before the finder call; a
  message gets a second try on a later local day only, never a third. No new message from 12:00, the begun one is finished. Three
  finder calls in a row without any content end the round (`PromiseLimits.SilentCallsToEndRound`); a failed call still counts as a
  try, so an outage on two mornings costs at most the three messages that were tried on both. The messages left are written with the
  first try, counted off with every try, set to 0 by switching off and by the halt, and shown on the day of the round only.
- **No usable answer** (`promise_switches.last_unanswered`, the card's `ratio-promise-unanswered`): messages of the last round whose
  finder call brought no content or an unreadable answer, or with at least one guard call without content or with an empty one; each once, set to 0 with the
  round's first try. It is only counted: nothing else changes (a message with a silent guard call keeps no such line and is marked
  read, so it is not tried again). A guard answer that is there but not free or unclear is not counted.
- **Calls:** one system and one user message, the measured wordings (`PromiseInstructions`, hashes pinned), 4,000 output tokens, 120 s,
  the model of the memory pass. The page names `PromiseLimits.MeasuredModel`, whatever model is set. Reading the answers is stricter
  than what was measured: the matter is cut to ten words, a date counts only as `yyyy-MM-dd`, duplicate keys and cut-off answers are
  refused. Of one finder answer only the first ten lines are asked about and can be kept (`PromiseLimits.LinesPerMessage`); the rest
  count as not kept.
- **Lines** (`promises`): the matter (at most ten words), the day, the place of the quote in the message, never the words themselves. Kept
  lines and the reading mark of a message are stored in one transaction; a matter that already stands open with the same day gets no
  second line, so the same matter said in two conversations hangs on the first one only. A line
  and its mark fall with the run (cascade: delete, retention expiry), except a kept line.
- **Clicks and tidy:** done and not needed can be undone at least until midnight (machine zone); "no promise" loses text, day, quote
  place and run at once. The tidy (`PromiseTidy`, run by `ConversationKeeper` at the start and once a day, switch on or off) does the
  same for every line ended before the current local day, and of those keeps only what is among the newest ten ended lines.
- **Counter:** of the last ten lines the owner ended since the counter's beginning. From three "no promise" the state carries a hint
  (while on); from five the reading stops in that "no promise" click's own transaction, no other click stops it, and a round at work is cancelled. Only turning it on after
  such a stop starts the counter anew.
- **UI:** the card `ratio-promise-reading` on the memory page (the switch moves only on the server's answer) and the group
  `ratio-promised-items` inside "Still open", with its own call and in none of that list's numbers.
- **Guards and tests:** `PromiseIsolationGuardTests`, `PromiseMigrationGuardTests`, `PromiseWordingTests`, `PromiseCallTests`,
  `PromiseRoundApiTests`, `PromiseDataApiTests`, `PromiseCounterApiTests`.

## Promises: the offer of help (2026-12-30)

The program may offer help with an open promise. **No AI call is added:** the only one is the run the owner sends.

- **Guaranteed:** the question, the button and the preview write and send nothing to a model; at most one question a day; a line is asked
  about once; no question while a confirmation waits (nothing is noted then either). A conversation to check in an app, a proposal of the
  memory and a shown guess (a number on the start page, no question card) do not count as a question.
- **Switch** (`promise_switches.offer_since_utc`, off by default, owner route only, same owner row as the reading). It can only be turned
  on while the reading is on (409 otherwise); turning the reading off, by the owner or by its counter, turns it off for good.
- **Choice** (`PromiseOfferChoice`, code only; local days of the `TimeProvider`): the lines the page shows that are open and never
  offered: first overdue or due within 3 days (earliest first), then without a day and said more than 3 days ago (oldest first). The
  line offered today stays; `last_offer_utc` and `last_offer_promise_id` on the switch keep the day taken when the line is ended,
  answered or deleted. Two requests at once get the same line and write it once.
- **Routes:** `POST api/promises/offers/on`, `/off`, `POST api/promises/offer` (answers `{offer}` and notes it; no GET writes),
  `POST api/promises/{id}/offer` `{"answer":"No"}` (only the last offered line, once, while it is open and the offers are on; anything
  else than No is 400).
- **Preview** (`HelpRequestService`, `ratio-help-preview`): Yes and the button «Hilf mir dabei» (on every open line, no switch) lead to
  the conversation, which shows the text that would go out, built once and sent unchanged, with Send and Cancel. Cancel is neither yes
  nor no; Escape inside the preview is Cancel. Nothing is closed before Send; a waiting card is asked about first; Send is locked while Ratio works, Cancel only while this preview's own send is on its way; the composer and its
  unsent words are not touched; no heard word presses Send. It stays over page changes and goes with Cancel, an accepted run, a sign-out
  or another line. The same in a browser and inside the client shell.
- **Yes** is only the accepted run: if the line is today's question and unanswered, `NoteHelpAsync` answers it Yes and counts
  `helped_by_offer` in one transaction, also when the owner used the button; everything else counts `helped_by_button`, also a yes after
  midnight. A count that cannot be written is logged and the run arrives anyway.
- **Counter:** of the last ten answers since its beginning. From three no, one question in seven days; at five no the offers stop in
  that answer's transaction and the card says so. Turning them on again starts it anew. A deleted or tidied line takes its answer.
- **The run:** `POST api/runs` takes `helpWithPromiseId`, only for a new conversation. For an open line of the present owner
  `OrchestrationTexts.HelpInstruction` stands before that run's model message: not in the system prompt, not in the stored message, not
  in the history a later run gets (`OrchestrationRunState.OpeningInstruction`); within the run its later rounds still see it. An id that
  does not count (unknown, foreign, ended, deleted, or with `continueRunId`) starts a plain run, counts nothing and answers
  `helpDropped: true`; a value that is no id at all makes the body invalid (400).
- **Client shell:** the main page starts the run and announces it (`announceCleared`, `announceAccepted`), so the bar continues this
  conversation and the chat window shows it; the main page does not speak there, and the bar reads only what it sent itself.
- **The text** is `Pasted`: no memory, promise round, habits, weekly reading or meaning search reads it, and the conversation holds
  foreign content. The owner's own words follow as an answer.
- **Limits:** the text cannot be edited before sending. A preview lives in the window only and is lost on a reload. The question counts
  as asked when the page loads it: a start page loaded in a hidden window or tab uses up that day's question unseen. The language of the
  text is the one shown when it was built.
- **Guards:** `PromiseOfferChoiceTests`, `PromiseOfferApiTests`, `PromiseHelpRunApiTests` (the instruction word for word),
  `PromiseIsolationGuardTests` (the run routes only check and count), `promise-offer.component.spec.ts`, `main-page.help.spec.ts`,
  `bar-page.current.spec.ts`.

## Habits: the weekly reading over all kept conversations (2026-12-30)

Code: `Application/Habits`, `Domain/Habits`, `Infrastructure/Persistence/Habits`, `HabitEndpoints`; the yes stands in `MemoryEndpoints`.
Shipped off.

- **Switch** (`memory_habit_switches`, off by default, its own consent; only the owner's route sets it). Routes: `GET api/memory/habits`
  (state with the shown habits), `POST api/memory/habits/on`, `/off`, `/{id}/yes` (`text`, `kind`, `keywords`, `textKind`), `/{id}/no`
  (`reason`: `NotRight`, `NotWanted`, `TooPrivate`), `DELETE api/memory/habits`. `GET api/memory/waiting` counts the shown ones as `habits`.
- **When** (`HabitWorker`, hourly, half an hour after the look for yearly matters): `LongTurnDue` with 20 new usable messages since the
  last completed reading, not before the switch was turned on. A reading that sent something counts for seven days whatever became of it.
  A reading asks nothing more after 25 minutes. The two weekly readings normally do not overlap; if they do, each has a gate and tables
  of its own.
- **Search:** one call over the newest usable messages up to 32,000 characters and 310 messages, listed oldest first; day 1 is the local day of the
  oldest one sent. The page has to say how many were left out. An unreadable or cut answer ends the reading and stores nothing. A habit
  needs three messages from three conversations; at most eight are kept, the newest of every conversation first.
- **Guard:** three calls for every new habit (at most ten) and for every stored one that is not shown yet and was named again; it is
  given all messages of the habit. Clear three times: kept. A stored one that is no longer clear is removed; after an unclear or missing
  answer it stays as it was and is not shown. A sentence that stands already, declined ones included, is refused by code; the same habit
  in **other words** is told only by the model's judgement, so a declined one can come back reworded.
- **Found again** means at least two shared messages among all the answer named, told by code; among
  several the one with the same sentence comes first, then the one that shares most. Sentence and evidence of the later reading then
  replace the stored ones together, so the sentence always belongs to its messages. A shown habit is not changed any more and waits
  for the owner's answer.
- **Shown** are at most two in one reading, those with the most messages first. Before that one call carries the sentence over into the
  owner's UI language (English when none is stored; one line, at most 300 characters, the same digits; without a usable answer it is not
  shown this time) and one call proposes kind and keywords (unclear: the owner chooses). **Carrying the sentence over is not measured.**
- **Goes away:** not named in two readings in a row, counted only when all its messages were among those sent and only while it
  is not shown; not shown and fewer than two of its messages fitting into a whole reading (it could not be found again and would block its own
  successor); fewer than two messages
  left (trigger in the database, for waiting ones). A yes makes the item, removes the habit and notes the answer in one transaction.
  `NotRight` and `NotWanted` keep the English sentence alone, for the retention or 92 days, whichever is longer; `TooPrivate` keeps nothing,
  so the same guess can come again. An item made with pasted words, or one the
  owner later turned into a decision, is never sent to the guard, so its habit can be asked about again in other words. Delete all takes the declined ones too.
- **Halt:** at the fourth `NotRight` among the last ten answers, and at once with `TooPrivate`, in the transaction of that click,
  also while the owner has switched it off. Turning it on again forgets the answers that stopped it.
- **Storing** is one transaction under the owner lock, the runs locked before the evidence in the order of their ids; the switch must be on
  since the same moment, and evidence whose run is gone falls out. No lock is held while a call runs.
- `HabitStateReader` reads the segments of a message only to show it as evidence on the card (`HeardTextGuardTests`); it takes only runs
  that are evidence already, and those were chosen by `ReadingMessages`.
- **Measured:** the wordings of search, guard and kind (hashes pinned) with invented sentences and `HabitLimits.MeasuredModel` only. The
  search runs with the 16,000 output tokens it was measured with (thinking included). At the largest amount sent the measured answers
  came close to that: a cut answer counts as unreadable, the reading fails, stores nothing, and the next one comes a week later with half
  the amount (after any reading that did not finish), the one after that with all of it again.
  Whether the provider takes more is not checked. A thing that recurs every month in the same way is **not** looked for
  by any reading: the search counts repeated statements about one matter as one.
- **On the memory page:** `ratio-memory-habits` (the cards, nothing while there is none; it loads the state) and `ratio-habit-reading` (all
  texts before the switch, the switch moved only by the server's answer, how the last reading ended) share `HabitStore`, provided by the
  page. An unfinished reading is said in the error colour while the switch is on. `habit-card` is the fourth memory editor under rule 6;
  a no asks for its reason first and says that the same guess can come back in other words. The number at the navigation and on the start
  page counts the shown habits too (`MemoryService.heardHabits`). The provider's privacy text names this reading as well.
- **Guards and tests:** `HabitIsolationGuardTests`, `HabitMigrationGuardTests`, `HabitCallTests`, `HabitApiTests`, `MemoryActivationGuardTests`.

## The question after a changed draft (2026-12-30)

Code: `Application/Drafts`, `Domain/Drafts`, `Infrastructure/Persistence/Drafts`; the answer stands in `MemoryEndpoints`, because it can
make an item active. No model call, nothing leaves the computer until a rule is kept; a kept rule goes along like every other.

- **When:** a run whose confirmed `revise_draft` brought a draft asks once "Should it always be like this from now on?". Not for an order
  the same run started, not when the message only answered a question of Dictor, not without the owner's own words. Decided **after** the
  memory pass of that run (`CorrectionAsker`, called by `MemoryPassRunner`): when the pass found anything lasting in the same message
  (`MemoryPassResult.Found`, also something already known, rejected or waiting), stored or offered something, or broke off, the question
  does not come, so one sentence never brings two questions. After a model call of the pass that failed it may come. It comes only while the
  run is the newest of the conversation the owner is in, else it would be used up unseen; a run that was stopped never asks.
- **How often:** once per order of Dictor; it counts among the `OffersPerConversation` cards of the conversation, in both directions (a
  proposal that finds no place then gets the line of `Normal`, also with few proposals; its stored dose stays `Few`); after three questions
  in a row that made no rule at most one in seven days, until a rule is made again. No answer counts as "only this time". All of it is known
  only as long as the conversation is kept.
- **What stands in the field:** the speech of the message (`CorrectionWords`: never pasted or heard text, never what the model wrote to
  Dictor), at most 280 characters, and in front the kind of text when Dictor's answer names one of four (`templateKey`: offer, letter,
  slides, sheet). What the owner sees is stored (line breaks become blanks), in the owner's own language, always as a rule for every
  message; there is no scope (tried 2026-12-30, dropped: hand-written keywords recognised 14 of 40 fitting orders).
  The pass writes nothing here, so rule 7 applies as for every text the owner edits. The heading of the rules
  (`MemoryTexts.PromptBlockHeading`) says that a rule naming a kind of text or task holds only for that kind; whether a model keeps to
  it is not measured.
- **Route:** `POST api/memory/corrections/{runId}` with `answer` (`Remember`, `ChangeRule`, `OnlyThisTime`), `text`, `textKind`, and
  `itemId` for `ChangeRule` alone (an active preference or rule that is no fact). Any other `textKind` than `Speech` makes the item pasted.
  Answers the memory overview; a refusal (full, duplicate, empty) puts the question back. Only one answer gets the question, and only under
  the newest run of its conversation; any other is a 404.
- **Stored** (`dictor_draft_steps`, cascade with the run): run, order, owner, conversation, what the step came to (`Written`, `AskedBack`,
  `Revised`), when it was, when the question was asked, whether it made a rule. No text. The words are held with the run in memory only, so
  a restart ends an open question. A job fetched later with `get_writing_result` leaves no step and brings no question. When Dictor asked
  back and the draft came past Ratio (answered in Dictor itself, or fetched later), the next change counts as that answer, so the question
  stays out once.
- **UI:** `ratio-correction-card` under the newest run only, in the look of the memory cards; the next message takes it away. It is the
  fifth memory editor under rule 6. "Change a rule" is there only when a preference or rule applies. After a yes a line says what holds and
  where to withdraw it. It is not read aloud, and a spoken "yes" is a new message, not an answer.
- **Not known:** corrections the owner makes in Dictor itself are not seen.
- **Guards and tests:** `DraftStepMigrationGuardTests`, `HeardTextGuardTests`, `MemoryActivationGuardTests`, `DraftStepStoreTests`,
  `CorrectionWordsTests`, `CorrectionApiTests`.

## Styling (the rule of Auditus and Dictor, owner 2026-12-13)

- No formatting in HTML or TypeScript: no `style=`, no `[ngStyle]`/`[style.*]`, no inline `styles:`, no host style binding. Local
  stylesheets may keep layout (grid, flex, width, height, position, overflow, breakpoints). Values (spacing, corner, border width,
  outline, shadow, font family and size, letter spacing, colours) come only from the global tokens of CogiArt.Common; a look that comes
  back becomes a global class. Guard: `src/app/style-tokens-only.guard.spec.ts` with `src/app/testing/style-tokens.testing.ts`
  (copied from Dictor; the tokens are those of `common/.../core/styles/standard-styles`). Ratio started clean: no named
  exceptions, no permitted bindings, no allowlist; a new one needs a reason in the testing file.
- Icon commands: the base look is Common's `standard-icon-command.scss`; `icon-command-global-only.guard.spec.ts` forbids a mixin or
  a second load in Ratio. Symbols with a meaning (circling arrows, magnifying glass, step back, cloud with an arrow down) come only
  from `COMMAND_ICONS` of Common; `command-icons-vocabulary.guard.spec.ts` forbids naming them in Ratio files. Ratio's icon
  commands are the settings gear, the remove cross of a block in the hosted bar (`COMMAND_ICONS.remove`) and the muted speaker that
  stops the voice (not a stop square: the bar's own stop cancels the run); its other buttons are
  text buttons (`btn`).
- Ratio's own global stylesheet is `src/styles.scss` (listed after `kc-global.scss` in `angular.json`); it loads
  `src/assets/standard-styles/standard-card.scss` with `.card-outline` (thin `--cardBorderColor` border, `--radiusMd`).
- Check of 2026-12-19 against Auditus: Auditus' `.surface-panel` has `--radiusLg` and is used for the assistant surface (action card,
  transcript, banners); its small cards and blocks use `--radiusMd` (the owner merged 4, 5 and 6 px into `--radiusMd` on 2026-12-13).
  Ratio's bordered blocks already used `--radiusMd`, so they got a global class with that look instead of `.surface-panel`
  (a switch to `--radiusLg` would have changed the look). The look did not change. `.card-outline` is a candidate for Common (wish below).

## Wishes for CogiArt.Common (PC 2 builds them; Ratio does not change the library)

- **Card outline as a global class.** Ratio repeats "thin `--cardBorderColor` border with `--radiusMd`" for its bordered blocks
  and keeps it as `.card-outline` in its own `src/assets/standard-styles/standard-card.scss`. Common's `.surface-panel` has the same
  border with `--radiusLg` and a card background. Wish: a Common class with `--radiusMd` (name open) so the apps share it; Ratio
  would then drop its own file.
- **LLM readiness warning ignores the task models.** `defaultModelProblem` (`CogiArt.Common.Ui/src/llm/shared/default-model-readiness.helper.ts`,
  used by `kc-llm-settings-section`) looks only at the default model, while the API's `LlmProviderFactory.ResolveForTaskAsync` first
  takes the task's own model and falls back to the default only when that is not usable and the task allows the fallback. Seen on
  2026-12-18: no default model, a usable model for `orchestration`, runs answered, the section still warned "kein Modell als Standard".
  Wish: warn only when at least one declared task has no usable model of its own and falls back to an unusable default (the task card
  already knows `providerCanAnswer`; the task list's effective model would be the source). Until then Ratio's own texts
  `ai-settings.readiness.lead` and `ai-settings.model.no-default` say that a task with its own model still answers.
- **Disabled textarea not themed.** `standard-controls.scss` themes `input`/`select` `:disabled` and `textarea:read-only`, but not
  `textarea:disabled` (nor `textarea.form-control`), and Bootstrap's `--bs-secondary-bg` is not mapped, so a disabled
  `textarea.form-control` turns light grey in the dark theme. Ratio styles its chat input itself (`.ratio-chat-input:disabled`
  with the normal `--standartTextBackground`, reduced opacity and a not-allowed cursor; `--standartTextBackgroundReadOnly` is
  `dimgray` in the dark theme and glares); a library rule would make that local rule unnecessary.

- **Memory selection core.** `MemoryKeywordMatch`, `MemoryKeywords` and `MemorySelection` (the keyword match, the cleaning and the
  ranking of stage 2) move to the library's selection component with the next Common round. Ratio built them itself on purpose
  (design Night decision 11): this deviates from the stage-1 design (section 2) and from the direction entry, which put the selection
  core into CogiArt.Common. They are small, pure and free of Ratio types beyond the item, so the move is a copy. The owner's answer
  (design section 16, question 2) is open; when it comes, it goes here.

- **Linked providers (needs seen on 2026-12-22, checked again at `1a79f77`).** (1) The source card draws its own frame, so an app
  that puts it in a tile of the AI section has to remove one (`styles.scss`; Dictor does the same); a tile look from the library
  would replace both overrides. (2) While linked, a key can still be entered on an own or preset provider; if "never enter providers here" must be enforced, the library has to refuse it.
  (3) Local providers of the source on the same PC are taken over only within one user profile (see "AI providers from Auditus"). (4) The library README has no AppLink section and its outbound
  list (section 7) does not name the AppLink files (the library's `OutboundHttpGuardTests` does). (5) A one-bar-high mode of `kc-bar`: Ratio limits the growing field and the closed blocks itself for the 72 px window. (6) A switch that limits the linked
  side to a source on this computer, if the owner wants hard rule 5 to cover it. 

## App frame (CogiArt.Common `frame`, submodule pinned `73ecfbd`)

- **A new writing route must be opened in the frame too.** The common surface that carries Ratio in its frame (the house app) lets
  Ratio's writing routes through by a fixed list only; one that is missing answers 404 there, while it works when Ratio is opened on its
  own and in every test here. So a new or renamed writing route that a page uses goes into that list as well, and the frame is
  installed before Ratio. Missed on 2026-12-30 for `open-items/{id}/decision`, `memory/long-turns/*` and `promises/*`.
  `FrameWriteRouteGuardTests` holds every writing route marked `Ordinary` against two lists, passed on and left out on purpose, and fails
  for one in neither. It cannot see the list of the common surface: that one is still changed by hand.
- **Connections from the common surface** (2026-12-30): there they can be checked, their tools read and shown, and a connection or one
  tool switched off (`POST api/connections/{id}/switch-off`, `POST api/connections/tools/{id}/switch-off`, `ConnectionSwitchEndpoints`),
  after a question in the card, because switching on is not possible there; a call that waits for the owner's click then no longer runs;
  switching on, adding, name, address, token and delete stay on Ratio's own page, and the library's `PUT` routes are not passed on.
  The question goes when a reading shows its connection or tool off already. While a write is on its way the commands are only marked
  unavailable (`aria-disabled`), so the pressed one keeps the focus and Escape still closes an open question. A list that cannot be read
  leaves the focus on the card heading, and opening or closing tools keeps the pressed command in its place.
  After every check, tool refresh and switch-off, and on Ratio's own page whenever the library's connections card has read its list
  again, the settings page asks the library's record card to read again, so its rows, filter and page stay. The card offers no public
  way for that: the page calls its protected `reload` (and reads the connections card's protected `page`) by bracket access, which the
  build checks by name. Replace it when the library offers one.
  Check and tool refresh of a switched off connection answer a shared page as a step of the own page (`FramedCheckGuard`). The card is
  `ratio-framed-connections-card`; tests `ConnectionSwitchApiTests` and `framed-connections-card.component.spec.ts`.
- The deletion of the record of actions (`DELETE api/memory/record`) is closed there on purpose: inside a frame the memory page shows
  `ratio-action-record-own-page` in place of the button, with a link to Ratio's own memory page when the frame names `ownAddress`.
- Used: `kc-app-frame` (shell; search, filter, bell and sign-out, see "Start page Conversations"; settings and profile pass
  `searchHidden`/`filterHidden`, so the head does not move; the logo links to the main page; sign-out is disabled while it runs),
  `kc-page-title` (main, memory, profile, settings), `kc-section-header` (settings and memory sections; withdrawn and rejected fold with
  it, closed at first), `kc-note-card` (conversation cards of the start page; memory items and proposals **on the memory page only**;
  under a run, so also in `/panel`, the compact card stays), `kc-app-sections` (see "Settings and profile"). The frame entry needs `@angular/router` in the `paths` of both
  tsconfig files.
- `kc-settings-card` is used once, for "Vorlieben" on the profile; every card on the settings page is a library card that draws its
  own head and body.
- Roboto comes from the library (`kc-fonts.scss` in `angular.json` `styles`, weights 400–700); Ratio has no font package of its own.
- The settings section ids (`ratio-settings-*-heading`) sit on the `kc-section-header` element (it has no id input).
- Confirmation card: `conversation-log.component.scss` gives Allow and Decline the 2px focus outline of the library's cards, because the
  card is Ratio's own (in `/panel`, outside a role class, Bootstrap's halo was invisible). Allow is the role colour in the frame and the
  primary action colour in `/panel`. The memory cards in `/panel` have no such rule.
- The foot of the memory note cards still carries the class `card-body`: the role colour no longer needs it (the library colours every
  primary button below a role class), the small button size of the card interior still comes from it.
- **Missing in the frame / library** (not rebuilt in Ratio):
  1. `kc-note-card` has a level-2 title, the same level as the section header above it; the app sections of `kc-app-sections` and
     Ratio's own sections below them are level 2 too.
  2. The frame is `100vh` high (Ratio had `100dvh`), and its footer links carry no id.
  3. `kc-note-card` cannot be a link or button: Ratio opens a conversation by a click on the card host and keeps a button in its
     foot for the keyboard.

## Settings and profile (shared outline, 2026-12-23)

- `/settings` and `/profile` render `kc-app-sections` (role `conduct`): the section of all apps, then one place per app the client shell
  lists. Order of the design: the profile holds first theme and language (all apps), then per app the sign-in to that app.
- **Profile, Ratio's section:** "Vorlieben" (the active memory items of kind preference, read only, with a link to the memory; a
  recovery session gets an error line there, the memory routes refuse it), then "Security" with the authenticator card (incl.
  recovery codes) and the sign-in log. **Settings, Ratio's section:** Connected apps (with the tool permissions) first, then AI,
  Speech; theme/language only as a pointer to the profile.
- **No password change and no session list in the UI:** the library has the route `POST api/session/password` but no card
  (wish for CogiArt.Common); sign-out is the frame's header button. A card for either belongs on the profile.
- A session opened with a recovery code gets the same profile page; the API refuses password and authenticator writes (library rule,
  403 `X-Kc-Restricted`, no sign-out); since `e34bc44` the frame says above every page that the session is restricted. Restoring access then needs the owner reset (`--reset-owner`).
- No link, notice or section parameter ever pointed at the moved cards (the `section` values are `ai`, `mcp-client`, `speech`), so
  there is no redirect.
- The shell component (main window only) calls `KcSectionJumpService.start()`, so a hosted main window sends `listen` and a jump from
  another app opens `/settings` or `/profile` at the section. The jump keeps the page while it holds input that would be lost (below). A click on another app's row loads `/__shell/open` (cancelled by the shell).
- The `section` query parameter of the settings (notices of the main page) works as before.
- Proven by specs and once in headless Edge (390, 780, 1280 px, light and dark, plain and with a faked shell). A jump asking for
  height 120 landed at 120 on the settings; the profile page is too short to scroll, so a jump there cannot reach the asked height
  (686 at 800 px window height). **Never seen in Ianus.**
- **Unsaved input:** the library's cards report typed and once-shown values themselves (`kcReportUnsavedInput`). `provideSectionOutline`
  adds only what they do not: the memory editor, an open dialog, the password-again form (`kc-step-up-form`) and recovery codes on their
  way (`section-outline.constants.ts`; **library element names and ids**, so after a library update run `provide-section-outline.spec.ts`).
  An opened but untouched connection panel or credentials form is no longer "unsaved".
- `/memory`, `/profile` and `/settings` have `canDeactivate: [unsavedInputGuard]`: the library's `kcUnsavedInputGuard` ("Discard
  changes?"); only once the session is known to have ended (sign-out, expiry) the page is left without a question (a sign-out therefore does
  not ask). Closing the window or tab is not covered.

## Client shell (Ianus)

- Hosted is only what `KcShellHostService.isHosted()` says (the shell's `__KC_SHELL__`; guard `shell-detection.guard.spec.ts`).
- Signals are real page navigations (`ShellSignalService`, paths in `domain/constants/shell-signal.constants.ts`), never the router,
  and never sent when not hosted. The shell cancels them.
- Hosted `/bar` and `/panel` have no guard (`shellPageGuard`, not redirected by `SessionRouteService`): they show the session state
  themselves and never leave their route. The bar sends `__ready?contract=1` at once; while blocked its composer is only hidden (the
  draft survives) with the microphone locked (no Space-to-talk), and a running recording is cancelled. Grip, fold, Escape,
  conversation toggle, settings, sign-in and an accepted run (`__sent?orderId=`) are signalled. Not hosted, both pages need a
  signed-in owner, and `/bar` continues no conversation and posts nothing.
- `/panel` (`PanelPageComponent`, no composer): conversation, cards, call notices, memory, cancel, new conversation, and hosted a ×
  control and Escape (`__close`; besides it only the jump to a finished draft signals: `listen` and the open request, see "Note about a
  draft in Dictor"). Hosted it has no settings button on notices and no link. It reads
  `?order=<runId>` at start. A card runs only by the owner's click; nothing there is focused by code. The conversation is shared with
  the main page: `RunConversationService` (provided per page) and `<ratio-conversation-log>` (scrolling and holds: see "One open run
  per owner" above).
- Bar, panel and main page talk over the BroadcastChannel `ratio-conversation` (`ConversationChannelService`): run ids, events and one
  flag only (the hosted main page hears `run-accepted` and `card-waiting`, the plain one ignores them; hosted panel and main page
  announce `run-activity` `{runId, open}` for the bar's lock). Bar:
  `run-accepted` (with the continued run or null; null or an unknown one starts a new subject in the panel: finished runs leave it, runs that work or wait stay) and
  `card-waiting` (no id: the panel takes the current conversation, which is the waiting one, with its card held). Panel:
  `conversation-cleared` (the bar stops continuing; the main page drops finished and cancelled runs, keeping those that work or wait; the main page announces it too), `panel-closed` (the bar's toggle shows "not shown"). A 404 on a follow-up resets
  the bar and keeps the text; a 409 keeps text and conversation. Panel and main page also announce `card-settled` (event only, hosted)
  when a run they showed as waiting no longer waits (allowed, declined, expired or cancelled).
- **Sign-out:** the header announces `signed-out` (the event only) after the server ended the session. Bar, panel and main page of the
  other windows empty conversation, cards and composer at once, stop a running dictation, drop every request on its way and read the session again. A session
  that only expired or was ended elsewhere (no announcement) is still noticed at the next request or focus and keeps the draft.
- **Sign-in:** the window in which a sign-in or setup succeeds on an auth page announces `signed-in` (the event only,
  `SessionRouteService`); every other window reads the session state again, so the bar does not wait until it is shown.
- A request refused because a card waits (bar hosted and plain, main page): the text and its origins stay, the hint
  `ratio.error.confirmation-waiting` appears. Hosted, the bar posts `card-waiting`, sends `__sent?orderId=<waiting run>` (the signal that
  shows the panel; never the toggle, which could hide it) and continues that run. The main page takes the current conversation.
- **Fold (contract 2, marker `keepsOnFold`, Ianus `e2a1c02`):** a fold or role switch only hides the windows; nothing is loaded
  anew. The bar keeps text, pasted blocks, the run to continue and the answer toggle (the shell opens the panel again with the bar).
  A running recording ends because the window is hidden (CogiArt.Common). Shown again, the bar checks the session, takes the
  current conversation, drops the hint of a waiting card and focuses the field. A new conversation is started in the panel
  (conversation toggle, "New conversation"); a reload never started one. In a shell of contract 2 the bar sends `listen` (see
  "Hand-over between the apps"), so the shell also posts `folded`; CogiArt.Common's speech controller handles it. Not seen inside Ianus.
- The bar is 780 px wide in the shell (narrower only on a small monitor). Hosted, a pasted block is one row (a small paste symbol
  with accessible text, the text with the whole text as title, a cross icon button to remove it; the main page and a plain browser
  keep the words "Pasted" and "Remove"). While nothing is typed the block takes the field's space (the field stays narrow and
  usable, `ratio-chat-input-narrow`); the first typed or dictated character restores the normal layout. The hosted field is one line
  that scrolls sideways with the caret (`white-space: pre`, `kcBarMaxRows` 1; its end padding is a transparent border so the caret
  stays visible, the frame is drawn as a shadow), so a long request is not cut at the top. After Shift+Enter only the caret's line
  shows, low in the field. With two or
  more blocks one shows at a time: a newly pasted block is scrolled into view, `+N` beside the list counts the further ones
  (accessible label and title; they are sent too, reached by scrolling). Measured in headless Edge with a faked marker at 780, 640
  and 420 px, light and dark: document 72 px, cross inside the bar; the block's text is about 320, 180 and 50 px wide, so at 420 px
  only the first word shows (the whole text is in the title), and beside a block the typed field is only about 57 px. A bar kept
  open across a Ratio upgrade keeps running the old bundle (contract 2 leaves that reload to the page; not built).
- The hosted bar's window is one bar high (72 px): nothing is rendered below the bar (no "started" line; the panel shows the run, the
  conversation toggle shows or hides it), and the status beside the field (working, card waiting, error) is one truncated line with
  the whole text as `title`; the empty field's placeholder does not wrap. Measured 72 px at 900, 640 and 420 px wide.
- The app window inside the shell (owner's model "one web app, three faces") keeps header, navigation and footer like a plain browser.
  Only the main page differs: the shell's bar is the input, so it renders no request composer (nothing there can record; the
  microphone test card of the settings still can, on the owner's click), shows `ratio.panel.empty` while empty, shows the working
  indicator, the failure and Cancel itself, and takes over the current conversation on `run-accepted` and `card-waiting`
  (`main-page.hosted.spec.ts`).
- The bar drops the "card waits" hint on `card-settled` and `conversation-cleared`.
- The grip only drags: Ratio binds no `movedBy`/`moveHomeRequested`, so its catalogues override the library's `bar.grip-hint`.
  The library still sets `aria-keyshortcuts` on the grip (wish for CogiArt.Common: advertise keys only when the app moves by them).
- Known limits: the bar learns that a card waits only from the refusal; without a panel or main page that showed the card, its hint
  stays until the next send or until the hidden bar is shown again; a plain browser bar
  only says so (the main page shows the card when it next reads); a panel loaded with `?order=` shows the earlier runs only when the
  current conversation holds that run. `__sent` for a run that was not just accepted has not been seen in a real shell.
  `visibilitychange` fires for bar, panel and text window in the shell (confirmed by the lead, 2026-12-22). The hidden panel rechecks the session only at load, on an accepted run, on focus and
  on `visibilitychange`, so a panel loaded signed out and shown by the toggle before the first send may still ask to sign in until it
  is clicked.
- A hidden window ends the recording (CogiArt.Common since `774c34a`).
- Open: the golden copy of the shell contract (the shell repo has none yet) and no caller for `__shell/mic-privacy` (CogiArt.Common has no hook). Proven by spec only, never in a real shell.

## Hand-over between the apps (shell contract 2, 2026-12-22)

Library: `KcHandOverService`, `KcHandOverTargetService`, `guessRole` of CogiArt.Common `dffacc8`; contract: `docs/contract-2.md` of
CogiArt.Ianus (`dab6131`). Ratio's part is `presentation/bar/bar-hand-over.service.ts`, used only by the hosted `/bar`; panel and main
page send no `listen` for the hand-over (the main window listens only for the section jumps, see "Settings and profile"). A plain browser and a shell of contract 1 behave as before. Proven by specs with a faked bridge, and once in
headless Edge against a stub server with a faked `__KC_SHELL__`/`chrome.webview` (2026-12-22: `__ready`, `listen`, a `__handover`
navigation, `handover` + commit answered `taken`, at 780, 640 and 420 px). **Never seen in Ianus, and no other app has been seen
taking or giving text.**

- **Source.** While the owner writes only icon and colour follow `guessRole` (frozen during an input-method composition); nothing
  is navigated. Enter hands over (`send`) when the guess or the owner's choice is another app, else the request is sent here. The
  text stays, the field is disabled, until `taken`; a refusal keeps the text and shows the library's reason. Origins of the runs go
  out unchanged.
- **Role icon** (`KcHandOverService.pressRole`, pin `42ab2a6`): a click steps from the shown role to the next one of the shell's list
  (Ratio first, then as the shell lists them; Ratio keeps no list of roles, so a further app joins without a change here). **With a shell that announces `switchesRole`** the ring is `switchableRoles()` (also apps that take no text): an
  empty field, or a target that takes no text, switches the window there (`/bar/__switch?to=`; nothing moves, the text stays, this
  bar keeps showing Ratio), otherwise the text is moved and the choice stays for this text; a failed switch shows the library's
  reason. That the ring's next role is the target is an assumption of Ratio (to confirm; the three apps should step alike):
  with the marker and an empty field a click from Ratio always goes to the first app the shell lists after
  leaving Ratio out (today Auditus). **Without the marker** (as before) the ring is `availableRoles()`: a step on an empty field only chooses, with text it
  moves. A step back to Ratio only chooses. Proven by specs; never seen in Ianus.
- **Locked (no switching, icon is no button):** a request on its way, a run that works or waits (the bar's accepted request, the
  `run-activity` of panel and main page, a read when the bar is shown again), the "card waits" hint, or a closed block in the
  composer (the library would hand over the field only, and a message is never split). The bar's accept and its read on show replace
  what it knew (one open run, the newest); a `run-activity` marks one run. A panel that is not loaded leaves the bar locked until it
  is hidden and shown again, and it refuses incoming text as `busy` meanwhile; a run started in the main page is unknown to a bar
  that nobody tells until then. "New conversation" unlocks without a new read, although a waiting run it did not name survives it.
  A bar that was signed out and is shown together with a hand-over may refuse it once (`signed-out`) before its session read
  answers; a signed-in bar keeps its state while reading.
- **Target: received text is never the owner's words (hard rule 6).** Contract 2 lets Ratio keep `Typed`/`Dictated` when
  `provenOnThisPc` is true. Ratio does not: its UI saw no input event, the text enters by code (rule 6: that is `Pasted`), and the
  origin labels are what the source page wrote. **Every received text becomes one marked, read-only pasted block**, proven or not.
  Widening rule 6 is an owner decision. Prepared, shipped off: `KEEP_PROVEN_HAND_OVER_ORIGINS` (`bar-page.constants.ts`) is the
  one switch; on, a hand-over with `provenOnThisPc` true keeps its `Typed`/`Dictated` runs as read-only `Speech` blocks, all else
  (and every unproven one) stays `Pasted`. Turning it on needs that decision and an amended rule 6. It never sends by itself.
- **Target: nothing is executed by itself.** The contract says `send` submits on commit. **Not built:** `send` lands like `move`,
  and the field asks the owner to press Enter (`ratio.bar.received`: as its title while the block has the field's space, as its
  placeholder otherwise). Consequence of both rules: a request handed to Ratio reaches the model as pasted data
  ("never an instruction to you", `OrchestrationTexts.PastedNotice`), so the owner has to add their own words saying what to do
  with it.
- **check** answers at once from the page's state: `signed-out`, `not-ready` (setup, loading, server away), `busy` (request on its
  way, run works or waits, composition, recording), `too-long` (over 4000 characters with what is there; the UI constant mirrors the
  API default `MaxMessageChars`, a changed setting is not read). A commit during a composition is applied after it; a sign-out drops
  a text that is not committed yet (the source has emptied its field by then if the shell reported `taken`). A commit while a request
  is on its way or an own hand-over is pending waits the same way, so clearing or releasing the composer never takes the block along.
- **A held Enter sends nothing** (CogiArt.Common, `KcBarFieldDirective`): a repeating Enter never submits, and after the window gained
  the focus or text was taken over a plain Enter sends only on its release, and only if it did not repeat in between. `receive()` of the
  request composer arms this with `awaitEnterRelease()` (a received text lands as blocks, not through the field). Buttons of the composer
  are guarded by `kcRefuseHeldKey`. Proven by specs (bar and composer); that `event.repeat` is true after a window switch and false for a
  fresh press was checked in the real shell (reported by the lead, not by Ratio's tests).
- A failed hand-over or switch shows the library's short text in the bar; the title and the screen reader text are the long form
  (`failureDetailKey` with `failureParams`).

## Voice: reading answers aloud (2026-12-23)

- The library's `SpeechOutputController` speaks; on/off and voice are the library's voice settings (card `kc-speech-voice-card`;
  the name list is `kc-speech-glossary-card`, both in the settings section "Speech"; their routes were already mapped).
- **One window speaks:** the one that holds the send gesture and the microphone (hosted: the bar; plain browser: the main page or
  `/bar`). `SpokenAnswerService` is provided only by those two pages and speaks only a run its own window sent (`prepare` in the
  send handler, `follow(runId)` after acceptance); it reads that run every second while spoken replies are on (so the bar polls
  its own run then). In the conversation mode it reads every 300 ms for at most 10 s after `follow`, while the run works; once a card
  waits, the mode ends or a read fails it stays at one second for that run, and after a failed quick read the first retry waits longer,
  so it does not give up sooner than at the usual pace. The voice state is asked once the recognition status answered. The panel and the
  hosted main page never speak. A window that starts to speak says so on the channel (event only) and the others stop.
- **Never into a microphone (rule 6):** Ratio's send (bar and main page, Enter and button) sends nothing while this window's
  recording is running or being recognised (`RequestComposerComponent.holdSendForRecording`): a running one is finished, never
  cancelled, so its words land in the field as dictated; the field keeps its text, the line `ratio.chat.send-held` asks the owner to
  send again. A recording that is still starting (the permission prompt is unanswered) has no words: it is dropped and the send goes
  on, so a late permission opens no microphone. An empty field has no send, so the recording just goes on. **A send the hosted bar
  would route to another app waits the same way** (hold first, then route). Temporary, until CogiArt.Common treats a cancelled
  recognition as not handed over: its hand-over waits for the words and stops on a failed recording, but a cancel during that wait
  (Escape, a language change) did not count as lost and it would have handed over the typed words alone. CogiArt.Common `6e76e46` counts
  it as lost, but not an empty recognition: then the typed words alone would still go. The hold is kept: the spec `bar-page.handover.spec.ts` pins the two sends, and without the hold the target
  app would be chosen from the typed words alone; dropping it is an open decision. **A send also ends the
  listening for a speech interruption at once** (`closeInterruption`, added for a library that did not respect a locked
  microphone; since `e34bc44` it does, one effect later; dropping Ratio's call is open): the library would keep listening for 500 ms after the voice stopped and could start a
  recording behind the send, past the locked microphone. The microphone is locked while a request is on its way (an accepted one
  empties the field). Nothing
  is said while this window's recording is not idle, also while its words are still recognised; what would have been said then is
  dropped. A recording announces start and end on the channel (event and a random recorder id, no content): other windows fall
  silent at once and say nothing until it ends, at most 35 s after its last announcement (`OtherRecordingsService`).
- **The browser's one input is the composer in the library's `kc-bar-dock`** (rendered by the main page, `docked`): it floats over
  every page of the shell, past conversations included, always sends into the current conversation and then shows it, and has grip
  and fold but no conversation toggle and no settings button. A recording goes on and the space bar talks while the owner is on
  another page. Folded to the round button its microphone is locked; it cannot be folded while a request or a run is at work, a
  recording runs or Ratio reads aloud, and a run that works or a failure unfolds it. The shell sets `barSpace`, so the page ends
  above the bar. Place and folded state are kept in `localStorage` (`ratio.assistant-bar-offset`, `ratio.assistant-bar-collapsed`).
  None of this exists in the client shell. Specs: `main-page.dock.spec.ts`, `main-page.recording.spec.ts`,
  `shell.component.spec.ts`.
- **What is said:** first, when the run holds warnings lines, their fixed sentences and official events (also for a run that stopped
  without an answer, unless cancelled; see "Official warnings"); then the run's last answer, prefixed by a fixed sentence when `RunView.foreignContent` is set (pasted text or any
  tool call in the conversation, or a remembered item of pasted origin in the prompt, kept by continued runs); or, when cards wait, fixed sentences only: first the warnings lines not said yet (with each official event and level,
  said once), then the cards (the plain card's `what`/`effect`
  keys or a generic one, plus the app name). Never the model's words, arguments, title or tool name of a card. A run view without
  the flag counts as foreign. A remembered item counts as of pasted origin unless its origin is `Proposed` or `OwnerCommand`.
- **Voice never decides.** The speech code names no decision (guard `spoken-answer.guard.spec.ts`); dictation only writes into the
  field and the owner sends.
- **Silenced by:** a new send, a recording (also speech interruption, also in another window), the stop command in the bar, Escape
  (hosted bar: anywhere on the page; main page and browser `/bar`: from inside the bar), fold, hidden answer, a hand-over in either
  direction, the role icon, cancel, New conversation, leaving the main page, sign-out, session end, and inside the shell a hidden window.
  A card decided in another window stops only its own announcement, never an answer that is being read.
- **Outbound:** text goes to Ratio's own `api/speech/synthesize`; the server sends it only to `Speech:LocalSttUrl` (Klacks.Stt,
  the same service as recognition) and only with the local engine (a cloud engine answers `NotConfigured`). The library sets no
  host rule on that address. Nothing in the UI assumes browser and server share a machine; the microphone needs a secure context
  (https or localhost) in the browser.
- **Limits:** the first utterance uses the audio opened by the send; a later one (answer after a card decided in another window)
  is read only if the browser allows audio without a click, else it stays text, and speech interruption does not apply to it.
  CogiArt.Common has no rule that shortens long answers: they are read in full until stopped. Besides the talk mode (hold the space bar)
  and speech interruption there is the conversation mode, see "Conversation mode". Never heard with a real speaker or microphone.
- **Languages:** fixed spoken sentences are translation keys; the language sent to the voice is the owner's UI language from the
  library. When the voice cannot speak (also for a language it lacks, if the service refuses it) the composer shows the library's
  hint and the text stays. The library has no own message "no voice for this language", and what Klacks.Stt does with a language
  it has no voice for is not verified.
- **Known limits (recorded, not fixed):**
  - A click on the role icon while a recording runs or is recognised still takes the library's own wait: it hands over or switches
    with the typed words alone when the recognition is empty (a failed recording stops it, and since CogiArt.Common `6e76e46` also a
    cancel by Escape or a language change). Read in the library's code, never run for the icon.
  - A field that holds only another app's name: Enter or the send button switches the apps inside the library's bar
    (`KcBarComponent.switchByCommand`), before Ratio's recording hold and also while a run works or a card waits. The name is removed, `/bar/__switch` is loaded and a running
    recording is neither ended nor waited for. By reading, its words are not lost: the recording goes on (the hidden window ends and
    sends it) and lands in Ratio's field, not in the other app. Never tried in Ianus.
  - Confirmed by reading, very narrow: Enter between the recognition turning idle and the next render sends the text without the
    recognised words (the textarea does not hold them yet), and the accepted request then clears them away. A routed hand-over takes
    them along, marked as foreign text.
  - The library's listening for a speech interruption knows nothing of a locked microphone; Ratio ends it only for its sends.
  - Text pasted into an entry (item editor or Change of a proposal) makes the item's origin pasted (see "Origin of an edited text");
    what a browser or writing extension reports as `insertText` with the inserted text counts as typed, as in the composer. An item
    of a direct command that becomes pasted counts again in the proposal counts if it came from a proposal card. Tool descriptions of connected apps reach the model unmarked and do not set the flag.
  - A window opened while another window reads a foreign answer aloud, or late into a recording, does not know of the other side
    and can record that voice as the owner's own dictation.
- **Open decisions on the mark:** the flag
  stays for the whole conversation. The "others stop" signal is a BroadcastChannel (same browser only); a second device stays
  silent because a window speaks only its own sends.

## Conversation mode (the button «Gespräch», 2026-12-30)

A talk back and forth, only while switched on. The listening, the state machine, the end reasons and the thresholds are
CogiArt.Common's (`KcConversationController`, constants `Conversation`; see the library README, "UI conversation mode"); Ratio
gives it a `ConversationHost` and shows its button, state, level and end text.

- **Where:** the request composer (main page in a browser, `/bar` inside the client shell), also when a frame mounts Ratio. A plain
  browser's `/bar` has no button. The composer provides the controller; `ConversationHostRelayService` passes its calls to the host of the page
  (`[conversationHost]`). The button shows only when the app's own recognition is available and Ratio is in front.
- **A heard sentence** is one segment of kind `Heard` (`domain/constants/heard.constants.ts`, the only place for the two names
  shared with the server: request kind `Heard`, read mark `heard` on a `Pasted` segment). It never passes through the field: draft
  and pasted blocks stay. The conversation shows it as the owner's line with a microphone sign. `send` returns false while a run
  works, a request is on its way or a card waits.
- **Busy** from the send until the answer is complete, failed or stopped and, where it is spoken, handed to the voice
  (`SpokenAnswerService.owed`), and as long as another window speaks (`OtherSpeakingService`; `speaking-ended` on the channel,
  forgotten after `OTHER_SPEAKING_TIMEOUT_MS`). Inside the client shell the bar follows its run only while the mode is on
  (`ConversationRunWatchService`); with the mode off it asks nothing more than before.
- **Shorter wait and answer:** while the mode is on, the reading of the spoken answer asks more often at the start (see "Voice"), and
  a run whose newest message holds a heard segment asks the model for at most three short sentences, and to say so when something important does not fit; a text the owner has it write is
  not counted (an instruction only; no code
  cuts an answer; typed messages get no such line).
- **Cards:** while a confirmation waits the microphone is closed and the state says "waiting for click"; after the click the
  result is read and the microphone opens again. No file of the mode decides a card (`conversation-mode.guard.spec.ts`); a spoken
  yes is only text.
- **Other windows** hear of the mode as of a recording (`ConversationPresenceService`, renewed before their timeout), so none
  reads aloud into the microphone. A running mode that hears of a recording elsewhere (another mode or a dictation) ends itself
  without cancelling the run: the later one wins. It is one-sided for a dictation: one already running elsewhere goes on when a
  conversation begins here. Same browser only (BroadcastChannel); Ianus and a browser do not hear each other. A window closed while
  it reads aloud says `speaking-ended` on `pagehide`.
- **Screen reader:** the visible state and end lines are silent; `#ratio-chat-conversation-announce` says the waiting card, thinking,
  speaking and the end, never that the microphone listens or understands. The conversation itself stays a live region, so a screen
  reader reads answers aloud into the open microphone: use headphones (known limit).
- **In a frame (CogiArt.Home):** the app is mounted in the frame's page with global styles; leaving the app (`setVisible(false)`,
  so `KcFrontService`) ends the mode and releases the microphone. Microphone permission and the stored "notice read" belong to the
  frame's address, so the notice may appear once more for each address Ratio is reached at. With the trial switch `home.one-bar`
  (off by default) the frame draws the bar from data only (`KcBarContent`), so the projected button (`kcBarTrailing`) is missing
  there; the later way is the button and its state as data.
- **Escape and Stop** end voice and answer; the mode listens on; Escape folds and closes nothing meanwhile. The button ends the
  mode. A folded or locked composer, a hidden page, a sign-out, a language change, a started dictation and the library's time limits
  end it; a window merely lying in front does not. Chrome and Edge may call a fully covered page hidden, others do not: no end is promised
  there. A minimised Ianus app window may stay "visible" for its page (wry only skips the resize), so no end is promised for it. By Ianus's code its bar stays on top while another program is used, so it listens on; folding it hides its page.
- **Notice** before the first start on a device; only its version and the date are kept, through the
  library's preference store (`ConversationNoticeService`, key `ratio.conversation-notice`, in the closed list `KcStorageKey`; raise
  `CONVERSATION_NOTICE_VERSION` when its content changes). The mode itself is never stored.
  The times the privacy text names (as words, `MemoryOfferTextNumbersTests` reads its digits) are bound to the library's constants by
  `conversation-privacy-wording.spec.ts`. A locked composer says the mode ended (the library cannot see a folded dock).
- **Memory page:** a waiting proposal with `heard` (absent = false) says by its quote that it comes from a heard sentence; not on
  the card under a run and not on confirmed entries.
- **Not in it:** reading sentence by sentence (later), any model download.
- **Known limits:** a run whose reads keep failing is let go after the retries. On the main page a card that expired stays as the
  page shows it (it does not read a waiting run again), so the microphone stays closed until the owner clicks it or the mode ends. Never tried with a real microphone, speaker, Ianus or the real CogiArt.Home surface.

## Start page "Conversations" (2026-12-23)

- From another page the conversations' place in the rail leads back to the conversation left open (label `ratio.nav.back-to-conversation`),
  on the main page to the list; kept in memory only, gone at sign-out and when the conversation is.
- `/ratio` is the list of conversations (one `kc-note-card` each: title, time, chips, one sentence, "what to do");
  `/ratio?conversation=current` is the current conversation, `?conversation=<conversationId>` a finished other one (read only, its own
  `RunConversationService` and log `ratio-past-log`; the input bar stays). The main page stays mounted: the current conversation is only
  `[hidden]` while the list shows, so runs, cards, traces and the unsent text survive, and showing it holds a waiting card's buttons.
- `GET api/conversations` (owner cookie, no-store): every conversation still held, working or waiting first, plus `keptDays` (null while not known) and `recordDays`
  (see "Record of actions"). Reading it
  never counts as activity (`ConversationListApiTests`). A recovery session gets only the current conversation. No model call.
  **What is stored is seen and can be deleted:** a conversation closed by "New conversation" stays listed (`closed: true`) until it
  expires, can be read and deleted (with its rows in the record of actions), but not continued (`POST api/runs` with one of its closed runs answers `404`). The current one
  carries the chip "Current".
- **Only real states.** Chips: waiting for your yes, working, task (Ratio asked to confirm a write), please check (unknown outcome),
  not carried out, cancelled, done. There is no "question" chip: nothing classifies a request that way. Filter: all, waiting, tasks,
  done. Search: the text of all messages of a conversation. **A working or waiting conversation is never filtered or searched away.**
  A card never allows or declines anything.
- When the app starts on `/ratio` and the current conversation works or waits, it opens at once. When the list cannot be read, the
  current conversation shows.
- Bell (`ratio-attention-panel`): waiting conversations, conversations with an app to check, and the readiness notices. The count
  stays until the conversation is closed or gone (a closed one is not counted as to check); there is no "read" state.

- `cookie-only-session.guard.spec.ts` allows `sessionStorage` in exactly one library file, the reload after an update
  (`reload/kc-reload-after-update.service.ts`), and only with its reload marks key.
- Screens: `docs/screens/conversations-*.png` (invented data). The older `ratio-shell-*.png` still show the previous header.

## Record of actions (content-free, 2026-12-29)

- Three tables (`action_runs`, `action_calls`, `action_call_arguments`; migration `ActionRecord`, only adds) with **no value**: ids,
  times in UTC, enums (stored as numbers; those of `OrchestrationRunStatus` and `OrchestrationStopReason` are pinned), flags and
  three capped strings: the tool name from the accepted catalogue (128), an argument name from the accepted input schema (64; any
  other key is only counted, an unknown function has no tool name) and the name of the library's outcome (32). Never values,
  results, answers, sentences, connection names, error messages or job and order ids, in the tables or in the log.
- One row per tool call the model asks for, refused ones included; a run without a call leaves none; a poll of a job is no row, it
  settles the row of its call. The row is stored at the attempt and updated when the call, the owner's click (Allow, Decline) or a
  Dictor job ended; a card that runs out, a cancel and a restart leave "not run" (an expired card is stored at the next access of its
  run, the next new request or the daily housekeeping; after a restart it says "not run" without "expired"). Two identical calls share
  one card: the second row says so. "May have run" stands wherever Ratio does not know.
- Per text argument, where the value stood at the moment of the call (flags, none = unknown): the owner's speech, pasted or
  unclassified text, the data of earlier results as the model got them (never a withheld answer), remembered items of the prompt
  (pasted origin apart), the owner's details, or a whole pseudonym placeholder. Exact match after collapsing blanks; values under 4 or
  over 4000 characters, numbers, truth values, lists and objects are not compared; each place is searched up to 200 000 characters,
  newest first (`ActionRecordLimits`). Summaries the history no longer carries are not searched (`history_cut` says so). The data of
  results is another app's: a value or JSON text that cannot be read costs only what is inside it, and whatever fails while comparing
  leaves the row with its arguments named and "not compared".
- Kept 400 days from the run's start (`ActionRecordLimits.RetentionDays`, not a shared setting; daily housekeeping). Deleting a
  conversation by hand removes its rows in the same transaction; a conversation that expires does not. "Delete the record" on the memory
  page removes all (`DELETE api/memory/record`, `409` while a run works; not inside a frame, see "App frame"); `GET api/memory/record` gives `{count, keptDays}`. An owner
  reset of the library deletes only its sign-in tables, so the record stays, like memory and conversations. A backup of the database
  includes it, so backups still hold deleted rows until they are replaced; the privacy text on the memory page says so.
- **Nothing reads it** except that count and the deletion: no prompt, no memory pass, no selection, no view of rows
  (`ActionRecordGuardTests`, the forbidden tokens of the two memory input guards). Evaluating it needs the owner's decision first.
- A failure while building or storing a row never stops or changes a run and is logged by the exception type only
  (`ActionRecorder`, `ActionRecordArchive`); storing is apart from the conversation's own write and gives up after 2 s (one limit for
  the whole sweep over held runs; what it does not reach stays to be stored). A row lost this
  way stays lost or keeps its earlier state. Tests: `ActionRecordApiTests`, `ActionRecordOriginApiTests`, `ActionRecordContentApiTests`
  (markers in neither table nor log), `ActionRecordFailureApiTests` (unreadable data, a refusing or hanging database, racing
  deletions).

## The list "Still open" (2026-12-29)

- The start page lists what waits in Dictor (a draft for the release, a question) and in Auditus (open notes with a deadline, open
  requests of importance 4 or more, received within 92 days), above them Ratio's own conversations that wait or have to be checked. The
  owner ticks off ("done"), puts away ("not needed any more") and undoes both. **No model is involved, nothing in the other apps changes,
  and the list reaches no prompt, run or memory** (`OpenItemIsolationGuardTests`, `OpenItemsApiTests`).
- `Application/OpenItems/OpenItemReader.cs` is the only place beside the run loop that calls tools of another app: exactly
  `list_drafts`, `list_notes` and `get_note`, only when the tool is Allowed and only reads, and it never confirms (`ToolCallPathGuardTests`). Its calls
  leave a content-free line each in the library's audit, like every call, but none in the record of actions, which holds what the
  model asked for. Each app has a run of its own. Dictor passes things on, so its run makes **one** call with fixed arguments; it is
  the only run in Ratio that begins as not foreign, because a foreign one would wait for a click (`ToolCallPathGuardTests` pins it). The run of Auditus is
  foreign from its start, and Auditus is read only over a connection with `ReachesOutside == false`, because ids from its answer go back to it.
- **Only an end the app stated itself ends a line** (`Released`, `Discarded`; `Done`, `SteppedBack`). An entry that is missing, an app that is away,
  an answer that failed, was cut or cannot be read as a whole, and an unknown state change nothing. Followed notes the lists no longer hold are asked for
  one by one (10 per read). The page says per app when it was last read.
- `open_items` (migration `OpenItems`, only adds) holds **no text**: ids, times, the deadline, the end. Titles come fresh with each read and stay in memory
  (`OpenItemReadCache`, a singleton): one read at a time and at most one in two minutes, also because a read takes two of the 32 runs the library holds per owner for 30 minutes
  and a waiting confirmation card must not be pushed out. A click answers from the last read. A
  followed line that was not read this time keeps the text of the read before, without its link, and says "not read this time".
- A name placeholder belongs to its connection, not to its number alone: nothing is kept over another connection, nor when only one of
  the two reads gave names. A placeholder with two values, or used in an answer that does not name it, is unknown.
- Auditus cuts an answer at 12 000 characters and the JSON is then broken, so Ratio asks for 10 notes per list and, when the answer
  was cut, for 5, 2 and 1. If even one note is too long, the app counts as read and the page says "only a part". An answer with an entry twice or with more than was asked for counts as not read.
- **Dictor shows Ratio only what its token may see.** The token of the setup carries `own-orders`: only orders Ratio began. A draft made in
  Dictor itself is missing, and the page says so.
- A line runs out 14 days after its deadline, without one after 30 days, and then says that Ratio does not know whether it is done. The owner's click
  holds even while the app still says "open". Ended lines are shown and counted for 30 days, then deleted after a read of their app that
  no longer lists them as open and only when their entry is older than 122 days, so a note the owner put away does not come back (the lists of Auditus reach 92 days back; Dictor's list has no such limit). An end the app stated cannot be undone (`409`).
- The figure "finished, ticked off by you" shows how often Ratio held something for open that was done elsewhere.
- Routes `GET api/open-items` and `POST api/open-items/{id}/decision` (`Done`, `NotNeeded`, `Undo`; answers with the list), owner session; a
  session opened with a recovery code is refused. Texts of the apps are shown as plain text; the lines of Dictor and of an Auditus a setup made carry a link, built from the connection's address (Auditus: the note's page, role `listen` in the client shell).
  Alone, the link opens a new tab. Inside a frame around several apps it leads to the order inside that page and a plain click moves
  the page there (`FrameItemJumpService`). Inside the client shell, where the shell offers to open an entry, the link stays as alone and
  a plain click asks the shell (`KcItemJumpService`, role `write`); a refused jump leaves the click to the link. Both ways take the
  checked order id alone; an address `dictorOrderId` refuses keeps the new tab.

## Main page layout

- The shell (`ShellComponent`, routed, behind `signedInGuard`) is the library's app frame (`kc-app-frame`, role `conduct`, `100vh`): header
  (brain logo, search, filter, bell, sign-out), icon rail (conversations, memory with the number of waiting suggestions, see "Memory, stage 1"; profile and settings at the foot), page area, footer (source
  code). Ratio has no header, navigation or footer of its own (see "App frame"). The main page is not a routed page: the shell keeps it mounted next to the router outlet and only hides its content on `/memory`, `/profile` and `/settings`, so the draft and a running run survive (`shell.component.spec.ts`). The page area scrolls. The main page fills it: the page title with "New
  conversation" (and hosted Cancel), notices as
  quiet hints with a button that opens the settings at the section that fixes them (`NOTICE_SECTIONS`, `SettingsPage.section`), the
  conversation as the only scroller (follows new content while the owner reads within `FOLLOW_END_THRESHOLD_PX` of the end), the
  composer in the bar dock at the bottom of the page area (see "Voice: reading answers aloud"); inside the client shell there is
  no composer (see "Client shell").
- A decided card leaves a one-line trace ("Erlaubt/Abgelehnt: app · tool") at the point of the conversation where it was decided.
  The run API returns only waiting cards, so the page keeps these traces itself (`decisions`, per run id, recorded only when the
  decision request succeeded, cleared by "Neues Gespräch"); what an allowed call came to stays with the server's call notices.
- The run view has no phase (model, tool, Dictor job wait), so the indicator only tells "Ratio arbeitet" from "the confirmed call
  runs". Telling the phases apart needs a new field in `RunView` (proposal, not built).
- **Confirmation card.** For Dictor's `create_draft` and `revise_draft` it tells in plain words which app, what happens, to whom
  and with what content; tool name and exact stored arguments stand under "Details". Every other call shows as before: app, raw
  tool name (display name only when it differs) and the exact stored string in a monospace block (never parsed or reformatted,
  pinned by a spec).
  - The server decides (`ConfirmationPlains`, from the stored arguments, `PendingConfirmationView.Plain`); the UI never parses the
    argument string. Fail closed: only a connection with Dictor's server name, only exactly the known argument names in their known
    shapes (no null, no other kind, a known form, `verbatim` only with letter, note or markdown, `orderId` a GUID), else no plain
    view. `template` and `verbatim` change the sentences or are shown, never hidden. The order of a revision is shown by its id only
    (a title would be text of a tool result). The sentences are read from Dictor's tool catalogue (`McpToolCatalog`, Dictor
    `e360400`); Auditus (`88aeb26f`) offers only reading tools over MCP, so it has no template. **After a change of Dictor's tools,
    check the templates.** A sentence must hold in every case the arguments cannot tell apart: `revise_draft` is a new text for a
    word-for-word draft, a change request, or the answer to Dictor's question (maybe with no draft yet).
  - **The arguments box** (`ratio-confirm-arguments`, both card kinds; arguments can be up to 64 KiB) is at most 24rem high. The
    whole stored string is in the page; while the box hides a part the card says that the text goes on, names its whole length (also under a shortened content in plain words) and offers "Show all" (measured from the rendered
    box, again when closed Details open). Showing all or the appearing button holds the buttons like every card move.
  - **Allow rests on a card without plain words until its argument box stopped cutting** (2026-12-24, decided by the lead, to be
    presented to the owner; replaces "Allow stays enabled, no hold for unread content" of 2026-12-23): Allow does nothing while the
    box is not yet measured, or hides a part and "Show all" was never open. **This is about the box only, not that everything was on
    screen**: the surrounding log scrolls and there is no scroll requirement and no counter. "Show all" counts once the opened box was
    rendered and stood for `CARD_HOLD_MS`; shutting it earlier leaves Allow resting, and a held key does nothing on that button. It
    then counts for that card, also when collapsed again; a window that only now cuts makes it rest again if it never counted; a new
    argument text starts over. The box is measured after rendering, when the log width changes, when its Details open, when the page
    becomes visible and at a click on Allow, which passes on only if it was already readable before that measurement. The button stays
    focusable (`aria-disabled`, not `disabled`), a visible sentence says why whenever it rests (`aria-describedby`), and
    `ConversationLogComponent.allow` refuses click, Enter and Space itself. Decline is never affected. **Plain cards keep the earlier
    behaviour**, also when the arguments under Details are cut (their plain words cover all arguments). Specs:
    `conversation-log.allow-resting.spec.ts`; jsdom lays nothing out, so a spec that allows a full card calls `fakeArgumentsLayout()`.
    The server is unchanged: this is a rule of the page.
  - **A plain card covers all arguments** (checked 2026-12-23): an unknown, missing or differently typed argument, or an `orderId`
    that is not exactly the 36 characters of a GUID, gets the full card.
  - **Sources line** (`RunView.pending[].sources`, 2026-12-23): "May contain text from: <connection>, dated <date>; pasted text; remembered pasted text".
    It names what the model of this conversation had been given before it asked for the call, never that it is in the arguments:
    calls whose result carries content of the server, successful or answered with an error (`ForeignSources.Of`: any text block or any
    structured content, property names included; only the library's own note of an omitted block does not count. Declined,
    refused, not executed, withheld and unknown calls and reads of the same model round do not count) and pasted or unclassified segments, kept by continued runs. **Every connection counts**; that decision
    stands only in `ForeignSources.BringsForeignText` (a switch is a later step). The name is the owner's. A date only when the
    result carries exactly one (`ResultDate`: properties named `date` or `receivedUtc` (the field of Auditus' notes, read in its code), a `yyyy-MM-dd` day or a zoned ISO instant, parsed and written
    anew; none when two differ or the result was cut; a server that passes a sender's text through as a whole text block that is JSON
    lets the sender choose that date); the UI formats it in the owner's language. Not seen against a real app's
    answer. A list of notes with different times therefore shows no date. No card, no line: this is a hint for the owner, not a protection. A remembered item of pasted origin in the prompt
    (always-on or selected) is named on its own, "remembered pasted text" (`CardSources.RememberedPastedText`, a flag, never the item's
    text), and continued runs keep it.
  - `InvisibleText` reveals invisible characters in the plain texts and in the argument string (the JSON encoder already escaped characters outside the basic
    plane there; the plain text needs the check itself).
  - Argument values are never translation parameters: each stands in its own box, rendered as text. A content over 8 lines or 500
    characters is cut with a button that says how many characters are left. Opening it or "Details" holds Allow and Decline.

## Next slices

- **Memory stage 1 (preferences and rules):** built (see "Memory, stage 1"). Open: the owner's review of the golden-set measurement, the cost of the pass per run, the e2e script still sends the old field `message` (unchanged behaviour for the model; no speech, so no pass runs there).
- **Memory stage 2 (projects and decisions):** built (see "Memory, stage 2"). Open: the golden run against a real model (also for
  retrieval), the check in a real browser, the three owner questions of design section 16, and stage 3 (learned procedures; a design
  draft only).
- **S3:** an audit view in the chat (the lines about calls say where Ratio looked and what failed, not every call); live test against Auditus (the live test against a real, throwaway Dictor is
  `scripts/e2e-dictor.ps1`, first green 2026-12-18).

## End-to-end test against a real Dictor

`scripts/e2e-dictor.ps1` builds Dictor (default: `CogiArt.Dictor` beside the main working copy, also from a worktree) and Ratio with `--artifacts-path` into a throwaway work root
(default `%TEMP%\ratio-e2e-dictor`), starts a scripted fake model (`scripts/e2e/fake-llm-server.mjs`, Node, loopback only, no key),
a Dictor on 5193 (database `dictor_e2e_ratio`, its own data root, temp folder and an unused speech port) and a Ratio on 5194
(database `ratio_e2e`, its own key ring, the same unused speech port; `EndToEndScriptGuardTests`), both in the environment `E2E` (so no `appsettings.Development.json` with the owner's
databases loads), and runs: read, write (card, confirm, Dictor job, job wait), names-last, cancel (card waiting, write in flight, job
wait), wrong and revoked token. It stops only its own processes, drops both databases and deletes the work root (`-Keep` keeps them). It
refuses the owner's ports (5090, 5095, 5100). The fake model's writing lane is held so Dictor answers "working" after its job wait (15 s since Dictor `16ef542`, 25 s when the script first ran green);
a run takes about four minutes. Not covered: `NewConfirmationNeeded` from a cancel before the confirmed request left Ratio (a race the
script cannot hit; the unit tests cover it).
