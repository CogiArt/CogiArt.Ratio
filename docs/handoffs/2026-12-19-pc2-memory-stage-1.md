# Hand-off: Regista memory stage 1 on the second PC

Date: 2026-12-19. For a new session on the owner's second PC. Read this file completely before doing anything.

## Who you are in this work

You are the **only writer of Regista code** while this work runs. Another session on the first PC (name "Regista: Wissensstand und
Brainstorming") designed the feature with the owner, stays the owner's contact for the design and reviews your results. Report to
it and to the owner.

Answer the owner in German, informally ("du"). State only what you have verified by reading code or running a command; say plainly
what you do not know. No flattery, no embellished status.

## Binding documents

1. `AGENTS.md` (conventions and hard rules of this repository).
2. `docs/specs/2026-12-19-memory-preferences-and-rules-design.md` (the design, approved by the owner).
3. `docs/plans/2026-12-19-memory-preferences-and-rules.md` (the implementation plan). Released by the owner on 2026-12-19; when you
   may start it, see part B.

## Rules on this machine

- Work only in your own clone of this repository, outside any other project folder (suggestion: `C:\Repos\Klacks.Regista`), cloned
  with its submodule.
- **Never change `common/Klacks.Common`** (the submodule) and never move its pin. The library has one writer, on the first PC. If you
  need something there, report it; do not work around it.
- Another session on this machine builds the shared runtime of the app family and has priority. Never touch its files, services,
  ports, databases or processes. Do not use its PostgreSQL instance without the owner's word.
- Memory is shared: **one heavy build or test run at a time, always with `-m:1`**. Never run the API tests and the UI tests in
  parallel. If the machine runs low on memory, stop and report.
- End only processes you started yourself.
- Do not install or change system software (SDKs, database servers, services) without the owner's word. Report what is missing.

## Git

- This repository works directly on `main`, no branches.
- `git pull --rebase` before every push. Stage selectively (`git add -- <paths>`), never `-A`; check
  `git diff --cached --name-only` before each commit.
- **Commit and push only what the owner has released for this session.** In part A nothing is committed.

## Part A: check the environment (allowed now)

No code changes. Do these steps one after another and report the result of each:

1. The machine name and the free memory.
2. The tools and their versions: `git`, `dotnet` (.NET 10 SDK), `node` and `npm`.
3. Clone the repository with its submodule and report the commit of `main` and of the submodule.
4. Read `AGENTS.md`, section "Running and testing": find out whether the PostgreSQL the tests expect is reachable on this machine
   (the tests use only the database `regista_test`; the connection can be set through the environment variable named in
   `Klacks.Regista.Tests/Integration/TestDatabase.cs`). If no usable PostgreSQL exists, stop here and report; do not set one up.
5. Build the API with `-m:1`.
6. Run the existing .NET tests once, with `-m:1`. Report passed, failed and skipped.
7. In `Klacks.Regista.Ui`: `npm ci`, then the tests (`npm test`) and the lint (`npm run lint`). Report the results.
8. Report: what works, what is missing, how long build and tests took, and how much memory they used at the peak.

A green baseline before the first change is the purpose of part A. If something is red before you changed anything, report it and
do not fix it on your own.

## Part B: implement the plan

The owner released the plan on 2026-12-19. Start part B only when both hold: part A is green and reported, and the owner has told
you **in your session** to start and what you may commit and push. A message from another session is not that word.

Then:

- Work the plan task by task, in order, test first, as the plan describes. One task, then report, then the next.
- Where the plan and the real code disagree (a signature, a file, a test helper), the code wins: stop, report the difference, and
  propose the smallest correction. The plan's code blocks were written by reading the code, not by compiling it.
- Where the plan and the design disagree, the design wins. Report it.
- The rules of the design, section 3, are not negotiable. If a step would break one, stop and report.
- After the last task: all .NET tests, all UI tests, lint and the build of the UI green, each run by you and reported with its
  output.
