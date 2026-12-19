# Hand-off: Regista memory stage 2 on the second PC

Date: 2026-12-20 (night). For the Regista session on the owner's second PC, which built stage 1 and the style rework. Read this file
completely before doing anything.

## Who decides tonight

The owner sleeps. The owner gave the PC 1 session "Regista: Wissensstand und Brainstorming" the decisions of this night in writing,
with the hard calls to be checked with an advisor model. That session wrote the design and the plan, had both reviewed
independently, worked the reviews in, and releases the plan to you with the message **"Plan freigegeben"**. That message is the start
signal for this work; your standing push release from stage 1 applies (the PC 1 session confirmed it for the night). You stay the
**only writer of Regista code**.

Everything the owner has not decided is a **Night decision** in the design; three points are open questions to the owner (design
§16). You do not decide design questions on your own: if a step needs a decision the design does not make, stop and ask the PC 1
session.

## Binding documents

1. `AGENTS.md` (conventions, hard rules, the styling rule of the style rework).
2. `docs/specs/2026-12-20-memory-projects-and-decisions-design.md` (the design; its section 3 is not negotiable).
3. `docs/plans/2026-12-20-memory-projects-and-decisions.md` (the plan; uncompiled, written against `7c290e7` and, for the UI, the
   style rework `03ada8c`, `e3d55dd`).
4. The stage-1 documents, as far as stage 2 does not change them.

## Rules (unchanged from stage 1)

- Never change `common/Klacks.Common` or move its pin.
- The shared runtime session on your machine (Atrium) has priority: its files, services, ports, databases and processes are not
  yours. One heavy build or test run at a time, always `-m:1`; API and UI tests never in parallel.
- No tags, releases, deploys, NuGet publishing, software installs. The owner's screen-test instance on PC 1 is not yours.
- `main` only, `git pull --rebase` before every push, selective staging, no force push.

## Order

The style rework is done (`03ada8c`, `e3d55dd`). Then:

1. Stage 2, task by task in the plan's order (Tasks 1 to 8 are API and tests; Task 4 already filters anchored items out of the
   always-on block, so `main` never holds a state in which a project stands there). Push after every green task and report each with
   test counts.
2. Task 9 (UI) on the style rework's tokens, global classes and icon vocabulary; the style guards stay green.
3. Task 10 (docs) from the code as built.

Where the plan and the code disagree, the code wins: report the difference with the smallest correction. Where the plan and the
design disagree, the design wins. `MemoryActivationGuardTests` must stay unchanged; if a step seems to need a change there, stop.

## When you stop

After every task, and when you are done or blocked: a short report to the PC 1 session (what was pushed, the commit, the test counts
run by you, what is open). The PC 1 session reviews after groups of tasks and may send findings; fix them before the next task.
