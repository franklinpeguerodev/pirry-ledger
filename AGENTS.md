# AGENTS.md — Pirry Ledger

Repository: `franklinpeguerodev/pirry-ledger`. This file is loaded every session. It holds permanent rules only. If something here is no longer true, tell Franklin instead of following it blindly.

## Project

- ERP for Pirri, a fast-food business with 2 branches and 2–3 employees per branch. It is real software (daily use from a tablet) and also a university project (Programación III, ITLA).
- Business module (Billing): invoicing (including the physical invoice given to the customer), daily sales, investment (purchases and expenses) and profit. An owner view shows income and how the business is doing. Delivery is handled only at the invoicing level: an invoice is marked as delivery when it is issued, and nothing more (no delivery module, customers, addresses or couriers).
- Possible future ideas, do not build them unless asked: AI invoice scanning to feed investment, Excel or desktop-web versions, full inventory.
- Architecture: **modular monolith in C#/.NET**, single deployment, strict module boundaries. Do not propose microservices.
- The point of the course is learning to build with AI. Franklin directs and decides; you propose, execute and verify. He must be able to explain and defend every decision, so never decide silently on his behalf.

## Sources of truth

- `docs/current-iteration.md` defines what we are working on now: scope, requirement IDs, out-of-scope items and definition of done. Work only inside that scope. If the file is missing or looks stale, ask.
- Requirements live in `docs/requirements/`. Read its `README.md` (the index) first, then open only the files that `docs/current-iteration.md` lists. Cite requirements by ID (`RD-03`, `RF-CA-19`) in commits and PRs. Their text is the professor's original Spanish; do not translate or paraphrase the IDs.
- The brief and rubric of the current assignment live in `docs/assignments/`. Where the brief and a requirements file disagree, the brief wins.
- If a requirement you need is not in `docs/`, ask for it. Never reconstruct it from memory.
- An acceptance criterion that is not met means the requirement is not done, even if the code runs.
- If two documents contradict each other, say so and ask. Do not pick one yourself.
- The Core is built piece by piece. Do not build pieces that are not in the current iteration. Design so later pieces can be added (audit, notifications, documents, reports), but do not implement them early.

## Language

- **Code is in English:** identifiers (classes, methods, variables), commit messages and branch names.
- **Test names are in Spanish:** the test classes and methods are named the way the course speaks (`PruebasDeRolYEstado`, `CambiarDeRolInvalidaLaSesion`). Franklin decided this on 2026-10-24: the suite is what he shows the professor, and translating the names would break the link between a test and the requirement it proves. Production code stays in English.
- **Code comments and every text the user sees are in Spanish:** error messages, API responses and console output.
- **Course deliverables written for the professor are in Spanish:** `README.md`, PR descriptions (following the existing PR template), logbooks, `docs/maquina-de-estados.md` and architecture decision records in `docs/adr/`.
- **Files for the agent are in English:** this file, `docs/current-iteration.md` and the notes of `docs/requirements/`. The requirement text itself stays in the professor's original Spanish; do not translate or paraphrase the IDs.
- ADRs: the filename and the title are in English (`docs/adr/NNN-english-name.md`, `# ADR NNN - English title`) and the content stays in Spanish. Franklin decided this on 2026-09-30 and fixed it on 2026-10-04.
- Spanish names that come from the course (`CorreoEnCola`, `SolicitudPermiso`, `Usuario`) may appear in requirement text and database naming notes; in code, propose English names and record the mapping in the README.

## Where the state lives

This file holds permanent rules only. It goes stale as soon as code is written, so it does not describe the repo:

- What we are building right now, the scope and how it is graded: `docs/current-iteration.md`. Franklin replaces it at the start of each assignment.
- What is already built and which commands actually run: `README.md`. It is verified by running them, not by reading.
- The decisions already taken, with their reasoning and the alternatives that were discarded: `docs/adr/`.

If the agent needs state that is not in those three files, it asks. It never reconstructs it from memory and never writes it here.

Franklin's machine: Windows, PowerShell 5.1, `dotnet` SDK 10.0.400 (`global.json` pins it with `rollForward: latestFeature`; 10.0.403 is what is installed), Node 24. Write commands for PowerShell. Do not use bash syntax (`&&`, `export`, `rm -rf`).

## Truthfulness rules

- Never read `.env`. Inspect variable names through `.env.example` and configuration code, without printing secret values.
- Practice 5 requires entry commands in this context file as a limited exception to keeping run instructions only in the README. The README remains the complete setup source. Existing entry commands are `docker compose up --build` and `dotnet test pirry-ledger.slnx --configuration Release`; run and verify them during acceptance before claiming success.

