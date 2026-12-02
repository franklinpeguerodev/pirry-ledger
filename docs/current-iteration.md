# Current iteration — Final backend delivery

- Status: the Programación III (ITLA) final backend delivery was merged into
  `main` on 2026-12-01 (America/Santo_Domingo) in
  [PR #151](https://github.com/franklinpeguerodev/pirry-ledger/pull/151).
  Tested source: `develop` at `4b7945c`. Delivery merge: `7137880`. The
  GitHub comparison reports zero changed files between these commits.
- Scope: record the delivery in the README, this file and the logbook on
  `docs/final-backend-delivery`, based on `develop`. This is a documentation
  change. The public acceptance guide is in the [README](../README.md#entrega-final-del-backend).
- Delivery includes the Files rename, catalog image handling and its audit
  events, the demonstration retirement and the state machine guide update
  (PRs 147–150).
- Evidence: `dotnet test pirry-ledger.slnx --configuration Release` passed
  868 tests on `4b7945c`, with zero failures and skips. Prior Codespace Compose
  checks cover the Files rename and catalog images. An integrated Compose run,
  including the HTTP check for the retired route, is pending. See the logbook
  for the environments and commits tested.
- Deployment: the Standard source reviewed for PR 149 still called the
  retired permission and route. Confirm the compatible Standard release before
  deploying the backend. Production deployment and the Assignment 4 tag and
  Moodle submission are separate from the GitHub merge.
- Logbook: [Final backend delivery](bitacoras/bitacora-entrega-final-backend.md).

## Sales summary demonstration retirement

- Status: [PR #149](https://github.com/franklinpeguerodev/pirry-ledger/pull/149)
  merged into `develop` as `f14a8a6`. The guide update followed in
  [PR #150](https://github.com/franklinpeguerodev/pirry-ledger/pull/150)
  as `4b7945c`.

- Base: `develop` at `a697fac`. Branch: `feature/remove-demo-sales-summary`.
- Scope: retire the Permissions demonstration route and `ViewSalesSummary`
  from the request catalog and route authorization. Preserve recorded requests,
  grants and audit entries. Administrators can reject legacy pending requests,
  while approval returns a controlled error before any write.
- Sources: [design rules](requirements/design-rules.md),
  [access control](requirements/access-control.md),
  [permissions](requirements/permissions.md),
  [business module](requirements/business-module.md) and
  [Practice 3 logbook](bitacoras/bitacora-practica-3.md).
- Acceptance: the former route is absent, the retired permission cannot be
  requested or approved, and the active password and invoice cancellation
  flows still pass Release tests (RF-CA-05, RF-GP-01, RF-GP-05, RD-07, RD-12).
  Verify the deployed HTTP behavior with Docker Compose where available.
- Deployment dependency: the Standard mobile app still calls both the demo
  request and the demo endpoint. Release the mobile UI cleanup before deploying
  the backend. The mobile repositories are outside this branch.
- Logbook: [Sales summary demonstration retirement](bitacoras/bitacora-retiro-resumen-ventas.md).

## Catalog images in Files

- Status: [PR #148](https://github.com/franklinpeguerodev/pirry-ledger/pull/148)
  merged into `develop` as `a697fac`. Franklin approved the feature and immediate
  cleanup on 2026-12-01. Release passed 866 tests. The Codespace Compose
  upgrade verified the existing cursor, audit, rollback, and concurrent
  image replacements.
- Base: `develop` at `1dc4926`. Branch: `feature/manage-catalog-images-in-files`.
- Scope: move technical image handling to Files through Core.Contracts. Business
  owns the catalog association and cursor and records confirmed changes in Audit.
- Sources: [design rules](requirements/design-rules.md), [access control](requirements/access-control.md),
  [audit](requirements/audit.md), [ADR 015](adr/015-imagenes-del-catalogo.md),
  [ADR 029](adr/029-explicit-cross-module-transactions.md) and
  [ADR 039](adr/039-catalog-image-files-and-audit.md).
- Acceptance: preserve the catalog HTTP contract, authorization, configuration,
  object keys, database schema and synchronization cursor. Verify immediate
  compensation, audit rollback, concurrent revisions and project boundaries.
  Run the Release suite and Compose compatibility checks.
- Logbook: [Catalog images in Files](bitacoras/bitacora-imagenes-catalogo-files.md).

## Files rename closure

- Status: [PR #147](https://github.com/franklinpeguerodev/pirry-ledger/pull/147)
  merged into `develop` as `1dc4926`. Franklin approved the rename on
  2026-11-30. The rename passed the
  Release suite (859 tests), the Host build, the PostgreSQL schema check
  and fresh and upgrade acceptance with Docker Compose in the project Codespace.
- Base: `develop` at `f46ef29`. Branch: `feature/rename-documents-to-files`.
- Scope: rename the Core module, projects, namespaces, composition and test
  references to Files. Update the README and current architecture documentation.
- Sources: [design rules](requirements/design-rules.md), [Assignment 4 brief](assignments/asignacion-4.md),
  [Practice 4 brief](assignments/practica-4.md), [ADR 017](adr/017-document-storage-in-seaweedfs.md)
  and [ADR 038](adr/038-transactional-audit-history.md).
- Acceptance: preserve RD-01, RD-03, RD-06 through RD-12, RF-DOC-01 through
  RF-DOC-05 and RF-AUD-01 through RF-AUD-07. Keep document HTTP routes,
  authorization, audit action and entity identifiers, database migration IDs,
  table and object keys, and environment variables. Run the Release suite and
  verify a fresh Compose deployment and an upgrade with existing documents and
  audit records. Review references to the old module name.
- Logbook: [Files rename](bitacoras/bitacora-renombre-files.md).
- Out of scope: catalog image storage, image audit events, and mobile changes.

## Assignment 4 closure

- Status: technical work complete. PR [144](https://github.com/franklinpeguerodev/pirry-ledger/pull/144)
  was merged into `develop` on 2026-11-30 as `94e5463`.
- Brief: [Assignment 4](assignments/asignacion-4.md). Requirements:
  [RF-AUD-01 through RF-AUD-07](requirements/audit.md) and RD-03, RD-06,
  RD-07, RD-09, RD-11 and RD-12.
- Audit is the sixth Core piece. Permissions, Documents and AccessControl
  record their audited changes through Core.Contracts. Administrators can
  query the append-only history by actor, entity and civil date range.
- Acceptance: 859 Release tests passed on the reviewed PR head `4e88bf5`.
  The isolated Compose run at that head verified all ten events, access
  rejection, filters, rollback and persistence across down/up. The merged
  tree is identical to the verified head. The Release suite also passed
  all 859 tests on `94e5463`.
- Design: [ADR 038](adr/038-transactional-audit-history.md). Evidence:
  [Assignment 4 logbook](bitacora-asignacion-4.md).
- Academic delivery: the `asignacion-4` tag and Moodle submission are
  Franklin's delivery steps.

## Environment configuration closure

- Base: develop `7c69696`. Plan: [environment configuration](hitos/configuracion/plan-configuracion-entorno.md).
- Planning PR 134 integrated into develop as `80466ea`.
- Deployment PR 135 integrated into develop as `6eda07c`.
- First administrator PR 136 integrated into develop as `13eab64`.
- SMTP PR 137 integrated into develop as `ef3eb37`.
- Credential lifetime PR 138 integrated into develop as `6213177`.
- Request limit PR 139 integrated into develop as `a181f9d`.
- Business calendar PR 140 integrated into develop as `bc88847`.
- Transfer deadline PR 141 integrated into develop as `483a073`, closing
  the last planned feature. New sale and debt transfers persist their UTC
  deadline, and legacy transfers keep the original 96-hour window
  (RF-NOT-03, RF-NOT-12, RD-09, RD-10, RD-11, ADRs 024 and 032).
- Requirement sources: design-rules.md, access-control.md, notifications.md,
  reports.md and business-module.md. Preserve RD-03, RD-07 through RD-12,
  RF-CA-14, RF-CA-19 and the existing notification and report contracts.
- Documentation acceptance: README distinguishes the running configuration
  from planned changes and records the fixed account, queue and report rules.
  Each implementation PR runs its acceptance checks, the Release suite and
  isolated Docker verification before review.
- Logbook: docs/bitacoras/bitacora-configuracion-entorno.md.

## Billing API decoupling closure

PR 133 integrated into develop as `7c69696`.

- Base: develop 30292d0. Branch: feature/decouple-business-api.
- Scope: Billing API, shared request rate limit metadata, and HTTP verification.
- Sources: design-rules.md, access-control.md and business-module.md.
  Preserve RD-01, RD-03, RD-06 through RD-09, RD-12, RF-CA-05, RF-CA-06 and RF-NEG-06.
- Acceptance: Billing production projects depend only on their own projects and
  Core.Contracts. Keep all 33 HTTP method, route and operation mappings, eight
  request-bound revalidations (ADRs 036 and 037), invoice identity and branch
  scope, and the product-image synchronization limit. Verify the Release suite
  and Docker HTTP acceptance.
- Verification: 832 Release tests and 44 isolated Docker HTTP checks passed.
- Logbook: docs/bitacoras/bitacora-desacoplamiento-facturacion.md.

## Core decoupling closure

## Integrated verification

PRs 128 through 131 are integrated. The agent verified develop
`c3ae2216fa9b4afb1204d08433dec156b538d926`, which has the same tree as the
reviewed PR 131 head, `883996d`. Release build and 798 tests passed. The
restored graph of the 16 production projects from Notifications, Reports,
Permissions and Documents contains only their own projects and Core.Contracts.
Docker passed 40 HTTP checks from a clean clone of the same commit, including
authorization, permission grants and document persistence.

The closure log is in docs/bitacoras/bitacora-desacoplamiento-documentos.md.
Billing decoupling was outside the Core closure.

## Documents decoupling baseline

Franklin authorized Documents after PR 130. The branch
feature/decouple-documents starts from develop 7ee9e05.

- Scope: Documents API, Application and composition. Apply ADR 036 and 037.
- Sources: design-rules.md, access-control.md and assignments/practica-4.md.
  Preserve RD-01, RD-06 through RD-09, RD-12 and RF-DOC-01 through RF-DOC-04.
- Acceptance: independent production projects, four route declarations,
  request-bound revalidation and unchanged ownership and file handling.
  Verify the Release suite, Docker and persisted bytes.
- Logbook: docs/bitacoras/bitacora-desacoplamiento-documentos.md.
- PR 131 integrated on develop as c3ae221.

## Permissions decoupling baseline

Franklin authorized the Permissions phase after PR 129. The branch
feature/decouple-permissions starts from develop f0dbc7e.

- Scope: Permissions API, Application and composition, request-bound
  revalidation and branch directory lookup. ADR 037 records Franklin's choice.
- Sources: design-rules.md, access-control.md and permissions.md.
- Acceptance: six routes keep their declared operations and authorization.
  Revalidation rejects revoked sessions and different operations before writes.
  Keep self-resolution, permission grants and the Billing gateway behavior.
  Verify independent projects, the Release suite and Docker.
- Logbook: docs/bitacoras/bitacora-desacoplamiento-permisos.md.
- PR 130 integrated on develop as 7ee9e05.

## Reports API decoupling baseline

Franklin approved continuing the plan after PR 128. The Reports branch
feature/decouple-reports-api starts from develop b1be57e, which includes PR 128.

- Scope: Reports.Api route declarations, its project references, and verification.
- Sources: design-rules.md, access-control.md and reports.md. Preserve RD-01,
  RD-06 through RD-08, RD-12, RF-CA-05, RF-CA-06, RF-REP-04 and RF-REP-05.
- Decision: apply ADR 036. Logbook: docs/bitacoras/bitacora-desacoplamiento-reportes.md.
- Acceptance: independent Reports.Api build and dependency graph, all ten GET
  routes associated with their existing operations, administrator-only access,
  preserved date binding and branch filters, full Release suite and Docker checks.
- PR 129 integrated on develop as f0dbc7e.

## Notification authorization baseline

Franklin approved the alternative 2 plan on 2026-11-29, with one PR per
feature and approval before starting the next feature. This branch starts from
develop aab5fd1. PR 127 was closed without merging.

- Branch: feature/operation-metadata-authorization.
- Scope: group authorization in AccessControl, shared OperationMetadata,
  Host and test composition, and the six Notifications API routes.
- Sources: design-rules.md, access-control.md and notifications.md. Preserve
  RD-01, RD-06 through RD-08, RD-12, RF-CA-05 and RF-CA-06.
- Decision: ADR 036. Logbook: docs/bitacoras/bitacora-autorizacion-por-metadatos.md.
- Acceptance: independent Notifications.Api build and dependency graph,
  unchanged route operation and HTTP behavior, one session lookup for a
  notification inbox read, rejection of ungrouped or undeclared application
  routes, full Release suite and Docker acceptance evidence.
- Initial rollout: Notifications. Billing participates in the common route
  registration.
- PR 128 integrated on develop as b1be57e.

## Assignment 3 closure baseline

Franklin authorized documentation corrections and atomic commits after the
static comparison of c8cc3fa with production code. Current work on
docs/organize-logbooks aligns API examples, architecture, schema, implementation
status and state-machine documentation with that code and accepted ADR amendments.
Verification distinguishes static checks from historical runtime evidence.
No implementation decision is open for this documentation correction.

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
