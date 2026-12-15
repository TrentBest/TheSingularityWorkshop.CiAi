# CiAi Repository Experience Brief

## Current V1 implementation snapshot — 2026-12-15

Canonical branch: `development`  
Latest validated head: [`ae45d363a85a79f21eb1a23b5cff897bb73e893a`](https://github.com/TrentBest/TheSingularityWorkshop.CiAi/commit/ae45d363a85a79f21eb1a23b5cff897bb73e893a)  
Validated implementation baseline: [`5dff82d776709388a9adffce47c8c7ef7f393de6`](https://github.com/TrentBest/TheSingularityWorkshop.CiAi/commit/5dff82d776709388a9adffce47c8c7ef7f393de6)

CiAi has one active workflow-evidence packet and delivery path. The serialized packet is explicitly `contractVersion: 1` with schema `ciai.workflow-evidence.v1`. Provider run/job observations, provenance, and host-registered required-check bindings/observations are carried together. The outbox verifies packet/binding parity, rejects duplicate JSON properties in both packet and outer JSONL wrapper, preserves exact payload bytes/digests on replay, and never restores host trust from durable data. The dispatch enqueuer requires complete evidence, trusted workflow definition, verified checkout, and a non-empty host-registered required-check set.

The parallel evidence packet, outbox, enqueuer, schema, and test suites have been removed. The observer sample and workflow gate consume `ciai.commit-observation.v1` and the V1 evidence packet. Dependency-registration delivery and the CiAi workflow grammar definition also use V1 identities. Exact-run evidence is scoped to a uniquely selected run ID/attempt; unrelated truncation in a wider run inventory does not invalidate that exact-run observation.

## PR #131 candidate validation

The draft source-audit candidate at [0e101cc9106ff87a51db72160f5c3a045ae8c243](https://github.com/TrentBest/TheSingularityWorkshop.CiAi/commit/0e101cc9106ff87a51db72160f5c3a045ae8c243) passed:
- [CiAi Contract Verification](https://github.com/TrentBest/TheSingularityWorkshop.CiAi/actions/runs/49226107406), including the expanded contract suite, package validation, and isolated external package-consumer build.
- [CiAi ADP — First Live Loop](https://github.com/TrentBest/TheSingularityWorkshop.CiAi/actions/runs/49226107422), including exact-candidate build/test and evidence delivery.
- [Cog Ecosystem Integration](https://github.com/TrentBest/TheSingularityWorkshop.CiAi/actions/runs/49226107478), including vertical-contract and live-provider-evidence jobs.
- [Sith Policy](https://github.com/TrentBest/TheSingularityWorkshop.CiAi/actions/runs/49226103437).
- [Pages workflow](https://github.com/TrentBest/TheSingularityWorkshop.CiAi/actions/runs/49226107411), where static artifact build/upload succeeded and deployment was skipped.

The source-audit contract suite now reports 69 checks in its durable dependency ledger test group. Codecov patch coverage improved to 95.01%; 20 changed lines remain uncovered. Review the remaining paths before treating the candidate as fully polished. PR #131 remains draft and unmerged; successful validation does not make it part of `development` or authorize publication.

The inventory-to-graph coverage proof is now implemented on the stacked PR #133 candidate branch. The next proof boundary is the immutable, renderer-independent Atlas projection and its validation; the Atlas remains a design target, not a live feed.
## PR #133 inventory-coverage candidate

[PR #133](https://github.com/TrentBest/TheSingularityWorkshop.CiAi/pull/133) is a draft stacked candidate for [issue #132](https://github.com/TrentBest/TheSingularityWorkshop.CiAi/issues/132). Its `FromInventory(...)` path requires a complete trusted installation inventory and one current-process verified ledger for every inventoried repository. It validates audit-to-ledger source identity, carries provider/revision/digest provenance into the graph, lists out-of-scope ledgers separately, and leaves external dependency targets as unobserved source endpoints. `FromLedgers(...)` remains `Partial`; only the inventory-backed path can report `CompleteForInventory`.

PR #133 currently includes PR #131's commits because it is stacked and its base is `development` for the repository's standard PR validation matrix. Merge order must remain PR #131 first, then PR #133; after PR #131 is integrated, PR #133's diff will reduce to the inventory-reconciliation implementation. Its exact head `d1265456b5b60eabee95461cb845f5ad53fc9c7c` passed CiAi Contract Verification ([49229618800](https://github.com/TrentBest/TheSingularityWorkshop.CiAi/actions/runs/49229618800)), ADP First Live Loop ([49229618793](https://github.com/TrentBest/TheSingularityWorkshop.CiAi/actions/runs/49229618793)), Cog Ecosystem Integration ([49229618869](https://github.com/TrentBest/TheSingularityWorkshop.CiAi/actions/runs/49229618869)), Pages build ([49229618829](https://github.com/TrentBest/TheSingularityWorkshop.CiAi/actions/runs/49229618829)), and Sith Policy ([49229612337](https://github.com/TrentBest/TheSingularityWorkshop.CiAi/actions/runs/49229612337)). The Pages deploy job was skipped as intended for PR validation. It remains a draft and is not part of `development`.
## Exact-head validation

The latest `development` head, `ae45d363a85a79f21eb1a23b5cff897bb73e893a`, passed all four workflows triggered by its documentation-only push:
- [CiAi Contract Verification](https://github.com/TrentBest/TheSingularityWorkshop.CiAi/actions/runs/49214718512) — success, including build, contract harness, package validation, and isolated external package-consumer validation.
- [CiAi Exact Commit Evidence](https://github.com/TrentBest/TheSingularityWorkshop.CiAi/actions/runs/49214718472) — success; exact source evidence was observed and validated.
- [Sith Policy](https://github.com/TrentBest/TheSingularityWorkshop.CiAi/actions/runs/49214718461) — success.
- [Pages workflow](https://github.com/TrentBest/TheSingularityWorkshop.CiAi/actions/runs/49214718498) — static site build and artifact upload succeeded; deploy job skipped by design because this was a push event, not an explicit publication dispatch.

Cog Ecosystem Integration did not run for this documentation-only commit; its latest source-code validation remains the successful run on `8c1b14d793209b079f2347706aaac0e3013a13b9` ([run](https://github.com/TrentBest/TheSingularityWorkshop.CiAi/actions/runs/49211092758)), where both vertical-contract and live-provider-evidence jobs succeeded.

The current Pages artifact is [`16718447266`](https://github.com/TrentBest/TheSingularityWorkshop.CiAi/actions/runs/49214718498), 28,148 bytes, SHA-256 `49329eb7b256b3e55492757ac606ebb5350f35408d12633188355722ea1d5b65`. This is a validated build artifact, not evidence of a public deployment. The Pages workflow requires a deliberate `workflow_dispatch` with `deploy=true` from `development`; no such dispatch was made.

The preceding source-code head `8c1b14d793209b079f2347706aaac0e3013a13b9` passed all five workflows, including Cog integration and the HTTP inventory-provider contract suite.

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

The inventory-to-graph coverage proof is implemented on the stacked PR #133 candidate branch. `CiAiEcosystemGraphSnapshot.FromLedgers(...)` remains deliberately `Partial`; only `FromInventory(...)` can establish `CompleteForInventory` for one named, complete installation inventory, with exactly one current-process verified source ledger per inventory entry. A source-verification boundary already exists: `CiAiDependencyRegistrationSourceVerification.Verify(...)` binds a dependency snapshot to the exact successful push run, run attempt, candidate SHA/ref, complete required checks, and host-issued protected-workflow trust decision. On the `development` baseline preceding PR #131, `FileCiAiDependencyRegistrationLedgerStore` persisted only snapshot JSON, source revision/SHA, and a snapshot digest, dropping the verification's run attempt, evidence payload digest, workflow path/ref, observation time, and protected trust-decision facts.

Candidate PR [#131](https://github.com/TrentBest/TheSingularityWorkshop.CiAi/pull/131) adds a versioned schema-v2 audit envelope retaining those facts and the exact V1 evidence-packet JSON. The audit digest detects accidental corruption only; it is not an authenticity mechanism. A newly accepted record is marked `VerifiedInCurrentProcess`, but a reload is explicitly `RequiresHostRevalidation`; legacy schema-v1 records remain readable as `LegacyUnverified`. The graph projection now rejects both reloaded and legacy ledgers until a host revalidates them in the current process. The store now supports explicit same-revision revalidation: a host must independently reacquire the exact run/provenance/workflow evidence, reconstruct a fresh `CiAiDependencyRegistrationSourceVerification`, and apply it again. Only that newly verified call can promote an identical durable snapshot to `VerifiedInCurrentProcess`; a snapshot-only replay cannot. The provider orchestration that performs those independent refetches and invokes this path is not implemented yet, so post-restart ledgers remain graph-ineligible until a host performs the revalidation. PR #131 remains a draft candidate, but exact head `2c1ef5a90fa0a9c6a1a6e7dad131356d76c9e374` has now passed CiAi Contract Verification, ADP First Live Loop, Cog vertical-contract and live-provider-evidence integration, and Sith Policy. Its Pages artifact build/upload also passed with deployment skipped. Codecov reports 92.24% patch coverage with 28 changed lines uncovered. These candidate changes are not yet part of `development`.

[PR #133](https://github.com/TrentBest/TheSingularityWorkshop.CiAi/pull/133) implements inventory-to-ledger reconciliation but remains stacked on PR #131 and unmerged. Draft PR [#135](https://github.com/TrentBest/TheSingularityWorkshop.CiAi/pull/135) now carries the source-manifest and first immutable projection-envelope slice: versioned public-safe graph facts, explicit coverage explanation, installation provenance when applicable, stable ordered JSON payload, and a SHA-256 semantic digest that excludes projection time. Its reader rejects duplicate properties recursively, unknown members, unsupported schemas, and digest mismatches; source facts are validated and immutable. The digest is deterministic identity/corruption detection, not a signature or authenticity proof. Contract tests cover round-trip, time-independent digest identity, duplicate properties, unsupported schema, and payload tampering. Exact-head validation for the current PR #135 head is still queued; the earlier exact-head ADP and Contract runs passed before the envelope slice, while Cog/Pages/Sith evidence remains incomplete for the current head. Deterministic validation diagnostics, per-source freshness policy/facts, host-side revalidation orchestration, GUI renderer integration, Atlas UI, global build planner, and live feed remain outstanding. Stored audit records alone do not restore trust after restart. The Atlas is not a live data feed or deployed dashboard.

## Remaining boundary and authority

The pinned external GrammarAi dependency owns a separately versioned tagged-reference wire format. CiAi's own grammar definition is V1; the external codec was not rewritten from this repository's work lane and needs a separate GrammarAi-domain decision.

No package was published, no release was created, no merge was performed, no credentials were changed, no branch was deleted, and no Pages deployment was triggered.
