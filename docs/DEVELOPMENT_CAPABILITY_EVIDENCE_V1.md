# Development Capability Evidence v1

## Purpose

A development capability is an exact, tested source capability offered by a provider repository. It is not a published NuGet package, release, deployment, or consumer authorization.

The first vertical slice is:

- Provider: `TrentBest/TheSingularityWorkshop.Physics`
- Capability: `physics.kinematics.prescribed-motion.v1`
- Capability version: `1`
- MicroBundle: ID `5203`, version `0.1.0-alpha.1`
- Consumer: `TrentBest/raWWar`

The provider declares the capability and emits a run-scoped evidence artifact. CiAi independently verifies the declaration against GitHub API metadata and the actual test artifacts. Parsing the envelope alone is not sufficient for admission: the parser returns an envelope-valid but test-unverified result until the existing TRX/provenance report pipeline verifies every declared test archive.

## Trust binding

A valid evidence packet is bound to all of the following:

1. Provider repository and exact candidate source ref/SHA.
2. Workflow path, workflow ref/SHA, run ID, and run attempt.
3. Event name/ref/SHA and actual checkout ref/SHA. A PR merge ref must never be mislabeled as the checked-out source branch.
4. Exact external dependency checkout SHAs.
5. Required job name and successful terminal conclusion from GitHub's run/job API.
6. Required step IDs and successful outcomes.
7. Required artifact names, file digests, sizes, and MicroBundle identity.
8. Provider artifact ID, GitHub-reported SHA-256 digest, size, and non-expired state.
9. Policy ID/version and the exact expected source-file set.

The provider-generated JSON is untrusted input. A self-reported `identityValid`, `satisfied`, or SHA value is never sufficient. The artifact archive digest and job/run identity must come from independent GitHub API observations.

## Three-stage admission

Admission is deliberately split into three independent stages:

1. **Envelope:** `CiAiDevelopmentCapabilityEvidenceParser.ParseAndValidate` validates schema, binding, required steps/artifacts, candidate/workflow/event identity, dependency checkout identities, and policy. This proves only that the declaration is structurally consistent.
2. **Test results:** `CiAiDevelopmentCapabilityEvidenceVerifier.VerifyTestResults` validates every observed TRX/provenance archive using the existing `CiTestResultArtifactArchive` pipeline. A missing not-yet-observed test archive remains **Waiting**; an invalid supplied archive, failed test, or contradictory identity is **Blocked**.
3. **Artifact bytes:** `VerifyArtifactBytesFromGitHubAsync` independently retrieves the provider artifact metadata and ZIP, checks the GitHub-reported digest and size, retrieves each expected source blob from the exact commit → tree → blob chain, and invokes `CiAiDevelopmentCapabilityArtifactBytesVerifier`. A transport failure remains **Waiting**; invalid or contradictory bytes are **Blocked**.

The host-facing `CiAiDevelopmentCapabilityGateObserver.ObserveAsync` composes these stages and returns the normalized `CiAiRepositoryGateEvaluation` consumed by the existing composite gate evaluator. It does not dispatch LLM work or grant write authority. The gate can become Satisfied only when all three validation stages are complete.

## Provider capability ZIP layout

The provider capability artifact ZIP contains exactly one `evidence.json` envelope entry plus the artifact entries declared by that envelope. The embedded `evidence.json` bytes must be byte-for-byte identical to the envelope passed to the parser; a recomputed outer ZIP digest cannot substitute a different embedded declaration.

For the Physics pilot, the declared entries are:

- `physics-prescribed-kinematic-motion.mbundle`
- `physics-microbundles.trx`
- `physics-tests.trx`
- `provenance.json`

The two test-result archives uploaded separately remain strict two-entry ZIPs containing only `results.trx` and `provenance.json`; they are not confused with the larger capability ZIP.

The `.mbundle` is a binary FSMB container, not JSON. CiAi checks its 20-byte little-endian header: `FSMB` magic, schema version 1, the exact bundle ID, and an assembly length matching the remaining bytes. The version and provider/capability identity are declared in the separate `microbundle.json` source file. That manifest must be included in the exact-source file set and retrieved through the immutable commit → tree → blob chain. CiAi validates its bundle ID/version, provider IDs, and capability ID against the binding. The assembly is never loaded or executed during evidence verification.

