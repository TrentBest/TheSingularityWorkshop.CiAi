# CiAi branch recovery register

**Snapshot:** 2026-12-03  
**Policy:** `development` is the mutable integration line; `master` is the immutable published state. This register exists to recover useful work before temporary branches are retired. It is a point-in-time inventory, not a substitute for checking GitHub immediately before cleanup.

## Current branch inventory

| Branch | Related PR | Observed purpose | Recovery / disposition |
|---|---:|---|---|
| `development` | — | Current source and dependency integration line | Preserve as the only mutable integration branch |
| `master` | — | Published/released immutable state | Preserve; never use as a development scratch branch |
| `feature/adp-address-book-admission` | #123 | ADP ownership, repository address book, fail-closed admission evaluator, typed enrollment contract, atomic single-host file-store reference, tests | Active current work. Exact head `49d443a0fe0801d63a91682d42161848f6cc9244` passed First Live Loop, Contract Verification, Cog Ecosystem Integration/live-provider evidence, Pages build, and Sith Policy. Keep until shared production store, authenticated host integration, signed issuer proof, and end-to-end n+1 refusal are proven and deliberately integrated |
| `feature/dispatch-bound-http-artifact-publisher` | #124 | HTTP artifact publication for current v2 workflow evidence and v1 test-result contracts | Recovered from #92 into a focused branch based on current development. Exact head `6bd1d978434f1595552e0833f553d27cbe996a88` passed First Live Loop, Contract Verification (including external package consumer), Cog Ecosystem Integration/live-provider evidence, Pages build, and Sith Policy. Keep draft until production host credential provider, ServerApp/FSM_Execution wiring, and real artifact endpoint are proven |
| `fix/exact-run-observer-evidence` | #122 | Exact-run observer evidence completeness and canonical repository manifest correction | Verified at `cdba6aeb06a6c80f78caf2232c43e9f773dcc6b2`: 12 commits ahead, 0 behind current `development`; all four PR validation workflows passed on that exact head. Keep as a focused, independently reviewable recovery candidate until the owner resolves the draft PR. Its manifest correction is already reused in #123; the remaining seven-file observer/test slice is not yet integrated |
| `feature/durable-ci-rerun-requests-development` | #92 | Large CODE RED evidence, durable rerun intent, authorization/replay ledger, receipt handoff, artifact publisher, and cross-repository integration | High-value recovery source: 226 commits ahead and 178 behind current development at the original snapshot. Do not merge wholesale or delete. The HTTP artifact publisher has been recovered as focused draft PR #124; continue reconciling remaining unique rerun/authorization work and downstream pins in small, exact-SHA-validated slices |
| `feature/commercial-license-and-repository-entitlement` | #94 | Commercial source-license proposal, five-repository allowance, entitlement evaluator, pricing research and admission documentation | Preserve for product/legal review. It is based on the durable-rerun feature line rather than current development. Its employee-based price points are explicitly provisional and are not approved. The custom license requires legal review; do not publish or enforce it without explicit approval |

## Recovery findings

### #92 — durable evidence and rerun work

This branch contains substantial work that must not be lost merely because it is old or far behind current development. Its PR description records the evidence lifecycle, authenticated dispatch authorization, replay protection, receipt reconciliation, artifact publication, and coordinated FSM_Execution / ServerApp / HeadlessAi / raWWar candidate pins.

The branch is substantially diverged from current development. Treat its PR description and commits as a recovery map, not proof that its current head is compatible or validated against today's source. For each recovered slice:
1. identify the exact source commits and files;
2. compare against current development and current consumer contracts;
3. preserve the newest compatible implementation rather than reintroducing renamed or superseded APIs;
4. update downstream exact-SHA pins only after the producer candidate is validated;
5. run producer and consumer validation on the exact candidate heads.

### #94 — licensing and commercial admission

This branch contains useful product and legal research, but it is stacked on #92 and changes the repository license. The price table is a historical working hypothesis, not an approved schedule. Current product direction is progressive cross-subsidy: keep Indie access exceptionally useful with almost no arbitrary product-imposed usage limits, and have larger organizations contribute modestly more to support indie access. Exact prices remain undecided.

The five-repository free allowance is a product hypothesis under active implementation, not authority to change the license. Keep license text, pricing policy, entitlement enforcement, and billing activation as separate approval decisions. No license transition, billing activation, or public pricing commitment is authorized by this recovery register.

### #122 — exact-run evidence

This branch contains a focused observer-evidence correction and canonical manifest fix. The manifest correction was reused in #123. The remaining observer changes should be reviewed for whether they are already present in current development or still uniquely required before closing the recovery loop.

## Safe branch-retirement gate

A non-policy branch is eligible for retirement only after all of the following are true:

- Its purpose and associated PR/issues have been identified.
- Every unique commit and changed file has been reviewed; no valuable tests, docs, schema, workflow, or implementation is silently discarded.
- Required changes are integrated into `development`, or explicitly rejected with the reason recorded.
- Exact-head build, contract, policy, and relevant downstream consumer checks pass on the integrated candidate.
- No open PR, workflow, pinned consumer, release process, or human review still depends on the branch.
- The owner has reviewed the recovery disposition and explicitly authorized deletion.

