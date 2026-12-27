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

The following are `development` branch heads observed during reconnaissance on 2026-12-20. Each row is a point-in-time observation; Atlas must refresh it rather than treating this table as a live feed.

| Repository | Observed source SHA | Relevant boundary |
|---|---|---|
| Experiences | `545cc3b4d59753e5be788362f1dddf94e29f2809` | Experience definitions, identity, schema-v1 manifest and Contracts parser |
| WebApp | `8ed764ca1e6c77f443722c8b4fa37fe903ac1523` | Browser host and presentation |
| MyVR | `2b43c63b7ddc713456cd2e657e7ac23fbba1d63d` | VR device/session host; optional Experiences schema-v1 source path |
| ServerApp | `cdb2b3339caa0b1539fe598b366a568f72dafe13` | Governed server-role provisioning and lifecycle |
| FSM_API.ConsoleApp | `58d92d60721ce3c8de169e7273f33299744284da` | Console host and compiled executor catalog |
| MicroBundleDomain | `fdd45a1ba460b246b673c18d43534aa5aa4dabb3` | MicroBundle descriptors, dependencies, provider/contract identity |
| MicroBundleRepository | `50b5a7ec4ff4514c6be64989cb595fb5703c3047` | Immutable artifact delivery and integrity |
| FSM_COS | `757ca482264f34a9126eef7dabf07a6ae5c0b8c8` | Dependency closure and RuntimeAssembly composition |
| AnyApp | `57e9d8363df7c5585a3a2775fe4b99fcee11360d` | Desktop host's portable manifest/admission path |

## Experience source observations

The Experiences directory describes itself as an authored discovery contract, not a running WebApp or deployment claim.

- `experiences/EXPERIENCE_DIRECTORY.md` distinguishes Experience identity/intent from domain behavior and StoryBuilder narrative ownership.
- `experiences/ConstructorBots/EXPERIENCE.md` is explicitly preforge: proposed key `constructorbots`, no allocated numeric Experience ID, no immutable artifact root. Its capability IDs are candidate semantic requirements, not provider registrations. It reports a real browser Pages/WebAssembly Worksite proof but explicitly says that this is not the manifest-loaded five-host runtime.
- `experiences/SingularityBunnies/EXPERIENCE.md` is also preforge: proposed key `singularity-bunnies`, no allocated numeric ID, and no immutable artifact root. Its capability IDs are requirements, not provider registrations.

