# CiAi repository experience brief

**Owner:** CiAi (domain truth, evidence, policy, and repository-owned demonstration)
**Narrative coordination:** StoryBuilder (shared visitor grammar and Workshop continuity)
**Pages source:** `index.html` on `development`
**Public destination:** https://trentbest.github.io/TheSingularityWorkshop.CiAi/
**Status:** deployed experience is a synthetic, read-only walkthrough; it is not a live CI dashboard or connected agent host.

This brief applies StoryBuilder's [Cinematic Pages Experience Contract](https://github.com/TrentBest/StoryBuilder/blob/development/docs/CINEMATIC_PAGES_EXPERIENCE_CONTRACT.md) to CiAi. StoryBuilder owns narrative continuity and shared visitor grammar. CiAi owns all domain claims, evidence semantics, and the implementation of its own Pages surface.

## Identity and promise

CiAi exposes continuous-integration facts and bounded development capabilities to AI. It is not an AI-powered CI runner. CI providers remain authoritative for workflow execution and provider facts; CiAi observes, normalizes, correlates, and evaluates evidence under explicit policy. An LLM may propose work, but model output and a green CI result do not grant repository authority.

The visitor should leave understanding that trustworthy autonomous development requires more than a green check: exact source identity, provider-authenticated evidence, explicit policy, scoped host authorization, durable execution lifecycle, and human approval at consequential boundaries.

## Visitor journey

| Beat | Visitor sees | Domain truth / evidence class |
|---|---|---|
| Arrival | CiAi identity and the animated Workshop moniker | Brand presentation; not runtime telemetry |
| Purpose | The evidence-observation flow and the distinction between CI facts and AI proposals | Implemented architecture, explained through a static authored projection |
| Demonstration | A guided fail-closed gate and evidence flow | Synthetic teaching fixture; never a live GitHub run |
| Composition | CiAi's relationships to CommandAi, GrammarAi, ProtocolAi, HeadlessAi, the authenticated host, and FSM_Execution | Responsibility map; each integration claim must be checked against its owning source and exact evidence |
| Invitation | Inspect the observer sample, contracts, workflows, and technical documentation | Source-backed links to the actual implementation |

The current experience is a guided, responsive control-room walkthrough rather than a first-person game. Do not add FPS/RPG movement merely for uniformity: the most truthful interaction for CiAi is inspection of evidence, policy decisions, provenance, and ownership boundaries.

## Technical truth and public evidence

The current Pages artifact is assembled from the repository-owned `index.html`. Its demonstration data is synthetic and read-only. It does not connect to GitHub telemetry, invoke an LLM, authenticate a user, dispatch a workflow, authorize a repository operation, or synchronize a session with a host.

The page and documentation must preserve these distinctions:

- **Implemented:** a source-backed contract or code path exists in the identified repository revision.
- **Verified:** an exact commit and named workflow/test provide successful evidence for the specific claim.
- **Synthetic / illustrative:** authored fixtures or diagrams explain behavior but do not execute the production path.
- **Planned / unverified:** host integration, provider configuration, credentials, persistence, or end-to-end behavior remains incomplete.

A successful Pages artifact build proves only that the static artifact was assembled and validated. A deployment is a separate, explicit owner action. The repository's `pages.yml` intentionally permits publication only through `workflow_dispatch` with `deploy=true` from `development`; push and pull-request events build/validate but do not publish.

The first viewport should continue to make CiAi's purpose immediately legible. Build/test/Pages status must link to exact provider workflows where available and must never be inferred from decorative animation, cached fixtures, or the existence of a Pages artifact.

## Ownership boundaries

- **CiAi:** CI vocabulary, provider observation normalization, exact-run/attempt provenance, evidence completeness, policy evaluation, ADP relationship and orchestration contracts, and bounded work context.
- **GitHub Actions / CI provider:** authoritative workflow execution, run state, jobs, steps, and provider artifacts.
- **Authenticated host:** identity, authentication, authorization, scoped capabilities, credential handling, budgets, and human approval.
- **FSM_Execution:** accepted task execution and durable lifecycle; it does not authenticate callers or grant repository authority.
- **CommandAi:** generic versioned atomic command representation and codec.
- **GrammarAi / ProtocolAi:** structural validation and interoperable identity/correlation primitives; neither grants authority.
- **HeadlessAi:** bounded LLM invocation and resumable repair turns.
- **StoryBuilder:** shared narrative grammar, continuity, visitor handoff, and ecosystem destination coordination; it does not own CiAi's technical claims or implementation.
- **GUI / Renderer / Visualize:** reusable presentation, rendering, and visualization capabilities only where an actual supported integration is implemented and verified.

A repository link, shared visual, or documented relationship is not proof of a runtime integration.

