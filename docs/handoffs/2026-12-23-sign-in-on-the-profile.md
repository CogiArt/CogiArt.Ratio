# Sign-in to Ratio moved to the profile (2026-12-23)

Local commits on `main`, nothing pushed. Details: `AGENTS.md`, sections "App frame" and "Settings and profile".

- Roboto from CogiArt.Common; `@fontsource/roboto` removed.
- CogiArt.Common pinned to `c37e809`; leave guard on memory, profile and settings; Ratio's DOM reading reduced to what the cards do not report.
- Authenticator app (with recovery codes) and sign-in log moved from the settings to `/profile`.
- One change in a guard helper: `testing/style-tokens.testing.ts` lists the library's new token file `kc-role-tokens.scss` (as the library's own guard does).
- Behaviour changes in `provide-section-outline.spec.ts`: an untouched connection panel or credentials form no longer holds the page; the specs now type first.
- .NET unchanged by these commits, `dotnet test` not rerun.
- Never seen in Ianus.

## Wishes for CogiArt.Common

- A password-change card (the API route exists, no UI).
- `kc-step-up-form` should report its typed password and code (`kcReportUnsavedInput`).
- The totp card should report recovery codes while they are on their way (renew in flight).
- `kcUnsavedInputGuard` should let a page go once the session ended.
