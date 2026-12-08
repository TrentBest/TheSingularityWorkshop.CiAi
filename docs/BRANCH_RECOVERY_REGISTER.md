# CiAi branch recovery register

**Snapshot:** 2026-12-05  
**Policy:** `development` is the mutable integration line; `master` is the immutable published state. This register exists to recover useful work before temporary branches are retired. It is a point-in-time inventory, not a substitute for checking GitHub immediately before cleanup.

## Current branch inventory

| Branch | Related PR | Observed purpose | Recovery / disposition |
|---|---:|---|---|
| `development` | — | Current source and dependency integration line | Preserve as the only mutable integration branch |
| `master` | — | Published/released immutable state | Preserve; never use as a development scratch branch |
| `feature/adp-address-book-admission` | #123 | ADP identity/address book, atomic single-host enrollment reference, unified manifest/evidence v1 contracts, dispatch-bound HTTP publisher, required-check evidence, exact-run discovery fix, tests | Active integration branch. Current exact head `9a326aa622173ec452893c76787595787b9d1693` passed First Live Loop, Contract Verification, Cog Ecosystem Integration/live-provider evidence, Pages build, and Sith Policy. The exact-run fix now scopes both the v1 packet and raw run observation to the uniquely selected run/attempt; regression coverage proves unrelated in-progress runs and truncated optional inventory cannot invalidate complete exact evidence. Keep until shared production store, authenticated host integration, signed issuer proof, real endpoint, and end-to-end n+1 refusal are proven and deliberately integrated |
| `feature/dispatch-bound-http-artifact-publisher` | #124 (closed) | HTTP artifact publication for workflow evidence and test-result contracts | Publisher, credential-provider contract, and tests are ported and adapted into #123's single v1 integration branch. PR #124 was closed as superseded after verifying the adapted source and tests on #123. Owner-led deletion candidate after checking remaining refs/workflow dependencies |
| `fix/exact-run-observer-evidence` | #122 (closed) | Exact-run observer evidence completeness and canonical repository manifest correction | All unique changes are ported into #123. The exact-run evaluator and tests are byte-identical across donor and integrated branches. PR #122 was closed as superseded after verification. Owner-led deletion candidate after checking remaining refs/workflow dependencies |
| `feature/durable-ci-rerun-requests-development` | #92 | Large CODE RED evidence, durable rerun intent, authorization/replay ledger, receipt handoff, artifact publisher, and cross-repository integration | High-value recovery source: currently 226 commits ahead and 198 behind current `development` (2026-12-05 comparison). Do not merge wholesale or delete. The HTTP artifact publisher has been recovered as focused draft PR #124; continue reconciling remaining unique rerun/authorization work and downstream pins in small, exact-SHA-validated slices |
| `feature/commercial-license-and-repository-entitlement` | #94 | Commercial source-license proposal, five-repository allowance, entitlement evaluator, pricing research and admission documentation | Preserve for product/legal review. It is based on the durable-rerun feature line rather than current development. Its employee-based price points are explicitly provisional and are not approved. The custom license requires legal review; do not publish or enforce it without explicit approval |
| `feature/human-interaction-pages` | #125 | Human interaction / decision-desk Pages prototype | Active exploratory UI PR. Keep separate from the ADP runtime until its value and integration boundary are reviewed; it is not a prerequisite for the first operational evidence/repair loop |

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

The complete seven-file correction has now been reconciled into #123. Both construction paths now scope discovery completeness to the exact uniquely selected run ID + attempt; optional same-SHA inventory completeness remains diagnostic. Required workflow selectors retain their stricter rule: path-only selection still requires complete inventory, while exact path/run/attempt selection can be sufficient independently. Regression tests cover a truncated inventory containing an unrelated in-progress observer run, plus exact failed-run and selector-policy behavior. The integrated candidate passed all exact-head producer, contract, Cog live-provider, Pages-build, and Sith workflow checks. PR #122 was closed as superseded on 2026-12-05 after confirming the evaluator and tests are byte-identical to the integrated #123 versions. Its donor branch is now an owner-led deletion candidate after checking remaining refs/workflow dependencies.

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

PR #92 currently has 226 commits ahead and 198 behind current `development`, with GitHub reporting it non-mergeable. This reinforces the slice-recovery rule: do not merge or retire the branch wholesale. Recover the publisher and tests only after adapting them to the current contract and running exact-head producer plus ServerApp consumer validation.


#### #92 HTTP publisher compatibility audit (2026-12-03)

The publisher was inspected against the current `development` source rather than inferred from its branch-local tests. It is **not a drop-in recovery**:

- The publisher is now integrated against `ICiWorkflowEvidenceDispatchBoundArtifactPublisher` and the canonical `CiWorkflowEvidenceDelivery`; test-result publication remains `ICiTestResultDispatchBoundArtifactPublisher` over `CiTestResultReport`. Host dispatch identity and capability-scoped idempotency remain mandatory.
- Workflow evidence and its host-registered required-check observations now share the single pre-release `ciai.workflow-evidence.v1` envelope. The host re-supplies its trusted required-check bindings on reload and recomputes them from provider observations. The artifact capability version is `1`; test results remain `ciai.test-results.v1`, capability version `1`.
- The #92 source references `IExecutionIngressCredentialProvider`, but that contract is not defined in the current CiAi project and the branch's CiAi project file does not add a dependency that supplies it. Recover a narrow, explicit host-supplied credential abstraction rather than importing an unexplained dependency or embedding credentials.
- The implementation has useful defenses: exact-byte comparison, bounded upload and receipt sizes, SHA-256 validation, HTTPS/default-port and same-origin retrieval checks, redirect rejection, and a safe client factory with redirects/proxy/cookies disabled. However, its constructor also accepts an arbitrary `HttpClient`; callers must use the safe factory or independently guarantee redirect behavior. Tests should cover that integration contract and receipt edge cases.
- Both publisher overloads preserve the host-supplied request/operation identity plus capability-scoped idempotency. Workflow evidence is bound to the exact v1 run/attempt, workflow definition, candidate checkout, and required-check set.

**Recovery result — PR #124:** the publisher, narrow host-supplied credential-provider contract, and tests were ported into #123 and adapted to the unified v1 packet. Exact canonical bytes and the bounded HTTPS receipt remain validated. The #124 branch contains no remaining unique implementation; PR #124 was closed as superseded on 2026-12-05. Its branch is now an owner-led deletion candidate after checking remaining refs/workflow dependencies.

The #124 exact-head checks listed above are historical evidence for the isolated publisher branch only. Its implementation and tests have now been ported to #123, where they use the single `ciai.workflow-evidence.v1` packet and capability version `1`; PR #124 is closed as superseded. ServerApp PR #24 is being aligned to that same v1 contract and independently revalidates the host-registered required check from provider observations. Production credentials, authenticated listener, real artifact endpoint, durable shared storage, and a live end-to-end upload/receipt/Execution proof remain unproven.


## Current integrated candidate — 2026-12-05

- Active integration PR: #123, head `9a326aa622173ec452893c76787595787b9d1693`.
- Exact-head build, contract verification, First Live Loop, live-provider evidence, Cog integration, and Pages checks passed.
- PR #122 and PR #124 were closed as superseded after verifying their unique implementation was integrated into #123. Their branches were not deleted.
- `feature/human-interaction-pages` / PR #125 remains an active exploratory UI branch, not a prerequisite for the first live repair loop.
- Current CiAi branch inventory remains eight branches. The owner-led cleanup candidates are `fix/exact-run-observer-evidence` and `feature/dispatch-bound-http-artifact-publisher`; do not delete #92, #94, #123, or #125 branches under this register.
