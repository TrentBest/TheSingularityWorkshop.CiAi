# Atlas Capability and Manifest Source Map

**Checkpoint:** 2026-12-20  
**Purpose:** record source-backed boundaries for the first Atlas capability/manifest projection. This is an engineering inventory, not a claim that Atlas currently consumes these sources live.

## Design rule

CiAi indexes and explains declarations owned by domain and host repositories. It does not replace their schemas, compose runtime assemblies, materialize executable code, or authorize activation.

Keep these facts distinct:

1. repository identity observed at an exact source commit;
2. authored Experience definition and its maturity;
3. publishable Experience manifest validated against its owning schema;
4. domain-owned capability/provider declaration and version;
5. immutable artifact identity and verified bytes/provenance;
6. host-specific admission and compatibility evidence;
7. FSM_COS composition and FSM_Execution lifecycle evidence;
8. explicit host authorization.

A requirement is not a provider. A proposed key is not a canonical identity. A browser build is not evidence of five-host compatibility. Discovery and relationship registration do not grant trust or execution authority.

## Source checkpoints

The following are the `development` branch heads observed during reconnaissance on 2026-12-20. Each row is a point-in-time observation; Atlas must refresh it rather than treating this table as a live feed.

| Repository | Observed source SHA | Relevant boundary |
|---|---|---|
| Experiences | `4a6c46c9d37e72c1a2aae742a21342b20b9454a0` | Experience definitions, identity, capability requirements, manifest schema |
| WebApp | `8ed764ca1e6c77f443722c8b4fa37fe903ac1523` | Browser host and presentation |
| MyVR | `2b43c63b7ddc713456cd2e657e7ac23fbba1d63d` | VR device/session host; optional Experiences schema-v1 source path |
| ServerApp | `cdb2b3339caa0b1539fe598b366a568f72dafe13` | Governed server-role provisioning and lifecycle |
| FSM_API.ConsoleApp | `58d92d60721ce3c8de169e7273f33299744284da` | Console host and compiled executor catalog |
| MicroBundleDomain | `fdd45a1ba460b246b673c18d43534aa5aa4dabb3` | MicroBundle descriptors, dependencies, provider/contract identity |
| MicroBundleRepository | `50b5a7ec4ff4514c6be64989cb595fb5703c3047` | Immutable artifact delivery and integrity |
| FSM_COS | `757ca482264f34a9126eef7dabf07a6ae5c0b8c8` | Dependency closure and RuntimeAssembly composition |
| AnyApp | `de6c695a564ae0fb4adbd172f11cc40d816234ce` | Desktop host manifest/admission work; revalidate exact head before implementation |

## Experience source observations

The Experiences directory describes itself as an authored discovery contract, not a running WebApp or deployment claim.

- `experiences/EXPERIENCE_DIRECTORY.md` distinguishes Experience identity/intent from domain behavior and StoryBuilder narrative ownership.
- `experiences/ConstructorBots/EXPERIENCE.md` is explicitly preforge: proposed key `constructorbots`, no allocated numeric Experience ID, no immutable artifact root. Its capability IDs are candidate semantic requirements, not provider registrations. It reports a real browser Pages/WebAssembly Worksite proof but explicitly says that this is not the manifest-loaded five-host runtime.
- `experiences/SingularityBunnies/EXPERIENCE.md` is also preforge: proposed key `singularity-bunnies`, no allocated numeric ID, and no immutable artifact root. Its capability IDs are requirements, not provider registrations.

Do not manufacture conforming manifests for these definitions. The checked-in Experience Manifest v1 schema and Contracts parser are the publication gate. A future projection should preserve the authored definition even when publication identity is not yet available, while clearly marking the manifest as absent/unpublishable.

## Host admission matrix

