# CiAi live repository audit addendum — 2026-12-17

This addendum supersedes the comparison figures and validation checkpoint in the older branch-reconciliation snapshot where they conflict. It is an evidence register, not authorization to delete branches, merge PRs, release packages, or deploy Pages.

## Exact development checkpoint

- Branch: `development`
- Commit: `5a6ffd0f11f78f507916eee506589850e977808f`
- Branch inventory: 13 branches total — canonical `development` and `master`, plus 11 noncanonical branches.
- Every noncanonical branch and `master` was compared against this exact development SHA on 2026-12-17. All comparisons are `diverged`; none is certified ready for owner deletion.

| Branch | Ahead | Behind | Current disposition |
|---|---:|---:|---|
| `master` | 57 | 1,067 | Preserve unchanged; release-baseline question remains unresolved. |
| `docs/adp-operational-boundary-2026-12-15` | 2 | 26 | Preserve for owner review; PR #137 open. |
| `feature/adp-address-book-admission` | 161 | 148 | Selective recovery only; PR #123 open. |
| `feature/ci-ai-atlas-freshness-diagnostics` | 79 | 26 | Preserve as Atlas candidate; PR #136 open/draft. |
| `feature/ci-ai-durable-source-audit` | 28 | 26 | Stacked donor; unique work not yet dispositioned. |
| `feature/ci-ai-immutable-atlas-envelope` | 53 | 26 | Stacked donor; unique work not yet dispositioned. |
| `feature/ci-ai-inventory-graph-coverage` | 37 | 26 | Stacked donor; unique work not yet dispositioned. |
| `feature/commercial-license-and-repository-entitlement` | 20 | 326 | Preserve for explicit legal/product review. |
| `feature/dispatch-bound-http-artifact-publisher` | 11 | 148 | Closed-PR donor; verify recovery before owner retirement. |
| `feature/durable-ci-rerun-requests-development` | 226 | 326 | Selective semantic recovery only; highly diverged. |
| `feature/human-interaction-pages` | 26 | 148 | Preserve visual prototype for StoryBuilder review. |
| `fix/exact-run-observer-evidence` | 12 | 148 | Closed-PR donor; verify recovery before owner retirement. |

These counts are exact compare results against `5a6ffd0...`; do not mix them with older snapshots. Recheck heads, PRs, consumers, unique commits/files, and exact-head CI before any future deletion recommendation. No branch was deleted, no PR closed, and no ref rewritten.

## Exact-head workflow results

All four push-triggered workflows for `5a6ffd0...` completed successfully:

- [CiAi Exact Commit Evidence](https://github.com/TrentBest/TheSingularityWorkshop.CiAi/actions/runs/49971019083) — exact-source observation succeeded.
- [CiAi Contract Verification](https://github.com/TrentBest/TheSingularityWorkshop.CiAi/actions/runs/49971019349) — contract job succeeded.
- [Sith Policy](https://github.com/TrentBest/TheSingularityWorkshop.CiAi/actions/runs/49971019107) — workflow succeeded, but the policy remains advisory, not fail-closed enforcement.
- [Deploy CiAi Pages](https://github.com/TrentBest/TheSingularityWorkshop.CiAi/actions/runs/49971019057) — build succeeded and produced the `github-pages` artifact (29,637 bytes; artifact ID `17078406709`); deploy job was skipped by the owner-controlled gate.

A successful Pages artifact build is not a public deployment. No public Pages deployment was performed or authorized.

## PR #136 durable-audit blocker

PR #136 remains open/draft at exact head `e2da8028fe9243534dc45ee1474c591e8cb3cafb`. Its four exact-head checks previously passed, but review found a durable evidence self-consistency gap:

- `CiAiDependencyRegistrationVerificationAudit.Validate()` verifies the embedded packet digest and top-level schema/version but does not strictly parse the packet and bind its observed repository, commit SHA, run ID/attempt, workflow path, candidate ref, and observation timestamp to duplicated audit fields.
- A recomputed semantic digest is not authenticity and cannot make inconsistent provenance acceptable.
- The existing strict `CiWorkflowEvidencePacket.FromJson(...)` parser requires the host's expected required-check binding set for packets containing required-check observations. The audit currently persists the packet and digest, not that host binding set.
- Fix without weakening the strict parser or treating packet-supplied keys as host authorization. Parse with workflow trust false; bind the packet to the audit's expected identity and duplicated provenance; retain independent host-side protected-workflow revalidation. Historical approved protected ref/revision and workflow-content digests must not restore current trust on reload.
- Add adversarial tests that mutate embedded packet provenance, recompute packet and outer audit digests, and still require rejection.

Review details are recorded in the PR #136 review submission (ID 6384235273) and discussion comment [#7793627467](https://github.com/TrentBest/TheSingularityWorkshop.CiAi/pull/136#issuecomment-7793627467). No author fix has been observed at this checkpoint. Do not adopt the Atlas stack wholesale until this is resolved and revalidated on exact development SHA.

## StoryBuilder boundary

The CiAi showcase remains the read-only Publication Observatory: Source Constellation, Evidence Telescope, Diagnostic Console, Admission Airlock, and Publication Chamber. CiAi owns evidence, policy, provenance, and pipeline mechanics; StoryBuilder owns narrative continuity and scene composition; GUI/Renderer/Visualize own reusable presentation and rendering. Clearly label synthetic/demo data and unavailable live integrations. Do not imply live telemetry, authenticated admission, a complete CODE RED red-to-repair-to-green loop, or public deployment.

## Owner-controlled boundaries

No branch deletion, PR merge/closure, force-push, release, package publication, credential change, or Pages deployment occurred as part of this audit. The repository owner retains those decisions.

## Subsequent documentation checkpoint — 2026-12-17

The audit register above preserves its explicitly dated branch-comparison baseline at `5a6ffd0f11f78f507916eee506589850e977808f`. The documentation-only follow-up commit `328678a74cd048d934abbc6935c0a53e32c4bceb` received a separate exact-head push validation:

- [CiAi Contract Verification](https://github.com/TrentBest/TheSingularityWorkshop.CiAi/actions/runs/49972284900) — success.
- [CiAi Exact Commit Evidence](https://github.com/TrentBest/TheSingularityWorkshop.CiAi/actions/runs/49972284911) — success.
- [Sith Policy](https://github.com/TrentBest/TheSingularityWorkshop.CiAi/actions/runs/49972284939) — success; still advisory rather than fail-closed enforcement.
- [Deploy CiAi Pages](https://github.com/TrentBest/TheSingularityWorkshop.CiAi/actions/runs/49972284931) — build and artifact upload succeeded; deploy was skipped by the owner-controlled gate. The resulting `github-pages` artifact is ID `17079490505`, 29,635 bytes.

This later checkpoint validates the documentation commit and its Pages build; it does not refresh the branch comparison counts above, resolve PR #136's audit-packet consistency blocker, or authorize public deployment. The Pages artifact remains a build product, not a published site.
