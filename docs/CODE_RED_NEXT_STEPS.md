# CODE RED — implementation status and next steps

> **Status snapshot — 2026-12-01.** Current review target: draft [PR #92](https://github.com/TrentBest/TheSingularityWorkshop.CiAi/pull/92), branch `feature/durable-ci-rerun-requests-development`. The validated producer-code pin is `69f65e4ab1d727851d4d1ff93eb9bcece2d92e9f`. The current PR branch has since received documentation/status-only updates; downstream workflows intentionally pin the exact validated code SHA.

> **First CODE RED fixture:** raWWar. Its .NET 10 source workflow, exact-SHA observer workflow, and controlled failure fixture are prepared on draft [PR #15](https://github.com/TrentBest/raWWar/pull/15). The fixture has **not** been dispatched. The observer job is skipped on pull-request events by design; after the PR is approved and merged to `development`, a manual source-workflow dispatch with `contract_failure_fixture=true` will produce the controlled failure and the `workflow_run` observer will validate its exact provenance and TRX evidence.

> **Version policy:** CiAi remains pre-`1.0.0` (`0.1.0-alpha.1`). Initial CiAi-owned contracts are unnumbered. The current capability marker is `CapabilityVersion = "initial"`; no parallel `v2` or `v3` replacement is authorized.

## Current cross-repository verification

All four repositories remain on draft feature branches; no PR has been merged.

| Repository | Candidate | Exact-head result |
|---|---|---|
| CiAi | [PR #92](https://github.com/TrentBest/TheSingularityWorkshop.CiAi/pull/92), producer code pin `69f65e4` | Producer contract suite passed when consumed by FSM_Execution |
| FSM_Execution | [PR #50](https://github.com/TrentBest/TheSingularityWorkshop.FSM_Execution/pull/50), head `40e1d241` | Full runtime, producer-contract, build, probe, and scenario workflow passed |
| ServerApp | [PR #24](https://github.com/TrentBest/TheSingularityWorkshop.ServerApp/pull/24), head `39922d7e` | Build and contract checks passed with the validated CiAi and FSM_Execution pins |
| raWWar | [PR #15](https://github.com/TrentBest/raWWar/pull/15), head `edcc2989` | .NET 10 build/contracts and observer-workflow validation passed |

The raWWar observer job is skipped for PR events by design. Its manual observer path validates an exact source run ID, branch, and SHA, then checks the controlled failure marker in that exact run's TRX artifact. The workflow file must be present on the default branch before GitHub will allow the manual dispatch; therefore the live fixture remains behind human approval of PR #15.

**Not yet proven:** a live provider-to-human-approved-repair-to-exact-SHA-green cycle. The current tests use deterministic host/publisher/receiver fakes. A real host-supplied artifact publisher/transport, credentials, and receiver authentication configuration remain necessary before claiming that ADP is operational in production.

## Implemented evidence path

The CiAi self-hosting path already demonstrates an independently observed CI evidence loop:

1. A development push resolves to one exact source SHA and workflow revision.
2. The authoritative CI workflow restores and builds with the pinned .NET 10 SDK, verifies source dependency pins, runs the contract harness, and writes genuine TRX results.
3. CI emits workflow-provenance and test-result artifacts for the exact run/attempt. It packages the current CiAi NuGet candidate into an isolated local feed and builds an external package consumer against that feed.
4. The separate observer resolves the authoritative run and attempt for the same source SHA, downloads the exact provenance and TRX artifacts, validates workflow provenance, provider identity, required-job status, archive digest, and test diagnostics, then retains JSON and Markdown evidence.
5. The observer does not turn model output or candidate-controlled booleans into a passing verdict. Missing, mismatched, stale, incomplete, or untrusted evidence remains non-passing.

Earlier run IDs recorded in the historical implementation notes are not proof of the current PR head. The exact-head cross-repository results above are the current verification record.

## Implemented capabilities

- **Initial workflow evidence:** one unnumbered `ciai.workflow-evidence` envelope combining provider facts, validated provenance, and host-registered required-check observations. Host trust is re-evaluated on reload.
- **Test-result evidence:** unnumbered `ciai.test-results` diagnostics with stable `CompletePass`, `ActionableFailure`, `IncompleteOrUntrusted`, and `NonActionableFailure` verdicts. TRX reading is bounded and digest-verified.
- **Durable evidence publication:** exact packet bytes, immutable delivery identity, host-supplied artifact publisher, and metadata-only artifact-ready notice enqueue.
- **Authenticated receipt reconciliation:** the generic ingress receipt ledger exposes the exact acknowledged notice digest. CiAi correlates that receipt to one notice and one evidence delivery, validates the full identity/digest chain, and records an unnumbered `ciai.workflow-evidence-receipt` schema. Restart reconciliation closes the remote-acceptance/local-acknowledgement crash window.
- **Bounded handoff cycle:** `CiWorkflowEvidenceHandoffCoordinator` composes prior receipt reconciliation, evidence publication/notice enqueue, authenticated notice delivery, and post-delivery reconciliation. It owns no credentials, timers, network listener, or provider client.
- **FSM_Execution host boundary:** exact-SHA workflow dispatch authorization, durable replay protection, evidence receipt handling, and host-required-check binding are implemented on draft PR #50 and passed its exact-head workflow. No live provider dispatch has been exercised.
- **ServerApp receiver:** authenticated artifact-ready notice and evidence lifecycle receiver foundations are implemented on draft PR #24 and passed its exact-head build/contract checks.
- **Execution planning:** typed workflow plans, deterministic scheduling, fail-closed in-process execution-result contracts, and Pages publication-plan composition.
- **Await/Gate:** durable file-backed registrations and gate contracts plus an event outbox.
- **CI Matrix:** deterministic bounded expansion, stable cell identity, and explicit exclusions.
- **Semantic stack:** typed GrammarAi/ProtocolAi workflow catalogs and cross-reference validation.
- **CommandAi proposals:** deterministic command identity, idempotency keys, and explicit outcomes.
- **Repository foundation:** the existing `CiAiRepositoryBuilder` and repository manifest remain the canonical composition API.

The 22-family workflow catalog remains a vocabulary inventory. A family appearing in the catalog is not evidence that its runtime, provider adapter, or release gate is implemented.

## Branch and review status

- FSM_Execution PR #50 candidate `7706e2071ea914b96982f3e52c10772f61695e49` is based on current `development`; the exact build/evidence workflow and permanent branch-policy checks **PASS**.
- CiAi PR #92 candidate `59814da0c4c01fd9ece4f75edc783ba7758ab8dd` passes its exact-head contract workflow, but its base remains stale/dirty and its permanent branch-policy check is blocked by extra branches.
- ServerApp PR #24 candidate `1510b1546327f87498c52d7d69a9228034c2c549` passes exact-head build/contract validation with CiAi `59814da0...` and FSM_Execution `7706e207...` pinned. Its permanent branch-policy check is blocked by extra branches and its base remains stale.
- raWWar PR #15 candidate `3c711d5ecbe5cf1d7cd9a1e7b449e0217f12ebb8` passes the static CiAi workflow-contract/observer validation; its exact .NET 10 build/contracts run is in progress (the preceding producer candidate passed). Its base and permanent branch-policy check remain blocked by stale base/extra branches; the controlled failure fixture remains undispatched.
- Permanent Sith Policy checks fail in CiAi, ServerApp, and raWWar because extra branches remain. FSM_Execution's exact-two-branch check passes.
- Branch cleanup belongs to the repository owner. No branch was deleted or rewritten by the assistant.

## Deferred intent — rebuild from this plan, not from parallel branches

### 1. Durable rerun and dispatch requests

Implemented on the isolated CiAi candidate branch in draft PR #92 and consumed by FSM_Execution PR #50. The initial identities are unnumbered: `ciai.workflow-evidence`, `ciai.workflow-provenance`, `ciai.test-results`, and `ciai.workflow-rerun-request`. The receipt schema is also unnumbered. The request binds the canonical repository, workflow YAML path, trusted `refs/heads/development` workflow-definition ref and exact workflow SHA, isolated candidate feature ref and exact candidate SHA, source run/attempt, correlation ID, idempotency key, expiry, and a maximum of three additional attempts. The ledger is append-only, digest-verified, bounded, and idempotent.

Request intent alone does not dispatch. The host independently verifies that the trusted workflow revision is approved, that the workflow is registered for manual dispatch, and that the candidate isolated branch still resolves to the candidate SHA before each dispatch. FSM_Execution supplies the authorization gate, replay ledger, and exact run-marker observer. ServerApp's `ServerAppCiAiDispatchHost` persists the intent before calling the authorization-gated dispatcher and later reconciles only from the exact run/attempt marker artifact. raWWar's protected build workflow now accepts the exact candidate and request inputs, verifies the ref/SHA, and emits that marker. A live provider dispatch remains unexercised until the host's authorization context/observation providers and GitHub credentials are configured.

### 2. Repository enrollment and README badges

The competing `CiAiRepositoryComposition` API and its README-stamper CLI were intentionally not imported. Extend the existing `CiAiRepositoryBuilder` and manifest rather than introducing a second public composition model.

The intended feature is a deterministic, idempotent managed README region with check-only CI validation. It should support Sith and Autonomous Development status badges, derive status from evidence, and report state rather than perform repository mutations. Enrollment must be explicit per repository; no repository is enrolled merely because it is visible to GitHub.

### 3. External observer profiles

The `CiWorkflowObserverProfile` contract is present. CiAi's self-observer and the raWWar observer are implemented and validated on draft branches. The raWWar profile binds the exact candidate-ref resolution and checkout-verification step names, and the runtime observer rejects mappings that name different steps. AnyApp remains the next source-based consumer. Each profile must bind the exact workflow path, required job, artifact templates, provider metadata, candidate proof steps, and protected workflow revision. A green repository-contract badge is not trusted test evidence and does not authorize autonomous repair.

### 4. FSM_Execution and ServerApp runtime integration

The concrete artifact-transfer slice is now implemented on coordinated draft branches:

- CiAi PR #92 provides `HttpCiAiArtifactPublisher`, implementing both workflow-evidence and test-results publisher contracts. It uploads exact canonical bytes using a host-supplied credential provider and validates the server receipt before producing the unnumbered initial manifest. Both publisher paths pass the CiAi contract suite.
- FSM_Execution PR #50 provides authenticated ASP.NET Core upload/retrieval routes, a request-bound immutable storage envelope over the existing content-addressed file store, a single configured HTTPS-origin binding, a ClaimsPrincipal authenticator adapter, optional host-supplied credentials in the pinned HTTPS retrieval transport, and the unnumbered exact-run dispatch-marker reader/reconciler. Its exact-head build/evidence workflow passes.
- The trusted `CiWorkflowObserverProfile.RaWWar` binds the exact candidate resolution and checkout proof step names. The observer rejects dispatch mappings that name different steps.
- raWWar PR #15 now accepts the five CiAi dispatch inputs, resolves the isolated candidate ref to the requested SHA, checks out/verifies that exact SHA, records unnumbered `ciai.workflow-provenance`, and uploads the exact `execution.ciai-dispatch-marker` artifact used by FSM_Execution's run reconciler.
- ServerApp PR #24 now provides `ServerAppCiAiDispatchMappingFactory` and `ServerAppCiAiDispatchHost`: it creates mappings from trusted profiles, requires the separately observed protected-branch event SHA, persists intent before dispatch, requires the authorization-gated GitHub dispatcher, and reconciles only from exact run/attempt marker evidence. It also composes the artifact store, pinned transport, upload/retrieval routes, and authoritative workflow-evidence lifecycle ingress. The latest dependency-pin build/contract run is in progress.
- ServerApp's artifact hosting contract and remaining gates are documented in `docs/CIAI_ARTIFACT_HOSTING.md`.

The live service is **not yet operational**. Remaining host-owned work is a running ServerApp ASP.NET Core listener, production JWT issuer/audience/signature validation and identity/scope configuration, producer and receiver credential providers, GitHub read credentials and approved artifact redirect origins, durable task/request/lease creation and host-supplied one-shot authorization context/observation providers, storage retention/garbage collection, and the configured HeadlessAi/operation-policy/human-approval runtime. No credentials were added to source.

WebApp's `development` branch does contain an ASP.NET Core/Blazor Server host, but WebApp's documented responsibility is AnyApp for the web—an independent browser Experience host. It is not the right owner for privileged CiAi artifact/evidence endpoints; keep those in ServerApp.

The host owns execution, resource isolation, credentials, cleanup, and authorization. CiAi owns evidence validation and gate policy. HeadlessAi may assess validated evidence, but model output cannot change the verdict. Human approval remains authoritative for introducing a repair candidate and for merge, NuGet publication, release, and deployment.

### 5. Gauntlet and adversarial execution

Gauntlet remains an explicit opt-in design. Do not execute candidate-controlled code in the CI orchestration job. Production disposable-VM/strong-isolation, resource limits, replay protection, and independent qualification must exist before candidate-supplied probes are enabled.

### 6. Dependency graph and performance aggregation

The dependency-readiness and ecosystem-performance documents describe intended gates. A runtime graph evaluator, bounded fan-out, performance aggregation, and provider-specific required-check policy remain separate implementation tasks.

## Deliberate non-actions

- No NuGet package was published.
- No release or deployment was created.
- No PR was merged.
- No canonical branch was deleted or rewritten.
- No branch was deleted by the assistant.
- No controlled raWWar failure fixture has been dispatched.
- No automatic provider rerun/dispatch or candidate-code execution was authorized by a passing evidence report.
