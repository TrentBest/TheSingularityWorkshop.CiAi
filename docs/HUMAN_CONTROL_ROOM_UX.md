# Human Control Room — Pages UX Direction

**Status:** interactive visual prototype and product direction; not a live approval system.

## Product purpose

CiAi Pages should make the human-in-the-loop path the primary experience. The visitor is not asked to operate the CI engine or understand its internal Cogs. The interface presents the smallest useful explanation of a pending decision, the exact evidence behind it, and the precise authority being requested.

The primary landing destination is a **Human Control Room** with a prioritized decision queue. Architecture exploration, capability maps, and synthetic lifecycle walkthroughs remain secondary learning surfaces.

## Primary screen

### 1. Decision queue

The first viewport answers:
- How many decisions need attention?
- Which one is most urgent, and why?
- What is blocked while the decision is pending?
- Is this a real item backed by a current projection, or a clearly labeled demonstration fixture?

Each queue item has a short human-readable title, repository, requested operation, risk/impact, age/freshness, and a plain-language reason it needs a human. Do not use an unexplained traffic-light color as the status.

### 2. Decision workspace

Selecting an item opens one coherent review workspace:

1. **What changed?** A short explanation written for a reviewer, with affected files and scope.
2. **Why is this here?** The originating task/request, agent identity, and causal link to the current candidate.
3. **What did CiAi verify?** Separate evidence rows for exact source identity, diff completeness, required checks, policy evaluation, and dependency readiness. Each row links to its authoritative source.
4. **What remains unknown?** Missing, stale, contradictory, unavailable, skipped, or incomplete evidence must be explicit and must not be summarized as green.
5. **What am I authorizing?** Repository, base SHA, candidate SHA, target ref/branch, allowed operation, path scope, capabilities, expiry, and any limits. The human must not approve an ambiguous or broader action.
6. **What happens next?** State the immediate next step and what will not happen.

### 3. Unified change review

Use one continuous, ordered diff artifact rather than side-by-side panes:
- unchanged context: neutral/black;
- removed/previous content: green;
- added/current content: red.

Preserve file path, hunk header, and old/new line positions. Show a completeness summary and explicitly list files for which the provider did not return a textual patch. Never synthesize missing diff content.

### 4. Decision actions

Actions should be explicit and scoped: **Approve this exact operation**, **Request changes**, or **Reject**. The confirmation step repeats the exact target, candidate SHA, operation, and scope. Approval is a one-operation authorization receipt, not a persistent permission grant.

A green CI result, a policy pass, an agent suggestion, or a prior approval is not authorization. Revalidate evidence and authorization at the host boundary immediately before a consequential operation. Pages itself remains read-only; it may present a decision request but must not dispatch, mutate, merge, publish, release, or deploy.

## Status vocabulary

Keep independent dimensions separate:
- lifecycle: working, awaiting human approval, disabled only when authoritative disablement is present, unknown/unavailable;
- evidence: complete, incomplete, stale, mismatched, failed, unavailable;
- dependency: ready, waiting, building, failed, stale, unknown/unavailable;
- authorization: not requested, requested, approved for exact scope, rejected, expired, consumed.

Never collapse these into one boolean or one generic green badge.

## Interaction principles

- One obvious next action; advanced detail is progressively disclosed.
- Use plain language first and technical provenance immediately available.
- Show exact SHA and source links where they support a decision; do not force a reviewer to copy/paste identifiers to understand the request.
- Distinguish real provider data from fixtures at every entry point.
- Use accessible text and icons in addition to color, keyboard navigation, focus states, responsive layout, and reduced-motion support.
- Keep the reviewer in one workspace; avoid sending them across many tabs to reconstruct context.
- Show a useful unavailable/error state rather than an empty panel or optimistic default.

## Prototype boundary

The Pages prototype may use synthetic fixtures to demonstrate layout and local interaction. Every such screen must be visibly labeled **SIMULATION — SYNTHETIC DATA**. Local Approve/Request changes/Reject interactions may demonstrate confirmation and state transitions only; they must never call GitHub or imply that a real authorization was recorded.

## Architecture alignment

The future live view consumes a single immutable, versioned, validated projection. It does not create a parallel status model. GitHub remains authoritative for CI facts; CiAi owns evidence normalization and policy evaluation; FSM_Execution remains authoritative for ADP lifecycle; the trusted host enforces human authorization. GUI/Blazer owns reusable presentation components. The Pages shell is a read-only projection.

Coordinate this UX slice with CiAi #62 (Pages dashboard/projections), #61 (AD status contract), #54 (dependency aggregation), and #91 (Pages capability/host lifecycle). Do not duplicate their contracts or imply that the visual prototype completes their implementation.
