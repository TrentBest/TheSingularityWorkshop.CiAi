# CiAi Repository Experience Brief

## Current V1 implementation snapshot — 2026-12-16

Canonical branch: `development`  
Latest fully validated implementation checkpoint: [`8439a2aa6a08cc8acca130c6640b904fcbe755d7`](https://github.com/TrentBest/TheSingularityWorkshop.CiAi/commit/8439a2aa6a08cc8acca130c6640b904fcbe755d7)  
Validated implementation baseline: [`5dff82d776709388a9adffce47c8c7ef7f393de6`](https://github.com/TrentBest/TheSingularityWorkshop.CiAi/commit/5dff82d776709388a9adffce47c8c7ef7f393de6)

CiAi has one active workflow-evidence packet and delivery path. The serialized packet is explicitly `contractVersion: 1` with schema `ciai.workflow-evidence.v1`. Provider run/job observations, provenance, and host-registered required-check bindings/observations are carried together. The outbox verifies packet/binding parity, rejects duplicate JSON properties in both packet and outer JSONL wrapper, preserves exact payload bytes/digests on replay, and never restores host trust from durable data. The dispatch enqueuer requires complete evidence, trusted workflow definition, verified checkout, and a non-empty host-registered required-check set.

The parallel evidence packet, outbox, enqueuer, schema, and test suites have been removed. The observer sample and workflow gate consume `ciai.commit-observation.v1` and the V1 evidence packet. Dependency-registration delivery and the CiAi workflow grammar definition also use V1 identities. Exact-run evidence is scoped to a uniquely selected run ID/attempt; unrelated truncation in a wider run inventory does not invalidate that exact-run observation.

## ADP address-book reference implementation — 2026-12-16

Development commit [fb1f107](https://github.com/TrentBest/TheSingularityWorkshop.CiAi/commit/fb1f10767abd6f3d71999e9df29f3760b9397ed8), with documentation follow-up [8439a2a](https://github.com/TrentBest/TheSingularityWorkshop.CiAi/commit/8439a2aa6a08cc8acca130c6640b904fcbe755d7), adds typed ADP enrollment records, a deterministic repository-capacity evaluator, a trusted-verifier interface, and a durable single-host file-store reference implementation.

The exact 8439a2a development head passed:
- [CiAi Contract Verification](https://github.com/TrentBest/TheSingularityWorkshop.CiAi/actions/runs/49696267639) — restore, build, contract harness with coverage, NuGet pack, isolated local-feed package-consumer restore/build, and artifact validation all succeeded.
- [CiAi Exact Commit Evidence](https://github.com/TrentBest/TheSingularityWorkshop.CiAi/actions/runs/49696267597) — exact source run/attempt resolved and independently observed; JSON and Markdown evidence retained.
- [Sith Policy](https://github.com/TrentBest/TheSingularityWorkshop.CiAi/actions/runs/49696267579) — success.
- [Pages workflow](https://github.com/TrentBest/TheSingularityWorkshop.CiAi/actions/runs/49696267624) — static build and artifact upload succeeded; deploy job skipped.

The Pages artifact is a build result, not a public deployment. The reference store serializes local reservations with an exclusive file lock and checksummed atomic snapshot replacement. Contract tests prove the licensee-wide five/six repository boundary across ADPs, idempotency, repository-ID/name conflicts, rename/version behavior, restart persistence, verifier failure/mismatch, reactivation capacity, and in-process concurrency. They do not independently launch separate processes. The injected verifier is a deterministic test seam, not production issuer cryptography; it currently runs under the global lock and must remain bounded/local. A shared transactional multi-node store, authenticated host authorization, production issuer/revocation infrastructure, lifecycle transitions, ADP-count reservation, and audit outbox remain integration gates.
## Latest implementation and Pages artifact checkpoint — 2026-12-16

The latest fully validated implementation/documentation checkpoint remains `8439a2aa6a08cc8acca130c6640b904fcbe755d7`. Its four development-push workflows all succeeded:
- [CiAi Contract Verification](https://github.com/TrentBest/TheSingularityWorkshop.CiAi/actions/runs/49696267639) — restore, build, coverage-backed contract harness, NuGet pack, isolated local-feed package-consumer restore/build, and artifact validation succeeded.
- [CiAi Exact Commit Evidence](https://github.com/TrentBest/TheSingularityWorkshop.CiAi/actions/runs/49696267597) — exact source run/attempt resolved and independently observed; JSON and Markdown evidence retained.
- [Sith Policy](https://github.com/TrentBest/TheSingularityWorkshop.CiAi/actions/runs/49696267579) — success.
- [Pages workflow](https://github.com/TrentBest/TheSingularityWorkshop.CiAi/actions/runs/49696267624) — static build and artifact upload succeeded; deploy job skipped.

The subsequent documentation checkpoint `5f0f7090f59a43619557230c4699f1f028c7c772` passed Contract Verification ([run 49716151937](https://github.com/TrentBest/TheSingularityWorkshop.CiAi/actions/runs/49716151937)), Exact Commit Evidence ([run 49716151921](https://github.com/TrentBest/TheSingularityWorkshop.CiAi/actions/runs/49716151921)), and Pages artifact build ([run 49716151955](https://github.com/TrentBest/TheSingularityWorkshop.CiAi/actions/runs/49716151955)); its Sith run was cancelled by a subsequent push, not failed.

Pages exhibit commit `521452cd11950f4fedc4efa90d176b22562e0332` adds a synthetic ADP address-book exhibit: five licensee-wide repository slots, a sixth-repository refusal, and a rename interaction demonstrating that a stable GitHub repository identity retains its slot. The interactions are explicitly illustrative; they do not call GitHub, enroll a real repository, authorize execution, or mutate an address book. The [Pages build and artifact upload](https://github.com/TrentBest/TheSingularityWorkshop.CiAi/actions/runs/49716253915) and [Sith Policy](https://github.com/TrentBest/TheSingularityWorkshop.CiAi/actions/runs/49716254014) both succeeded on this exact commit. The `github-pages` artifact is [16961782030](https://github.com/TrentBest/TheSingularityWorkshop.CiAi/actions/runs/49716253915), 29,637 bytes, SHA-256 `6a169e48e778019c6fc59a0e7621f4b79eb91a272e79747004ac874818476319`.

The Pages workflow deliberately separates artifact construction from publication. Its deploy job runs only for a deliberate `workflow_dispatch` from `development` with `deploy=true`; the input defaults to false. Accordingly, the build and Sith checks passed but the deploy job was skipped. No public deployment is claimed or initiated.

## Previous exact-head validation — 2026-12-16

The earlier documentation head, `eca7324f38a760d60f3a63ecbe754e96af802a53`, passed all four workflows triggered by its development push:
- [CiAi Contract Verification](https://github.com/TrentBest/TheSingularityWorkshop.CiAi/actions/runs/49691533913) — success.
- [CiAi Exact Commit Evidence](https://github.com/TrentBest/TheSingularityWorkshop.CiAi/actions/runs/49691533970) — success; the job resolved the exact authoritative source run/attempt, downloaded its provenance archive, ran the pinned observer, validated exact-source evidence, and retained JSON/Markdown evidence.
- [Sith Policy](https://github.com/TrentBest/TheSingularityWorkshop.CiAi/actions/runs/49691534095) — success.
- [Pages workflow](https://github.com/TrentBest/TheSingularityWorkshop.CiAi/actions/runs/49691533909) — static site build and artifact upload succeeded; deploy job skipped.

The earlier Pages artifact is [`16950319139`](https://github.com/TrentBest/TheSingularityWorkshop.CiAi/actions/runs/49691533909), 28,150 bytes, SHA-256 `ff430dd288506e8440ef8f5a5d1035cddfbb3ccaf44cf3cef6b71a10b2f6dab1`. It is a validated build artifact, not evidence of a public deployment. No explicit publication dispatch was made.

Cog Ecosystem Integration did not run for this documentation-only push. Separately, PR #136's exact candidate `e2da8028fe9243534dc45ee1474c591e8cb3cafb` passed both vertical-contract and live-provider-evidence jobs in [run 49499461648](https://github.com/TrentBest/TheSingularityWorkshop.CiAi/actions/runs/49499461648). PR #136 remains draft and unmerged, so this is candidate validation, not integrated development evidence.

A subsequent durable-audit review identified an unresolved self-consistency gap on that PR #136 candidate: `CiAiDependencyRegistrationVerificationAudit.Validate()` verifies the embedded packet digest and top-level schema but does not parse the packet through the strict V1 evidence parser or bind its observed repository, run/attempt, workflow path, candidate SHA/ref, and observation time back to the duplicated audit fields. The strict parser also requires the host expected-check binding set when required-check observations are present; packet-supplied check names must not be treated as host authorization. Review notes are recorded on [PR #136](https://github.com/TrentBest/TheSingularityWorkshop.CiAi/pull/136#issuecomment-7793627467). Until the candidate adds adversarial packet/audit mismatch tests and preserves the reload boundary (`workflowDefinitionTrusted: false`, followed by independent host revalidation), treat its durable audit as requiring hardening despite the green exact-head workflows. No corresponding Atlas candidate changes have been adopted into `development`.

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

This is inventory acquisition, not inventory-to-graph coverage proof. `CiAiEcosystemGraphSnapshot.FromLedgers(...)` remains deliberately `Partial`; accepted source ledgers retain exact source revision/SHA and registration identity. A source-verification boundary already exists: `CiAiDependencyRegistrationSourceVerification.Verify(...)` binds a dependency snapshot to the exact successful push run, run attempt, candidate SHA/ref, complete required checks, and host-issued protected-workflow trust decision. However, `FileCiAiDependencyRegistrationLedgerStore` currently persists only the snapshot JSON, source revision, source SHA, and snapshot digest. It does not retain the verification's run attempt, evidence payload digest, workflow path/ref, observation time, or protected trust decision. That provenance is therefore transient at the durable-ledger boundary and cannot yet support an auditable post-restart inventory coverage proof. The next safe implementation step is to define and test a durable, integrity-checked verified-source envelope before building reconciliation; do not treat the current ledger store as proof of retained verification. No implemented adapter yet proves that every inventoried repository has a matching accepted, durably evidenced source record or emits the complete canonical Atlas/dashboard projection envelope. The Atlas remains a contract and design target, not a live data feed or deployed dashboard.

## Remaining boundary and authority

The pinned external GrammarAi dependency owns a separately versioned tagged-reference wire format. CiAi's own grammar definition is V1; the external codec was not rewritten from this repository's work lane and needs a separate GrammarAi-domain decision.

No package was published, no release was created, no merge was performed, no credentials were changed, no branch was deleted, and no Pages deployment was triggered.

## Owner direction and StoryBuilder readiness — 2026-12-19

CiAi's product direction is the Workshop developer nexus, not merely a CI dashboard or ADP launcher. The intended developer journey is repository → declared capabilities → compatible providers/consumers → versioned relationship → exact source/evidence → explicit ADP membership → host-authorized execution boundary. CiAi owns discovery/indexing, typed relationship admission, ADP membership and evidence semantics; domain repositories own their capability contracts and implementations; HeadlessAi supplies bounded repository observations; ProtocolAi, GrammarAi and CommandAi retain their interoperability boundaries; FSM_Execution and the authenticated host retain consequential lifecycle and authorization. Discovery, a declared relationship, or a green build never grants execution permission.

A concrete product scenario is a developer discovering FSM_Dungeons volume types, locating a separate provider for a needed monster type, and registering a versioned, attributable provider/consumer relationship. The Atlas must distinguish observed identity, declared capability, accepted relationship, verified evidence, ADP membership, and authorized execution. Unknown or inaccessible territory stays explicit. This is a product target, not a claim that the full nexus, live traversal, or Atlas UI already exists. See the owner clarification in [CiAi issue #62](https://github.com/TrentBest/TheSingularityWorkshop.CiAi/issues/62#issuecomment-7872724762).

### Current exact-head status

Development commit [a6ee49c3](https://github.com/TrentBest/TheSingularityWorkshop.CiAi/commit/a6ee49c3fa646c04318276ea7a1b017e1e788a45) passed all four push workflows: [Contract Verification #1903](https://github.com/TrentBest/TheSingularityWorkshop.CiAi/actions/runs/50525551726), [Exact Commit Evidence #480](https://github.com/TrentBest/TheSingularityWorkshop.CiAi/actions/runs/50525551757), [Sith Policy #1945](https://github.com/TrentBest/TheSingularityWorkshop.CiAi/actions/runs/50525551740), and [Pages artifact build #697](https://github.com/TrentBest/TheSingularityWorkshop.CiAi/actions/runs/50525551748). The Pages workflow built/uploaded an artifact; deployment was not run. The commit also corrects the FSM_API README badge to identify the SVG as an unverified template rather than asserting CiAi is a verified FSM_API consumer.

### Pages experience: current exhibit versus target

The current `index.html` is a self-contained, responsive, animated 2D Evidence Control Room with synthetic, locally interactive walkthroughs. It demonstrates evidence gates, bounded control-room decisions, an illustrative ADP address-book five-slot limit and rename continuity, and exact commit comparison through GitHub's public API. Synthetic actions do not enroll repositories, authorize work, or mutate the Workshop. The exhibit is not a live ADP telemetry dashboard and does not yet consume the immutable Atlas projection.

The StoryBuilder shared visitor contract calls for a 20–45 second repository-specific cinematic (threshold → reveal → source-backed demonstration → purpose/identity → invitation), then visitor-controlled exploration, with skip/replay, captions, silent comprehension, reduced motion, keyboard/touch behavior, and an honest source/evidence surface. CiAi's proposed story: a candidate change enters a visible evidence boundary; its exact source identity and required checks resolve; accepted facts assemble into a navigable Workshop map; the camera reveals that the map is not authority, and the visitor is invited to inspect relationships and provenance. The proof beat must use exact verified evidence and label any synthetic UI state.

The current exhibit is not a Workshop-native 3D runtime and its controls are not a verified FSM_UserIO semantic integration. The production target is the Workshop Renderer → Visualize pipeline with FSM_UserIO interaction semantics, using the GUI-owned graph renderer rather than a parallel CiAi layout engine. No Three.js adapter is acceptable. The 3D path, real Atlas adapter/feed, visitor route, and browser/device accessibility acceptance remain unimplemented or unverified. StoryBuilder owns canonical destination/scene/beat identities and visitor continuity; CiAi owns the technical model, data, evidence, and state claims. StoryBuilder readiness therefore remains partial and the canonical route remains unset until integration, validation, and owner-authorized deployment/public-route observation are complete.

### Atlas candidate gate — not yet adoptable

Draft PRs [#131](https://github.com/TrentBest/TheSingularityWorkshop.CiAi/pull/131), [#133](https://github.com/TrentBest/TheSingularityWorkshop.CiAi/pull/133), [#135](https://github.com/TrentBest/TheSingularityWorkshop.CiAi/pull/135), and [#136](https://github.com/TrentBest/TheSingularityWorkshop.CiAi/pull/136) remain unmerged candidates. Their intended sequence is durable source-verification audit → installation-inventory reconciliation → immutable source manifest/envelope → freshness/diagnostics. The latest recorded #136 head passed Contract Verification, ADP First Live Loop, Cog Ecosystem Integration, and Pages artifact validation; the PR remains draft. Critically, the durable audit parser consistency review remains unresolved: its embedded evidence packet must be structurally validated and bound back to the duplicated audit facts without treating packet-supplied required-check keys as host authorization. Reload must never restore protected-workflow trust. Do not treat green candidate workflows as resolving that review gap or as evidence that the candidate is integrated.

The next safe Atlas engineering gate is to close that audit self-consistency gap with adversarial mismatch tests, preserve independent host revalidation, then refresh exact-head validation and review coverage before considering adoption. Until then, do not publish the candidate as a live Atlas feed or claim complete inventory coverage in Pages.


## Workshop capability nexus checkpoint — 2026-12-20

This section supersedes earlier status statements above where they describe the Pages deployment or PR #136 parser gap; those statements remain as historical checkpoints.

### Live development Pages publication

The current development publication workflow is configured to deploy after a successful build on pushes to `development`. The exact development checkpoint `fc32faab2b4667459c371f5b887350e3d1f5466f` was deployed successfully by [Pages run #699](https://github.com/TrentBest/TheSingularityWorkshop.CiAi/actions/runs/50571164133), including a successful deploy job and reported public URL: https://trentbest.github.io/TheSingularityWorkshop.CiAi/

This confirms publication of the current exhibit, **not** adoption of the unmerged Atlas candidate chain. The exhibit remains a synthetic 2D Evidence Control Room until a real, validated Atlas adapter and Workshop-native presentation path are integrated.

### Manifest and capability discovery are now explicit Atlas concerns

The Workshop's next discovery surface must connect repository identity to declared capabilities and manifest relationships, not merely display a repository dependency tree. This direction is grounded in existing sibling work:

- [AnyApp #70](https://github.com/TrentBest/AnyApp/issues/70) owns manifest-first native arrival, manifest validation, host compatibility, capability consent, and launch.
- [AnyApp #62](https://github.com/TrentBest/AnyApp/issues/62) already separates bounded content discovery from Experience/MicroBundle capability discovery. Those query families remain distinct.
- [AnyApp #7](https://github.com/TrentBest/AnyApp/issues/7) assigns immutable MicroBundle artifact delivery/materialization inputs to the repository boundary; [FSM_COS #51](https://github.com/TrentBest/TheSingularityWorkshop.FSM_COS/issues/51) covers immutable dependency pins and composition closure.
- CiAi [#102](https://github.com/TrentBest/TheSingularityWorkshop.CiAi/issues/102) owns federated dependency-registration observations; [#134](https://github.com/TrentBest/TheSingularityWorkshop.CiAi/issues/134) and PRs [#133](https://github.com/TrentBest/TheSingularityWorkshop.CiAi/pull/133)/[#135](https://github.com/TrentBest/TheSingularityWorkshop.CiAi/pull/135) define the inventory-backed Atlas publication sequence.

The intended Atlas model has two related but distinct projections:

1. **Repository graph:** exact-source repository identities, declared dependencies, typed directed edges, explicit ADP membership, and evidence/freshness.
2. **Capability/manifest graph:** source-owned capability declarations, Experience manifest requirements, immutable MicroBundle references, provider/consumer relationships, and explicit host/schema compatibility declarations.

Every declaration must bind to its owning repository, exact source commit, stable declaration or manifest identity, contract/schema version, and observation time. A target-side registration is a derived observation, not a second authoritative declaration. The graph must distinguish observed identity, declared capability, accepted relationship, verified artifact/source evidence, host compatibility, ADP membership, and host authorization. None implies the next.

AnyApp, WebApp, MyVR, ServerApp, and ConsoleApp are target host surfaces in the owner's Workshop direction. Their compatibility with a given manifest or capability must be declared and source-verified; it must not be inferred from the host name or from another host's support. CiAi indexes and explains these facts. The domain repositories own capabilities and manifests; FSM_COS owns composition; the host owns authorization, consent, activation, and execution boundaries.

This extension is an architecture handoff, not an implementation claim. The current Pages exhibit does not yet consume a live capability/manifest graph. Coordination was recorded in [CiAi #62 comment](https://github.com/TrentBest/TheSingularityWorkshop.CiAi/issues/62#issuecomment-7882289599) and [AnyApp #70 comment](https://github.com/TrentBest/AnyApp/issues/70#issuecomment-7882289960).

### Durable audit PR #136 — latest candidate correction

Draft [PR #136](https://github.com/TrentBest/TheSingularityWorkshop.CiAi/pull/136) now contains the strict embedded V1 evidence-packet parse and audit-to-packet/provenance/observed-run consistency checks described in its [2026-12-20 update](https://github.com/TrentBest/TheSingularityWorkshop.CiAi/pull/136#issuecomment-7880451983). The latest feature head is `cb08960005024b8279f28324a02d6a7d84c54531`; Sith Policy passed on that exact head ([run #50580741193](https://github.com/TrentBest/TheSingularityWorkshop.CiAi/actions/runs/50580741193)). Contract Verification has **not** run on that SHA. The earlier green exact-head Contract Verification on `e2da8028...` predates this parser correction and is not evidence for the current head. Keep the PR draft until the existing `workflow_dispatch` route on trusted `development` runs Contract Verification against the exact `target_sha` and succeeds.

### Integration and publication truth

- The manifest/capability Atlas is a proposed extension to the current Atlas candidate sequence, not yet a live feed.
- The current Pages deployment is verified for the existing exhibit only.
- No merge, NuGet publication, release, credential change, or branch deletion has occurred as part of this checkpoint.
- Preserve the two-branch Sith policy for long-lived branches; reconcile candidate branches through review/adoption decisions rather than silently deleting them.