## StoryBuilder coordination

Track the shared experience work in [StoryBuilder issue #26](https://github.com/TrentBest/StoryBuilder/issues/26). CiAi contributes a distinctive evidence-control-room experience: exact source and run identity, provenance inspection, fail-closed policy, and clear separation between observation, proposal, authorization, and execution.

The StoryBuilder roster should identify CiAi as the Workshop's evidence/governance instrument, not as a generic CI status badge or a live autonomous agent. The shared visitor journey should link visitors from the synthetic demonstration into the actual source workflows, observer sample, contract documentation, and relevant owning repositories.

**Consumer alignment is verified on the current StoryBuilder development source.** StoryBuilder's `.ciai/repository.json` declares `ciai.repository.v1`. Its `.github/workflows/pages.yml` calls CiAi's reusable `ciai-contracts.yml` pinned to immutable commit `99a28915ce1c9c959f4477e25d0fee9c442bbee7` and passes the same SHA as `ciai-ref`; the Pages artifact build asserts `ciai.repository.v1`. The pinned CiAi validator documentation also specifies the single pre-release v1 manifest. The earlier report of a StoryBuilder v2 manifest and historical-validator mismatch was stale and is withdrawn; no schema migration is required for this consumer based on the current source. Preserve StoryBuilder's six directed relationship declarations and `adp: null`. The current consumer-head validation runs are [StoryBuilder dotnet #2254](https://github.com/TrentBest/StoryBuilder/actions/runs/49181577422), [Pages #989](https://github.com/TrentBest/StoryBuilder/actions/runs/49181577427), and [Sith Policy #1509](https://github.com/TrentBest/StoryBuilder/actions/runs/49181577181); these were queued when this snapshot was written and must not be represented as passed. The handoff correction is recorded on [StoryBuilder issue #26](https://github.com/TrentBest/StoryBuilder/issues/26) and CiAi [issue #128](https://github.com/TrentBest/TheSingularityWorkshop.CiAi/issues/128).

## Acceptance checklist

- [x] The landing page explains what CiAi is and what it deliberately is not.
- [x] Synthetic teaching data is distinguished from live provider telemetry.
- [x] The page links to source, contracts, workflows, and implementation boundaries.
- [x] The Pages workflow separates artifact validation from owner-controlled deployment.
- [ ] Browser and accessibility review of the current visitor journey is recorded at an exact source revision.
- [ ] Every status indicator shown as current is backed by an exact provider run/attempt or explicitly labelled as a fixture.
- [x] StoryBuilder has added the existing `ciai` destination as the evidence/governance control room; its roster evidence snapshot should be refreshed as new exact-head artifacts are accepted.
- [ ] Any future live dashboard is backed by a safe, provenance-bound projection; Pages never receives credentials or performs consequential actions.

## Current verification snapshot

This brief's current verification snapshot is CiAi `development` source [`47be96c7b7f1f578b36f58a2e8359a4dfabf3a08`](https://github.com/TrentBest/TheSingularityWorkshop.CiAi/commit/47be96c7b7f1f578b36f58a2e8359a4dfabf3a08) (2026-12-14). All five exact-head workflows completed successfully:

- [Contract Verification #1768](https://github.com/TrentBest/TheSingularityWorkshop.CiAi/actions/runs/49183653813) — build, contract checks, coverage, package validation, and isolated external-consumer verification passed.
- [Exact Commit Evidence #408](https://github.com/TrentBest/TheSingularityWorkshop.CiAi/actions/runs/49183653789) — exact source/run/attempt provenance observation passed.
- [Sith Policy #1780](https://github.com/TrentBest/TheSingularityWorkshop.CiAi/actions/runs/49183653938) — permanent branch policy passed.
- [Pages artifact build #561](https://github.com/TrentBest/TheSingularityWorkshop.CiAi/actions/runs/49183653790) — build succeeded and uploaded [artifact 16705471586](https://github.com/TrentBest/TheSingularityWorkshop.CiAi/actions/runs/49183653790/artifacts/16705471586) (28,150 bytes; SHA-256 `6bcec35c3a0fd8d6999f500797050d9f700249ef57ab3b1733c13ef952b29bb5`).
- [Cog Ecosystem Integration #1146](https://github.com/TrentBest/TheSingularityWorkshop.CiAi/actions/runs/49183653795) — vertical contract and retrieved live-provider evidence verification passed.

The Pages workflow's `build` job succeeded and uploaded the artifact; its `deploy` job was skipped. This is validated artifact evidence, not a new public deployment. Publication remains an explicit `workflow_dispatch` with `deploy=true` from `development`. The public route therefore remains the previously published revision until an owner-authorized deployment is performed and independently verified.
