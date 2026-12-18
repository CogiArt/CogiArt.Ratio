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
   (Regista's own API code may name `ConfirmAsync(` only in the files of its allow-list, which is empty in S0; S2 adds exactly the owner
   route of the confirmation button).
3. **Drafts with `insertedValues = true` are never passed to an LLM.** Pennino marks a draft whose placeholders the owner filled with
   real values; such a draft (and its text) must not enter any prompt, tool argument or summary of Regista. In S0 no code handles
   drafts, so there is no guard yet; **S2 must add one** together with the first code that reads Pennino drafts (filter before the
   prompt, plus a test that a draft with `insertedValues = true` is refused).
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

## Next slices

- **S2:** orchestration loop in the app (tool catalogue from accepted connections, confirmation route, caps, audit, untrusted framing
  in prompts, the insertedValues filter of hard rule 3).
- **S3:** chat UI with confirmation cards and per-call trace; live test against running Pennino and Distill.
