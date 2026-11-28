# Current iteration — Assignment 3: Audit and delegation

## Current work

Planning requested and approved by Franklin on 2026-11-28. PR 118 is integrated.
Franklin explicitly requested continuing execution in the existing Codespace.
Franklin authorized publishing this planning branch and opening its PR on 2026-11-28.
Audit PR 119 is integrated in develop at 2291226.
H-01 PR 120 is integrated in develop at 1709d6f.
H-02 replacement PR 122 is integrated in develop at d02d15a.
Franklin approved continuing with H-03, opening PRs one at a time.
Review branch: fix/h-03-concurrent-permission-grants. This branch combines
all three corrections and preserves H-02 typed ISO query binding. ADR 035 was
already approved. Preserve the integrated audit and logbook.
The combined tree passed 753 tests, zero failed or skipped. Franklin explicitly
authorized syncing H-03, publishing its branch and opening its PR.
Merge into develop and delivery tagging remain subject to his authorization.
The isolated H-02 branch passed 736 tests before incorporating H-01.
The previous handler-based H-01/H-02 tree passed 740 tests before review.
Franklin explicitly authorized syncing H-02, publishing it and opening its PR.
PR 121 was closed without merging. Franklin rejected manual date parsing inside
handlers and explicitly requested reverting it and using typed ISO parameter
binding. Reversion f28388e restores the previous endpoint implementation while
retaining the original 27 regression cases, which failed as expected there.
The replacement uses Reports.Api.Binding.IsoDate.TryParse before handlers.
There are no ParseDate calls in handlers. Use cases still receive DateOnly.
Seven pure unit cases and four HTTP binding-error cases were added; none of the
27 original cases was weakened. A permissive-parser mutation failed three unit
cases and was restored byte for byte. The full suite passed 751 tests.
No implementation decision remains open for this replacement.
Historical audit branch: chore/assignment-3-audit, starting at develop 62cfc86.
Local and Codespace suites passed 709 tests. Codespace log has no NU1900.
H-01 plain-text mail encoding, H-02 non-ISO report dates and H-03 concurrent
grant creation are reproduced in docs/auditoria-asignacion-3.md.
scripts/audit/assignment-3.py reproduces the three findings against the test stack.
Franklin approved all three correction plans and the atomic PostgreSQL upsert
with its ADR on 2026-11-28. No implementation decision remains open.
Franklin approved creating the correction and separate logbook commits after
reviewing the reported tests and deployed acceptance. Each fix and its logbook
are committed on their isolated branches, all based on 62cfc86. Exact SHAs are
listed in the audit. H-03 adds ADR 035, complementing ADR 008.
The combined Codespace tree passed 742 tests. Deployed probes confirm original
plain-text content, HTTP 400 for non-ISO dates and two successful concurrent
approvals. All six deployed acceptance fronts passed, including document
persistence with matching SHA-256 after container recreation. Publication,
integration of the correction branches and verification of the final candidate remain pending.
PR merge into develop and the delivery tag require separate authorization.

Additional verification used a fresh Codespace clone at 62cfc86 and applied only
Src, Tests and ADR changes from the six recorded fix/logbook commits. File bytes
were checked against their Git blobs. Build completed without warnings/errors
and the canonical Release suite passed 742 tests, zero failed or skipped.
This temporary composed copy has a diff; it is not a merged delivery commit.

Franklin reconfirmed that ADR 023 and ADR 024 channel policies are approved.
Audit operational channels against that policy. Preserve RF-NOT-06 original
academic wording and the documented difference as a historical antecedent.

## Scope and sources

Assignment: docs/assignments/asignacion-3.md, transcribed from Franklin's PDF.
Audit Practice 5 notifications, email queue and reports, then fix confirmed findings.
Plan: docs/plan-ejecucion-asignacion-3.md.
Audit evidence: docs/auditoria-asignacion-3.md.
Required logbook: docs/bitacora-asignacion-3.md.

Read docs/requirements/README.md first. Requirement sources in that directory:
notifications.md, reports.md, design-rules.md, permissions.md, access-control.md,
business-module.md and entities.md.
Audit RF-NOT-01 through 13 and RF-REP-01 through 05, especially RD-02, RD-03,
RD-06, RD-07, RD-08, RD-10 and RD-11. Regression tests follow RD-12.
Preserve previous requirements through the six accumulated regression fronts.

Original criteria: docs/criterios-notificaciones-reportes.md.
Business rules: docs/reglas-operativas-practica-5.md.
Report definitions: docs/business-report-contract.md.
Previous assignment: docs/assignments/practica-5.md.
Relevant decisions: ADR 023 through 034 and earlier ADRs used by a tested flow.
Historical evidence: docs/aceptacion-practica-5.md and
docs/verificacion-docker-practica-5.md. Recheck behavior during this assignment.

## Baseline and Git workflow

Local baseline: develop 860d0fd10f887d4a49c0ef4691737883c8d792c2.
Main 1fa48d2 has the same tree. Confirm remote state before audit execution.
Execution baseline: 62cfc86148368396354dbee657adf370e782a274 after PR 118.
The Codespace checkout was clean at 7e53a79 before starting this audit branch.
Differences to the execution baseline were documentation only; existing containers
run the same production code. Existing synthetic data was preserved and new A3
fixtures were added. The mailer and email preference were restored after probes.
Preparation branch: docs/assignment-3-planning, based on develop.
Subsequent branches target develop after their dependencies are integrated.
One correction branch and one fix commit per confirmed finding.
Fix subjects cite H-XX and applicable requirement IDs. Include regression and
affected documentation with the fix; logbook entries have separate commits.

Franklin reviews the plan before execution, each correction plan before coding,
and commits and logbook before publication. This planning PR is authorized.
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
