# Knowledge hand-off, step 3 (Ratio)

Corrected copies of the knowledge entries of the super repo (`origin/main` 8ad6f56e) that name the old Ratio name. Produced by the rename tool with the final names (Ratio, Dictor, Auditus, Ianus, CogiArt.Common), then reviewed by hand. The files sit below this folder under their NEW path; the SourcePath of an entry is the path below `docs/knowledge/`. The old path of every entry (with the old product word) is not written here because the residue guard of this repo forbids old words; the column "Old blob" names the exact source file (`git -C C:\SourceCode ls-tree -r origin/main docs/knowledge` shows its old path).

| Old blob (origin/main 8ad6f56e) | New SourcePath | Changed lines |
|---|---|---|
| af325e69bb | `auditus/cogiart-auditus-ianus-bar-and-speech-stack-d0-d6-2026-12-20.md` | 7 |
| dad35c09de | `auditus/cogiart-auditus-internet-login-server-move-2026-12-05.md` | 73 |
| eac515fe3e | `ianus-shell-g1-rename-guards-2026-12-21.md` | 5 |
| 89c8b77828 | `ops/pc1-night-operations-goldenset-kills-dotnet-2026-12-20.md` | 1 |
| 647f98eccf | `parakeet-local-stt-2026-10-22.md` | 7 |
| 01a58de75a | `dictor/dictor-overview-2026-12-16.md` | 95 |
| 0813aa1ed6 | `ratio/ratio-direction-2026-12-19.md` | 43 |
| 001cf1c4b0 | `ratio/ratio-overview-2026-12-18.md` | 51 |

Notes:

- File names: the tool renames `<old family>-<old word>-...` to `cogiart-<new word>-...` (two entries in the Auditus folder keep a `cogiart-` prefix); drop the prefix on import if the plan's shorter names are wanted.
- Left unchanged on purpose: the production host name of the Auditus server, its cookie name in the one login-server entry and a stale host name in the Dictor overview (infrastructure facts, owner decision D8: production host unchanged; the cookie and host move with their own steps).
- One cross-reference to another entry was updated to its new SourcePath (Dictor website entry, folder `dictor/`).
- The entry about the Ianus shell guards had sentences that the tool turned into nonsense (name mapping, retired names, a "kept until renamed" list with literal old values); they were rewritten by hand, the retired names were removed.
- Not added: the first line "formerly ..." of plan 12.3 rule 3, because an old word inside this repo fails its residue guard; the owner session adds it on import if wanted.
- Not part of this hand-off: `docs/unified-client` documents (listed in the report) and the DevKnowledge store itself (re-ingest, old SourcePath check and duplicate deletion are the owner session's step).