Until that gate is satisfied, preserve the branch. Branch count is not the goal; a small, understandable, rebuildable development line is. Recoverability and evidence come first.


### #92 — compare against current development, not the old merge base

A fresh direct content inspection found that several files shown as additions in the branch's historical compare are **not unique additions today**: current `development` already contains `CiWorkflowDispatchAuthorizationEvaluator.cs`, `CiWorkflowDispatchAuthorizationReplayLedger.cs`, `CiWorkflowRerunRequest.cs`, and `FileCiWorkflowRerunRequestLedger.cs`, but their blob SHAs differ from the branch versions. These are competing revisions of existing current-development components, not safe copy-as-new files. Their behavior must be compared semantically before any recovery.

One concrete producer-side hidden gem remains absent from current `development`: `HttpCiAiArtifactPublisher.cs` (322 lines) plus `HttpCiAiArtifactPublisherTests.cs` (221 lines). It uploads exact canonical evidence/report bytes to the registered HTTPS artifact origin, requires a host-supplied bearer credential, disables redirects/proxy/cookies in its recommended client, bounds payload/receipt sizes, and validates the returned immutable receipt against request identity, digest, size, media type, artifact version, and same-origin retrieval path. This is a promising recovery candidate for the producer-side publisher gap, but it is not yet integrated or validated against the current development API surface. The branch also consolidates evidence/report publication around the unnumbered `initial` capability contract; reconcile that deliberately with current development's existing packet and capability contracts rather than copying files blindly.

PR #92 currently has 226 commits ahead and 178 behind current `development`, with GitHub reporting it non-mergeable. This reinforces the slice-recovery rule: do not merge or retire the branch wholesale. Recover the publisher and tests only after adapting them to the current contract and running exact-head producer plus ServerApp consumer validation.


#### #92 HTTP publisher compatibility audit (2026-12-03)

The publisher was inspected against the current `development` source rather than inferred from its branch-local tests. It is **not a drop-in recovery**:

- Current development exposes `ICiWorkflowEvidenceV2DispatchBoundArtifactPublisher` for `CiWorkflowEvidenceV2Delivery` and `ICiTestResultDispatchBoundArtifactPublisher` for `CiTestResultReport`. The #92 publisher implements the older `ICiWorkflowEvidenceArtifactPublisher` and `ICiTestResultArtifactPublisher` names, and its workflow-evidence overload accepts the v1 `CiWorkflowEvidenceDelivery` rather than the current v2 envelope.
- Current workflow evidence is `ciai.workflow-evidence.v2`, with the required-check set bound by the trusted host. Its capability version is `2`; test results remain `ciai.test-results.v1`, capability version `1`. The #92 tests expect the unnumbered `initial` capability version for both, which must not be carried forward.
- The #92 source references `IExecutionIngressCredentialProvider`, but that contract is not defined in the current CiAi project and the branch's CiAi project file does not add a dependency that supplies it. Recover a narrow, explicit host-supplied credential abstraction rather than importing an unexplained dependency or embedding credentials.
- The implementation has useful defenses: exact-byte comparison, bounded upload and receipt sizes, SHA-256 validation, HTTPS/default-port and same-origin retrieval checks, redirect rejection, and a safe client factory with redirects/proxy/cookies disabled. However, its constructor also accepts an arbitrary `HttpClient`; callers must use the safe factory or independently guarantee redirect behavior. Tests should cover that integration contract and receipt edge cases.
- The publisher's test-result overload is much closer to current development, but must implement the exact dispatch-bound interface and preserve the host-supplied request/operation identity plus the capability-scoped idempotency key. Workflow evidence must bind the v2 run/attempt and capability scope, not the retired v1 delivery shape.

**Recovery result — PR #124:** the publisher is now recovered in `feature/dispatch-bound-http-artifact-publisher`, based on current `development`, not copied wholesale from #92. It implements `ICiWorkflowEvidenceV2DispatchBoundArtifactPublisher` and `ICiTestResultDispatchBoundArtifactPublisher`, uses capability versions `2` and `1`, preserves host dispatch identity, and defines a narrow host-supplied credential provider. Exact canonical bytes and the bounded HTTPS receipt are validated. The canonical `.ciai/repository.json` correction was also carried into this branch after its first live-loop run correctly failed closed on the noncanonical manifest.

At exact head `6bd1d978434f1595552e0833f553d27cbe996a88`, First Live Loop, Contract Verification (including external package consumer), Cog Ecosystem Integration/live-provider evidence, Pages build, and Sith Policy all passed. PR #124 remains draft: production host credential provider, ServerApp/FSM_Execution wiring, and a real deployed artifact endpoint remain unproven. No package/API version shape was added merely to accommodate the old branch. A subsequent ServerApp PR #24 review found a concrete wire-compatibility gap: that host still expects workflow-evidence capability `initial` and a v1 packet, while #124 publishes the v2 envelope. #124's description now records the required host v2 acceptance gate. Do not wire the publisher into that receiver until the host validates the v2 required-check set and preserves the outer v2 exact-byte digest/schema in durable lifecycle evidence.
