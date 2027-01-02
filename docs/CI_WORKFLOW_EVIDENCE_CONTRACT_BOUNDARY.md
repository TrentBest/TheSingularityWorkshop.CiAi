# CI workflow evidence V1: contract boundary and extraction plan

**Status:** V1 packet and deterministic serialization checks exist in the CiAi application assembly. A standalone consumer contract assembly and checked-in golden wire fixture are not yet established. This document records the source-backed extraction boundary; it does not claim that extraction is complete.

## Why this boundary matters

The V1 packet is already consumed as durable evidence, so its JSON envelope, field meanings, digest rules, and fail-closed behavior are compatibility surfaces. A consumer such as FSM_Execution should not need CiAi's GitHub provider collection code, provider orchestration, or protected-workflow trust implementation merely to deserialize and validate the wire shape.

Do not move `CiWorkflowEvidencePacket.cs` wholesale. Its current responsibilities span both wire-contract behavior and producer-side evidence assembly. Moving the file without splitting those responsibilities would preserve the coupling under a new project name.

## Current responsibility map

| Responsibility | Current source concepts | Target ownership |
|---|---|---|
| Versioned V1 envelope, canonical JSON, payload digest, strict parse and identity validation | `CiWorkflowEvidencePacket` | Dependency-light contracts assembly |
| Immutable run/job observation values and run enums | `CiWorkflowRunEvidenceObservation`, job/step observations, `CiRunStatus`, `CiRunConclusion` | Dependency-light contracts assembly, after dependency audit |
| Provenance wire record and parser | `CiWorkflowProvenanceRecord` | Contracts assembly only if parser dependencies remain provider-neutral |
| Provider collection, exact run selection, provider workflow-ref reconciliation | `CiWorkflowRunCollection`, `CiWorkflowJobCollection`, collection factory paths | CiAi producer/provider adapter |
| Protected workflow-definition byte comparison and trust decision | `CiWorkflowDefinitionTrustPolicy`, `CiWorkflowDefinitionTrustDecision` | Host policy / producer trust adapter; never restored from JSON |
| Candidate checkout evidence and provider PR identity observations | `CiWorkflowCandidateCheckoutEvidence`, `CiProviderPullRequestObservation`, `CiPullRequestProviderIdentity` | Split immutable wire facts from provider adapters; host supplies independently verified facts |
| Required-check registration and host binding | `CiWorkflowRequiredCheckBinding`, required-check observation and binding logic | Contract may carry observations; host owns expected bindings and acceptance policy |
| Outbox, delivery, provider notification | `FileCiWorkflowEvidenceOutbox` and delivery types | Producer transport/durability layer, not wire DTO assembly |

This is a responsibility map, not a declaration that every named type can be moved unchanged. Before extraction, inspect each type's transitive references and public API use.

## Non-negotiable trust invariants

1. The serialized packet never carries an authoritative restored trust grant. A reload starts untrusted unless the receiving host independently re-evaluates the exact workflow definition against its protected policy.
2. Workflow-definition identity (workflow path/ref/SHA) is distinct from event head, candidate checkout, and pull-request source/base/merge identities.
3. Provider-reported run/job facts remain observations. They do not become host authorization or operation approval.
4. Required-check expectations are host policy inputs. A packet cannot define its own required-check policy.
5. Exact repository, run ID, and attempt must be bound during parse. A matching digest proves byte integrity only, not producer identity or trust.
6. Missing, duplicate, truncated, ambiguous, stale, or mismatched evidence must remain explicit and non-actionable. No missing value may be inferred from a convenient branch name or another run.
7. Serialization and digest calculations must be deterministic. The digest definition must specify the exact UTF-8 bytes (currently compact V1 JSON) and lowercase hexadecimal representation.

## Safe extraction sequence

### Phase 1 — Freeze the current wire behavior

- Capture a representative valid V1 packet as a checked-in JSON fixture generated from the current implementation, not hand-authored.
- Record the exact compact UTF-8 SHA-256 beside the fixture and verify it independently in the test.
- Assert parse/serialize behavior, duplicate-property rejection, exact identity binding, and trust reset after reload.
- Keep the current implementation as the behavioral oracle until fixture tests pass.

### Phase 2 — Separate wire models from producer adapters

- Introduce a dependency-light contracts project only after the transitive dependency audit.
- Move or recreate immutable wire value types and codec in small slices, preserving namespace/API compatibility where practical.
- Keep provider collection types, provider API adapters, workflow-byte retrieval, protected-ref policy, and delivery transport in CiAi/host layers.
- Replace boolean trust construction at the consumer boundary with a host-issued decision or verified host context. Never accept a serialized boolean as authority.
- Make expected required-check bindings explicit host inputs on consumer parse/acceptance.

### Phase 3 — Prove cross-assembly consumption

- Add a consumer contract test project that references only the contracts assembly.
- Load the checked-in fixture, verify its digest, bind exact repository/run/attempt, and assert trust remains absent until host policy is supplied.
- Run the existing CiAi contract suite unchanged against the extracted implementation.
- Add a consumer integration test in FSM_Execution before claiming the new assembly is a usable cross-repository contract.
- Preserve V1 bytes and semantics. Any incompatible wire change requires a new schema/version, not silent reinterpretation.

## Exit criteria

Extraction is complete only when all of the following are true:

