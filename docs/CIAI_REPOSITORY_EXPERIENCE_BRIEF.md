# CiAi Repository Experience Brief

## Current V1 implementation snapshot — 2026-12-14

Canonical branch: `development`  
Validated source commit: [`5dff82d776709388a9adffce47c8c7ef7f393de6`](https://github.com/TrentBest/TheSingularityWorkshop.CiAi/commit/5dff82d776709388a9adffce47c8c7ef7f393de6)

CiAi now has one active workflow-evidence packet and delivery path. The serialized packet is explicitly `contractVersion: 1` with schema `ciai.workflow-evidence.v1`. Provider run/job observations, provenance, and host-registered required-check bindings/observations are carried together. The outbox verifies packet/binding parity, rejects duplicate JSON properties in both packet and outer JSONL wrapper, preserves exact payload bytes/digests on replay, and never restores host trust from durable data. The dispatch enqueuer requires complete evidence, trusted workflow definition, verified checkout, and a non-empty host-registered required-check set.

The parallel evidence packet, outbox, enqueuer, schema, and test suites have been removed. The observer sample and workflow gate now consume `ciai.commit-observation.v1` and the V1 evidence packet. Dependency-registration delivery and the CiAi workflow grammar definition also use V1 identities. Exact-run evidence is scoped to a uniquely selected run ID/attempt; unrelated truncation in a wider run inventory does not invalidate that exact-run observation.

## Exact-head validation

- [Contract Verification](https://github.com/TrentBest/TheSingularityWorkshop.CiAi/actions/runs/49194309938) — success on the exact source commit, including contract tests, package validation, and isolated external consumer checks.
- [Exact Commit Evidence](https://github.com/TrentBest/TheSingularityWorkshop.CiAi/actions/runs/49194309922) — success; the observer checked out the triggering commit and validated the V1 report, packet identity, digest, and source-run binding.
- [Sith Policy](https://github.com/TrentBest/TheSingularityWorkshop.CiAi/actions/runs/49194309886) — success.
- [Pages build](https://github.com/TrentBest/TheSingularityWorkshop.CiAi/actions/runs/49194309926) — success; artifact build only, deployment job skipped.
- [Cog Ecosystem Integration](https://github.com/TrentBest/TheSingularityWorkshop.CiAi/actions/runs/49193366124) — success on source-identical code commit `54d50d6f5672a03e49926af1872672c21f3d2059`; the final `5dff82d` commit changed only the exact-observer checkout ref in the workflow.

Artifacts:
- Exact evidence artifact ID `16710265847`, 17,474 bytes, SHA-256 `affe77c8184e42f12967a701c7fc1f41aece630c39f668f035ddb0dd28fb6361`.
- Pages artifact ID `16709732896`, 28,150 bytes, SHA-256 `00e3e12ea4efc1ad95a405d2f4c980d25dcc65a26b473035d3d26a5ba1068e26`.

## Pages experience and StoryBuilder handoff

The Pages artifact is one self-contained `index.html` (98,531 bytes). It presents CiAi as an immersive system environment with observe/compose/correlate/govern/evolve instruments, a human control room, bounded change lab, continuous diff viewer, evidence-gate walkthrough, and separate configuration/execution/evidence graphs. Synthetic interactions and non-live telemetry are explicitly labeled; the experience does not grant execution, merge, release, or deployment authority.

The current artifact and exact source candidate were handed to [StoryBuilder issue #26](https://github.com/TrentBest/StoryBuilder/issues/26). The existing `ciai` destination row should remain `readiness: partial` and `canonicalRoute: null` until browser/keyboard/accessibility review, separately owner-authorized deployment, and independent public-route observation are complete. No public deployment occurred.

## Cross-repository consumer alignment

Coordination comments were posted to:
- [FSM_Execution PR #50](https://github.com/TrentBest/TheSingularityWorkshop.FSM_Execution/pull/50): migrate the consumer from the unnumbered packet to `contractVersion: 1` + `ciai.workflow-evidence.v1`, including host binding parity.
- [ServerApp PR #24](https://github.com/TrentBest/TheSingularityWorkshop.ServerApp/pull/24): register capability `ciai.workflow-evidence` at version `1` and compare required checks with host registration.
- [raWWar PR #15](https://github.com/TrentBest/raWWar/pull/15): migrate the report gate and tests to the V1 observer output while preserving CompletePass and ActionableFailure.

No downstream source branch or PR was changed or merged. The separately owner-approved `ciai.test-results.v1` diagnostic contract remains unchanged.

## Remaining boundary and authority

The pinned external GrammarAi dependency owns a separately versioned tagged-reference wire format. CiAi's own grammar definition is V1; the external codec was not rewritten from this repository's work lane and needs a separate GrammarAi-domain decision.

No package was published, no release was created, no merge was performed, no credentials were changed, no branch was deleted, and no Pages deployment was triggered.
