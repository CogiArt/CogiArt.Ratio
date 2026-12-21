# PC 2 session hand-off: CogiArt rename chain, Ratio UI rebuild, Atrium shell field (2026-12-21)

## State at the end of the session (all pushed to main, no tags, no releases)

| Repo | Head | What is in it |
|---|---|---|
| CogiArt.Common | `56dfd1b` | Text contrast tokens and the shared contrast guard (`989d03f`, `e4ef609`), registry schema pin with the optional `shell` object (`ee00ce0`), `KcShellHostService` and the shell-detection guard (`a177847`, `56dfd1b`), neutral example host and documentation IP (`afa9667`, `a2890e5`). |
| CogiArt.Atrium | `063e6d2` | Optional `shell` object per registry app (schema, sample, `ShellEntry`, tests). Nothing writes or evaluates it yet. |
| CogiArt.Ratio | `545c890` + this file | Rename step 3, Ratio UI rebuild (layers, routes, shell, toast, composer, `/bar`, hosted mode), runs API review and the other-owner tests. Common is pinned at `56dfd1b`. |

Details of the UI rebuild: `docs/handoffs/2026-12-21-ratio-ui-rebuild.md`. Screenshots: `docs/screens/ratio-*.png` (bar, bar page, shell main/memory/settings light and dark, narrow, toast). Screenshot procedure: `scripts/screenshots.ps1`.

## Open points

1. **Atrium `register-app` does not write `shell` yet.** Owner of that work: the Atrium session. The shared Atrium working tree belongs to that session; my own clone `C:\Repos\atrium-shell-work` can be deleted.
2. **Hosted mode of Ratio is proven by spec only.** No host sets `__KC_SHELL__` yet. Whether the marker reaches sub-frames in Tauri/WebView2/WKWebView is open for the client shell (G4.3).
3. **Pins:** Auditus follows after its own push, Dictor in a collective step by PC 1. Both can move to Common `56dfd1b` or newer.
4. **Footer** carries only the source link. Imprint and privacy follow with the server mode (owner decision).
5. **Candidates, not built:** lift the toast host into Common; cover `--backgroundColorHover` in the contrast guard; a run list (needs saved conversations, design proposal in the UI hand-off).
6. **Local test databases on PC 2:** `ratio_test` (used by the tests, created by them) and `ratio_screens` (screenshot runs). Both are throwaway.
7. **Persistent copy of the earlier shell field draft:** `C:\Users\hgasp\Documents\CogiArt-Handoff\shell-field-wip.patch` (obsolete now, the field is built).

## Lesson (not a bug in Ratio)

A stray empty file appeared in the shared super repo. Cause, from the agent that did it: PowerShell calls that used `[IO.File]::WriteAllText` with a relative path after `cd`; `cd` moves only PowerShell's location, the .NET process directory stays where the tool started (`C:\SourceCode`). Nothing in Ratio's code, tests or scripts writes there (checked by grep: all writes go to temp folders or an explicit output folder). Rule for briefs: absolute paths only, or `[IO.Directory]::SetCurrentDirectory`.

## Working rules that applied

One heavy build or test at a time; dotnet with `-m:1`; no installs; Rule 6 files (`MemoryActivationGuardTests`, `rule6-speech-origin.guard.spec.ts`, `main-page.rule6-contract.spec.ts`) never weakened; commit and push in separate steps, push only on green; super repo and the knowledge store are changed by PC 1 only.
