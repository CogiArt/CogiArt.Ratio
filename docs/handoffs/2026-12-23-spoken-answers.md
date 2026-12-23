# Hand-off: Ratio reads its answers aloud (2026-12-23)

Built (details in `AGENTS.md`, "Voice: reading answers aloud"): spoken answers from the window that sent the request, fixed
announcement of waiting cards, stop command, voice card and name list in the settings, `RunView.foreignContent`. No migration, no
change in `common/`, not pushed.

## Open

- **Never heard or spoken for real:** no speaker or microphone test, no real Klacks.Stt voice, no Ianus run. To check there: the
  answer is audible from the folded-out bar (autoplay), stops on fold and role switch, is not picked up by the microphone, the
  answer after Allow in the panel is audible, the stop icon and the voice hint fit the 72 px bar, the settings row with four cards.
- **Common needs:** a rule that shortens long answers; a stop/speaking control in `kc-bar`; speech interruption for `read`.
- **Server mode later:** `Speech:LocalSttUrl` defaults to loopback on the server (configurable); the browser needs https for the
  microphone; Ratio's local mode binds 127.0.0.1 only (rule 5 unchanged).
