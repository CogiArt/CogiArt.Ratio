# Ratio in the client shell: bar, panel, restore (PC 2, 2026-12-22)

State: everything below is pushed up to `9618678` (`dotnet test` 563 passed, 2 skipped; `npm test` 846; lint and build green).
The sections are in the order of the work; a later section replaces what an earlier one says (versions, limits, "local only").
The bar does not offer its own "new conversation" control (contract 2 expects a page to offer one); the panel has one.

## Built
- Hosted `/bar` with the shell signals, hosted `/panel`, `GET api/runs/current` and `POST api/runs/current/close` (memory only),
  the hold of Allow/Decline after cards move or appear, favicon, CogiArt.Common `774c34a`.
- Behaviour and limits: `AGENTS.md`, sections "Client shell (Ianus)" and the run routes.

## Changed afterwards: one web app, three faces (lead)
The app window inside the shell keeps header, navigation and footer; only the main page's request input is gone there. The
settings/memory cross links were removed as redundant. Details: `AGENTS.md`, "Client shell (Ianus)".

## Seen rendered (headless Edge, not inside Ianus)
Plain and hosted bar, signed-out hosted bar, empty panel, main page. `__ready` left 0.15 to 0.4 s after navigation; gear and Escape sent
their signals without leaving the page. No confirmation card, no run and no dictation was seen rendered. `scripts/e2e-dictor.ps1` was not
run after the API changes.

## Open
- The signed-out bar shows no microphone button; the shared-bar decision wants it visible and disabled.
- In a plain browser the hidden main page (behind memory and settings) may still record with Space in talk mode; read in code, not
  tested. Hosted it has no composer any more.
- With a card that expired next to a confirmed one, the confirmed call's result never reaches the model
  (`OrchestrationRunState.ExpireOverdue`).
- The hosted app window with header, navigation and footer was never seen rendered or inside Ianus (specs only); the header's
  sign-out and the footer's source link (new tab) are now reachable there.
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

## W7: AI providers from Auditus, linked side (2026-12-22)

Built: CogiArt.Common `6e22efe`, the linked side of AppLink (routes, own secret purpose), migration `AppLinkLinked`. Behaviour and
limits: `AGENTS.md`, "AI providers from Auditus"; wishes for Common there too.

**Upgrading: back up the owner database first.** Ratio migrates on every start, so the first start of this version changes the
database `ratio`. No owner database was started or migrated while building this.

No connect UI yet (W4, other session); the provider settings are unchanged, so a model can still be configured in Ratio.

Seen rendered (headless Edge against a throwaway database, dropped afterwards; shell marker faked, not inside Ianus): the new pill
bar on `/bar` fills the width, is 58 px high at a 900 px window and 50 px at 420 px, plus 6 px page padding on each side. Hosted at
420 px the field is only 148 px wide and its placeholder wraps with a scrollbar (not compared with the old pin).

Not done: a connect against a real Auditus, `scripts/e2e-dictor.ps1`.

## Findings of the Ianus test (commit `0dd8cec`), fixed in two commits
- **A click about 100 ms after a card appeared ran the write** (`/panel?order=`): reproduced. Every newly appearing card is now held
  (`CARD_HOLD_MS`), on every page and path.
- **A waiting card out of view** (`scrollTop` 0 on a panel with history): reproduced. The cause seen: the run of the address is shown
  first, the history is then put above its card, and the log did not scroll below a card already shown. The log now brings the card
  back, also when it comes into sight.
- Both checked in headless Edge against a stub of the API (shell marker faked, no Ianus, no database, no model): hidden tab to visible
  and the way back from `/memory` included.
- **Hosted bar 104 px in a 72 px window:** reproduced. No line below the bar hosted, one-line status, placeholder does not wrap.
- **Hosted `/ratio` had its own input / no sign-out** (both `3e81590`): not reproducible at HEAD; no composer, Cancel and sign-out
  visible, Cancel visible in the panel.
- **Sign-out left bar and panel filled:** the sign-out is now announced over the conversation channel. Designed here; no Auditus
  clone was available to compare with.
- **`scripts/e2e-dictor.ps1`:** Ratio gets an unused speech address; the default Dictor folder works from a worktree. The script was
  not run against real services.
