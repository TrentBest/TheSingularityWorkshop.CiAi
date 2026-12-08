# TheSingularityWorkshop.Renderer.Benchmarks: CiAi Integration Sample

## Current integration status

The Renderer benchmark adoption is tracked in [CiAi issue #127](https://github.com/TrentBest/TheSingularityWorkshop.CiAi/issues/127).

CiAi's existing [FSM_API report evaluator](../../src/TheSingularityWorkshop.CiAi/CiFsmRuntimeBenchmarkReportEvaluator.cs) is implemented for the narrow `fsm-benchmark.executive-report.v1` schema. It validates the FSM_API source/harness identities, .NET 10 hosted-runner metadata, five matched measurements, and recomputes derived comparisons. It intentionally does not create raw samples or issue a regression verdict from aggregate statistics.

That evaluator is **not** a generic Renderer adapter. Renderer has six distinct workload families and currently retains raw BenchmarkDotNet output plus a run manifest; it does not emit the FSM_API executive-report schema. Do not rename or reshape Renderer measurements to fit the FSM_API workload identities.

At the last verified Renderer benchmark head (`593b5ddffd0ba14ca2b9f6344de8d33e9e8e3f03`), Build #87 and Sith Policy #53 passed, but no new BenchmarkDotNet measurement artifact was produced. Therefore there is no new Renderer measurement for CiAi to accept yet.

## Renderer evidence boundary

The authoritative workload definitions and interpretation remain in the Renderer benchmark repository. CiAi consumes evidence; it does not redefine or execute these workloads.

Keep these workload identities distinct:

- Projection, lateral parallax, and view-angle math.
- Event Horizon selection.
- Renderer FSM scheduling.
- Population scaling.
- Temporal responsibility and cadence.
- Autonomous-world sparse event-state evaluation.

Preserve the current limitations in every projection: the 100M logical-agent experiment still traverses every logical identity; high-frequency, observable, and event-state evaluations are bounded at 1,000, 10,000, and 128 respectively. This is not sublinear traversal, indexed event routing, production agent simulation, GPU frame-time, or device-memory evidence.

## Evidence CiAi should consume

- Canonical harness repository, exact 40-character harness SHA, workflow path, event/ref, run ID, and run attempt.
- Exact Renderer package identity/version and package lane; if a development-source lane is later added, its exact source repository/SHA must be independently recorded.
- Exact workload/filter identity and workload parameters; never infer workload identity from a report filename.
- Terminal provider run/job evidence for the benchmark execution and the authoritative build/correctness checks.
- Runtime and SDK, runner image/name, OS, architecture, processor identity, and resolved dependency inventory.
- Raw BenchmarkDotNet report artifact reference, provider artifact ID/digest/size/expiry where available, and a verified artifact manifest.
- A distinct execution classification: build-only, correctness smoke, Dry/ShortRun exploration, or repeated Release measurement.

A structurally valid report is not automatically a calibrated baseline. Only repeated, comparable Release measurements with complete provenance may be considered by the existing sample-based benchmark policy. Never synthesize observations from means, standard deviations, or error estimates.

## How this repository should consume CiAi

1. Keep the existing benchmark workflow as the authoritative executor.
2. Pin the read-only CiAi observer to a full immutable CiAi source SHA.
3. Resolve the exact benchmark workflow run by repository, workflow path, event, branch/ref, source SHA, run ID, and attempt.
4. Retain the observer's JSON/Markdown evidence beside the original BenchmarkDotNet artifact; do not replace raw reports with a summary.
5. Keep workload semantics, correctness checks, and measurement methodology in this repository.
6. Treat missing, ambiguous, incomplete, artifact-less, or mismatched evidence as non-success/unknown; never convert it into a green measurement.
7. Keep this integration read-only. It grants no dispatch, merge, package publication, release, Pages deployment, default-branch promotion, or repository-write authority.

## Acceptance criteria

- CiAi contract tests reject wrong harness repository/SHA/run attempt, workload identity mismatch, missing environment/dependency provenance, and missing or digest-mismatched raw artifacts.
- Tests prove build-only, correctness smoke, and Dry/ShortRun exploration cannot become calibrated baselines.
- Repeated Release observations are passed to the existing sample-based policy as actual observations, never reconstructed from aggregate statistics.
- Every workload projection preserves the Renderer benchmark's documented semantic and scaling limitations.
- A real exact-SHA Renderer benchmark run and its raw artifact are independently verified before any Renderer performance result is described as CiAi-verified.

This sample documents the intended adapter boundary. It does not claim that the Renderer adapter, raw-artifact verifier, or live Pages projection is implemented.
