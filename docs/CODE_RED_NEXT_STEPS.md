# CODE RED — implementation status and next steps

> Status snapshot: 2026-12-09. Canonical implementation branch: `development`. The latest source-integrated implementation baseline `5345dc2feba6566a2be6cba8a4793229e9e56882` passed Build, Contract Verification, Cog Ecosystem Integration (including vertical contract and live-provider evidence verification), Exact Commit Evidence, and Sith Policy. Subsequent documentation/Pages commits `2d88fb802ac34cb02230216cfb067aa4c5fc8d9f` and `a04179b4dca0fe605cc939d83842b0bc8ea4359d` also passed their exact-head Contract Verification, Exact Commit Evidence, Pages artifact build, and Sith Policy workflows. The deployment job was intentionally skipped on both. A successful policy workflow does not mean the branch inventory is compliant: six extra feature/fix branches remain.

## What is implemented on development

### Evidence and trust
- Exact workflow/run/attempt and full-commit observation, including provider-derived jobs and steps.
- Workflow-definition trust checks, provenance validation, and separation of PR head, base, and merge identities.
- Required-check evaluation that fails closed for missing, ambiguous, stale, incomplete, or unsuccessful evidence.
- Digest-verified bounded TRX archive reading, normalized test results, structured diagnostics, and evidence receipts/outboxes.
- Exact-source contract verification, external package-consumer validation, and a separate read-only evidence observer.

### Repository and pipeline composition
- The canonical immutable `CiAiRepositoryBuilder` and repository manifest remain the composition surface.
- Directed repository relationships and immutable change-notice identity support explicit producer/consumer/Experience graphs.
- Workflow planning, deterministic scheduling, Await/Gate contracts, CI Matrix expansion, and typed GrammarAi/ProtocolAi workflow semantics.
- Pages publication-plan composition and deterministic workflow generation, kept separate from provider execution and deployment.
- Reusable evidence contracts and read-only consumer integrations, including the raWWar/SURPS relationship proof.

### Human interaction stream — implemented reference slice
- Bounded host-neutral session, message, and repository-snapshot contracts; repository observations preserve `Unknown` rather than converting missing telemetry into green.
- Immutable conversation events bind an attributed message to a session, conversation, host-assigned positive sequence, event ID, and payload digest.
- `FileCiAiHumanInteractionEventStore` provides append-only local persistence, event-ID idempotency, conflicting-ID and duplicate-sequence rejection, digest verification, and ordered replay.
- `FileCiAiHumanInteractionAcknowledgementStore` persists monotonic highest-contiguous cursors only after the event store proves every sequence through that cursor exists; gaps and backward movement are rejected.
- The three human-interaction contract suites are registered in the actual contract-test harness and passed on the verified head.

This is a host-side reference implementation, not an authenticated transport, live GitHub telemetry feed, cross-device synchronization service, or repository-write authority. The trusted host still allocates sequences, authenticates users/devices, authorizes scope, schedules delivery/retry, and gates consequential actions. The file-backed stores are single-host primitives, not distributed transactional storage. The Pages prototype remains synthetic/local-only and must visibly label fixtures `SIMULATION — SYNTHETIC DATA`.

### Authority boundaries
- CiAi owns orchestration contracts, evidence correlation, policy evaluation, and bounded work context.
- GitHub Actions remains authoritative for build/test execution and provider facts.
- The authenticated host owns identity, authentication, authorization, scoped capabilities, and human approval.
- FSM_Execution executes only accepted host-authorized work and owns its execution lifecycle; it does not authenticate callers or grant repository authority.
- Model output is untrusted proposal input. A green check is evidence, not permission.

## Exact-head verification

