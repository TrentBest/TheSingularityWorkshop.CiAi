# CiAi Repository Experience Brief

## Current V1 implementation snapshot — 2026-12-14

Canonical branch: `development`  
Latest validated head: [`8c1b14d793209b079f2347706aaac0e3013a13b9`](https://github.com/TrentBest/TheSingularityWorkshop.CiAi/commit/8c1b14d793209b079f2347706aaac0e3013a13b9)  
Validated implementation baseline: [`5dff82d776709388a9adffce47c8c7ef7f393de6`](https://github.com/TrentBest/TheSingularityWorkshop.CiAi/commit/5dff82d776709388a9adffce47c8c7ef7f393de6)

CiAi has one active workflow-evidence packet and delivery path. The serialized packet is explicitly `contractVersion: 1` with schema `ciai.workflow-evidence.v1`. Provider run/job observations, provenance, and host-registered required-check bindings/observations are carried together. The outbox verifies packet/binding parity, rejects duplicate JSON properties in both packet and outer JSONL wrapper, preserves exact payload bytes/digests on replay, and never restores host trust from durable data. The dispatch enqueuer requires complete evidence, trusted workflow definition, verified checkout, and a non-empty host-registered required-check set.

The parallel evidence packet, outbox, enqueuer, schema, and test suites have been removed. The observer sample and workflow gate consume `ciai.commit-observation.v1` and the V1 evidence packet. Dependency-registration delivery and the CiAi workflow grammar definition also use V1 identities. Exact-run evidence is scoped to a uniquely selected run ID/attempt; unrelated truncation in a wider run inventory does not invalidate that exact-run observation.

## Exact-head validation

The latest `development` head, `8c1b14d793209b079f2347706aaac0e3013a13b9`, passed all five push-triggered workflows:
- [CiAi Contract Verification](https://github.com/TrentBest/TheSingularityWorkshop.CiAi/actions/runs/49211092752) — success. The contract job completed successfully, including the contract harness with the new HTTP inventory-provider suite.
- [CiAi Exact Commit Evidence](https://github.com/TrentBest/TheSingularityWorkshop.CiAi/actions/runs/49211092746) — success.
- [Sith Policy](https://github.com/TrentBest/TheSingularityWorkshop.CiAi/actions/runs/49211092842) — success.
- [Cog Ecosystem Integration](https://github.com/TrentBest/TheSingularityWorkshop.CiAi/actions/runs/49211092758) — both vertical-contract and live-provider-evidence jobs succeeded.
- [Pages workflow](https://github.com/TrentBest/TheSingularityWorkshop.CiAi/actions/runs/49211092803) — static site build and artifact upload succeeded; the deploy job was skipped by design because this was a push event, not an explicit publication dispatch.

The Pages artifact is [`16716902697`](https://github.com/TrentBest/TheSingularityWorkshop.CiAi/actions/runs/49211092803), 28,151 bytes, SHA-256 `7f075915ef87105222bb70153c8a083125ca19799ca40aa177949e4e4e31b7cf`. This is a validated build artifact, not evidence of a public deployment. The Pages workflow requires a deliberate `workflow_dispatch` with `deploy=true` from `development`; no such dispatch was made.

The earlier exact-head validation at `0718396bcba6c9bbcc6ad352a1b2d0be3164a580` also passed all five push-triggered workflows. Its artifact and run records are historical evidence; the current exact-head results above supersede them.

## Pages experience and StoryBuilder handoff

The Pages artifact is one self-contained `index.html`. It presents CiAi as an immersive system environment with observe/compose/correlate/govern/evolve instruments, a human control room, bounded change lab, continuous diff viewer, evidence-gate walkthrough, and separate configuration/execution/evidence graphs. Synthetic interactions and non-live telemetry are explicitly labeled; the experience does not grant execution, merge, release, or deployment authority.

The artifact and exact source candidate were handed to [StoryBuilder issue #26](https://github.com/TrentBest/StoryBuilder/issues/26). StoryBuilder's manifest and workflows have since migrated to the same pre-release `ciai.repository.v1` identity: manifest commit [`a81f4b1`](https://github.com/TrentBest/StoryBuilder/commit/a81f4b14ecde61b764f50f5d67ca7a5255c80739), .NET workflow commit [`ce12361`](https://github.com/TrentBest/StoryBuilder/commit/ce123615975220c262274afa16331ef5e8d8428d), and Pages workflow commit [`1f95693`](https://github.com/TrentBest/StoryBuilder/commit/1f95693bbaa1e65413c8d116d83dc6c613a74e88). Both workflows pin CiAi's reusable contract and `ciai-ref` to `99a28915ce1c9c959f4477e25d0fee9c442bbee7`. The StoryBuilder source candidate [`47a61a7`](https://github.com/TrentBest/StoryBuilder/commit/47a61a7d44475cd1fb9c0df0125546c60f14b7f2) passed its .NET and Pages validation; the Pages artifact uploaded and deployment was skipped.

The `ciai` destination row should remain `readiness: partial` and `canonicalRoute: null` until browser/keyboard/accessibility review, separately owner-authorized deployment, and independent public-route observation are complete. No public deployment occurred.

## Cross-repository consumer alignment

- **StoryBuilder:** migrated to `ciai.repository.v1` and the V1 reusable contract pin as described above.
- **FSM_Execution PR #50:** remains a candidate consumer integration; reconcile its packet reader with the exact CiAi V1 API and host-required-check semantics before treating it as interoperable.
- **ServerApp PR #24:** host capability registration and the CiAi V1 producer/enqueuer contract still require exact source reconciliation.
- **raWWar PR #15:** migrate its evidence gate to the V1 observer output in lockstep, preserving CompletePass and ActionableFailure semantics.

The latter three candidate PRs have not been merged or changed from this repository's work lane. Do not claim an end-to-end producer → authenticated host → execution consumer chain until exact source/API/schema compatibility is verified. The separately owner-approved `ciai.test-results.v1` diagnostic contract remains unchanged.

## Ecosystem Atlas and inventory boundary

The installation-scoped `GitHubInstallationRepositoryInventoryProvider` is implemented. It retrieves every page of the GitHub App installation inventory, reconciles `total_count`, rejects duplicate/invalid identities and incomplete pagination, and records a trusted monotonic inventory revision plus a SHA-256 digest of the observed page payloads.

The durable `FileCiAiRepositoryInventoryRevisionProvider` now has focused contract coverage for revision sequencing and fail-closed persisted-state handling. The HTTP inventory provider now has a dedicated `GitHubInstallationRepositoryInventoryProviderTests` suite registered in the contract harness. It exercises the installation repositories endpoint and pinned request headers/bearer authorization; one- and multi-page retrieval; total-count reconciliation and changing totals; duplicate identities; premature termination and page-limit exhaustion; malformed payloads and invalid full names; HTTP failure propagation; pre-cancelled requests without revision allocation; stable SHA-256 evidence digests; and invalid installation IDs. The corrected cancellation stub explicitly observes the cancellation token. This validates the provider's acquisition boundary, not inventory-to-ledger coverage.

This is inventory acquisition, not inventory-to-graph coverage proof. `CiAiEcosystemGraphSnapshot.FromLedgers(...)` remains deliberately `Partial`; accepted source ledgers retain exact source revision/SHA and registration identity. No implemented adapter yet proves that every inventoried repository has a matching accepted source ledger or emits the complete canonical Atlas/dashboard projection envelope. The Atlas remains a contract and design target, not a live data feed or deployed dashboard.

## Remaining boundary and authority

The pinned external GrammarAi dependency owns a separately versioned tagged-reference wire format. CiAi's own grammar definition is V1; the external codec was not rewritten from this repository's work lane and needs a separate GrammarAi-domain decision.

No package was published, no release was created, no merge was performed, no credentials were changed, no branch was deleted, and no Pages deployment was triggered.
