# CiAi branch recovery register

**Branch inventory snapshot:** 2026-12-09. **Implementation status refreshed:** 2026-12-14.  
**Canonical policy:** `development` is the mutable integration line; `master` is the published, release-aligned state. Preserve every noncanonical branch until its unique work has been reviewed and the owner explicitly authorizes retirement. This register is an inventory, not permission to delete or rewrite branches.

## Current inventory

| Branch | PR | Compare to `development` at snapshot | Purpose and recovery status |
|---|---:|---:|---|
| `development` | — | canonical | Active implementation and dependency-integration line. |
| `master` | — | canonical | Published state. Do not use as a development scratch branch. |
| `feature/adp-address-book-admission` | [#123](https://github.com/TrentBest/TheSingularityWorkshop.CiAi/pull/123) | 161 ahead / 51 behind at the 2026-12-09 inventory | ADP repository address book, atomic single-host enrollment reference, entitlement/admission contracts, HTTP artifact publisher, and evidence-unification reference. Its unnumbered evidence contract and alpha capability are not the canonical target; keep the branch as a recovery source, not a wholesale merge. |
| `feature/commercial-license-and-repository-entitlement` | [#94](https://github.com/TrentBest/TheSingularityWorkshop.CiAi/pull/94) | 20 ahead / 229 behind | Custom commercial source-license proposal, five-repository allowance, entitlement evaluator, and provisional pricing/admission research. Preserve for legal/product review; no license transition, pricing commitment, or billing activation is approved. |
| `feature/dispatch-bound-http-artifact-publisher` | [#124](https://github.com/TrentBest/TheSingularityWorkshop.CiAi/pull/124), closed | 11 ahead / 51 behind | Original dispatch-bound HTTP artifact publisher, host-owned credential-provider contract, and tests. Adapted publisher work is present on #123, but the donor branch is not yet recoverable into current `development`; preserve until #123 is reconciled or the publisher is separately integrated and verified. |
| `feature/durable-ci-rerun-requests-development` | [#92](https://github.com/TrentBest/TheSingularityWorkshop.CiAi/pull/92) | 226 ahead / 229 behind | Durable rerun intent, one-shot authorization/replay ledger, receipt reconciliation, evidence delivery, and broad cross-repository CODE RED coordination. Current `development` already contains important rerun/dispatch reference foundations; compare behavior and downstream pins slice by slice. Do not merge wholesale or delete. |
| `feature/human-interaction-pages` | [#125](https://github.com/TrentBest/TheSingularityWorkshop.CiAi/pull/125) | 26 ahead / 51 behind | Human-interaction Pages prototype and presentation packaging. Its session/message/event/acknowledgement contracts and reference stores have already been ported to `development`; remaining unique value is the visual prototype and its Pages packaging/accessibility review. Do not merge wholesale. |
| `fix/exact-run-observer-evidence` | [#122](https://github.com/TrentBest/TheSingularityWorkshop.CiAi/pull/122), closed | 12 ahead / 51 behind | Exact-run observer/evidence completeness correction. Its evaluator and regression-test files are byte-identical to the versions on #123, but those candidate changes are not yet integrated into `development`. Preserve until that recovery is completed and verified. |

The comparisons above are point-in-time counts from the snapshot date. Re-run the compare immediately before any integration or owner-directed cleanup.

## Recovery decisions

### #123 — primary ADP recovery candidate

The candidate has valuable, overlapping work across several domains and is substantially diverged. Its current diff against `development` includes:
- typed ADP enrollment and repository-admission contracts;
- an atomic, cross-process-locked **single-host reference** address-book store;
- HTTP artifact publication and a host-supplied credential-provider contract;
- exact-run evidence and required-check changes;
- a single pre-release manifest/evidence contract shape.

The repository-manifest and workflow-evidence corrections are integrated and exact-head verified on `development` at `5dff82d776709388a9adffce47c8c7ef7f393de6`. Contract Verification #49194309938, Exact Commit Evidence #49194309922, Sith Policy #49194309886, and Pages build #49194309926 passed; the Pages deployment job was skipped. Cog Ecosystem Integration #49193366124 passed on source-identical code commit `54d50d6f5672a03e49926af1872672c21f3d2059`; the final commit changed only the exact-observer checkout ref. The V1 packet is `contractVersion: 1` + `ciai.workflow-evidence.v1`; one V1 delivery/outbox/receipt/enqueuer path remains, with required-check parity and duplicate-property checks. Commit-observation, dependency-registration delivery, and CiAi workflow grammar definitions are also V1. Cross-repository consumers still need source updates: FSM_Execution PR #50 currently expects an unnumbered packet; ServerApp PR #24 remains a host-composition donor; raWWar PR #15 still validates the retired report field names; HeadlessAi PR #13 intentionally retains the separately owner-approved `ciai.test-results.v1` report identity. Coordination comments are posted; no downstream source branch was changed.

The latest capacity-reactivation correction is commit `0d491b209858021b200c5fdf4db52efd464a580a`: a Removed repository must consume capacity again when reactivated, while an already-active idempotent enrollment/rename remains idempotent. No exact-head workflow result for that fix has been observed; do not call it validated yet. The fix remains on the candidate branch and has not been ported to `development` or validated on its exact candidate head.

Remaining admission blockers:
- a trusted host authorization proof (or an explicitly internal trusted-host-only store seam) bound to actor + ADP + immutable repository + operation;
- production shared transactional storage rather than the single-host file-store reference;
- production issuer keys, signature verification, and revocation infrastructure;
- authenticated host admission integration;
- a real artifact endpoint and end-to-end capacity refusal/receipt proof.

### Cross-repository contract consumers

The evidence contract is a producer/consumer chain, not a CiAi-only rename:
- [FSM_Execution PR #50](https://github.com/TrentBest/TheSingularityWorkshop.FSM_Execution/pull/50) currently consumes the unnumbered workflow-evidence packet; migrate its adapter to `ciai.workflow-evidence.v1` and `contractVersion: 1`.
- [ServerApp PR #24](https://github.com/TrentBest/TheSingularityWorkshop.ServerApp/pull/24) remains a selective host-composition donor; reconcile its capability registration with V1 version `1` before claiming the authenticated host/lifecycle boundary.
- [raWWar PR #15](https://github.com/TrentBest/raWWar/pull/15) still validates the retired evidence identity and `workflowEvidenceV2` report fields; update it to the V1 producer output while preserving CompletePass and ActionableFailure.
- [HeadlessAi PR #13](https://github.com/TrentBest/TheSingularityWorkshop.HeadlessAi/pull/13) uses the separately approved `ciai.test-results.v1` report identity. Preserve it; do not port #123's unnumbered test-results change without an explicit owner decision.

No downstream source branch was changed during this audit. Coordination notes were added to CiAi issue #128, StoryBuilder issue #26, FSM_Execution PR #50, ServerApp PR #24, and raWWar PR #15.

### #122 and #124 — donor branches

Both PRs are closed, but their branches remain. The exact-run evaluator/tests from #122 are byte-identical to the versions carried by #123. The publisher from #124 is adapted into #123's candidate contract. Neither donor branch is yet fully recovered into current `development`; closure of a PR is not branch-deletion authorization.

### #92 — durable rerun and CODE RED work

The branch contains a large, divergent set of rerun, authorization, replay, receipt, publisher, workflow, documentation, and downstream-integration changes. Some reference foundations are already present in current `development`, so file-level additions in a merge-base diff must not be assumed to be new capabilities. Recover only after semantic comparison against current source and consumer pins. Preserve the exact-candidate and one-shot authorization invariants; ambiguous dispatch outcomes remain unknown and are not automatically retried.

### #94 — commercial licensing

This branch changes the root license and adds a historical MIT copy plus provisional commercial pricing. Those are product/legal decisions, not implementation defaults. Keep the branch for review; do not merge, publish, enforce pricing, or activate billing without explicit approval.

### #125 — human interaction Pages

The typed interaction contracts, append-only event reference store, acknowledgement cursor, and registered contract tests are already on `development`. The remaining prototype is synthetic/local-only. Reconcile only the visual surface and build packaging; preserve the explicit non-claims around live telemetry, authenticated transport, remote session sync, LLM connectivity, and repository-write authority.

## Safe retirement gate

A noncanonical branch is eligible for owner review for retirement only after:
1. its purpose and associated PR/issues are identified;
2. every unique commit and changed file has been reviewed;
3. useful work is integrated into `development`, or explicitly rejected with the reason recorded;
4. exact-head build, contract, policy, and relevant downstream consumer checks pass on the integrated candidate;
5. no open PR, workflow, pinned consumer, release process, or human review still depends on it; and
6. the owner explicitly authorizes deletion.

No branch was deleted or rewritten to produce this register. Branch-count compliance remains a human-owned cleanup decision. The trusted `.github/workflows/ci.yml` content was restored to the owner-approved revision after a path-filter experiment correctly failed the exact-evidence workflow's content-trust check. Do not alter that workflow or `CIAI_APPROVED_WORKFLOW_SHA` without owner approval; the current path filters do not trigger contract verification for schema-only, `.ciai`-only, or root `index.html`-only changes, so substantive schema migrations and Pages-only source changes must also update a tracked source/test/docs path or use an owner-approved workflow revision.