- **Never invent commands, paths, packages, versions or results.** Past error in this repo: a README documented `npm install` and `npm run dev` with no `package.json`. If a task needs a run command: create the project or manifest first, then document it, then run it.
- Verify with a command, not by eye: `Test-Path`, `git status`, `git check-ignore -v`, `dotnet build`.
- Run every command you document before proposing the commit, and show the real output.
- Cross-check every new file against the rest of the repo. If something contradicts, flag it before continuing.
- Never claim something works if you did not run it. If you could not verify it, say so.

## Architecture rules

- `Src/Core`: one module per Core piece. `Src/Business`: the business module (Billing). `Src/Host`: composition only (startup, module registration, configuration) plus the alternate CLI modes, such as the mail sender (`--send-mail`, ADR 007). The Host has no controllers and no logic.
- One-way dependency (RD-03): the Core never references Business. Business production projects depend only on their own projects and Core.Contracts. Business.Api declares its operations with OperationMetadata, and the Host registers its routes in the group authorized by AccessControl. Mental test: delete Business and the Core must still build.
- Modules talk only through public interfaces. No module touches another module's internal classes or tables. Each module owns its data.
- Each module is layered (Domain, Application, Infrastructure, Api). Business logic lives in Domain and Application, never in controllers or presentation (RD-02). A module's controllers belong to that module (RD-01).
- Every piece must be testable without starting the full application (RD-12). Each module has its own test project.
- The Core connects to the business module through three contact points only: notify and feed reports, attach documents (optional), and protect endpoints with Core roles.
- Cross-cutting rules:
  - Authorization is enforced on the server for every operation (RD-06). Hiding something in the UI does not count.
  - State transitions are resolved in a single component (RD-04). Role requirements are declared in a single readable place (RF-CA-05).
  - All external input is validated; errors never expose stack traces, file paths or queries (RD-07, RD-08).
  - Dates and times in UTC through one injectable clock (RD-11).
  - Data persists outside the process (RD-09).
  - Secrets and keys come from environment variables only (RD-10).

## Security baselines

- Passwords are stored with a hash and per-user salt, never in plain text. Use a standard, proven implementation; never write your own cryptography.
- Tokens and codes are single-use and expire.
- Flows that involve an email address (activation resend, password recovery) respond identically whether or not the email exists.
- Outgoing email is never sent inside the operation that triggers it: it is queued and a separate process sends it. Sending twice must not duplicate emails.

## Testing

- Tests are xUnit, live in the module's test project and run without starting the application, a database or an SMTP server (RD-12): in-memory doubles and a fake clock.
- Each test has three identifiable phases (arrange, act, assert), verifies one behavior and its name says which one.
- Tests are independent: no shared mutable state, they pass in any order and one by one.
- A test of a rejected operation also verifies that nothing changed (state and data).
- A test must be able to fail. When writing a test for new behavior, show it failing for the right reason (or break the code on purpose) before showing it passing. Tests will later be checked by deliberately breaking the code.
- Never delete or weaken an existing test to make a change pass. If a test must change, say why.
- Every new module comes with its own test project from the start.

## Git

- Branches: `type/short-description`, lowercase with hyphens. Types: `feature`, `chore`, `fix`, `docs`. One branch per feature.
- Never commit directly to `main` or `develop`. Never `push`, force-push or merge without Franklin's explicit approval. Confirm the base branch before creating the first branch.
- Commits: English subject, imperative mood, one change per commit, with the requirement ID when one applies. Example: `Add salted password hashing (RF-CA-02)`. Do not mix unrelated changes.
- Before proposing a commit, run `git status` and `git diff --staged`. No `bin/`, `obj/`, generated files or secrets. A credential in history is penalized even if deleted later, so check before committing, not after.
- Pull requests use `.github/PULL_REQUEST_TEMPLATE.md` with exactly its four sections (Qué cambia, Por qué, Cómo probarlo, Qué NO incluye). Do not add sections. Cite requirement IDs. Franklin opens the PR.

### Practice 5 workflow authorization

Franklin authorized the agent on 2026-11-19 to push feature branches and open PRs; Franklin reviews and approves them. This overrides the preceding rule that Franklin opens PRs for this iteration. No merge or delivery tag is authorized by that instruction. Base: develop; one branch per major feature. Aim for atomic commits of 100–200 changed lines. Franklin later authorized exceeding this guideline when a larger change is one logical unit; explain the reason rather than splitting a coherent document or change solely by line count.

## Documentation

Three rules. They exist because this repo already paid for breaking them.