- Still not seen inside Ianus; no model, Dictor or microphone was involved. The e2e script has not been run since the API changes.

## Card holds and dictation on sign-out (follow-up, specs only)
- A memory line or lapse notice changing above a waiting card, and a new height of the log, now hold Allow/Decline. A sign-out
  elsewhere also stops a dictation on the main page. None of this was seen rendered or with a microphone.
- Still not held: changes inside the memory part that do not go through the conversation (a decided or refused candidate leaving, an
  undone or changed item, a card's edit mode or error text, an opened list of applied items), and content that grows or shrinks
  inside the log while its box keeps its size (beyond the changes above).

## Proposal for the owner: exception to hard rule 5 (not decided, AGENTS.md unchanged)

> Exception, app link only: to take over AI providers (address, key, models) from a source app of the same owner, Ratio may call
> that app over https on another machine. Only after the owner has entered the link code and confirmed the preview. No other
> content leaves this PC by this route, and no other function may use it.

Reason: the owner wants keys kept in one place only, and their Auditus runs on the server. The code already allows an https source
on any host (CogiArt.Common); after the first confirmed apply Ratio refreshes every 5 minutes without a further click. Until the
owner has decided, nobody links a real source.

## Connect card, fold without reload, 780 px (same day, later session)

Built (local commits, not pushed): CogiArt.Common `1a79f77` (no model change, so no new migration), the connect card in the AI
settings, the hosted bar for a fold that only hides it, and the layout fix for the 72 px window. Behaviour and limits: `AGENTS.md`,
"AI providers from Auditus" and "Client shell (Ianus)".

**The owner question below is now reachable in the UI:** the card accepts a link code that names an https source on another
machine. Hard rule 5 is unchanged and the proposed exception is still undecided; until then nobody links a real source.

Seen rendered (headless Edge, scratch database dropped afterwards, shell marker faked, `/api/runs` answered by a stub for the
waiting card): the unconnected card wide and narrow, the bar empty, with a long request, a pasted block and a status at 780, 640
and 420 px. Not seen inside Ianus; no fold by a real shell, no microphone, no source. `scripts/e2e-dictor.ps1` was not run.

## P6: hand-over between the apps (shell contract 2), 2026-12-22

Built on CogiArt.Common `dffacc8`; behaviour and rules: AGENTS.md "Hand-over between the apps". Local commits only.

Deliberately not built, needs an owner decision:

1. Auto-submit of a received `send` (contract section 4 step 5).
2. Keeping received `Typed`/`Dictated` as speech when `provenOnThisPc` (contract section 4, target rules; conflicts with hard rule 6
   as written). Until then a request spoken into another bar arrives in Ratio as pasted data.

Assumption to confirm: what a click on the role icon moves to (next role of the ring).

Needs on CogiArt.Common (not changed):

- The contract and `KcHandOverReceiver` describe `send` as "submits"; if Ratio's rule stays, say that a target may only place the text.
- The role icon click has no defined target role; define it once so the three apps step alike.
- `KcBarComponent.handOut` covers the field only; an app with closed blocks must lock or write its own source.
- `fakeShell` (`src/testing`) has no roles or message helpers for app specs; Ratio wrote its own bridge stand-in.

Seen once in headless Edge against a stub server with a faked shell marker (ready, listen, hand-over navigation, offer and commit at
780/640/420 px). Open: never seen in Ianus (real `chrome.webview`, window switching, `folded`), never run against Auditus or Dictor (Dictor `main` had no hand-over when this was built).

Tests: `dotnet test` 563 passed, 2 skipped; `npm test` 807 in 58 files; lint and build green.

## Hand-over receiving side hardened (2026-12-22)

A held Enter from the source bar can no longer send the received text, a commit that meets a request or an own hand-over waits, and
a newer hand-over refusal is shown over an older error. Behaviour: AGENTS.md "Hand-over between the apps". Specs only; never seen in Ianus.

Needs on CogiArt.Common (not changed): `kc-bar-field.directive` should not emit `sendRequested` for `event.repeat`.

## Small follow-ups (2026-12-22)

`signed-in` and `card-settled` on the conversation channel, and a grip hint without arrow keys. Behaviour: AGENTS.md "Client shell".
Specs only; never seen in Ianus.

- Needs on CogiArt.Common (not changed): no `aria-keyshortcuts` on the grip when the app does not move by keys.
- `scripts/e2e-dictor.ps1`: the default Dictor folder is right from a worktree (checked with a throwaway worktree; fixed earlier in
  `a4c138e`). On this machine there is no `C:\Repos\CogiArt.Dictor`, so a run here needs `-DictorRepo`. The script was not run.

## Open owner question: origin of a proven received text (2026-12-22)

**Question:** may a text another app hands over keep `Typed`/`Dictated` in Ratio when the shell proved it (`provenOnThisPc`)?
**Recommendation:** keep the origin only if proven; never auto-submit. This replaces items 1 and 2 of the P6 list above:
auto-submit is out of scope, the origin is the one open question.

Prepared, shipped strict: `KEEP_PROVEN_HAND_OVER_ORIGINS = false` in `domain/constants/bar-page.constants.ts` (read through the
token `HAND_OVER_KEEPS_PROVEN_ORIGINS`). Changing it to `true` is the whole code switch. Tried once and reverted: 11 specs then
fail on purpose, "ships strict" and 10 in `bar-page.handover.spec.ts` that expect a pasted block for a proven text; they have to
be adapted with the decision, and so does hard rule 6 in AGENTS.md. What "on" means: the kept words are the owner's speech, so
they can become memory like typed words; they stand in read-only blocks. `provenOnThisPc` is the shell's statement, the origin
labels are the source page's. Auto-submit of a received `send` is not built, neither switched nor hidden (contract 2 says `send`
submits). The target rule of `docs/contract-2.md` (CogiArt/CogiArt.Ianus) matches "on". Specs only, never seen in Ianus.