For the latest documentation/Pages audit head `a04179b4dca0fe605cc939d83842b0bc8ea4359d`:
- [Pages artifact build](https://github.com/TrentBest/TheSingularityWorkshop.CiAi/actions/runs/48459782577) — success; deployment job skipped.
- [Contract Verification](https://github.com/TrentBest/TheSingularityWorkshop.CiAi/actions/runs/48459782352) — success.
- [Exact Commit Evidence](https://github.com/TrentBest/TheSingularityWorkshop.CiAi/actions/runs/48459782473) — success.
- [Sith Policy](https://github.com/TrentBest/TheSingularityWorkshop.CiAi/actions/runs/48459782493) — workflow success; inventory still contains six extra feature/fix branches.

The preceding source-integrated implementation head `5345dc2feba6566a2be6cba8a4793229e9e56882` passed [Cog Ecosystem Integration](https://github.com/TrentBest/TheSingularityWorkshop.CiAi/actions/runs/48222988710), including vertical contract and live-provider evidence verification. The intervening commits only refreshed exact-head Pages evidence links, corrected README section numbering, and reconciled this status record.

## Candidate work — not yet integrated wholesale

These drafts contain useful work, but divergence means they must be reconciled against current development before integration. Do not treat their tests or documentation as proof for the current branch.

### ADP address book and admission — [PR #123](https://github.com/TrentBest/TheSingularityWorkshop.CiAi/pull/123)
The candidate adds typed repository enrollment, a durable single-host file-store reference implementation, entitlement evaluation, admission contracts, and an HTTP artifact publisher. Its limits remain explicit: production shared transactional storage, signed issuer/key and revocation infrastructure, authenticated host integration, and end-to-end capacity refusal/receipt behavior remain unproven. The last measured comparison on 2026-12-09 was 161 commits ahead and 50 behind `development`; compare again before any reconciliation because this count moves as `development` advances.

The previously identified capacity-reactivation edge case now has a regression-test fix committed on the candidate branch (`0d491b209858021b200c5fdf4db52efd464a580a`): reactivation is checked against the licensee-wide limit while active idempotent enrollment/rename remains idempotent. No exact-head workflow result for that fix has been observed, so it is not yet validated. The separate host-issued authorization proof/store-seam review remains open. The candidate now removes the parallel `v2` manifest/evidence schemas, `CiWorkflowEvidencePacketV2`, and the v2 outbox, folding useful behavior into one pre-release v1 shape; current `development` still contains those v2 surfaces. This is a valuable recovery target, but it must be reconciled and validated as a focused contract migration rather than merged wholesale. Close the host trust seam and rerun exact-head verification before considering integration.

### Human interaction Pages prototype — [PR #125](https://github.com/TrentBest/TheSingularityWorkshop.CiAi/pull/125)
The host-neutral interaction contracts, event store, acknowledgement store, and contract tests have already been ported to canonical `development`; do not merge this PR wholesale or duplicate those files. The remaining value is the Pages visual prototype and build packaging. The last measured comparison on 2026-12-09 was 26 commits ahead and 50 behind `development`; isolate/reconcile its visual surface against the current Pages workflow, then perform browser, keyboard, reduced-motion, mobile, and accessibility review. Keep it draft until that work is validated. It remains synthetic/local-only and is not deployed.

### Durable rerun and dispatch — implemented foundation on development
Development contains an immutable exact-candidate dispatch input contract; a bounded rerun-intent contract (maximum three additional attempts and a seven-day request lifetime); an idempotent file-backed request ledger; a fail-closed authorization evaluator bound to a fresh host observation (60-second default freshness) and short-lived host authorization (15-minute default lifetime); an append-only file-backed authorization replay ledger with an SHA-256 hash chain; and a coordinator that consumes one authorization immediately before issuing one GitHub Actions `workflow_dispatch`. Ambiguous dispatch outcomes are classified as unknown and are not automatically retried with the consumed authorization.

This is a tested contract/reference-implementation slice, not proof of a production authenticated host. The host must authenticate the authority identity, obtain fresh authoritative provider observations, protect the ledger's storage, and own credentials. The file-backed ledgers are single-host reference implementations, not distributed transactional storage. The full red → diagnosis → bounded repair → independent authorization → isolated change → exact-SHA verification loop remains unproven end to end.

### Commercial license and repository entitlement — [PR #94](https://github.com/TrentBest/TheSingularityWorkshop.CiAi/pull/94)
This draft contains proposed license transition and provisional pricing/admission language. Legal review and owner approval are required before any license or commercial enforcement change. Prices are not approved product policy.

## Next implementation sequence

1. Complete the narrow trusted-host integration for the human-interaction stream: authenticate the user/device, bind authorization to session and repository scope, allocate sequences server-side, deliver/replay events, and persist acknowledgements without exposing repository-write authority.
2. Reconcile the ADP address-book candidate with current development; preserve one canonical manifest/evidence schema, fix reactivation capacity accounting, and prove the host authorization seam before describing enrollment as end-to-end operational.
3. Reconcile the remaining PR #125 Pages prototype/visual surface without duplicating the already-integrated contracts; validate the browser and accessibility experience.
4. Connect ADP relationship notices to bounded work groups and existing Await/Gate plus FSM_Execution, without inventing a second scheduler.
5. Prove the full CODE RED red → diagnostic → bounded repair proposal → independent host authorization → isolated candidate change → exact-SHA green loop using the implemented dispatch coordinator, with ambiguous outcomes remaining non-retryable.
6. Keep Gauntlet as an explicit opt-in barrier until disposable isolation, resource limits, replay protection, and independent qualification are demonstrated.
7. Coordinate StoryBuilder's authored scene/beat sequence with CiAi's evidence semantics; every visible capability claim must link to implementation, tests, or exact workflow evidence.

## Pages and publication

CiAi's own Pages workflow intentionally builds on push/PR but publishes only after an explicit `workflow_dispatch` from `development` with `deploy=true`. Do not weaken that owner-controlled gate. The front door is an illustrative, static experience—not a live telemetry dashboard or production ADP host. StoryBuilder owns narrative sequencing and authored assets; CiAi owns its implementation, evidence, and policy semantics. Track the authored scene/beat handoff in [StoryBuilder issue #34](https://github.com/TrentBest/StoryBuilder/issues/34).

The current StoryBuilder handoff proposes a diegetic Conversation Airlock: distinct human message, repository-agent response, provider observation, and decision proposal; replay of a short event stream; a visible contiguous cursor; and a deliberate missing-sequence refusal. Unknown/stale state must remain visibly amber/unknown, never green. Fixture-only content must say `SIMULATION — SYNTHETIC DATA`.

## Branch and authority discipline

The canonical branch inventory is exactly `development` plus `master`. Current inventory contains six additional feature/fix branches. Inventory and recover their unique work before any owner-directed cleanup; no branch is deleted here.

No merge, NuGet publication, release, Pages deployment, credential change, or branch deletion is authorized by a passing build or evidence report.
