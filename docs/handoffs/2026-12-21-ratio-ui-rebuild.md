# Ratio UI rebuild: state after stages 1 to 6 (2026-12-21)

## State

The Ratio UI (`CogiArt.Ratio.Ui`, Angular, standalone, signals) was rebuilt on the shared CogiArt.Common UI library. Common is pinned at `e4ef609` (text contrast tokens and the shared contrast guard).

- **Layers** (`src/app`): `domain` (constants, models, no Angular services), `application` (services, guards, helpers), `infrastructure`, `presentation` (`auth`, `bar`, `shared`, `surface`, `toast`, `workplace`). `layer-dependencies.guard.spec.ts` pins the direction.
- **Routes** (`app.routes.ts`): `/login`, `/setup`, `/bar` (the Ratio bar only), and the shell with `/ratio` (default), `/memory`, `/settings`; everything else redirects to the shell root.
- **Shell**: header, side icon navigation, content area, footer with the source link. Narrow widths collapse the layout (see the narrow screens).
- **Toast**: built on `ngb-toast` with an own close button and aria roles; texts come only from translated keys (`toast-translated-text.guard.spec.ts`).
- **Autofill**: the directive `ratioNoAutofill` (`presentation/shared/no-autofill`) switches browser autofill off on secret and free-text fields; `no-autofill-secret-fields.guard.spec.ts` pins its use.
- **Composer**: `presentation/shared/request-composer` is the one request composer of the main page and the bar page; segments carry their origin (speech or pasted), RULE 6 stays untouched (`rule6-speech-origin.guard.spec.ts`, C# `MemoryActivationGuardTests`).
- **Appearance and LLM settings** come from Common (`kc-appearance-card`, `kc-llm-settings-section`, MCP client cards); the theme is stored through Common's `ThemeService` (browser copy plus server preference).

## Numbers (stage 5 baseline, unchanged in stage 6: no UI code changed)

- UI tests: 41 files, 557 tests (after open point 3d). Bundle about 968 kB, budget 1.25 MB.
- Api tests: 523 total, 521 passed, 2 skipped (stage 6 changed no Api code).

## Guards (UI, `src/app/*.guard.spec.ts`)

command-icons-vocabulary, cookie-only-session, copyright-header, i18n-catalogue, icon-command-global-only, layer-dependencies, mcp-token, no-autofill-secret-fields, one-class-interface-per-file, residue, rule6-speech-origin, shell-detection, style-tokens-only, text-contrast (shared with Common), toast-translated-text. Api guards: `CogiArt.Ratio.Tests/Architecture` (copyright header, one type per file, residue, memory activation/selection/pass input/migration, outbound http, owner confirmation, no send code, database name) and `Api/OwnerRouteGuardTests`.

## Runs API review (stage 6, part 1)

Routes: `POST api/runs`, `GET api/runs/{runId}?after=n`, `POST api/runs/{runId}/cancel`, `POST api/runs/{runId}/confirmations/{pendingId}` (`Presentation/Constants/RunRoutes.cs`).

- **No listing exists.** Runs live in memory (`OrchestrationRunStore`, a dictionary pruned after the library run lifetime), the UI only reads a run by id (`runs.service.ts`: start, read, cancel, decide). A run list or conversation overview needs a design decision: persistence of conversations (store, retention, memory interplay) and then a paged endpoint (default limit, server-side maximum page size, stable order such as newest first with an id tiebreak, a slim list item without messages, memory part and pending arguments). Not built.
- **Scope and auth**: every route goes through `RunEndpointConventions.Owner` (cookie scheme of the Auth area plus the unrestricted-owner-session gate); the read route alone allows a recovery-restricted session and then omits the memory part. Every lookup is `OrchestrationRunStore.Find(runId, ownerId)`, which returns null for another owner's run; start with a foreign `continueRunId`, read, cancel and decide all answer 404. Tests pin the route protection (`OwnerRouteGuardTests`) and the 404 for an unknown run (`A_follow_up_run_carries_the_conversation_and_a_message_too_long_is_refused`); the other-owner case (start with a foreign `continueRunId`, read, cancel, decide) is pinned by `OtherOwnerRunsTests` since this commit.
- **Over-sharing**: the run view holds the assistant and owner texts, never tool results; internal provider, model or key information is not part of it. The waiting call carries its complete stored arguments (needed for the confirmation card), the memory part carries item text and the owner's origin quote. Each poll resends the pending list and the memory part, only messages are cursor-based; acceptable for one owner.
- **Errors**: 400 for body invalid, message empty or too long, negative `after`; 409 for busy; 404 for unknown or foreign ids (no 403, so ids are not probed); all as ProblemDetails with fixed titles (`RunRoutes`), unhandled exceptions go through `UseExceptionHandler` with `AddProblemDetails` (`Program.cs`). The UI maps 409, 400, 404 and everything else to four keys (`run-error-key.helper.ts`). Limits: body 64 KB, `MaxMessageChars` 4,000 over all segments together; the segment count is only bounded by those two (about 4,000 one-character segments fit), harmless but unbounded by design.
- Tests of the run routes: `OrchestrationApiTests` (invalid bodies, busy, follow-up, caps), `NullSegmentApiTests`, `MessageSegmentsApiTests`, `OrchestrationBackgroundApiTests`, `MemoryRunApiTests`, `RestrictedSessionRunViewTests`.

## Screenshots

`scripts/screenshots.ps1` (with `scripts/screens/shoot-shell.mjs`) re-shoots the shell screens: own API on a free port, scratch database and data folder (removed afterwards), headless Edge. The theme is set only through the app's own appearance select; the script fails if the rendered theme or the select value disagrees. Earlier shots forced `data-theme` and left the select on the system theme, which was misleading; the settings screens were re-shot with the new script.

Files under `docs/screens`:

- `ratio-shell-main-light.png`, `ratio-shell-main-dark.png`: main page of the shell, wide.
- `ratio-shell-main-narrow-light.png`: main page at 420 px.
- `ratio-shell-memory-light.png`, `ratio-shell-memory-dark.png`: memory page.
- `ratio-shell-settings-light.png`, `ratio-shell-settings-dark.png`: settings page, the theme select shows Hell and Dunkel matching the render.
- `ratio-shell-toast-dark.png`: toast inside the shell.
- `ratio-toast-light.png`, `ratio-toast-dark.png`: the toast component alone.
- `ratio-bar-light.png`, `ratio-bar-dark.png`: the Ratio bar, collapsed.
- `ratio-bar-hint-light.png`, `ratio-bar-hint-dark.png`: the bar with its hint.
- `ratio-bar-grown-light.png`: the bar grown by a long request.
- `ratio-bar-conversation-light.png`, `ratio-bar-conversation-dark.png`: the bar with a conversation.
- `ratio-bar-page-light.png`, `ratio-bar-page-dark.png`: the `/bar` page; `ratio-bar-page-narrow-light.png` narrow.

Only the two settings screens were verified for the select; other screens do not show it. The toast screens were not re-shot.

## Open points

- Open point 3d (client detection) is done, pin CogiArt.Common 56dfd1b: the shell renders only the content area when `KcShellHostService.isHosted()` is true (no header, nav, footer; the main page stays mounted). Proven by spec only (provider stub); no host sets the marker yet. Tauri sub-frame behaviour is an open point for Ianus G4.3. Guard: `shell-detection.guard.spec.ts`.
- Footer imprint and privacy link wait for the server-mode owner decision.
- Candidate: lift the toast host into Common so all apps share it.
- `--backgroundColorHover` is not covered by the text contrast guard.
- A run or conversation list (see the runs review): needs persistence and an owner decision.
- The other-owner 404 on read, cancel, decide and continue is pinned by `OtherOwnerRunsTests` (no missing pin left).
- A scratch database named `ratio_screens` (without suffix) from an earlier stage may still exist on the development server; the script only drops its own suffixed database.