- A checked-in fixture and independently verified digest define the V1 byte contract.
- A clean consumer project can parse the fixture without referencing CiAi provider/orchestration assemblies.
- Existing producer tests and consumer tests pass on the same exact commit.
- Host trust, required-check policy, and execution authorization remain outside the packet and are re-applied by the consumer.
- A real FSM_Execution integration proof demonstrates exact evidence acceptance; a green CiAi-only build is not that proof.

## Current proof limits

The latest CiAi development commit has deterministic repeat-serialization and compact-payload-digest assertions in `CiWorkflowEvidencePacketTests`. Those tests establish repeatability within the current process and implementation; they do not yet establish a cross-version golden byte fixture or an independently deployable contract assembly. No authenticated ServerApp receipt, FSM_Execution acceptance, HeadlessAi interpretation, or authorized self-repair is implied by this document.
## Assembly-level dependency audit (2027-01-01)

The current `TheSingularityWorkshop.CiAi.csproj` targets `.NET 10`, enables nullable analysis, and treats warnings as errors. It directly references the CommandAi, GrammarAi, and ProtocolAi projects plus `NuGet.Versioning` 7.9.0. Therefore, the current CiAi assembly is not itself a dependency-light consumer contract, even if selected packet files use framework APIs and local types only.

The packet implementation also combines several seams that must be separated deliberately:

- `FromCollections` selects an exact run/attempt from provider collections, reconciles provider workflow-ref observations, and assembles the packet. This is producer-side construction, not a wire DTO concern.
- `FromValidatedProvenance` checks the exact observed run, event, workflow path, checkout, and PR identity before constructing the envelope. The host-issued trust decision overload is materially different from the legacy boolean overload; extraction must not accidentally make the boolean overload the consumer's trust API.
- `ToJson` owns the V1 wire projection and compact/indented JSON options. `PayloadSha256` hashes the compact UTF-8 output. `FromJson` validates the packet digest and exact repository/run/attempt, reparses provenance, and recomputes required-check observations from host-supplied bindings.
- `CiWorkflowProvenanceRecord.ParseAndValidate` is a framework JSON parser with explicit duplicate-property, schema, digest, identity, ref, and SHA checks. Its placement is a plausible contracts candidate, but its referenced value types must be audited before moving it.
- `CiWorkflowDefinitionTrustPolicy.Evaluate` compares independently fetched workflow bytes and creates a trust decision. It belongs on the host/policy side and must not be pulled into a portable wire-only package merely because the packet factory currently accepts its decision type.

The project-level reference list is evidence of current assembly coupling, not proof that each selected type depends on each referenced project. The next extraction gate is a type-by-type transitive reference audit (including enums, repository identity validation, candidate checkout, PR identity, job/step observations, and required-check values), followed by a buildable minimal project proof. Do not remove project references from CiAi or create a nominal contracts project until that audit identifies a real minimal dependency closure.

## Type-level dependency audit (2027-01-01)

A focused source inspection of the candidate value types narrows the likely minimal closure further:

- `CiProviderPullRequestObservation` is a validated immutable value: integer PR number, refs, and full commit SHAs. Its implementation uses only framework primitives and LINQ; it does not call a provider API or reference CommandAi, GrammarAi, ProtocolAi, or NuGet.Versioning.
- `CiPullRequestProviderIdentity` is also a framework-only immutable value. It validates the independently observed merge commit and its two parent SHAs, then compares that identity with the provider observation and provenance record. The identity is a fact supplied by the host, not a provider client.
- `CiWorkflowCandidateCheckoutEvidence` is a framework-only immutable value that constrains a feature-branch ref, candidate SHA, and exact job/step names. Whether it belongs in the portable contract depends on preserving its role as evidence, not treating the constructor's shape checks as proof that checkout actually happened.
- `RepositoryIdentity` is an internal, framework-only canonical owner/repository validator. It can be moved or duplicated only with tests proving identical acceptance/rejection behavior; silently changing its grammar would change the V1 boundary.
- `CiWorkflowRequiredCheckBinding` and `CiWorkflowRequiredCheckObservation` are currently declared at the end of `CiWorkflowEvidencePacket.cs`. They are simple records, but the binding is host policy input while the observation is provider-derived packet data. A contracts split should keep those roles visibly distinct rather than exporting a packet-controlled policy.
- `CiWorkflowRunEvidenceObservation` is not just a DTO: its constructor validates exact run/job URL association, run/attempt identity, status/conclusion consistency, and candidate-checkout step evidence. Its `FromCollections` path is producer-side collection selection and should remain outside the minimal wire project. The observation and its job/step value dependencies are nevertheless framework/local-type candidates.
- `CiWorkflowEvidencePacket` itself currently refers to the trust-decision type, provenance, run observation, required-check values, JSON, and cryptography. The boolean trust compatibility overload is a particular extraction hazard: a portable consumer API should accept an explicit host-verification context/decision, not promote a caller-supplied boolean into a durable trust grant.

The inspected value-type implementations do not themselves demonstrate a dependency on the three referenced sibling projects or NuGet.Versioning. This is not yet a complete transitive closure: job/step observations, run enums, provenance pull-request nested values, trust-decision visibility, and all public signatures/usages still need a repository-wide reference audit and compile proof. No project references have been removed and no contracts assembly has been created on the basis of this partial audit.
