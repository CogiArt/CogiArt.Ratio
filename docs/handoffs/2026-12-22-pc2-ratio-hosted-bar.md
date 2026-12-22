# Ratio in the client shell: bar, panel, restore (PC 2, 2026-12-22)

## Built
- Hosted `/bar` with the shell signals, hosted `/panel`, `GET api/runs/current` and `POST api/runs/current/close` (memory only),
  the hold of Allow/Decline after cards move or appear, favicon, CogiArt.Common `774c34a`.
- Behaviour and limits: `AGENTS.md`, sections "Client shell (Ianus)" and the run routes.

## Seen rendered (headless Edge, not inside Ianus)
Plain and hosted bar, signed-out hosted bar, empty panel, main page. `__ready` left 0.15 to 0.4 s after navigation; gear and Escape sent
their signals without leaving the page. No confirmation card, no run and no dictation was seen rendered. `scripts/e2e-dictor.ps1` was not
run after the API changes.

## Open
- The signed-out bar shows no microphone button; the shared-bar decision wants it visible and disabled.
- The hidden main page (behind memory and settings) may still record with Space in talk mode; read in code, not tested.
- A card that arrives by a poll or a first read is clickable at once.
- "New conversation" or a cleared message can drop finished runs of another conversation that the owner had not seen.
- A refused request with a waiting card was never seen rendered or inside Ianus (specs only); in particular that `__sent?orderId=` for
  an already accepted run shows the panel. `scripts/e2e-dictor.ps1` was not run.
- The golden copy of the shell contract is missing (the shell repo has none); nothing calls `__shell/mic-privacy` (no hook in Common).

## Decided and built: one open run per owner (lead, 2026-12-22)
A new request is refused while a card waits (`409` `ConfirmationWaiting` + `waitingRunId`); decline, cancel, "New conversation" and an
expired card release it. Behaviour and limits: `AGENTS.md` ("One open run per owner", "Client shell"). Removed: revealing an older
open card after a decision, cancel or close (`revealOpenCards`), the cancel target choice among several waiting runs, the
unfinished-first choice of the current conversation. Kept on purpose (a window can still show a stale card): card holds, close cancels
only named runs, unfinished runs first when the current list is trimmed, runs that work or wait never leave a page.
