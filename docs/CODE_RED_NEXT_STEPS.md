# CODE RED — implementation status and next steps

> Status snapshot: 2026-12-08. Verified development head: `56164acf46c49bfeab473368559e10c4f53e571f`. Exact-head Contract Verification, Exact Commit Evidence, Pages build, and Sith Policy workflows all completed successfully. The Pages artifact was built; the deployment job was intentionally skipped under this repository's owner-controlled publication rule.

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

### Authority boundaries

- CiAi owns orchestration contracts, evidence correlation, policy evaluation, and bounded work context.
- GitHub Actions remains authoritative for build/test execution and provider facts.
- The authenticated host owns identity, authentication, authorization, scoped capabilities, and human approval.
- FSM_Execution executes only accepted host-authorized work and owns its execution lifecycle; it does not authenticate callers or grant repository authority.
- Model output is untrusted proposal input. A green check is evidence, not permission.

## Exact-head verification

For `56164acf46c49bfeab473368559e10c4f53e571f`:

- [Contract Verification](https://github.com/TrentBest/TheSingularityWorkshop.CiAi/actions/runs/47985946070) — success.
- [Exact Commit Evidence](https://github.com/TrentBest/TheSingularityWorkshop.CiAi/actions/runs/47985946232) — success.
- [Pages build](https://github.com/TrentBest/TheSingularityWorkshop.CiAi/actions/runs/47985946082) — success; deployment skipped by design.
- [Sith Policy](https://github.com/TrentBest/TheSingularityWorkshop.CiAi/actions/runs/47985946054) — workflow success, but repository inventory remains non-compliant because six feature/fix branches remain beyond `development` and `master`.

## Candidate work — not yet part of development

These drafts contain useful work, but their divergence means they must be reconciled against current development before integration. Do not treat their tests or documentation as proof for the current branch.

### ADP address book and admission — [PR #123](https://github.com/TrentBest/TheSingularityWorkshop.CiAi/pull/123)

The candidate adds typed repository enrollment, a durable single-host file-store reference implementation, entitlement evaluation, admission contracts, and an HTTP artifact publisher. Its own limits are explicit: production shared transactional storage, signed issuer verification/key and revocation infrastructure, authenticated host integration, and end-to-end capacity refusal/receipt behavior remain unproven. The branch is 159 commits ahead and 34 behind current development. It must be reconciled and revalidated at one exact candidate SHA before review can advance.

### Human interaction and Pages prototype — [PR #125](https://github.com/TrentBest/TheSingularityWorkshop.CiAi/pull/125)

The candidate adds a clearly synthetic human-facing Pages prototype and host-neutral message/event/session contracts, including a local append-only event store and acknowledgement cursor semantics. It does not connect live GitHub telemetry, an LLM, remote transport, authenticated identity, AnyApp, or a production host. Browser/accessibility review and extraction/validation of the shared GUI contract remain necessary. The branch is 26 commits ahead and 34 behind current development; rebase/reconciliation and exact-head checks are required.

### Durable rerun and dispatch — [PR #92](https://github.com/TrentBest/TheSingularityWorkshop.CiAi/pull/92)

The candidate contains durable intent and authorization/replay concepts, but is substantially diverged from development. Rebuild or selectively port the required capabilities against the current canonical contracts rather than merging the stacked branch wholesale.

### Commercial license and repository entitlement — [PR #94](https://github.com/TrentBest/TheSingularityWorkshop.CiAi/pull/94)

This draft contains a proposed license transition and provisional pricing/admission language. Legal review and owner approval are required before any license or commercial enforcement change. Prices are not approved product policy.

## Next implementation sequence

1. Reconcile the ADP address-book candidate with current development; retain one canonical manifest/evidence schema and prove the production host boundary before treating enrollment as operational.
2. Reconcile the human-interaction candidate, then validate event ordering, idempotency, acknowledgement gaps, replay, browser accessibility, and the synthetic/live distinction.
3. Rebuild the durable rerun/dispatch slice on current contracts: exact candidate identity, bounded retries, immutable audit, host authorization, one-shot consumption, and replay protection.
4. Connect ADP relationship notices to bounded work groups and existing Await/Gate plus FSM_Execution, without inventing a second scheduler.
5. Prove the full CODE RED red → diagnostic → bounded repair proposal → independent host authorization → isolated candidate change → exact-SHA green loop.
6. Keep Gauntlet as an explicit opt-in barrier until disposable isolation, resource limits, replay protection, and independent qualification are demonstrated.
7. Coordinate StoryBuilder's authored scene/beat sequence with CiAi's evidence semantics; every visible capability claim must link to implementation, tests, or exact workflow evidence.

## Pages and publication

CiAi's own Pages workflow intentionally builds on push/PR but publishes only after an explicit `workflow_dispatch` from `development` with `deploy=true`. Do not weaken that owner-controlled gate. The current front door is an illustrative, static experience—not a live telemetry dashboard or production ADP host. StoryBuilder owns narrative sequencing and authored assets; CiAi owns its implementation, evidence, and policy semantics.

## Branch and authority discipline

The canonical branch inventory is exactly `development` plus `master`. Current inventory contains six additional feature/fix branches. Inventory and recover their unique work before any owner-directed cleanup; no branch is deleted here.

No merge, NuGet publication, release, Pages deployment, credential change, or branch deletion is authorized by a passing build or evidence report.
