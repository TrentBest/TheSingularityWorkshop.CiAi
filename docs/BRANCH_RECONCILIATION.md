# CiAi branch reconciliation

**Audit date:** 2026-12-15  
**Canonical policy:** exactly two persistent branches: `development` (active integration/source line) and `master` (published baseline). This document is an evidence-backed disposition register, not permission to delete, merge, close PRs, rewrite refs, release, or deploy.

Related owner-controlled work:
- [Operation Sith branch reconciliation (#23)](https://github.com/TrentBest/TheSingularityWorkshop.CiAi/issues/23)
- [Fail-closed Sith NuGet publish prerequisite (#22)](https://github.com/TrentBest/TheSingularityWorkshop.CiAi/issues/22)

## Executive result

GitHub reported **13 branches: the canonical pair plus 11 extras** at this audit. The branch-count policy is not currently satisfied.

| Branch | Head at audit | PR / status | Compare to `development` | Disposition |
|---|---|---|---:|---|
| `development` | `2804f39596fd3a937ef5c0be040c073e714c6809` | canonical | — | Keep; active integration line. |
| `master` | `ac9f37b900c37d5455f2c72c5381292dd2682ccb` | default / canonical | 1,041 behind; 57 master-only commits relative to development | Keep unchanged pending release-baseline decision; not demonstrably aligned to current package source. |
| `docs/adp-operational-boundary-2026-12-15` | head not captured in this inventory export | no PR identified | 2 ahead / 0 behind | Review and port useful documentation, then owner may retire; not yet deletion-ready. |
| `feature/adp-address-book-admission` | head not captured in this inventory export | #123 open | 161 ahead / 122 behind | Selective recovery only; do not merge wholesale. |
| `feature/ci-ai-atlas-freshness-diagnostics` | head not captured in this inventory export | #136 open | 74 ahead / 0 behind | Keep as the cumulative Atlas integration candidate while resolving review gaps. |
| `feature/ci-ai-durable-source-audit` | head not captured in this inventory export | #131 open | 28 ahead / 0 behind | Stacked donor; likely superseded by #136 after unique work is verified. |
| `feature/ci-ai-immutable-atlas-envelope` | head not captured in this inventory export | #135 open | 53 ahead / 0 behind | Stacked donor; likely superseded by #136 after unique work is verified. |
| `feature/ci-ai-inventory-graph-coverage` | head not captured in this inventory export | #133 open | 37 ahead / 0 behind | Stacked donor; likely superseded by #136 after unique work is verified. |
| `feature/commercial-license-and-repository-entitlement` | head not captured in this inventory export | #94 open | 20 ahead / 300 behind | Preserve for explicit legal/product review; no license/pricing/billing decision implied. |
| `feature/dispatch-bound-http-artifact-publisher` | head not captured in this inventory export | #124 closed | 11 ahead / 122 behind | Donor; publisher adaptation is present on #123, but verify recovery before owner retirement. |
| `feature/durable-ci-rerun-requests-development` | head not captured in this inventory export | #92 open | 226 ahead / 300 behind | Selective semantic recovery only; highly diverged. |
| `feature/human-interaction-pages` | head not captured in this inventory export | #125 open | 26 ahead / 122 behind | Preserve visual prototype for StoryBuilder review; typed interaction contracts reportedly ported. |
| `fix/exact-run-observer-evidence` | head not captured in this inventory export | #122 closed | 12 ahead / 122 behind | Donor; evaluator/tests reported byte-identical to #123 candidate, but recovery into development must be verified. |

**Evidence limitation:** exact branch heads were captured for the canonical pair in the current audit summary, but not retained for every extra branch. Ahead/behind counts and PR associations are the current comparison snapshot; they must be refreshed with exact SHAs immediately before integration or owner cleanup. No extra branch is certified **READY FOR OWNER DELETION** by this document.

## Adoption and recovery plan

### 1. Atlas stack: use #136 as the single candidate

The Atlas work is cumulative:
- #131: durable source-verification audit (28 commits ahead).
- #133: inventory-to-graph coverage (37 ahead).
- #135: immutable projection envelope (53 ahead).
- #136: freshness and deterministic diagnostics (74 ahead).

Keep #136 as the sole working candidate; do not integrate the four branches independently or preserve four competing integration lines. Before adoption, close the two known contract gaps:

1. **Unknown freshness representation.** The current serialized source manifest/audit/envelope requires a populated observation timestamp, so an Unknown observation cannot round-trip through the envelope or participate in its digest. Either represent missing observation end-to-end and test serialization/digest stability, or explicitly narrow the public contract to say accepted verified observations require timestamps and Unknown is defensive policy behavior only.
2. **Diagnostic scope.** Current deterministic diagnostics cover coverage/freshness/out-of-scope cases, while malformed or inconsistent projection inputs can fail earlier as exceptions. Either add deterministic rejection/result coverage for representable invalid inputs, or explicitly define these as hard validation failures outside the envelope diagnostic catalogue and update acceptance/tests accordingly.

Exact-head green checks previously observed for #136 (not a claim about its current head): Cog Ecosystem Integration run `49472268403`, ADP First Live Loop run `49472268336`, Contract Verification run `49472268342`. Pages build `49472268301` succeeded but deployment was skipped. The green workflow is not proof of a complete CODE RED red→repair→green loop.

After #136's gaps are resolved and the integrated development candidate passes exact-SHA checks, compare each donor's unique commits/files one final time. The donor branches can then be proposed for owner retirement if no open PR or consumer depends on them. Do not close their PRs automatically.

### 2. ADP admission and durable rerun

- **#123 / address-book admission:** recover only independently validated slices. The branch contains useful admission/address-book, publisher, exact-run evidence, and entitlement work, but is 161 ahead and 122 behind. A single-host file-store reference is not production shared transactional storage. Authenticated host authorization, issuer/revocation infrastructure, a real artifact endpoint, and end-to-end capacity/receipt proof remain integration gates.
- **#92 / durable rerun:** 226 ahead and 300 behind. Compare behavior and consumer contracts, not just file additions. Preserve one-shot authorization/replay, exact-run provenance, and the rule that ambiguous dispatch outcomes remain unknown rather than being automatically retried.
- **#94 / commercial licensing:** root-license and pricing changes require explicit owner/legal/product approval. Keep separate from technical ADP admission work.
- **#122 / #124 donors:** verify that the exact-run evaluator and publisher work has been recovered from their successor candidate before proposing retirement.

### 3. StoryBuilder Pages coordination

- **#125** is a presentation prototype, not an authority to make synthetic/local interaction appear live or authenticated.
- Keep CiAi responsible for real evidence, branch-policy evaluation, and pipeline contracts. StoryBuilder owns the narrative and experience composition; it must not implement CiAi mechanics.
- A suitable CiAi showcase is a read-only **Publication Observatory**: inspect exact source revisions and CI evidence; explore declared repository/pipeline relationships while distinguishing configuration from execution; trace a failed candidate to deterministic diagnostics; and show admission, authorization, and publication as separate gates.
- Clearly label synthetic/demo data, stale/partial coverage, and unavailable live integrations. Do not claim Pages is deployed: the last observed Pages deployment job was skipped.

## Sith policy: detection is not enforcement

The current `.github/workflows/sith-policy.yml` is advisory: deviation/unknown conditions produce warnings rather than a blocking failure. The previously inspected branch metadata reported `protected: false` for all branches; the rulesets query returned no rulesets. Branch-protection details were not fully readable, so effective protection is **unverified**, not proven absent.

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
