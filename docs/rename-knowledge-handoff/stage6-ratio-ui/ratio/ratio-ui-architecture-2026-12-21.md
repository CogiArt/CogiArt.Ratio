# Ratio UI architecture, guards and runs API facts (2026-12-21)

Ratio's UI is an Angular app (standalone components, signals) on the shared CogiArt.Common UI library, pinned at Common `e4ef609`. Routes: `/login`, `/setup`, `/bar` (the Ratio bar alone), and the shell with `/ratio`, `/memory`, `/settings`.

## Layers and shared parts

- `domain` (constants and models), `application` (services, guards, helpers), `infrastructure`, `presentation` (`auth`, `bar`, `shared`, `surface`, `toast`, `workplace`); the direction is pinned by a layer guard spec.
- One request composer is shared by the main page and the bar page; segments carry their origin (speech or pasted) and the Api's fail-closed rule applies (only the exact kind "Speech" is speech).
- Toast on `ngb-toast` with an own close button and aria roles; toast text comes only from translated keys.
- The directive `ratioNoAutofill` turns browser autofill off on secret and free-text fields.
- Theme and language come from Common (`ThemeService`, appearance card): browser copy plus server preference. A screenshot of the settings page is only honest when the theme is set through the select, not by forcing `data-theme`; `scripts/screenshots.ps1` does that and fails on a mismatch.

## Guards

UI specs `src/app/*.guard.spec.ts`: command icons vocabulary, cookie-only session, copyright header, i18n catalogue, icon command global only, layer dependencies, MCP token, no autofill on secret fields, one class or interface per file, residue (retired product names), RULE 6 speech origin, style tokens only, text contrast (shared with Common), toast translated text. Not covered by the contrast guard: `--backgroundColorHover`. Api guards live in `CogiArt.Ratio.Tests/Architecture` plus `Api/OwnerRouteGuardTests`.

## Runs API facts

- Routes: start (`POST api/runs`), read from a message cursor (`GET api/runs/{id}?after=n`), cancel, and the owner's confirmation of a waiting call. All need the owner cookie session; reading also works for a recovery-restricted session, without the memory part.
- Runs live only in memory (pruned after the library run lifetime); there is no listing and no persistence of conversations. A run list is a design decision (persistence, retention, paged slim list).
- Lookups are by run id and owner id; another owner's id gives 404 like an unknown id (never 403). Errors are ProblemDetails with fixed titles: 400 (body invalid, message empty or too long, negative cursor), 409 (another request still works), 404.
- Limits: body 64 KB, 4,000 characters over all segments together, one working run per owner. The UI maps 409, 400, 404 and everything else to four message keys.
- The view carries texts, pending calls with their complete stored arguments, notices and the memory part; never tool results, provider or key data.

## Open points

Client detection waits for Common G2; footer imprint and privacy wait for the server-mode decision; toast host may move into Common; a test pinning the other-owner 404 is missing.
