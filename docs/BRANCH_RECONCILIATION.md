# CiAi branch reconciliation

**Audit date:** 2026-12-17 (live branch-name, exact-head CI, and compare refresh)  
**Canonical policy:** exactly two persistent branches: `development` (active integration/source line) and `master` (published baseline). This document is an evidence-backed disposition register, not permission to delete, merge, close PRs, rewrite refs, release, or deploy.

Related owner-controlled work:
- [Operation Sith branch reconciliation (#23)](https://github.com/TrentBest/TheSingularityWorkshop.CiAi/issues/23)
- [Fail-closed Sith NuGet publish prerequisite (#22)](https://github.com/TrentBest/TheSingularityWorkshop.CiAi/issues/22)

## Executive result

GitHub currently reports **13 branches: the canonical pair plus 11 extras**. The branch-count policy is not satisfied.

| Branch | Exact head at 2026-12-17 audit | Current PR / status | Compare to current `development` | Disposition |
|---|---|---|---|---|
| `development` | `4f8f4629754bae258379dcfb9310846ea8c5a26c` | canonical | — | Keep; active integration line. |
| `master` | `ac9f37b900c37d5455f2c72c5381292dd2682ccb` | default / canonical | 57 ahead / 1,065 behind | Keep unchanged pending release-baseline decision. |
| `docs/adp-operational-boundary-2026-12-15` | `e3ce46ca9b7cf24d39ada16b0dc9121fb686fb01` | #137 open | 2 ahead / 24 behind | Keep for owner review; its docs correction remains separate from development adoption. |
| `feature/adp-address-book-admission` | `0d491b209858021b200c5fdf4db52efd464a580a` | #123 open | 161 ahead / 146 behind | Selective recovery only; do not merge wholesale. |
| `feature/ci-ai-atlas-freshness-diagnostics` | `e2da8028fe9243534dc45ee1474c591e8cb3cafb` | #136 open | 79 ahead / 24 behind | Keep as the cumulative Atlas integration candidate while resolving review/adoption. |
| `feature/ci-ai-durable-source-audit` | `5a631e12e346b44a3d6a2583812673a81dd015cd` | #131 open | 28 ahead / 24 behind | Stacked donor; likely superseded by #136 only after unique work is verified. |
| `feature/ci-ai-immutable-atlas-envelope` | `81f48044fbf49718a576e77be5bf82c34667c138` | #135 open | 53 ahead / 24 behind | Stacked donor; likely superseded by #136 only after unique work is verified. |
| `feature/ci-ai-inventory-graph-coverage` | `425f1957939c44152311cbb5aab5f19bee7dcd4f` | #133 open | 37 ahead / 24 behind | Stacked donor; likely superseded by #136 only after unique work is verified. |
| `feature/commercial-license-and-repository-entitlement` | `869783bbb004e670028d1e2239466da240f148be` | #94 open | 20 ahead / 324 behind | Preserve for explicit legal/product review; no license/pricing/billing decision implied. |
| `feature/dispatch-bound-http-artifact-publisher` | `6bd1d978434f1595552e0833f553d27cbe996a88` | #124 closed | 11 ahead / 146 behind | Donor; verify recovery before owner retirement. |
| `feature/durable-ci-rerun-requests-development` | `9987df69bd3a254bf2dcc0e07808d4c3486ebda9` | #92 open | 226 ahead / 324 behind | Selective semantic recovery only; highly diverged in the prior comparison. |
| `feature/human-interaction-pages` | `cdee05da3af197328b24891cea145062524332a8` | #125 open | 26 ahead / 146 behind | Preserve visual prototype for StoryBuilder review; typed interaction contracts reportedly ported. |
| `fix/exact-run-observer-evidence` | `cdba6aeb06a6c80f78caf2232c43e9f773dcc6b2` | #122 closed | 12 ahead / 146 behind | Donor; verify recovery into development before proposing retirement. |

**Evidence boundary:** all 13 branch names and exact heads above were read from the live GitHub branch API on 2026-12-16. Every extra branch and `master` was compared against current `development` head `9503c37c0d953dafb42828690c97488b1a8ef606`; the table records those exact ahead/behind counts. Open/closed PR associations were checked against the current PR inventory. The detailed comparison figures in the historical sections below describe the earlier 2026-12-15 snapshot only; they must not be used for deletion decisions. No extra branch is certified **READY FOR OWNER DELETION**.

## Historical comparison caveat

The candidate stack analysis in the sections below includes historical ahead/behind figures recorded against the earlier `e53785ca00727c54dd6f83a045831f2b3eca2a78` development snapshot. The executive table above is the 2026-12-17 comparison against `b4306c1df8148aa8117bfa83f4a4b6a6ff8dd6c3`. Refresh exact diffs, PR dependencies, pinned consumers, and exact-head CI immediately before any disposition or owner-deletion recommendation.

## Adoption and recovery plan

### 1. Atlas stack: use #136 as the single candidate

The Atlas work is cumulative:
- #131: durable source-verification audit (28 commits ahead).
- #133: inventory-to-graph coverage (37 ahead).
- #135: immutable projection envelope (53 ahead).
- #136: freshness and deterministic diagnostics (74 ahead).

Keep #136 as the sole working candidate; do not integrate the four branches independently or preserve four competing integration lines. The two previously open contract questions are now explicitly bounded in the implementation and documentation: accepted source observations require real timestamps (Unknown is a defensive evaluation result, not fabricated accepted source state), while malformed/inconsistent inputs are rejected as hard validation failures outside the envelope diagnostic catalogue. A further adversarial review also hardened deserialization to recompute freshness classification from the bound observation and policy rather than trusting a digest alone. The test-source newline defect discovered during exact-head validation was corrected in `e2da8028fe9243534dc45ee1474c591e8cb3cafb`; all four exact-head validation workflows passed (details below). A separate review on 2026-12-17 found an unresolved durable-audit consistency gap: `CiAiDependencyRegistrationVerificationAudit.Validate()` checks the embedded packet digest and top-level schema but does not strictly parse the packet or bind its observed repository/run/attempt/workflow/candidate/ref/time facts to the duplicated audit fields. The packet parser also requires host-registered required-check bindings, which the audit does not currently persist. Keep #136 isolated until this is fixed with adversarial tests; do not weaken strict parsing or promote packet-supplied check keys to host authorization.

At the current head `e2da8028fe9243534dc45ee1474c591e8cb3cafb`: Contract Verification run `49499459959` succeeded, including build, contract harness with coverage, package packing, isolated local-feed dependency/CiAi packing, external package-consumer restore/build, and evidence upload. ADP First Live Loop run `49499460049` succeeded, including exact-source build evidence, repository tests, bounded report delivery (not-configured is accepted), and the build gate. Pages artifact build `49499460119` succeeded; deployment remains skipped for this PR. Cog Ecosystem Integration run `49499461648` succeeded in both jobs: vertical-contract proof and live-provider-evidence verification. Earlier failed run `49497303483` exposed the escaped-newline compile defect; the failure is retained as evidence. Even green first-loop/build evidence is not proof of a complete CODE RED red→repair→green loop.

After #136's gaps are resolved and the integrated development candidate passes exact-SHA checks, compare each donor's unique commits/files one final time. The donor branches can then be proposed for owner retirement if no open PR or consumer depends on them. Do not close their PRs automatically.

### 2. ADP admission and durable rerun

- **#123 / address-book admission:** recover only independently validated slices. The branch contains useful admission/address-book, publisher, exact-run evidence, and entitlement work, but is 161 ahead and 144 behind. A single-host file-store reference is not production shared transactional storage. Authenticated host authorization, issuer/revocation infrastructure, a real artifact endpoint, and end-to-end capacity/receipt proof remain integration gates.
- **#92 / durable rerun:** 226 ahead and 324 behind. Compare behavior and consumer contracts, not just file additions. Preserve one-shot authorization/replay, exact-run provenance, and the rule that ambiguous dispatch outcomes remain unknown rather than being automatically retried.
- **#94 / commercial licensing:** root-license and pricing changes require explicit owner/legal/product approval. Keep separate from technical ADP admission work.
- **#122 / #124 donors:** verify that the exact-run evaluator and publisher work has been recovered from their successor candidate before proposing retirement.

### 3. StoryBuilder Pages coordination

- **#125** is a presentation prototype, not an authority to make synthetic/local interaction appear live or authenticated.
- Keep CiAi responsible for real evidence, branch-policy evaluation, and pipeline contracts. StoryBuilder owns the narrative and experience composition; it must not implement CiAi mechanics.
- A suitable CiAi showcase is a read-only **Publication Observatory**: inspect exact source revisions and CI evidence; explore declared repository/pipeline relationships while distinguishing configuration from execution; trace a failed candidate to deterministic diagnostics; and show admission, authorization, and publication as separate gates.
- Clearly label synthetic/demo data, stale/partial coverage, and unavailable live integrations. PR validation builds a Pages artifact but skips deployment; no public Pages deployment is claimed or authorized.

## Current `development` validation checkpoint

The documentation checkpoint `b4306c1df8148aa8117bfa83f4a4b6a6ff8dd6c3` has four successful push-triggered workflows:
- [Deploy CiAi Pages](https://github.com/TrentBest/TheSingularityWorkshop.CiAi/actions/runs/49966306365) — build succeeded; deploy skipped by the owner gate.
- [Sith Policy](https://github.com/TrentBest/TheSingularityWorkshop.CiAi/actions/runs/49966306211) — workflow succeeded, but remains advisory rather than fail-closed enforcement.
- [CiAi Contract Verification](https://github.com/TrentBest/TheSingularityWorkshop.CiAi/actions/runs/49966306225) — contract job succeeded.
- [CiAi Exact Commit Evidence](https://github.com/TrentBest/TheSingularityWorkshop.CiAi/actions/runs/49966306301) — exact-source observation job succeeded.

These runs validate the `b4306c1` checkpoint only; a subsequent documentation commit needs its own exact-head validation. The green Pages build is an artifact build, not a public deployment. The Atlas PR's four green workflows validate its exact feature head, not the unmerged candidate's adoption into `development`.

## Sith policy: detection is not enforcement

The current `.github/workflows/sith-policy.yml` is advisory: deviation/unknown conditions produce warnings rather than a blocking failure. The live branch API reports `protected: false` and `protection.enabled: false` for `development`; the repository rulesets endpoint currently returns an empty list. Effective required-check and write-protection controls are therefore not configured through these observed mechanisms. Recheck owner/admin settings before making changes.

Implement the existing issue #22 contract; do not create a competing policy engine:

1. Keep build/test/pack available independently.
2. Make live remote branch inventory a fail-closed check: pass only for the exact set `master` + `development`; extra/missing branches, API errors, permission failures, stale evidence, or unknown results block.
3. Require that check for every NuGet/package publish path, including manual and tag-triggered routes.
4. Keep explicit owner release authorization as a separate necessary gate. Sith pass never authorizes publication.
5. Emit deterministic evidence: repository, sorted branch set, policy identity/source, observation time, result, and blocking reason.
6. Test canonical pair, extra/missing branch, unavailable API, stale evidence, and each publish entry point.
7. Only after branch cleanup should the compliance check become a required status for routine canonical-branch updates; otherwise the known extras could freeze ordinary development. Evaluate ruleset controls separately, including preventing unauthorized new persistent branches.

## Master is not yet proven to be a published package snapshot

The observed history comparison is highly divergent: development is 1,041 commits ahead and master 57 commits ahead from the merge base. The master tree inspected during this audit lacks the current CiAi project file and build props; the development project targets `net10.0` and carries package version `0.1.0-alpha.1`. The GitHub Releases API returned no releases.

This does **not** prove that no package exists elsewhere, but it does mean the repository's current master branch is not demonstrably the release-aligned NuGet snapshot described by the policy. Do not merge, reset, force-update, or repurpose master as part of branch cleanup. Resolve the intended immutable release baseline with package/release evidence first.

## Owner-controlled cleanup protocol

For each noncanonical branch, immediately before deletion:
1. Refresh branch name, exact head SHA, open/closed PRs, compare against current development, unique commits/files, workflow references, pinned consumers, and latest exact-head CI.
2. Record whether useful work was adopted or deliberately rejected, with the destination commit/PR or rationale.
3. Verify no open PR, workflow, consumer, release process, or pending review depends on the branch.
4. Only then list the exact `TrentBest/TheSingularityWorkshop.CiAi:branch-name` as **READY FOR OWNER DELETION**.
5. The repository owner performs deletion. This automation performs no deletion, merge, PR closure, force-push, release, package publication, or deployment.

## Next sequence

1. Resolve #136's two contract gaps and update its tests/docs.
2. Decide #137 README adoption after checking its current exact head and ensure it describes only proven behavior.
3. Recover only approved slices from #123/#92; keep #94 for legal/product review.
4. Ask StoryBuilder to select the useful #125 visual prototype elements for the Publication Observatory experience.
5. Refresh this inventory with exact heads and CI immediately before producing any deletion-ready list.
6. After owner cleanup, activate the fail-closed Sith publish prerequisite and required canonical-branch protections.


## Subsequent live snapshot — development `58eb6257e6e2905be65029d3c2b5ba658d59f9e9`

The dated executive table above is historical. A fresh branch-ref inventory and exact compare against this development SHA reports 13 branches (canonical pair plus 11 extras). All 12 comparisons are diverged. Exact heads and counts are recorded in [the live audit addendum](LIVE_REPOSITORY_AUDIT_2026-12-17.md#live-refresh--development-58eb6257e6e2905be65029d3c2b5ba658d59f9e9). No extra branch is certified READY FOR OWNER DELETION. Preserve `master`; do not merge, close PRs, or delete branches automatically.


## Live refresh — 2026-12-26 — development `14c39f5c99019c1cf91d9f45611a008b506cc582`

GitHub branch API reports **13 branches**: canonical `development` and `master`, plus 11 extras. The exact extra heads and fresh compare counts against the stated development SHA are:

| Branch | Exact head | Ahead / behind | PR / disposition |
|---|---|---:|---|
| `docs/adp-operational-boundary-2026-12-15` | `e3ce46ca9b7cf24d39ada16b0dc9121fb686fb01` | 2 / 79 | #137 open draft; retain for review. |
| `feature/adp-address-book-admission` | `0d491b209858021b200c5fdf4db52efd464a580a` | 161 / 201 | #123 open draft; selective recovery only. |
| `feature/ci-ai-atlas-freshness-diagnostics` | `cb08960005024b8279f28324a02d6a7d84c54531` | 89 / 79 | #136 open draft; keep isolated pending audit consistency gap. |
| `feature/ci-ai-durable-source-audit` | `5a631e12e346b44a3d6a2583812673a81dd015cd` | 28 / 79 | #131 open draft; stacked donor, not deletion-certified. |
| `feature/ci-ai-immutable-atlas-envelope` | `81f48044fbf49718a576e77be5bf82c34667c138` | 53 / 79 | #135 open draft; stacked donor, not deletion-certified. |
| `feature/ci-ai-inventory-graph-coverage` | `425f1957939c44152311cbb5aab5f19bee7dcd4f` | 37 / 79 | #133 open draft; stacked donor, not deletion-certified. |
| `feature/commercial-license-and-repository-entitlement` | `869783bbb004e670028d1e2239466da240f148be` | 20 / 379 | #94 open draft; retain for explicit legal/product review. |
| `feature/dispatch-bound-http-artifact-publisher` | `6bd1d978434f1595552e0833f553d27cbe996a88` | 11 / 201 | #124 closed; donor, recovery not certified. |
| `feature/durable-ci-rerun-requests-development` | `9987df69bd3a254bf2dcc0e07808d4c3486ebda9` | 226 / 379 | #92 open draft; semantic recovery only. |
| `feature/human-interaction-pages` | `cdee05da3af197328b24891cea145062524332a8` | 26 / 201 | #125 open draft; presentation prototype for StoryBuilder review. |
| `fix/exact-run-observer-evidence` | `cdba6aeb06a6c80f78caf2232c43e9f773dcc6b2` | 12 / 201 | #122 closed; donor, recovery not certified. |

`master` remains `ac9f37b900c37d5455f2c72c5381292dd2682ccb`, compare status diverged, 57 ahead / 1,120 behind. Its changed-file comparison includes the release/CI workflows and repository policy additions on development; this is not a reason to merge or rewrite master. Preserve it unchanged.

**Exact-head validation for this development snapshot:** Contract Verification #1942, Cog Ecosystem Integration #1252, Exact Commit Evidence #519, Pages #736, and Sith Policy #2001 all completed successfully. The Cog workflow executed all 20 pinned ProtocolAi portable fixtures. Exact Commit Evidence successfully retrieved and validated the exact source workflow provenance archive. Pages build and deployment both succeeded. Sith's evaluation workflow succeeded; this is not a statement that the live inventory has been reduced to two branches.

**Disposition:** no extra branch is certified **READY FOR OWNER DELETION**. All 11 remain divergent and have unique commits relative to development; open PRs remain open, closed PR donors remain unverified for full recovery, and user-controlled deletion is still required. No branch was deleted, merged, or force-updated in this refresh.


## Live refresh — 2027-01-01 — development `c109e33bb6a86cd3199e896b785cf407a946c366`

This refresh reads the live GitHub branch API and compares every noncanonical branch against the exact `development` head above. The inventory remains **13 branches: `master`, `development`, and 11 extras**. Every extra branch has a nonzero unique-commit count and every comparison is diverged. The table is a disposition register, not a deletion authorization.

| Branch | Exact head | Ahead / behind development | PR / current disposition |
|---|---|---:|---|
| `docs/adp-operational-boundary-2026-12-15` | `e3ce46ca9b7cf24d39ada16b0dc9121fb686fb01` | 2 / 93 | #137 open; retain for review. |
| `feature/adp-address-book-admission` | `0d491b209858021b200c5fdf4db52efd464a580a` | 161 / 215 | #123 open; preserve for selective recovery and current consumer review. |
| `feature/ci-ai-atlas-freshness-diagnostics` | `cb08960005024b8279f28324a02d6a7d84c54531` | 89 / 93 | #136 open; keep isolated pending durable-audit consistency review. |
| `feature/ci-ai-durable-source-audit` | `5a631e12e346b44a3d6a2583812673a81dd015cd` | 28 / 93 | #131 open; stacked donor, not deletion-certified. |
| `feature/ci-ai-immutable-atlas-envelope` | `81f48044fbf49718a576e77be5bf82c34667c138` | 53 / 93 | #135 open; stacked donor, not deletion-certified. |
| `feature/ci-ai-inventory-graph-coverage` | `425f1957939c44152311cbb5aab5f19bee7dcd4f` | 37 / 93 | #133 open; stacked donor, not deletion-certified. |
| `feature/commercial-license-and-repository-entitlement` | `869783bbb004e670028d1e2239466da240f148be` | 20 / 393 | #94 open; retain for explicit legal/product review. |
| `feature/dispatch-bound-http-artifact-publisher` | `6bd1d978434f1595552e0833f553d27cbe996a88` | 11 / 215 | #124 closed, unmerged; its PR body says its unique publisher work was ported to #123. Verify #123's exact integrated head before owner deletion. |
| `feature/durable-ci-rerun-requests-development` | `9987df69bd3a254bf2dcc0e07808d4c3486ebda9` | 226 / 393 | #92 open; preserve for semantic recovery, not wholesale integration. |
| `feature/human-interaction-pages` | `cdee05da3af197328b24891cea145062524332a8` | 26 / 215 | #125 open; preserve visual prototype for StoryBuilder review. |
| `fix/exact-run-observer-evidence` | `cdba6aeb06a6c80f78caf2232c43e9f773dcc6b2` | 12 / 215 | #122 closed, unmerged; exact-run observer work requires explicit recovery verification before owner deletion. |

The canonical `master` head remains `ac9f37b900c37d5455f2c72c5381292dd2682ccb`; compare status is diverged, 57 ahead / 1,134 behind `development`. The changed-file comparison includes CI, release-observation, Sith policy, README, policy badge assets, and repository tooling. Keep `master` unchanged; this audit does not establish a release-baseline migration.

### Exact-head workflow checkpoint

At `c109e33bb6a86cd3199e896b785cf407a946c366`, the following push-triggered workflows completed successfully:

- [CiAi Exact Commit Evidence](https://github.com/TrentBest/TheSingularityWorkshop.CiAi/actions/runs/52879392999)
- [CiAi Contract Verification](https://github.com/TrentBest/TheSingularityWorkshop.CiAi/actions/runs/52879393030)
- [CiAi ADP — First Live Loop](https://github.com/TrentBest/TheSingularityWorkshop.CiAi/actions/runs/52879393008)
- [Cog Ecosystem Integration](https://github.com/TrentBest/TheSingularityWorkshop.CiAi/actions/runs/52879393031)
- [Deploy CiAi Pages](https://github.com/TrentBest/TheSingularityWorkshop.CiAi/actions/runs/52879393018)
- [Sith Policy](https://github.com/TrentBest/TheSingularityWorkshop.CiAi/actions/runs/52879393036)

The green Sith workflow is not proof of branch compliance: the live inventory still contains 11 extras. Treat that run as a successful evaluation workflow, not a compliant branch result or publication authorization. The exact-head evidence and contract workflows are green; package publication, merge, release, and deployment remain separate authorization gates.

### Owner disposition

No extra branch is certified **READY FOR OWNER DELETION** by this refresh. Open PRs remain open. Closed, unmerged PRs #122 and #124 do not imply their branches are safe to delete; #124's stated successor is #123, while #122's exact-run fix still needs an explicit recovery/consumer check. No branch was deleted, merged, force-updated, or rewritten.
