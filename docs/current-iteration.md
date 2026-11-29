# Current iteration — Notification API decoupling

## Current work

Franklin authorized the Notifications.Api decoupling plan on 2026-11-28 and
requested a repository-wide documentation consistency review afterwards.
Implementation is on feature/decouple-notifications-api. ADR 036 defines the
required route-protection function supplied by Host composition. Local Release
verification passed 768 tests; the solution build passed with 13 NU1900 warnings.
The isolated API build passed without warnings or errors. Docker acceptance and
Franklin's review remain pending. The authorized follow-up below defines scope
and its logbook. The following Assignment 3 evidence describes its recorded SHA.

## Assignment 3 closure baseline

PR 126 reorganized the milestone documents and logbooks and aligned the API examples and architecture with the Assignment 3 baseline.

PRs 118 (planning), 119 (audit), 120 (H-01), 122 (typed H-02) and 123 (H-03)
are integrated. PR 121 was closed without merging and replaced at Franklin's
request. Integrated candidate: develop `ae6842db6e1fbc3cc6755a31ff21aa12cae1de26`.
No implementation decision remains open. ADR 023/024 channel policies remain
approved; preserve the academic text and its documented historical difference.
ADR 035 records Franklin's approved atomic permission-grant upsert.

Final acceptance on that exact SHA used a fresh Codespace clone, no applied
patches, no .env and no pre-existing restore artifacts. Release build passed
with zero warnings/errors; the canonical suite passed 753, zero failed/skipped.
Final regressions compiled and failed for behavior on exact fix parents:
H-01 three failed/one passed, H-02 27 failed, H-03 one failed/one passed.
H-02's current fix is c0a0fd6, parent f28388e. It binds IsoDate before handlers;
use cases receive DateOnly. The rejected manual ParseDate path was reverted.

Docker was rebuilt from the integrated clone. Six accumulated fronts, real SMTP,
invalid-date rejection, report roles and concurrent approvals passed. Session,
document hash, sales, closing and H-03 data persisted after container recreation
with both named volumes preserved. Details and commands are in the audit.

Franklin confirmed reviewing PRs and agent results without running commands.
He confirmed the three missing cases in his initial criteria and review.
Attribute executions to the agent and decisions/review to Franklin.

Final documentation uses fix/h-03-concurrent-permission-grants, whose
pre-closure tree equals ae6842d. This reuses the existing branch; no sync merge
or new branch is needed. Franklin authorized the two closure commits, publication
and its PR on 2026-11-28. PR review remains his. No delivery tag or Moodle
submission has been authorized.

## Scope and sources

Assignment: docs/assignments/asignacion-3.md, transcribed from Franklin's PDF.
Audit Practice 5 notifications, email queue and reports, then fix confirmed findings.
Plan: docs/hitos/asignacion-3/plan-ejecucion-asignacion-3.md.
Audit evidence: docs/hitos/asignacion-3/auditoria-asignacion-3.md.
Required logbook: docs/bitacoras/bitacora-asignacion-3.md.

Read docs/requirements/README.md first. Requirement sources in that directory:
notifications.md, reports.md, design-rules.md, permissions.md, access-control.md,
business-module.md and entities.md.
Audit RF-NOT-01 through 13 and RF-REP-01 through 05, especially RD-02, RD-03,
RD-06, RD-07, RD-08, RD-10 and RD-11. Regression tests follow RD-12.
Preserve previous requirements through the six accumulated regression fronts.

Original criteria: docs/hitos/practica-5/criterios-notificaciones-reportes.md.
Business rules: docs/hitos/practica-5/reglas-operativas-practica-5.md.
Report definitions: docs/hitos/practica-5/business-report-contract.md.
Previous assignment: docs/assignments/practica-5.md.
Relevant decisions: ADR 023 through 035 and earlier ADRs used by a tested flow.
Historical evidence: docs/hitos/practica-5/aceptacion-practica-5.md and
docs/hitos/practica-5/verificacion-docker-practica-5.md. Recheck behavior during this assignment.

## Baseline and Git workflow

