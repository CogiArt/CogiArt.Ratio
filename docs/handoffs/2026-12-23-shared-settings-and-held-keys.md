# Hand-off 2026-12-23: CogiArt.Common a51072e, shared settings outline, held keys

Local commits on `main`, nothing pushed. Details: `AGENTS.md`, sections "App frame", "Settings and profile", "One open run per owner".

## Done

- Submodule pinned to CogiArt.Common `a51072e`.
- Frame: no bell (CSS workaround removed), logo links to the main page, sign-out disabled while it runs.
- Library `kcRefuseHeldKey`, `awaitEnterRelease()`, icon `remove`, short and long hand-over failure texts.
- Shared outline: new page `/profile` (theme and language moved there from the settings), `/settings` as the own section.
- Confirmation card: 2px focus outline also in `/panel`.
- `scripts/screenshots.ps1` shoots the profile too; `docs/screens` re-shot.

## Differences from the order

- The profile link of the rail is shown (the order said `showProfile=false`): the outline needs a profile page, because the settings
  page points to it and a jump from the shell goes to it. A hidden link to an existing page made no sense.

## Open

- Owner / lead: what belongs in Ratio's own profile section (today a heading without content).
- Never seen in Ianus: the rows of the other apps, the jump between apps, the `listen` of the main window.
- The memory cards in `/panel` have no 2px focus outline (same cause as the confirmation card had).
- CogiArt.Common, wishes: a way to leave the own section out when an app has nothing for it; a level below the app heading for the
  app's own sections; `kcRefuseHeldKey` has nothing for a held Enter in a textarea that just took the focus (Ratio keeps
  `refuseHeldEnter`); the README does not describe `kc-app-sections`.
