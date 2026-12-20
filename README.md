<!-- The Singularity Workshop animated moniker -->
<p align="center"><a href="https://github.com/TrentBest"><img src="https://raw.githubusercontent.com/TrentBest/TheSingularityWorkshop.Visualize/development/docs/assets/moniker.svg" alt="The Singularity Workshop animated moniker" width="720" /></a></p>

# The Singularity Workshop CiAi

[![Sith Policy](assets/sith-policy.svg)](https://github.com/TrentBest/TheSingularityWorkshop.CiAi/actions/workflows/sith-policy.yml)

[![FSM_API badge template — unknown until consumer evidence is verified](Documentation/Branding/fsm-api-powered.svg)](docs/FSM_API_BADGE.md)

**CiAi exposes CI to AI. It is not an AI-powered CI runner.** The lowercase `i` is intentional: CiAi supplies bounded capabilities and verified facts that an LLM can use.

CiAi is the application-owned boundary between continuous-integration systems and an LLM. CI providers remain authoritative for run state and evidence. CiAi normalizes provider data into typed contracts; model output does not grant permissions or turn arbitrary text into executable commands.

## 01 — See CiAi

**[Preview the interactive CiAi experience](https://trentbest.github.io/TheSingularityWorkshop.CiAi/) (source: [index.html](index.html))** — explore the evidence-observation flow, test an illustrative fail-closed gate, and follow the links to the Workshop capabilities that support it. The published Pages experience is a synthetic, read-only walkthrough; it does not connect to live GitHub telemetry. Pull requests targeting `development` build and validate the artifact without deploying. Every successful push to `development` builds and automatically deploys the validated artifact to GitHub Pages; manual `workflow_dispatch` remains opt-in and requires `deploy=true` on `development`. The deployment workflow is read-only with respect to repository contents and does not authorize merges, NuGet publication, releases, or branch changes. See [the Pages publication contract](docs/PAGES_PUBLICATION_CONTRACT.md). `master` remains the release-aligned branch. The browser walkthrough uses clearly labeled synthetic data; it does not claim to connect to GitHub.

## 02 — See the implementation in a minute

Requires the .NET 10 SDK.

Observe a real GitHub Actions run:

```bash
dotnet run --project samples/TheSingularityWorkshop.CiAi.ObserveRun -- TrentBest/TheSingularityWorkshop.CiAi 40027841199
```

Replace the example with a run ID that exists in the target repository. Public repositories can be queried without a token; set `CIAI_GITHUB_TOKEN` only when the target requires authentication. The client performs GET only.

Observe every matching workflow run, its exact attempt, jobs, and steps for one full commit SHA, then write JSON and Markdown evidence summaries:

```bash
dotnet run --project samples/TheSingularityWorkshop.CiAi.ObserveRun -- TrentBest/TheSingularityWorkshop.CiAi <full-40-character-commit-sha> artifacts/commit-observation.json
```

Use a real 40-character SHA in place of the placeholder. The observer uses bounded pagination and writes raw run/job evidence. To evaluate a policy, configure `CIAI_REQUIRED_WORKFLOW_PATHS` as a semicolon-separated list of exact workflow paths. Missing, duplicate, non-terminal, unsuccessful, or incomplete required evidence fails closed. The report separates API discovery completeness, required-evidence completeness, terminality, and success. Without a configured required-workflow policy, `complete` is false. The report is a raw, read-only observation—not a release verdict or publication approval. Raw job start/completion timestamps are retained exactly as returned; inverted pairs set `HasTimestampOrderAnomaly` in the JSON evidence and must never be interpreted as elapsed durations. Timestamp anomalies do not rewrite the provider's separate job status or conclusion.

## 03 — Agentic development: CODE RED

**The primary product direction is CiAi-driven, turn-stepped AI development.** An LLM is the developer under test: it receives bounded task context, proposes a typed repository operation, and must earn a fresh CiAi verdict for the exact candidate commit. A green CI result is evidence, not permission to mutate a repository.

The intended responsibility split is:

- **CiAi:** compose repository-development operations over CommandAi's generic proposal model; define required CI policy; validate exact-run provenance and test diagnostics; issue the authoritative evidence verdict.
- **CommandAi:** own the generic versioned atomic command representation and codec. CiAi must consume its public types rather than copy them.
- **GrammarAi / ProtocolAi:** validate structural form and carry interoperable correlation, provenance, and idempotency. Neither grants authority.
- **HeadlessAi:** own bounded, resumable LLM/repair turns. Model output remains untrusted input.
- **Authenticated host:** authenticate and authorize each proposed operation, enforce branch/base-SHA/path/capability/budget limits, and retain human approval at the host boundary. **FSM_Execution:** execute only accepted, host-authorized work and report its lifecycle and outcome.
- **GitHub Actions:** remain the source of truth for workflow runs, exact checked-out commits, jobs, and test artifacts.
- [Authoritative responsibility boundaries](docs/RESPONSIBILITY_BOUNDARIES.md) — identity, authentication, verification, entitlement, admission, execution, evidence, and human-approval ownership.

The first proof target is the manifest-driven Minesweeper Experience: a failing exact-SHA test artifact must become a provenance-bound diagnostic report, drive a bounded repair proposal for the same task, pass independent host authorization before any isolated-branch change, and then produce a new exact-candidate green verdict. Only after that loop works should the local manifest be loaded and played as an Experience.

**Implementation status:** the repository currently has draft provenance/evidence and TRX diagnostic slices; CommandAi has a separate generic proposal contract; the authenticated-host / FSM_Execution integration has draft ingress, report-consumer, and secure-transport foundations. These are not yet a live connected pipeline. AiCi's CommandAi/1 repository-proposal builder is implemented and covered by contract tests; CommandAi is consumed from a pinned source submodule, with an isolated package-consumer smoke test. This establishes deterministic, bounded proposal composition—not authenticated execution or repository-write authority. The authenticated-host authorization seam, end-to-end producer/host/FSM_Execution consumer chain, and a genuine red → diagnostic → bounded repair → independently authorized change → exact-SHA green CODE RED loop remain integration gates. No end-to-end autonomous development loop or red → repair → green CODE RED run is claimed.

Track the coordinated acceptance path:
- [CODE RED umbrella and acceptance criteria](https://github.com/TrentBest/TheSingularityWorkshop.CiAi/issues/27)
- [AgentDevelop product path](https://github.com/TrentBest/TheSingularityWorkshop.CiAi/issues/26)
- [Provenance-bound test diagnostics](https://github.com/TrentBest/TheSingularityWorkshop.CiAi/issues/34)
- [CommandAi proposal composition through AiCi](https://github.com/TrentBest/TheSingularityWorkshop.CiAi/issues/37)
- [Experiences Minesweeper pilot](https://github.com/TrentBest/TheSingularityWorkshop.Experiences/issues/37)

## 04 — First real consumer: AnyApp

AnyApp is CiAi's first source-based consumer pilot. It keeps GitHub Actions as the authoritative build/test/publish executor and uses CiAi to observe the exact AnyApp commit, run attempt, jobs, and steps. The integration is read-only and advisory; its first real runs are still exercising the failure-evidence path.

- [AnyApp consumer walkthrough and evidence-lane map](https://github.com/TrentBest/TheSingularityWorkshop.CiAi/blob/development/docs/Samples/AnyApp.md)
- [AnyApp CiAi evidence workflow](https://github.com/TrentBest/AnyApp/blob/development/.github/workflows/ciai-evidence.yml)

## 05 — New consumer: SingularityUniversalRoleplayingSystem

SURPS is the Workshop's shared roleplaying ontology. Its root AgentOnboarding contract passes CiAi v1 at an exact commit, and a pinned read-only observer reports its Pages workflow with separate completeness, terminality, and success facts. The Pages build and deployment now both succeed. SURPS consumes CiAi's pinned reusable `deploy-pages.yml`; its site-specific build remains owned by SURPS.

- [SURPS CiAi integration and evidence](docs/Samples/SingularityUniversalRoleplayingSystem.md)
- [raWWar bidirectional producer/consumer proof](docs/Samples/raWWar.md)
- [SURPS onboarding issue](https://github.com/TrentBest/TheSingularityWorkshop.SingularityUniversalRoleplayingSystem/issues/1)
- [CiAi onboarding issue](https://github.com/TrentBest/TheSingularityWorkshop.CiAi/issues/84)

## 06 — Next consumer: ServerSC2

ServerSC2 is the next CODE RED evidence integration. ServerSC2 owns authoritative SC2 match/replay evidence; CiAi owns exact GitHub workflow/artifact provenance, test-result normalization, and the CI verdict. This integration is coordinated but not yet implemented or verified.

- [ServerSC2 evidence integration contract](docs/Samples/ServerSC2.md)
- [ServerSC2 domain implementation issue](https://github.com/TrentBest/TheSingularityWorkshop.ServerSC2/issues/1)
- [CiAi integration issue](https://github.com/TrentBest/TheSingularityWorkshop.CiAi/issues/67)
- [Shared CODE RED / HeadlessAi handoff](https://github.com/TrentBest/TheSingularityWorkshop.CiAi/issues/34)

- [Await and Gate contracts: durable dependency declarations, exact-source evidence, adjudication, and event receipts](docs/AWAIT_GATE_CONTRACTS.md)

- [CI matrix workflow domain](docs/CI_MATRIX_DOMAIN.md) — deterministic bounded expansion and cell identity contracts.

- [AiCi repository command proposal contract](docs/AI_CI_REPOSITORY_COMMANDS.md) — deterministic CommandAi/1 proposal identity and bounded repository-operation intent.

- [CI semantic stack](docs/CI_SEMANTIC_STACK.md) — typed workflow vocabulary and protocol/grammar cross-reference validation.

- [Test-result evidence v1](docs/TEST_RESULT_EVIDENCE_V1.md) — exact-run TRX provenance, required-job policy, bounded archive verification, and diagnostics.
- [Development capability evidence v1](docs/DEVELOPMENT_CAPABILITY_EVIDENCE_V1.md) — source-bound capability claims and verification.
- [Composite pipeline gates](docs/COMPOSITE_PIPELINE_GATES.md) and [dependency readiness policy](docs/DEPENDENCY_READINESS_POLICY.md) — fail-closed dependency and gate composition.

- [CODE RED implementation status and next steps](docs/CODE_RED_NEXT_STEPS.md) — verified evidence path, implemented capabilities, and deliberately deferred work.
- [Branch recovery register](docs/BRANCH_RECOVERY_REGISTER.md) — point-in-time inventory of noncanonical branches, unique work, and owner-controlled retirement gates.
- [ADP repository address book and admission](docs/ADP_REPOSITORY_ADDRESS_BOOK.md) — implemented reference contracts, tested local reservation boundary, and explicit authenticated-host/production-store gaps.

## 07 — Architecture and proof

- [Pages publication contract](docs/PAGES_PUBLICATION_CONTRACT.md) — destination-specific approval policy, failure-safe last-known-good experience, operational dashboard, and current implementation status.
- [CiAi repository experience brief](docs/CIAI_REPOSITORY_EXPERIENCE_BRIEF.md) — the CiAi-specific StoryBuilder narrative handoff, visitor journey, synthetic-data boundary, and Pages acceptance criteria.
- [Ecosystem Atlas Pages contract](docs/ECOSYSTEM_ATLAS_PAGES_CONTRACT.md) — observed territory, discovery frontier, explicit ADP membership, provenance, and safe build-terrace rules.
- [Repository composition](docs/REPOSITORY_COMPOSITION.md) — the single immutable fluent builder for badges, dependency/fallback declarations, development pipelines, optional ADP, and LLM allocation budgets.
- [Repository build graph](docs/REPOSITORY_BUILD_GRAPH.md) — the deterministic configuration-graph projection, modifier coverage, and SVG/Markdown rendering contract.
- [Repository manifest v1](docs/REPOSITORY_MANIFEST.md) — the single pre-release schema for strict JSON declarations, directed ADP relationship graphs, provider-neutral badges, and bounded ADP settings.
- [Development progress v1](docs/DEVELOPMENT_PROGRESS.md) — weighted, evidence-referenced readiness declarations with explicit unassessed states and a GUI.SVG rendering boundary.

- [Gallery](Gallery.md) — current demonstrations and evidence.
- [Cross-Cog integration](integration/CogEcosystem.ContractTests/README.md) — pinned in-process contract proof.
- GrammarAi is consumed from immutable source pin `028b1d1f707e3e0614c680d6fc4a556424e2e02a`; ProtocolAi is consumed from immutable source pin `13e86c23c8eab6a33f3f124342b54598748e8756`. CiAi owns CI vocabulary and workflow semantics, ProtocolAi owns stable category/member identity primitives, and GrammarAi validates the typed workflow/evidence graph. Structural validity remains separate from CI policy/evidence verdicts and host authorization.
- [Inter-repository model](docs/INTER_REPOSITORY_MODEL.md) — request/result workflow and integration gaps.
- [ADP cross-repository model](docs/ADP_CROSS_REPOSITORY_MODEL.md) — directed producer/consumer/Experience relationships, causal feedback, exact artifact provenance, and the raWWar ↔ SURPS acceptance graph.
- [AgentOnboarding admission v1](docs/AGENT_ONBOARDING_ADMISSION_V1.md) — exact-commit onboarding validation, deterministic outcomes, and the host-enforcement boundary.
- [Reusable repository contract workflow](.github/workflows/ciai-contracts.yml) — exact-checkout validation of canonical manifest, weighted progress, and root-level AgentOnboarding admission.
- [Release readiness](docs/RELEASE_READINESS.md) — package and authorization boundaries.
- [FSM_COS coordination notes](FSM_COSLLM.md) — read-only evidence pilot and cross-repository contract.

The visitor experience is an introduction, not a substitute for source, tests, CI runs, or the implementation status recorded by each owning repository.