## App window on the shared frame (2026-12-23)

The app window (plain and hosted) uses the frame of CogiArt.Common `07c7caf`; Ratio's header, navigation and footer are deleted. `/bar`
and `/panel` keep their look (the pin itself brings the library's smaller card buttons, which reach only `.card-body` buttons). Behaviour,
confirmation cards, holds and hard rules are unchanged. Details and what the frame lacks: AGENTS.md "App frame".

- Specs changed: `shell.component.spec.ts` (selectors of the frame, the foot of the rail now lists profile and settings, new "no search,
  no filter"), `panel-page.component.spec.ts` (absent list names `kc-app-frame`), `memory-page.component.spec.ts` (kind label is the note
  card title; the rejected region folds with a section header button instead of `<details>`), `settings-page.component.spec.ts` (h2 inside
  `kc-section-header`). Protected rule-6, composer and memory contract specs and the guards unchanged.
- Seen rendered in headless Edge (scratch database, dropped afterwards; runs and memory answered by a stub): main, memory and settings at
  1280, 780 and 390 px, light and dark; a waiting card at 390 px was allowed by a mouse click. Not seen inside Ianus; the hosted app window
  is proven by specs only. `docs/screens` renewed with `scripts/screenshots.ps1`; the toast picture
  by hand with a stubbed failing save.
- Open for the owner: the profile icon without a profile page (AGENTS.md "App frame", point 2).

Tests: `dotnet test` 563 passed, 2 skipped; `npm test` 848 in 60 files; lint and build green.

## Library `42ab2a6`: held Enter, role switch, block and field layout (2026-12-23)

- Pin `42ab2a6`. The library's field covers a held Enter; Ratio's one-second hold and `enter-send-guard.ts` are removed. Ratio keeps
  only the cancel of a repeating Enter on a button and `takeOver([])` in `receive()`. A fresh Enter after a received text or after
  unfolding sends on its release.
- The role icon uses `pressRole`; with the marker `switchesRole` an empty field or a target without hand-over switches the window.
  The pasted-block prefix is cut with `kcCutText`.
- Hosted bar: an untouched block takes the field's space (cross button, paste symbol); the field is one line scrolling sideways.
- Checked: UI tests 859, lint, build; headless Edge with a faked shell and a stubbed API at 780, 640, 420 px, light and dark. No
  .NET or script change, so `dotnet test` was not run. Not seen in Ianus: the switch, the held key, the layout.
- Open: at 420 px only the first word of a block shows; multi-line text typed with Shift+Enter in the one-line field was not
  rendered. The library's cross icon is named `close` ("closes the panel"); a remove meaning would be a library wish.