The checked-in [Experience Manifest v1 schema](https://github.com/TrentBest/TheSingularityWorkshop.Experiences/blob/development/docs/contracts/experience-manifest.schema.json) requires schemaVersion, non-zero ExperienceId, ExperienceKey, version, title, at least one immutable artifact root (bundle ontology, exact version, SHA-256), and semantic capability requirements with contract-version intervals. The authoritative `ExperienceManifest.Parse` rejects unknown JSON properties and validates identity, roots, and requirements. `ExperienceManifestResolver.Resolve` selects unambiguous providers and resolves the complete artifact dependency closure, but explicitly performs no I/O, executable loading, or host selection.

Do not manufacture conforming manifests for preforge definitions. Preserve the authored definition in the index while marking manifest publication identity absent/unpublishable.

## Host admission matrix

| Host | Source-backed observation | Atlas interpretation |
|---|---|---|
| WebApp | README says Experiences owns identity/manifests, MicroBundleRepository owns immutable artifact retrieval/integrity, FSM_COS composes, and the canonical RuntimeAssembly-to-execution integration is not yet established. Pages is a static architecture portal, not the live ASP.NET host or a running Experience. | Host role declared. Experience execution admission remains unverified. |
| MyVR | Under `WORKSHOP_REPOSITORY_SOURCES`, `ExperienceManifestSnapshotParser.Parse` delegates to the authoritative Experiences schema-v1 parser and snapshots identity, all artifact roots, and capability requirements. Tests cover root preservation, unsupported schema, and invalid SHA. The optional source path is CI-checked against Experiences `development`. | Real metadata-consumption adapter. It does not retrieve artifact bytes, compose RuntimeAssembly, or execute. RuntimeAssembly → FSM_Execution handoff is not yet proven in MyVR source. |
| ServerApp | README describes bounded server-role manifest provisioning, in-memory placement, Execution → FSM_COS → role-adapter composition, and host-owned admission/drain/lifecycle. Its current CiAi evidence-ledger checkpoint says the executable host has not yet registered the observer/composer/ledger or connected accepted evidence to human approval and FSM_Execution transition. | Server-role admission is a distinct contract. Experience compatibility must remain unverified until a typed adapter and tests prove it. |
| ConsoleApp | README describes an in-process executor catalog compiled into the application; the concrete `operator-light` executor is registered locally. External plugin loading is not implemented. ConsoleApp is not a workflow scheduler or background-service supervisor. | Executor registration is not Experience manifest admission. Keep compatibility unverified. |
| AnyApp | Current `PortableExperienceManifest` validates a host-owned schema-v1 document containing ExperienceId/version, RuntimeId, content-pinned portable MicroBundle roots, and optional configuration snapshots. Its tests cover deterministic round-trip, pinning, unknown properties/schema versions, and duplicate roots. | Existing AnyApp contract is not the same wire document as Experiences schema-v1. Reuse its host-owned admission path; do not duplicate it in CiAi or silently equate schemas. |

## Manifest correspondence: an explicit non-lossy join

The current source contracts expose an important integration seam:

- Experiences schema-v1 carries ExperienceId, ExperienceKey, Experience version/title, artifact roots, and semantic capability requirement ranges.
- MyVR's optional source adapter parses that exact contract through the authoritative Experiences Contracts parser and snapshots its metadata without changing its meaning.
- AnyApp's portable host manifest carries ExperienceId/version, RuntimeId, content-pinned portable roots, and optional configuration snapshots. It does not carry ExperienceKey/title or semantic requirement ranges, and it adds host/runtime configuration data.

Therefore, **the two manifest documents are not interchangeable**. A shared ExperienceId or similar root name is not proof of equivalence. CiAi should represent both documents independently and add a correspondence edge only when an explicit, source-backed mapping proves identity and every mapped field. The edge needs an evidence status (unmatched, candidate, verified), source repository/commit/path, schema version, and observation time. Missing or unmapped fields must remain visible rather than being dropped.

The first safe cross-repository slice is a typed, loss-aware correspondence record in CiAi's index/projection—not a new host loader. Preserve Experiences artifact roots and requirement ranges; preserve AnyApp runtime identity and configuration snapshots; never infer provider selection, artifact retrieval, host compatibility, or execution authority from the correspondence itself.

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

## Provider declaration versus provider implementation

The MicroBundleDomain contract inspection adds a second important distinction to the Atlas model:

- `MicroBundleDescriptor.Providers` declares provider identifiers as metadata. A declaration does not locate a loaded object, establish a CLR interface, prove semantic compatibility, or invoke a capability.
- The development-only typed preparation seam adds exact `MicroBundleProviderReference` identity (owner bundle ID/version, provider ID, provider contract version), plus optional consumer-scoped lookup. The host derives the requester from the actual materialized descriptor and applies its own consumer-to-provider grant policy.
- MicroBundleDomain explicitly does not own a provider registry, provider implementation, semantic adapter, grant policy, or invocation policy. A successful typed lookup is not proof of semantic compatibility or invocation-time authorization.

Source contracts inspected on MicroBundleDomain `development`:

- [Provider Resolution Contract](https://github.com/TrentBest/TheSingularityWorkshop.MicroBundleDomain/blob/development/docs/PROVIDER_RESOLUTION_CONTRACT.md) states the declaration/lookup/compatibility/invocation separation and the minimum executable proof expected from a composition host.
- [Typed Provider Contracts and Preparation](https://github.com/TrentBest/TheSingularityWorkshop.MicroBundleDomain/blob/development/docs/PROVIDER_PREPARATION.md) records the exact provider identity, consumer-scoped requester derivation, fail-closed grant behavior, and preparation lifecycle. It also states these additive contracts are present in development source and not in published NuGet 1.0.1.

Atlas must therefore model at least three separate facts: (1) a provider identifier declared by a bundle descriptor, (2) a host/adapter registration that can resolve that exact declaration to a typed implementation, and (3) verified domain semantics and authorization evidence. The first must never be rendered as either of the latter two. An unversioned legacy declaration remains discoverable metadata but is not eligible for exact version-pinned typed resolution.

A concrete host-side example was inspected in AnyApp `development`: [ForgeMicroBundle.cs](https://github.com/TrentBest/AnyApp/blob/development/ForgeMicroBundle.cs) declares `ProviderId = "workshop-forge"` and constructs its descriptor with `new MicroBundleProvider(ProviderId)`. This is a real bundle-owned provider-ID declaration, but it uses the legacy unversioned constructor. It is therefore visible declaration metadata, not an exact version-pinned provider reference, typed host registration, or semantic compatibility proof. The source file's observed blob SHA is `5714f50cbce46988a46af21aa8fccb151d86ddb5`; the source-map AnyApp checkpoint remains the previously observed `development` commit `57e9d8363df7c5585a3a2775fe4b99fcee11360d`.

This checkpoint does not establish a complete ecosystem-wide provider inventory. It establishes the authoritative contract boundary that any such inventory must preserve. Next reconnaissance must inspect concrete domain bundle descriptors and host resolver registrations at exact source commits, then record each as declared, registered, semantically verified, or unknown with independent evidence.

## First implementation slice

1. Inventory actual domain-owned provider declarations separately from Experience-side requirements.
2. Define a renderer-neutral CiAi projection input over validated observations, with deterministic diagnostics and per-source freshness.
3. Add host compatibility only from host-owned typed declarations and exact tests. Keep all five hosts independent.
4. Publish only a safe allowlist to Atlas. Do not expose secrets, arbitrary file contents, executable payloads, or untrusted model-generated declarations.
5. Connect a live Pages adapter only after the source adapter and provenance/freshness checks are real. Until then, the deployed exhibit remains synthetic/read-only.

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


## CiAi correspondence contract — first executable slice

CiAi now contains `CiAiManifestCorrespondenceObservation` and `CiAiManifestFieldMapping` as a typed, loss-aware index contract. It records the two source repositories and schema identities independently, exact source commit/path/blob provenance for each side, both source Experience IDs and versions separately, AnyApp's RuntimeId, observation time, and field-by-field mapping dispositions tagged with their owning source contract.

The initial candidate mapping keeps only the independently declared `experienceId` and `version` fields as candidate correspondences; it does not collapse the values from the two source documents. The record can represent mismatched IDs and versions as `unmatched`. It explicitly retains the currently unmapped Experiences fields `experienceKey`, `title`, `artifacts`, and `requirements`, and the AnyApp fields `runtimeId`, `roots`, and `configurations`. No unmapped field is silently discarded. A `verified` disposition requires equal source identity values, every declared field mapping to be verified, and explicit bounded verification evidence; the model does not provide a promotion operation or grant host authority.

Source checkpoints used to define the contract:
- Experiences schema-v1: repository head `545cc3b4d59753e5be788362f1dddf94e29f2809`, schema path `docs/contracts/experience-manifest.schema.json`, blob `e9f7f1132a22142e72df7aeb70ed8b90d2cac3c9`.
- AnyApp portable manifest: repository head `57e9d8363df7c5585a3a2775fe4b99fcee11360d`, path `PortableExperienceManifest.cs`, blob `254947cb6fdccc40cd477f56bbd34865cad2f5df`.

Implementation: [CiAiManifestCorrespondenceObservation.cs](../src/TheSingularityWorkshop.CiAi/CiAiManifestCorrespondenceObservation.cs) and [contract tests](../tests/TheSingularityWorkshop.CiAi.ContractTests/CiAiManifestCorrespondenceObservationTests.cs).

This is a metadata contract only. It does not parse or retrieve live source manifests, assert that any specific Experience is admitted by AnyApp, compare artifact roots or configuration payloads, prove host compatibility, register providers, or authorize composition/execution. The next increment must build source-backed adapters that populate the two independent snapshots without flattening their contracts, then add evidence-backed field mappings only where exact source data and tests justify them.

## 2026-12-26 source-backed adapter checkpoint

The earlier 2026-12-20 table is a historical reconnaissance snapshot. The following exact `development` heads and blobs were rechecked on 2026-12-26 before defining the next adapter increment:

| Repository | Exact development head | Source path | Blob SHA | Adapter boundary |
|---|---|---|---|---|
| Experiences | `ff19de168668fd873fc78860c350672000333ad3` | `docs/contracts/experience-manifest.schema.json` | `e9f7f1132a22142e72df7aeb70ed8b90d2cac3c9` | Canonical schema-v1 manifest contract |
| MyVR | `1305fa36ed8b17d89d226f7240844ead9e0312a8` | `src/MyVR.Core/ExperienceManifestSnapshot.cs` | `74e922fb653f8253c0dcb158ac5e539457e82bc9` | Existing conditional source adapter |
| MyVR | `1305fa36ed8b17d89d226f7240844ead9e0312a8` | `tests/MyVR.Core.Tests/ExperienceManifestSnapshotTests.cs` | `e3029773da9312b881a18b0dc295ec44e989a7e8` | Parser delegation and lossless root/requirement tests |
| AnyApp | `7086815fcb5ebc752dd7649a6ce762c07c17cdd8` | `PortableExperienceManifest.cs` | `254947cb6fdccc40cd477f56bbd34865cad2f5df` | Host-owned portable schema-v1 parser and validation |

### Concrete adapter seam already implemented in MyVR

MyVR's `ExperienceManifestSnapshotParser.Parse(string)` is compiled only when `WORKSHOP_REPOSITORY_SOURCES` is defined. It delegates parsing to `TheSingularityWorkshop.Experiences.Contracts.ExperienceManifest.Parse`, then copies the complete validated identity metadata (`SchemaVersion`, `ExperienceId`, `ExperienceKey`, `Version`, `Title`), every artifact root (`BundleId`, exact `Version`, `Sha256`), and every capability requirement (`CapabilityId`, minimum-inclusive and optional maximum-exclusive contract version, required flag, rationale). The lists are wrapped read-only.

MyVR's `MyVR.Core.csproj` enables this path only with `WorkshopUseRepositorySources=true` and references the sibling Experiences Contracts project. Its CI workflow checks out Experiences `development` and runs the core test suite with that property. The source-backed tests explicitly verify two artifact roots and a full capability version interval, plus rejection of unsupported schema and invalid artifact hash. This is a real parser-backed metadata adapter and a useful precedent; it is not a live CiAi feed, artifact retrieval, RuntimeAssembly composition, or execution proof.

### AnyApp remains a separate source adapter

AnyApp's `PortableExperienceManifest.Parse(ReadOnlyMemory<byte>)` is compiled under `WORKSHOP_USE_REPOSITORY_SOURCES`. Its host-owned parser validates its own schema-v1 document, including non-zero ExperienceId and RuntimeId, exact safe version, at least one unique content-pinned root, and optional configuration snapshots whose Base64 payload, byte limit, and SHA-256 are checked. It intentionally rejects unknown JSON properties.

This is not the Experiences wire contract. Experiences owns ExperienceKey/title, its artifact schema, and semantic capability requirements; AnyApp owns RuntimeId, portable MicroBundle roots, and configuration snapshots. The current AnyApp source file's blob SHA is unchanged from the earlier checkpoint, but its repository head has advanced; the exact head above is the observation boundary for this checkpoint.

### Next safe implementation

CiAi should consume **two independently parsed snapshot envelopes**, each carrying its own exact repository/head/path/blob/schema provenance. Reuse the MyVR precedent for Experiences parser delegation and AnyApp's own portable parser for AnyApp data. Keep the two payloads nested and schema-specific; add correspondence only as a separate join over independently preserved identities and fields. If either sibling parser is unavailable, stale, or fails validation, record that source as unavailable/invalid and do not emit a verified correspondence.

Do not add a CiAi-side reimplementation of either parser, do not flatten both documents into one DTO, and do not turn successful parsing into a claim of host admission, artifact-byte retrieval, provider compatibility, consent, activation, or execution. A first CiAi ingestion adapter must be explicit about where it runs and how it obtains exact source bytes/commit identities; until that runtime path exists, the current Pages exhibit remains synthetic/read-only.

## 2026-12-26 actual manifest inventory — parser/schema mismatch found

This section supersedes the earlier AnyApp/Experiences head observations in the preceding adapter checkpoint where the exact heads differ. Fresh recursive Git-tree reads on `development` returned non-truncated trees:

| Repository | Exact tree/commit SHA | Relevant file | Blob SHA | What it actually is |
|---|---|---|---|---|
| Experiences | `d3d1a35a85c66e6a35fb66e7d5774886b844a53d` | `docs/contracts/experience-manifest.schema.json` | `e9f7f1132a22142e72df7aeb70ed8b90d2cac3c9` | Canonical Experiences schema-v1 |
| Experiences | `d3d1a35a85c66e6a35fb66e7d5774886b844a53d` | `docs/contracts/experience-manifest.example.json` | `ac43a9142ead80a2e1c3940cdcad77ec748e8d06` | Example manifest: ID 4201, key `minesweeper`, version `0.1.0`; one immutable root and two semantic requirements |
| Experiences | `d3d1a35a85c66e6a35fb66e7d5774886b844a53d` | `src/Contracts/ExperienceManifest.cs` | `cc0dab4b5c11a3baea1aace5c18f2aae855a44c5` | Authoritative parser/validator source |
| AnyApp | `78180c89fce16ebe08d0b2f0d8b48a1d072214dd` | `PortableExperienceManifest.cs` | `254947cb6fdccc40cd477f56bbd34865cad2f5df` | Conditional parser for a distinct portable schema-v1 document |
| AnyApp | `78180c89fce16ebe08d0b2f0d8b48a1d072214dd` | `experiences/moniker/1.0.0/manifest.json` | `b0125f7f6d54df8a9b82bf12582bcf9a362929dc` | Existing legacy manifest: ID 3101, version 1.0.0, runtime 3111, `bundles` and `artifactCatalogue` |
| AnyApp | `78180c89fce16ebe08d0b2f0d8b48a1d072214dd` | `experiences/moniker/development/manifest.json` | `89c56fdf8a58a0b7ffc193db18e20f4671f3a3e4` | Legacy development manifest: ID 3101, version 1.0.0-dev, runtime 3111, `bundles` |
| AnyApp | `78180c89fce16ebe08d0b2f0d8b48a1d072214dd` | `experiences/forge/1.0.0/manifest.json` | `ca45c865da6165b1a5bc4b50a712f5aa39ad5727` | Existing legacy manifest: ID 3201, version 1.0.0, runtime 3211, `bundles` and startup moniker bundle IDs |
| MyVR | `1305fa36ed8b17d89d226f7240844ead9e0312a8` | `src/MyVR.Core/ExperienceManifestSnapshot.cs` | `74e922fb653f8253c0dcb158ac5e539457e82bc9` | Conditional adapter delegates to Experiences parser |

### Critical distinction: AnyApp portable parser is not the existing AnyApp manifest format

The conditional `PortableExperienceManifest.Parse(ReadOnlyMemory<byte>)` accepts a host-owned portable schema-v1 document with `schemaVersion`, `experienceId`, `version`, `runtimeId`, non-empty `roots` (ontology + exact version + lowercase SHA-256), and optional `configurations` (canonical Base64 + SHA-256). Unknown JSON properties are rejected.

The three actual JSON files found in AnyApp's complete, non-truncated current `development` tree use the older `bundles` shape instead. The Moniker 1.0.0 manifest also has an `artifactCatalogue`; Forge has `startupMonikerBundleIds`; the development Moniker manifest has `bundleVersion` declarations without content hashes. These documents are **not** portable schema-v1 inputs and must not be sent to `PortableExperienceManifest.Parse` or silently converted into portable roots. The portable parser currently has no matching checked-in example/document in that tree.

### Correspondence cannot yet be verified from the checked-in examples

The Experiences example is a Minesweeper document (ID 4201 / `minesweeper` / 0.1.0). The checked-in AnyApp manifests are Moniker (ID 3101) and Forge (ID 3201), with different versions and a distinct legacy manifest shape. There is no same-Experience pair among these checked-in examples, and no evidence that the portable schema is currently emitted by AnyApp's manifest authoring/publication path.

Therefore:
- keep the correspondence model's separate source IDs/versions and `unmatched` state;
- do not create a verified Experiences↔AnyApp mapping from these examples;
- do not use source-code file provenance as though it were a manifest-document observation;
- treat the portable parser as a supported contract implementation, not proof that current checked-in manifests use that contract;
- next sibling handoff is to AnyApp: identify the authoritative writer/consumer for the portable schema and decide whether the existing `bundles` manifests are to be migrated, adapted explicitly, or remain a separate legacy contract. Any migration requires AnyApp-owned code/tests and a deliberate compatibility/versioning decision.

CiAi can now retrieve exact immutable source blobs with `GitHubActionsSourceFileCollector`, but retrieval is only provenance/content evidence. It does not substitute for the owning parsers or establish that two source documents represent the same Experience.

### Additional AnyApp host-model evidence: established ExperienceManifest vs portable DTO

Further exact-file inspection on AnyApp `development` (`78180c89fce16ebe08d0b2f0d8b48a1d072214dd`) establishes a second distinction:

| File | Blob SHA | Role evidenced by source |
|---|---|---|
| `ExperienceManifest.cs` | `e4ea83a5b9fae5ef13503efc1187e1f759793cae` | Established host manifest model: `LoadFile`, `LoadEmbeddedResource`, `Parse`, `ToRuntimeManifest`, startup Moniker composition, artifact/configuration catalogues |
| `tests/TheSingularityWorkshop.AnyApp.Tests/BundledExperienceManifestTests.cs` | `8b7acb0fe30e6dbcc452b62a956424be41086504` | Tests loading embedded Forge and Workshop Moniker manifests |
| `PortableExperienceManifest.cs` | `254947cb6fdccc40cd477f56bbd34865cad2f5df` | Separate conditional portable schema-v1 DTO/parser |
| `tests/TheSingularityWorkshop.AnyApp.Tests/PortableExperienceManifestTests.cs` | `0e9d382778d9a94d9748b73e896c2752ef17fa1c` | Portable DTO create/serialize/parse and validation tests, compiled only under repository-source mode |

The established `ExperienceManifest` is the stronger current host integration signal: it is used to load embedded resources and transform bundle requests into an FSM_COS `RuntimeManifest`; when repository-source mode is enabled, its pre-resolved path enforces immutable artifact and resolved-configuration identities. Its contract is still different from both the Experiences semantic manifest and the newer portable DTO.

The portable DTO's tests prove its own round-trip and validation behavior, but the inspected tree does not establish that it is the writer/reader used by AnyApp's current bundled Experience launch path. Do not label it canonical for current launch until its production call sites and publication path are proven.

**Revised AnyApp handoff:** AnyApp must identify which manifest contract is canonical for each lifecycle (authored publication, bundled Experience, portable external distribution, runtime handoff), and define explicit adapters between them if needed. CiAi should index each contract under its own schema and lifecycle role. The legacy `bundles` document must not be relabeled as portable roots; the Experiences semantic contract must not be relabeled as a host runtime manifest; and the portable DTO must not be promoted to active launch authority based only on isolated parser tests.



## 2026-12-27 canonical session and AnyApp startup checkpoint

This checkpoint incorporates the latest owner decisions and exact source changes observed on 2026-12-27. It supersedes any earlier suggestion that CiAi or an individual host should author a session-manifest schema or infer Forge as an empty-session destination.

### Experiences owns the cross-host Session Manifest

[Experiences #11](https://github.com/TrentBest/TheSingularityWorkshop.Experiences/issues/11) is the canonical owner for the Workshop Session Manifest. Its latest owner decision (comment 8107532967) establishes these distinct fields/roles:

- `defaultExperience`: explicit authored landing destination; Workshop Garden is intended, but its runnable identity is not yet published.
- `assignedExperiences`: ordered explicit destinations; an empty list does not imply Forge or any other hard-coded Experience.
- `moniker`: shared canonical Experience identity for visitor threshold/presentation, not a host-local implementation or device-session ID.
- `sessionId`: portable logical cross-host correlation identity; each host retains its own process/device/runtime session identity.
- `hostRequirements` and optional companion requirements: explicit source-backed compatibility declarations, never inferred from host names or Pages deployment.

The owner deliberately has **not** frozen a normative session schema/parser or test vectors yet. That gate depends on Experiences #74's immutable publication tuple/canonical-byte decision and #81's actual Garden publication. The current `docs/schemas/workshop-session-manifest.example.json` remains illustrative, not normative. ExperienceManifest v1 remains unchanged; the session document is a separate contract and is not FSM_COS RuntimeManifest.

The intended shared startup sequence remains: validate session intent → resolve exact immutable Experience identities → verify complete MicroBundle closure → compose through FSM_COS → hand off to FSM_Execution → host-owned manifestation/lifecycle. Session intent does not grant capability authorization.

### Publication identity and Garden remain real upstream blockers

- [Experiences #74](https://github.com/TrentBest/TheSingularityWorkshop.Experiences/issues/74) remains open. Its publication identity/canonical-byte proposal is review-only. No canonical Experience package identity, digest, or publication pointer has been minted. Open decisions include the exact package file inventory and interoperable canonical bytes for the schema-v1 `ulong experienceId` domain.
- [Experiences #81](https://github.com/TrentBest/TheSingularityWorkshop.Experiences/issues/81) remains open and has no published Garden manifest/identity. Experiences owns Garden's runnable definition/content; StoryBuilder owns narrative canon/continuity; AnyApp owns host startup/admission/consent.
- Therefore CiAi must not fabricate a Garden Experience ID, version, manifest path, scene ID, artifact hash, or a verified default-session mapping.

### AnyApp startup recovery no longer treats Forge as an implicit fallback

AnyApp `development` now points to exact head `2a512b57613fb0e91892e810cd9eef9197861925`.

The source commit `f97d42d0afc6e8d0d59f745de0b3daf4ac2676e9` (`fix(anyapp): keep Forge out of implicit startup fallback`) changes the established legacy startup path:

| File | Exact blob SHA | Observed change |
|---|---|---|
| `ExperienceStartupCoordinator.cs` | `8e87c4b6bbf7bd806049de7cbb1293a280619879` | Invalid/missing cached state, missing previously published Experience, mismatched refreshed identity, and non-offline catalogue failures return `BrowseExperiences`; implicit `LaunchForge` decision removed |
| `MainWindow.xaml.cs` | `6d1f9bfa8f1b07e30e481fa39f92c9d027ca6fc5` | Removes automatic Forge launch branch |
| `tests/TheSingularityWorkshop.AnyApp.Tests/ExperienceStartupCoordinatorTests.cs` | `e815732d0e934436c20b77f306712768dff5b791` | Tests now require Browser recovery for missing/mismatched publications |

The follow-up documentation commit `2a512b57613fb0e91892e810cd9eef9197861925` updates AnyApp README blob `6f9dce6527d6bb3260eb1a13da75c27037662668`: Forge is reachable only through the explicit `WORKSHOP HOME` navigation action, not as automatic startup or recovery fallback. The README also says the complete no-manifest Garden first-run sequence remains unimplemented.

**Verification boundary:** the reported AnyApp `development` head is `2a512b57613fb0e91892e810cd9eef9197861925`; no new Actions run was returned for that exact SHA at the time of this checkpoint. The source/test changes are observed, but their exact-head build/test status is unverified here. Do not turn the test edits into a green-check claim.

### CiAi Atlas consequences

1. Index the Session Manifest as a distinct Experiences-owned contract lifecycle, with status `illustrative` until the normative schema, parser, canonical vectors, and publication evidence exist.
2. Keep `defaultExperience` unresolved until Garden has an exact published immutable identity. Empty assignments remain empty; no Forge inference.
3. Preserve AnyApp's legacy bundled `ExperienceManifest`, portable DTO, Experiences ExperienceManifest, and future Session Manifest as separate schema/lifecycle records.
4. Record the AnyApp startup recovery change as source evidence, not as proof of the portable startup coordinator being wired into the normal WPF launch path or of Garden activation.
5. Keep the five host roles and their admission/compatibility evidence independent. A successful AnyApp startup test does not prove WebApp, MyVR, ServerApp, or ConsoleApp activation.

No sibling source was changed by this CiAi checkpoint. This is still an index/source-map update, not a live Atlas adapter or native execution claim.
