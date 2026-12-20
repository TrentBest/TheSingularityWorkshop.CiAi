# Destination-specific publication policy and Pages experience contract

**Historical exact-head verification (2026-12-08, development `d28965b4046f2b6525e6b98e56f23285923da5c2`):** [Contract Verification](https://github.com/TrentBest/TheSingularityWorkshop.CiAi/actions/runs/48005642870), [Exact Commit Evidence](https://github.com/TrentBest/TheSingularityWorkshop.CiAi/actions/runs/48005642831), [Pages build](https://github.com/TrentBest/TheSingularityWorkshop.CiAi/actions/runs/48005642817), and [Sith Policy](https://github.com/TrentBest/TheSingularityWorkshop.CiAi/actions/runs/48005642869) all completed successfully. The Pages deployment was intentionally not triggered. Sith Policy reports six additional feature/fix branches beyond `development` and `master`; no branch was deleted.

**Latest verified development build (2026-12-16, commit `eca7324f38a760d60f3a63ecbe754e96af802a53`):** [Contract Verification](https://github.com/TrentBest/TheSingularityWorkshop.CiAi/actions/runs/49691533913), [Exact Commit Evidence](https://github.com/TrentBest/TheSingularityWorkshop.CiAi/actions/runs/49691533970), [Pages build](https://github.com/TrentBest/TheSingularityWorkshop.CiAi/actions/runs/49691533909), and [Sith Policy](https://github.com/TrentBest/TheSingularityWorkshop.CiAi/actions/runs/49691534095) all completed successfully. The Pages artifact (`16950319139`, 28,150 bytes, SHA-256 `ff430dd288506e8440ef8f5a5d1035cddfbb3ccaf44cf3cef6b71a10b2f6dab1`) was uploaded; deployment was skipped. This is build validation, not public deployment.

**Historical verification (2026-11-26):** The policy evaluator, deterministic Pages plan, and workflow text generator are implemented on `development`. Contract Verification, Exact Commit Evidence, Sith Policy, and the existing Pages deployment all succeeded for exact SHA `900cda96c18c2b4cc3dbe27d4ecd280202a01ec8`. The preceding source-contract baseline `711ccd529d75bda0b7e586e5448d8499aa52ab75` passed 123/123 contract tests and also passed Cog Ecosystem Integration. The GitHub Actions Pages host adapter, durable site assembly, and GUI.Blazer integration remain planned and unverified.

## Why publication policy belongs to the destination

A successful build is evidence that a candidate may be eligible for a destination. It is not a universal instruction to publish. Each destination declares its own mode and approval requirement.

| Destination policy | Approval | Result after complete, current, unambiguous successful evidence |
|---|---|---|
| Automatic Pages | None | Publish automatically after complete, current, unambiguous successful evidence |
| Automatic protected destination | Required | Awaiting approval |
| Manual destination | None | Awaiting manual action |
| Disabled destination | None | Disabled |

The current implementation is a pure policy evaluator. It does not invoke GitHub APIs, write workflows, access credentials, deploy, or grant host permissions. The host adapter must honor the selected destination policy and still prove exact artifact/run/deployment identity; it must not invent a human gate for a destination configured for automatic publication.

## Evidence required for eligibility

The policy evaluator requires all four facts to be true for the exact attempt:

- build succeeded;
- evidence is complete;
- the attempt is current, not superseded by a newer attempt;
- run identity is unambiguous.

A failed, cancelled/unsuccessful, incomplete, stale, or ambiguous attempt is blocked. The caller must bind the evidence to repository, source ref, full commit SHA, run ID, and attempt. Provider adapters remain responsible for proving those identities from authoritative provider records.

## Standard Blazer-backed Pages site

Every participating repository should converge on a stable presentation contract with two independently meaningful views:

1. **Operational dashboard:** latest attempt, current state, diagnostics, provenance, and evidence/recovery links.
2. **Last successful experience:** the most recent known-good site, documentation, demos, and assets, which remains accessible while later attempts fail.

A failed build updates operational visibility but does not promote its failed output or change the last-successful pointer. A successful build promotes its exact validated artifact and advances that pointer.

### Suggested site contract

```text
/
├── index.html                    # stable GUI.Blazer shell / dashboard entry
├── dashboard/
│   └── status.json               # latest attempt and diagnostics
├── experience/
│   ├── current.json              # pointer to last successful publication
│   └── releases/<full-source-sha>/ # immutable successful site content
└── assets/
```

This is a proposed logical layout, not yet a generated or deployed structure. The retention source must outlive short-lived Actions artifacts. The publication host must assemble and deploy one complete site artifact; GitHub Pages deployments replace the site as a whole, so independent dashboard and experience deployers must not race or overwrite one another. Serialize publication and update the current pointer only as part of a successful, verified promotion.

### Required status distinctions

The dashboard must not conflate the latest attempt with the last successful publication. At minimum expose:

- latest attempt identity and state;
- last successful publication identity and URL;
- whether the current attempt changed the last-successful pointer;
- diagnostic/evidence completeness;
- provider workflow/run/attempt and deployment links when available.

## CiAi's coordination boundary

CiAi coordinates contracts and evidence across specialized builders, validators, artifact producers, host adapters, deployment providers, and presentation consumers. It does not need to own each domain's build logic. GUI.Blazer consumes standardized metadata and renders a consistent front door; repository-specific experience content remains owned by its repository.

## Implementation status

| Capability | Status |
|---|---|
| Destination-specific automatic / manual / disabled policy | Implemented as a pure contract and evaluator |
| Approval-required destination mode | Implemented as a pure contract and evaluator |
| Fail-closed exact-attempt eligibility inputs | Implemented as a pure evaluator; provider binding remains future work |
| Deterministic Pages plan expansion and pipeline composition | Automatic Pages policy (`Automatic + None`) verified by Contract Verification #1701 and Exact Commit Evidence #343 on `07aa9bfe0de3fd5d07f1c724f07abe9824b68113` |
| Deterministic Actions workflow text generation with full-SHA action pins | Implemented; host-side validation and installation not yet implemented |
| GitHub Actions Pages host adapter and deployment evidence | Not implemented |
| Durable immutable last-good content retention | Not implemented |
| Single serialized full-site publisher and rollback proof | Not implemented |
| Standard Blazer shell and metadata producer/consumer | Not implemented |
| GUI shadow parity and consumer migration | Not started; existing consumer workflows remain untouched |

See [issue #91](https://github.com/TrentBest/TheSingularityWorkshop.CiAi/issues/91) for the complete capability acceptance criteria.

## Implemented Pages plan slice

The first deterministic Pages declaration now exists in `CiPagesPublicationPlan`. It accepts a repository, safe relative source path, source branch, artifact name, and plan ID, then expands into the existing `CiWorkflowPlanDraft` contract:

1. build the site;
2. validate the generated site;
3. package the exact validated site artifact;
4. deploy that artifact to Pages.

The expansion is deterministic, provider-neutral, and side-effect free. It rejects absolute/traversal/platform-dependent source paths, unsupported source branches, malformed identifiers, and invalid repository identities. The resulting Pages destination policy is automatic with no additional human-approval gate. The policy evaluator returns `PublishAutomatically` only after complete, current, unambiguous successful evidence for the exact attempt; failed, incomplete, stale, or ambiguous evidence remains blocked. This is an eligibility result, not proof that the provider accepted a deployment or that a deployment identity and URL were recorded.

This slice now includes `CiPagesWorkflowGenerator`, a pure deterministic generator for a GitHub Pages workflow. It requires full 40-character action commit SHAs for checkout, Pages configuration, artifact upload, and deployment; it emits read-only contents permissions, the Pages deployment permissions, an explicit `github-pages` environment, a site-entry-point check, and non-cancelling per-repository deployment concurrency. `CiPipelineBuilder.WithPages(...)` composes the validated Pages plan into the immutable pipeline definition. The generator emits workflow text only: it does not write into a repository, overwrite user-authored workflows, invoke Actions, upload or retain artifacts, or deploy Pages. The GitHub host adapter, workflow diff/validation and installation boundary, provider evidence collection, durable last-good retention, and Blazer shell remain outstanding. Generator and composition contract tests are registered in the executable test runner; the exact-source Contract Verification run passed 123/123 tests on `711ccd529d75bda0b7e586e5448d8499aa52ab75`.

## Explicit build and artifact contract

The current workflow generator now separates the build and deployment jobs:

- `CiPagesPublicationPlanDraft.SourcePath` identifies the repository-relative Pages source directory.
- `BuildCommand` is an optional, repository-owned, single-line command executed from the checkout root. An empty value supports an already-built static site; CiAi does not invent a framework or build command.
- `OutputPath` is relative to `SourcePath` and must contain `index.html`. The default `.` means the source directory itself is the built site.
- `ArtifactName` is used consistently by the Pages artifact producer and deployment consumer.
- The build job checks out the exact workflow source revision without persisting checkout credentials, runs the configured build command when present, validates the output entry point, and uploads the Pages artifact.
- The deploy job depends on successful build completion, configures Pages, and deploys that named artifact. It does not check out source or rebuild different content.
- The generated workflow uses LF line endings and immutable full-SHA action pins. Version comments are explanatory labels; the host must supply and review the actual pinned revisions.

The plan/generator remain pure: they validate declarations and return inspectable workflow text. They do not execute the command, write a workflow, invoke GitHub, or deploy. The repository owner must review the generated diff and explicitly install/manage it through the host boundary.

The build/output declaration and split-job generator have contract coverage. Contract Verification and Cog Ecosystem Integration both succeeded on `711ccd529d75bda0b7e586e5448d8499aa52ab75`. This does not close the Pages host-adapter, exact deployment evidence, durable last-good retention, serialized dashboard assembly, or GUI.Blazer work.

- Push triggers cover every commit on the declared source branch rather than path-filtering only the site directory; repository-specific build commands may depend on files elsewhere in the checkout.
- Manual dispatch is explicitly rejected unless its selected ref is the declared source branch, so a manual run cannot silently deploy an unrelated branch.


## CiAi repository-specific publication control

The reusable destination-policy contract above supports `Automatic + None` for GitHub Pages. Complete, current, unambiguous successful evidence makes an artifact eligible for automatic publication; failed, cancelled, stale, incomplete, or ambiguous evidence does not. Approval requirements are destination-specific and must not become a universal CiAi gate.

CiAi's **own public Pages site intentionally retains a narrower owner-controlled workflow boundary**. The owner explicitly reaffirmed this requirement during the human-interaction Pages review: this repository's workflow must build on push/PR but publish only on an explicit `workflow_dispatch` from `development` with `deploy=true`. The checked-in workflow implements that local rule:

- Pushes to `development` and pull requests targeting `development` build and validate the static site artifact only.
- A manual `workflow_dispatch` must explicitly set the boolean input `deploy=true`.
- The selected ref must be exactly `development`; dispatches from other refs may build but cannot publish.
- The deployment job is the only job with Pages write and OIDC permissions. The build job receives neither.
- The workflow checks its explicit-false default and deployment guard during site assembly.

These are two intentionally distinct layers, not a policy-model defect: the reusable Pages capability expresses destination eligibility; the repository's self-publication workflow adds a local owner-authorization boundary. Do not generalize that local manual gate to other repositories or mutate this workflow to auto-publish. A deployment still requires the owner's explicit action. The reusable deployment workflow remains a narrow provider adapter; it does not grant permission to merge, release, publish packages, modify credentials, or delete branches.

The current front door is a static, synthetic demonstration of CiAi's evidence-observation and fail-closed policy concepts. It is not connected to live GitHub telemetry, an LLM, a remote session service, or a production ADP host. The open human-interaction prototype PR is likewise explicitly synthetic and remains separate until its contracts and browser/accessibility validation are accepted.


### 2026-12-07 workflow hardening

The first exact-head run of the explicit deployment gate failed before job steps because GitHub could not resolve the existing `actions/upload-pages-artifact` SHA. The workflow now pins the verified upstream commit `5f327015a708106f6f1b7c9a633901af30fe80cb`. The replacement commit has fresh Contract Verification, Exact Commit Evidence, Pages, and Sith runs queued/in progress; do not mark the fix validated until those exact-head runs finish successfully. The separate reusable `actions/deploy-pages` pin was resolved against its upstream repository and is valid.


## Current CiAi Pages workflow — 2026-12-20

The historical owner-controlled manual-only paragraph above is superseded by the current checked-in workflow and the explicit development-push publication direction. The actual repository workflow now has these semantics:

- A push to `development` builds the static site, validates its entry point and publication guard, and uploads the Pages artifact.
- The deploy job runs only after that build succeeds and only for a `development` push, or for a manual dispatch from `development` with `deploy=true`.
- A pull request targeting `development` builds and validates the artifact but does not deploy.
- The build job has no Pages write or OIDC permissions; only the deploy job receives the Pages deployment permissions.
- Deployment does not merge code, publish NuGet packages, create releases, change credentials, or alter branches.

This behavior was verified on development commit `0d001fcdeefc58e0de88436a417e29b4e0d29eac`: [Pages run #700](https://github.com/TrentBest/TheSingularityWorkshop.CiAi/actions/runs/50594175126) completed with both build and deploy jobs successful. The public site is https://trentbest.github.io/TheSingularityWorkshop.CiAi/. This confirms deployment of the existing synthetic 2D Evidence Control Room only; it does not claim a live Atlas data adapter, capability/manifest graph, GUI-owned graph renderer, or Workshop-native 3D visitor experience is deployed.

The generic destination-policy contract remains reusable and destination-specific. This repository's concrete workflow now opts into automatic publication on successful development pushes; do not infer that every other Workshop repository should use the same publication policy.