## Exact PR source-head checkout proof

A pull-request run has two different identities: the event/workflow run may be associated with the PR merge ref and merge SHA, while the capability candidate is the PR head branch and head SHA. CiAi must preserve both identities rather than treating the merge SHA as the candidate source SHA.

For a PR capability candidate, the host constructs `CiWorkflowCandidateCheckoutEvidence` from its trusted workflow policy and independently observed job steps. The evidence binds:

- the exact candidate branch ref and source SHA;
- the provider job that performs the checkout;
- the named checkout-resolution step;
- the named verification step that records and checks the actual checkout.

`CiWorkflowEvidencePacket` accepts this PR candidate path only when the candidate ref/SHA matches the provenance checkout ref/SHA and the PR event's head ref/SHA, the observed run ref and event SHA match the provenance, and the configured checkout and verification steps completed successfully. A merge-ref checkout without this exact candidate proof remains insufficient for a development-capability gate.

For the Physics pilot, the provider job is `test`, the checkout step is `Checkout`, and the verification step is `Create exact Physics workflow provenance`. Candidate refs may be isolated `feature/`, `adp/`, or `integration/` branches; protected `master`, `development`, and `main` refs are not valid candidate refs.

## Test-result artifacts

Each declared test-result artifact is a ZIP containing exactly:

- `results.trx`
- `provenance.json`

The separate archives allow the existing `CiTestResultArtifactArchive` verifier to validate each archive digest and provenance without weakening its strict two-entry limit. CiAi then creates a `CiTestResultReport` for each archive using the exact workflow/run/attempt/job policy. `CiAiDevelopmentCapabilityEvidenceVerifier.VerifyTestResults` compares the actual archive digest, TRX digest/size, provenance digest, provider artifact identity, source checkout, workflow/event identity, job identity, expiry, and terminal test verdict against the envelope. Any failed, mismatched, or expired report blocks admission; provider-authored step outcomes alone cannot override a failing TRX. If one or more required archives have not yet been observed, the validation remains Waiting until they arrive or the provider run reaches a terminal evidence failure.

The larger development-capability artifact also carries the MicroBundle, both TRX files, workflow provenance, source hashes, and the complete versioned evidence envelope.

## Readiness semantics

- **Waiting:** the provider workflow/run has not reached a terminal state, required test/artifact data is not yet available, or GitHub retrieval is temporarily unavailable. Persist the consumer candidate and keep it dormant; do not allocate an LLM turn or poll.
- **Satisfied:** exact terminal provider evidence is independently verified, every required check passed, all required artifacts are present, and the source candidate matches the consumer's declared capability requirement.
- **Blocked:** terminal provider failure, invalid/revoked evidence, mismatched source/dependency/workflow identity, failed required checks, contradictory or malformed bytes, an expired artifact, or a terminal run missing required artifacts.

An envelope marked `incomplete` after a terminal run is not a neutral wait; it is a failed evidence contract and must not satisfy a gate.

## Candidate versus protected-push evidence

A green PR run proves only that the exact PR candidate passed its declared checks. It is not trusted protected-push evidence.

The parser returns `IsProtectedPushEvidence` only when the host's branch policy marks the development branch protected and all of these hold:

- event is `push`;
- source ref and event ref are exactly `refs/heads/development`;
- event SHA equals the candidate source SHA;
- checkout SHA equals the candidate source SHA;
- exact workflow/run/attempt/job/artifact bindings all validate.

The host must still use its current branch-protection policy and revocation state. A valid candidate artifact cannot authorize merge, package publication, release, deployment, or protected-branch writes.

## Existing gate integration

`CiAiDevelopmentCapabilityEvidenceParser` validates the versioned envelope and independently observed metadata. It does not create a second scheduler or gate engine. Its verified result now feeds `CiAiRepositoryGateEvaluation` as a typed leaf in the existing composite AND/OR pipeline evaluator, alongside (but never conflated with) `PublishedDependencyEvidence`. The same evaluator handles both evidence families; there is no second gate engine.

Published-package readiness and source-capability readiness are distinct evidence kinds. Never mark a source capability as a published package, and never let a successful development capability imply NuGet publication.
