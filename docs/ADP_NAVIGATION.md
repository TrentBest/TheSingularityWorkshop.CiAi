# ADP Control Room navigation contract

**Canonical destination:** https://trentbest.github.io/TheSingularityWorkshop.CiAi/#adp

## Requirement

Every public GitHub Pages experience that participates in, presents, or embeds CiAi must expose a visible, persistent navigation link to the Autonomous Development Pipeline (ADP) Human Control Room.

Use a consistent human-readable label such as **ADP Control Room** or **Autonomous Development Pipeline**. Put it in the site's primary navigation where one exists; otherwise place it in the site's primary header or landing-page action area. Do not hide the only entry in a README, footer-only link, or deeply nested documentation page.

The link should open the central control room directly, not merely the CiAi repository source:

```html
<a href="https://trentbest.github.io/TheSingularityWorkshop.CiAi/#adp">
  ADP Control Room ↗
</a>
```

The `#adp` deep link opens the Human Control Room view directly. The central site remains the canonical destination; participating sites should not fork or recreate its decision queue, evidence model, authorization UI, or status vocabulary.

## What counts as a participating site

Apply this convention to a Pages site when any of the following is true:

- CiAi provides or is planned to provide that repository's CI evidence observation.
- The site embeds or presents CiAi-owned status, badges, evidence, dependency readiness, or ADP projections.
- The repository is enrolled in the ADP ecosystem and its Pages experience is a human-facing entry point to that work.

A repository being listed as a possible future pilot is not proof that it is already integrated. Keep the inventory explicit and distinguish active, planned, and not-yet-verified participation.

## Trust and UX boundaries

- The link is navigation only; it does not grant authority.
- The control room is read-only. A visible decision request is not itself an approval or execution.
- Every consequential approval remains scoped to the exact repository, candidate SHA, operation, target, and limits, and is enforced by the trusted host.
- The UI must distinguish live validated projection data from synthetic fixtures and unavailable/stale evidence.
- Participating sites should preserve their own design systems while making the ADP entry easy to find and keyboard accessible.

## Current CiAi Pages implementation

The CiAi landing page provides a primary-navigation link, a hero action, and an ADP showcase describing the Command Center, Review Workspace, and Ecosystem Map. The canonical `#adp` route opens the Human Control Room directly.

The current review interaction remains a clearly labeled synthetic UX prototype. The production dashboard must consume the single validated projection tracked by [CiAi #62](https://github.com/TrentBest/TheSingularityWorkshop.CiAi/issues/62); it must not invent a parallel state model.

## Rollout

Track participating repositories and their Pages entry points in CiAi #62. Coordinate each consumer's implementation through that repository's own issue/PR. Do not make silent cross-repository edits or assume a site is integrated because it links to CiAi.
## Evidence contract engineering

The V1 CI workflow evidence wire boundary, current producer/host responsibilities, trust invariants, and staged extraction criteria are documented in [CI workflow evidence V1: contract boundary and extraction plan](CI_WORKFLOW_EVIDENCE_CONTRACT_BOUNDARY.md). Treat it as an implementation plan and source-backed boundary audit, not as proof that a standalone consumer assembly or authenticated end-to-end flow already exists.
