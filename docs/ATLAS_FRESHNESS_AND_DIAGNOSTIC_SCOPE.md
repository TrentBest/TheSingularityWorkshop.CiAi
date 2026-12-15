# Atlas freshness and diagnostic contract decision

**Candidate:** [PR #136](https://github.com/TrentBest/TheSingularityWorkshop.CiAi/pull/136)  
**Branch:** `feature/ci-ai-atlas-freshness-diagnostics`  
**Reviewed head:** `9c76b33035a9eb20d343332153b6a7062e63e306`  
**Decision date:** 2026-12-15

This note records the deliberately narrow contract implemented by the candidate. It supersedes older queued/pending validation notes for this PR head; it does not claim the candidate is merged into `development`.

## Accepted observation-time invariant

Accepted source ledgers, their durable verification audits, and the public source manifest require a real, non-default observation timestamp. An undated or unverified observation cannot enter the accepted graph projection. The implementation must not manufacture an observation time from projection time, evaluation time, file modification time, or the local clock.

`CiAiEcosystemGraphFreshnessPolicy.Evaluate(..., observedAt: null, ...)` retains `Unknown` as a defensive classification for callers evaluating an unaccepted observation. That defensive policy result is not currently serializable as an accepted source-manifest fact. This is intentional: the verified-source boundary remains strict. If a future product requirement needs undated observations to remain visible, it needs a separate explicit unverified-input state and diagnostic; it must not weaken the accepted-ledger invariant.

For accepted sources, the policy takes a stable policy ID, a positive maximum observation age, and a caller-supplied evaluation time. It classifies `Fresh`, `Stale`, or `FutureDated`; the exact maximum-age boundary is Fresh. Freshness facts bind repository, full source SHA, source revision, observation time, policy identity/age, and evaluation time. Current-observation readiness (`Fresh`, `Qualified`, `NoObservedSources`, `NotEvaluated`) is separate from structural `Partial` / `CompleteForInventory` coverage.

## Diagnostic scope

The envelope derives deterministic, public-safe diagnostics from an already accepted projection:
- partial coverage;
- freshness not evaluated or no observed sources;
- stale, unknown (defensive only), or future-dated freshness facts;
- accepted source ledgers excluded as out-of-scope for the selected installation inventory.

Diagnostics have stable code, severity, subject, and fixed safe message; canonical ordering is by code then subject. The reader verifies that the serialized diagnostic set exactly matches the deterministic derivation from the accepted payload and includes it in the semantic digest.

Malformed, unsupported, internally inconsistent, duplicate, or noncanonical serialized inputs fail closed with validation exceptions. They are not converted into an envelope containing diagnostics. This is a deliberate boundary: diagnostics explain accepted projection facts; parser/validator failures reject invalid payloads. A future richer rejection-result API may add stable machine-readable rejection codes, but must remain separate from the valid immutable envelope and must never serialize raw evidence, credentials, prompts, logs, or exception dumps.

## Contract verification

The contract tests cover:
- rejection of a default/missing timestamp at the accepted source-manifest boundary;
- deterministic policy evaluation and exact maximum-age boundary behavior;
- stale, unknown, and future-dated classifications;
- stable policy identity and exact source revision binding;
- deterministic JSON/digest for identical inputs;
- freshness-derived diagnostics, canonical ordering, round-trip, and digest sensitivity;
- empty/unobserved source distinctions and graph coverage boundaries.

Exact-head PR-event runs for `9c76b33035a9eb20d343332153b6a7062e63e306`:
- [Cog Ecosystem Integration](https://github.com/TrentBest/TheSingularityWorkshop.CiAi/actions/runs/49472268403) — success.
- [CiAi ADP — First Live Loop](https://github.com/TrentBest/TheSingularityWorkshop.CiAi/actions/runs/49472268336) — success. This is not proof of the end-to-end CODE RED red-to-repair-to-green acceptance loop.
- [CiAi Contract Verification](https://github.com/TrentBest/TheSingularityWorkshop.CiAi/actions/runs/49472268342) — success.
- [Deploy CiAi Pages](https://github.com/TrentBest/TheSingularityWorkshop.CiAi/actions/runs/49472268301) — workflow completed successfully; artifact build succeeded and deployment was skipped as intended for PR validation.

## Still outside this candidate

- Host-side independent source revalidation orchestration after restart.
- A structured rejection-result API for malformed projection inputs.
- GUI renderer integration, Atlas visitor UI, browser/keyboard/accessibility review, and a live Atlas feed.
- StoryBuilder route approval and owner-authorized Pages deployment.
- A real end-to-end CODE RED repair loop.

The projection digest is deterministic identity/corruption detection, not a signature or authenticity proof. The Atlas remains a read-only design/candidate contract, not a live feed or deployed dashboard. PR #136 remains draft and unmerged.


## Deserialization hardening follow-up

A final adversarial review found that the envelope reader checked freshness-fact source/policy binding and enum validity, but did not independently recompute the classification from the bound observation timestamp and policy. Because the digest is not an authenticity signature, a payload author could otherwise alter a status, update readiness/diagnostics, and recompute the digest while retaining a semantically false freshness claim.

The candidate now recomputes each expected status from the exact source observation and serialized policy during envelope validation, and rejects a mismatched status. A contract test constructs a forged stale classification, updates readiness and the deterministic diagnostic set, recomputes the semantic digest, and verifies that deserialization still rejects it.

Implementation commit: `c7a3bf65503576f791fc115c7873e7ff0fe693c2`  
Adversarial contract-test commit: `c1bc8cb98332236a28f24e3867636fa61e5aad6d`

These commits require fresh exact-head CI; earlier green runs do not validate them.