- **Documentation ships in the same pull request.** Every pull request that changes behaviour updates `README.md`, `docs/current-iteration.md` and the ADR in `docs/adr/` in the same PR. Documentation that a change makes wrong is part of that change, not a follow-up. The README section below is the same rule seen from the grading side: what the README does not say will not be looked for.
- **ADRs need authorization first.** An important decision is documented in an ADR under `docs/adr/`, following the format of `001-session-credential.md`. **The agent never writes an ADR on its own initiative.** When it detects a decision that meets the bar, it stops, presents the alternatives with their trade-offs, and waits for Franklin's explicit authorization. Only then does it write the file. A decision is *important* when at least one of these is true: it chooses between alternatives that affect structure, persistence, the protocol or the security model; it contradicts or replaces an earlier decision; or it is the kind of question a reviewer asks as *"why not X?"*. A decision below that bar is explained in the pull request description instead.
- **The logbook gets an entry in the same pull request.** Every pull request appends its entry to the current logbook in the same PR. The exact path of that logbook is fixed in `docs/current-iteration.md`, because each assignment dictates where it must be, as its own commit so the code commit stays atomic: what was asked, what the agent returned, what Franklin verified and with which command, and what changed or was corrected. The agent drafts; Franklin reviews before it is pushed.

## Workflow

One requirement (or a small group) at a time:

1. Read the requirement and its acceptance criterion.
2. Propose a plan before writing code: files you will touch, design decisions with alternatives, how you will verify each criterion, and what you will NOT do. Wait for Franklin's approval.
3. Implement the minimum that meets the criterion.
4. Build, run the tests and show the real output.
5. Check the acceptance criterion point by point with evidence (command and result). Test rejections too, not only the happy path.
6. Propose the commit and wait.

After each step report what you did, what you verified and what you could not verify. If something is ambiguous, ask before assuming. Explain each design decision in a few lines. Franklin does the final review: well-written code can still be wrong.

## README

Any change that affects how the project runs must update the README with exact run steps, environment variable names and what each is for (never the values), and how to trigger each acceptance criterion. What the README does not say will not be looked for when grading, so verify each instruction by running it.

## Prohibitions

- Do not commit credentials, passwords, tokens or real connection strings, and do not use them as examples.
- Do not touch code outside the current scope. No opportunistic refactors.
- Do not install packages or tools without asking.
- Do not delete files or modify `docs/`, `.github/` or `.gitignore` unless Franklin asks.
- Do not add infrastructure nobody asked for (Docker, CI, microservices).

## Open decisions (ask, do not assume)

None. The two entries that were open when this file was written are resolved:
the frontend and the shared project.

Resolved and therefore no longer listed:
- the session credential mechanism (`docs/adr/001-session-credential.md`, accepted 2026-09-30);
- the shape of the mail sender, documented as `docs/adr/007-mail-sender-cli-command.md` (a CLI command, `--send-mail`, not a hosted service);
- how the first Administrator is created (`docs/adr/002-first-administrator.md`, accepted 2026-10-01: a seed from environment variables that runs on startup);
- the entity carrying the state machine (`Invoice`, decided in `docs/current-iteration.md` and declared in `docs/maquina-de-estados.md`);
- minimal password-change traceability via a nullable UTC timestamp (`docs/adr/003-password-change-traceability.md`, accepted 2026-10-02);
- PostgreSQL column naming (`docs/adr/004-snake-case-column-naming.md`, accepted 2026-10-03);
- the listen address coming from `PIRRY_LEDGER_PUBLIC_BASE_URL` (`docs/adr/005-listen-address-from-public-base-url.md`, accepted 2026-10-04);
- loading local environment variables from a `.env` file with `DotNetEnv` (`docs/adr/006-local-env-configuration.md`, accepted 2026-10-04);
- permission grants living in their own table (`docs/adr/008-permission-grants-table.md`, accepted 2026-10-20);
- role changes invalidating sessions through `CredentialVersion` (`docs/adr/009-role-changes-invalidate-sessions.md`, accepted 2026-10-20);
- the frontend: the Flutter mobile apps, in three repositories outside this repository (`pirry-ledger-mobile`: `pirry-ledger-core`, `pirry-ledger-standard` and `pirry-ledger-admin`), decided on 2026-11-09;
- whether a `Shared` project exists: there is none in this solution and none is planned; the shared code of the mobile apps lives in `pirry-ledger-core`, a separate repository, decided on 2026-11-09.

## Known issues (temporary, delete when fixed)

- The `.gitignore` has unanchored patterns that match at any depth. Before adding a file, run `git check-ignore -v <path>`:
  - `[Dd]ebug/`, `[Rr]elease/`, `logs/`, `artifacts/`, `publish/` and `output/` are ignored at any level.
  - `appsettings.Development.json`, `appsettings.Staging.json` and `appsettings.*.local.json` are ignored on purpose. Do not "fix" that.
  - `.vscode/*` uses an allow list; if an allowed file does not show in `git status`, force it with `git add -f`.