| Host | Source-backed observation | Atlas interpretation |
|---|---|---|
| WebApp | README says Experiences owns identity/manifests, MicroBundleRepository owns immutable artifact retrieval/integrity, FSM_COS composes, and the canonical RuntimeAssembly-to-execution integration is not yet established. Pages is a static architecture portal, not the live ASP.NET host or a running Experience. | Host role declared. Experience execution admission remains unverified. |
| MyVR | README describes optional `WorkshopUseRepositorySources=true` consuming the authoritative Experiences schema-v1 parser and snapshotting artifact roots/capability ranges, with CI checking against Experiences `development`. It explicitly does not retrieve bytes, compose RuntimeAssembly, or execute. RuntimeAssembly → FSM_Execution handoff is not yet proven in MyVR source. | Manifest consumption is source-backed for the optional build path. Artifact materialization, composition, execution, and rendered VR Experience remain unverified. |
| ServerApp | README describes bounded server-role manifest provisioning, in-memory placement, Execution → FSM_COS → role-adapter composition, and host-owned admission/drain/lifecycle. Its current CiAi evidence-ledger checkpoint says the executable host has not yet registered the observer/composer/ledger or connected accepted evidence to human approval and FSM_Execution transition. | Server-role admission is a distinct contract. Experience compatibility must remain unverified until a typed adapter and tests prove it. |
| ConsoleApp | README describes an in-process executor catalog compiled into the application; the concrete `operator-light` executor is registered locally. External plugin loading is not implemented. ConsoleApp is not a workflow scheduler or background-service supervisor. | Executor registration is not Experience manifest admission. Keep compatibility unverified. |
| AnyApp | Existing portable Experience manifest and artifact-root work is tracked in AnyApp #70; portable manifest and host boundaries must be rechecked at the exact current source revision before implementing the projection. | Reuse the existing source-owned manifest/admission contract; do not duplicate it in CiAi. |

## Ownership and joins

- **Experiences** owns Experience identity, authored definitions, manifest contract, visitor intent, and manifestation-neutral requirements.
- **Domain repositories** own authoritative behavior and provider contracts. A proposed capability requirement does not establish a provider.
- **MicroBundleDomain** owns descriptor/dependency/provider contract semantics.
- **MicroBundleRepository** owns immutable artifact delivery and integrity verification.
- **FSM_COS** owns dependency closure, validation, ordering, and RuntimeAssembly composition.
- **Hosts** own environment-specific admission, compatibility, consent, materialization, and activation boundaries.
- **FSM_Execution** owns shared execution lifecycle through its supported contracts.
- **CiAi** owns the cross-repository index, typed relationship semantics, provenance, freshness, diagnostics, and safe projection.
- **StoryBuilder** owns narrative canon and visitor continuity.
- **GUI / Renderer / Visualize** own graph presentation and scene realization.

The Atlas graph should retain two related but distinct projections: repository/dependency relationships and capability/manifest relationships. A source-backed relationship edge should carry owner repository, exact source commit, stable declaration/manifest identity, schema or contract version, observation time, and evidence reference. Missing declarations stay unknown; they are not inferred from repository names, project references, or build success.

## First implementation slice

1. Read the exact Experiences schema and Contracts parser API, then inspect the MyVR optional source-path invocation and tests.
2. Revalidate AnyApp's current `development` head and inspect its portable manifest/admission path.
3. Inventory actual domain-owned provider declarations separately from Experience-side requirements.
4. Define a renderer-neutral CiAi projection input over validated observations, with deterministic diagnostics and per-source freshness.
5. Add host compatibility only from host-owned typed declarations and exact tests. Keep all five hosts independent.
6. Publish only a safe allowlist to Atlas. Do not expose secrets, arbitrary file contents, executable payloads, or untrusted model-generated declarations.
7. Connect a live Pages adapter only after the source adapter and provenance/freshness checks are real. Until then, the deployed exhibit remains synthetic/read-only.

## Related work

- [CiAi #102 — federated dependency registration](https://github.com/TrentBest/TheSingularityWorkshop.CiAi/issues/102)
- [CiAi #134 — inventory-backed Atlas publication](https://github.com/TrentBest/TheSingularityWorkshop.CiAi/issues/134)
- [CiAi #135 — immutable Atlas source envelope](https://github.com/TrentBest/TheSingularityWorkshop.CiAi/issues/135)
- [CiAi #136 — deterministic diagnostics and per-source freshness](https://github.com/TrentBest/TheSingularityWorkshop.CiAi/issues/136)
- [CiAi #140 — source-backed capability and manifest index](https://github.com/TrentBest/TheSingularityWorkshop.CiAi/issues/140)
- [AnyApp #70 — manifest-first host boundary](https://github.com/TrentBest/AnyApp/issues/70)
- [FSM_COS #51 — dependency closure and RuntimeAssembly composition](https://github.com/TrentBest/TheSingularityWorkshop.FSM_COS/issues/51)

## Explicit non-claims

This document does not claim a live Atlas source adapter, complete five-host manifest runtime, Experience compatibility for every host, artifact materialization, runtime execution, or authorization. It records source observations so those capabilities can be implemented and verified without collapsing ownership boundaries.