Local baseline: develop 860d0fd10f887d4a49c0ef4691737883c8d792c2.
At planning time, main 1fa48d2 had the same tree. Final remote state is recorded above.
Execution baseline: 62cfc86148368396354dbee657adf370e782a274 after PR 118.
The Codespace checkout was clean at 7e53a79 before starting this audit branch.
Differences to the execution baseline were documentation only; at that stage,
existing containers ran the same production code. Existing synthetic data was preserved and new A3
fixtures were added. The mailer and email preference were restored after probes.
Preparation branch: docs/assignment-3-planning, based on develop.
Subsequent branches target develop after their dependencies are integrated.
One correction branch and one fix commit per confirmed finding.
Fix subjects cite H-XX and applicable requirement IDs. Include regression and
affected documentation with the fix; logbook entries have separate commits.

Franklin reviewed the plan before execution and each correction plan before coding.
He reviewed the closure proposal and authorized its commits and PR.
Publication of later branches/PRs requires his authorization. Merge and delivery tag require explicit
authorization. PRs retain the existing four-section template.

## Acceptance criteria

- At least three reproducible findings including notifications and reports.
  Each has a number, justified severity, violated criterion/requirement, exact
  baseline, setup, executed command and observed result.
- Each finding declared fixed is corrected in its own commit citing its number.
  Review recurrence of the root cause. Low-severity deferrals are explicit,
  justified and reviewed by Franklin.
- Each fixed finding has a new independent xUnit regression with Spanish name,
  identifiable arrange/act/assert and H-XX in its name or comment. It fails for
  expected behavior on exact parent code and passes on corrected code.
  Compilation errors do not demonstrate the defect. Use doubles and fake clock.
- README contains one full-suite command in its tests section, executed from a
  clean clone. Verify build and dotnet test pirry-ledger.slnx --configuration Release.
- Verify README startup with docker compose up --build and the six inherited
  fronts: registration/activation, sessions/roles, recovery, permissions,
  Billing/business days and document persistence after container recreation.
- Verify real SQL, persistence, SMTP and concurrency where applicable, with safe
  evidence. An environment limitation leaves that criterion unverified.
- Logbook is organized by finding with all six assignment fields, real delegation
  evidence, explanation of escaped defects, correction instructions and commits,
  and preventive changes visible in context or criteria. Attribute agent and
  Franklin checks accurately. Keep original criteria traceable by baseline SHA.
- Final candidate replays defects on parent commits and verifies all regressions
  and corrected behavior on delivery tree. Tag asignacion-3 only when authorized.

## Out of scope

New business features, mobile changes, a general audit module, infrastructure
changes and operational data resets. Use existing infrastructure and isolated
test data. Preserve module boundaries, approved channel policy and report contracts.

## Authorized follow-up — Notification API decoupling

Franklin approved the concrete plan with "desacopla" on 2026-11-28, including
ADR 036 and documentation. This is an additional architectural change after
Assignment 3 closure. Preserve the assignment evidence above as historical.

Branch: feature/decouple-notifications-api, rebased onto origin/develop aab5fd1.
Scope: Notifications.Api, Host composition, the two existing test consumers,
authorization regressions and documentation. Requirements: RD-01, RD-06,
RD-12, RF-CA-05 and RF-CA-06. Required logbook for this follow-up:
docs/bitacoras/bitacora-desacoplamiento-notificaciones.md.

MapNotifications requires a protection function. Host and test consumers pass
AccessFilter.WithAccess. Acceptance requires independent compilation and a
restored dependency graph without AccessControl.Api, the six method/path/operation
associations, HTTP rejection and success cases, unchanged data on rejection,
per-user inbox identity, one filter authentication per inbox query and rejection
of an undeclared route. Run the Release suite and attempt Docker acceptance.
Record environmental blockers explicitly before claiming final acceptance.

Local commits follow the approved sequence: tests, implementation, documentation,
and logbook. Franklin reviews the logbook before publication. Publication and PR
creation require his authorization. Final runtime acceptance remains pending when
Docker is unavailable.
