# Ecosystem Atlas Pages contract

**Status: design contract for the Pages consumer; not a live data feed or deployed Atlas.**

The Atlas is a read-only view over CiAi's accepted ecosystem observations. It must show the boundary of what CiAi has actually observed, not turn a partial graph into an apparently complete picture. The existing arrival experience remains the front door; the Atlas is the next navigable layer.

Related implementation and coordination:
- [Dashboard and embeddable projections](https://github.com/TrentBest/TheSingularityWorkshop.CiAi/issues/62)
- [Federated dependency registration](https://github.com/TrentBest/TheSingularityWorkshop.CiAi/issues/102)
- [Repository build graph model](REPOSITORY_BUILD_GRAPH.md)
- [GUI directed-graph renderer](https://github.com/TrentBest/TheSingularityWorkshop.GUI/pull/91)

## 1. The map has three different boundaries

### Known territory

Known territory consists only of canonical repository identities and relationships supported by accepted source registrations. Every repository node and dependency edge must retain its source provenance. A repository can be known even when its own outgoing declarations have not been observed; that does not make its dependencies known.

### Discovery frontier

The frontier is the boundary between accepted observations and everything not yet established. A missing node or edge beyond the frontier is **unknown**, not absent. The UI must not draw a closed world, imply that all repositories have been discovered, or describe an unobserved relationship as nonexistent.

The current `CiAiEcosystemGraphSnapshot.FromLedgers(...)` deliberately reports `Partial` coverage. It projects only the supplied accepted ledgers. A complete claim requires a separate authoritative repository inventory plus verified source coverage for every inventory entry. Merely knowing a repository exists in an inventory does not prove that its outgoing declarations were observed.

The stacked [PR #133](https://github.com/TrentBest/TheSingularityWorkshop.CiAi/pull/133) candidate implements `CiAiEcosystemGraphSnapshot.FromInventory(...)`. It reports `CompleteForInventory` only when the trusted inventory is complete and every inventoried repository has exactly one current-process verified ledger whose retained audit matches the ledger's repository, source SHA, and source run/revision. `FromLedgers(...)` remains `Partial`. The snapshot carries inventory provider identity, revision, and evidence digest; out-of-scope source ledgers are listed separately and excluded, while dependency targets outside the inventory remain endpoints rather than observed sources. This is complete source coverage for one named installation inventory, not a claim about the global GitHub ecosystem. Exact-head CI for `d1265456b5b60eabee95461cb845f5ad53fc9c7c` passed Contract Verification, ADP First Live Loop, Cog Ecosystem Integration, Pages build, and Sith Policy. The Pages deploy job was skipped as intended for a pull-request validation run. PR #133 remains draft and stacked on PR #131.

### ADP territory

ADP membership is an explicit cluster declaration, represented independently from dependency adjacency. A repository does not become an ADP member because it is nearby in the layout, depends on a member, or is depended upon by a member. Cluster identity, title, and exact member set must come from accepted cluster definitions.

## 2. One graph, multiple evidence layers

Keep these projections distinct:

1. **Configuration:** accepted repository declarations and their directed relationships.
2. **Execution:** concrete operations and dependency expansions for a selected pipeline or task.
3. **Evidence:** exact provider-observed commits, runs, attempts, jobs, artifacts, and validated outcomes.
4. **Lifecycle:** FSM_Execution/host-authoritative ADP lifecycle state.

The Atlas may compose these layers for presentation, but it must not collapse their authorities into one status. In particular, a green CI result is not an ADP lifecycle state, dependency readiness is not a build result, and neither is human authorization.

Each visible claim must be traceable to the layer that owns it. Unknown, stale, incomplete, conflicting, inaccessible, or mismatched observations remain visibly unavailable or qualified; they never become success by default.

## 3. Focused and global navigation

The initial Atlas should support two navigational scopes:

- **Repository neighborhood:** center a selected focal repository and show its observed direct dependencies, observed dependents where accepted inbound registrations exist, and explicit ADP clusters. Label traversal direction and relationship kind. This view may be useful with partial coverage.
- **Discovered ecosystem:** show the connected set of accepted observations available to the snapshot, while displaying the partial-coverage frontier prominently. Do not title it "all repositories" or "complete ecosystem" unless the inventory and source-coverage proof actually establish that claim.

The focal repository remains visible even if no ledger for it has been supplied. Its outgoing dependency set is then unobserved, not empty.

## 4. Build terraces and blocker paths

A build terrace is a local exploration of dependency readiness, not automatically a global execution plan.

- A focused neighborhood may explain observed blockers and show independent observed upstream work.
- A blocker path must follow actual directed declarations and identify the exact source registration and evidence behind every step.
- Optional, tooling, fallback, and required edges must remain distinguishable.
- Cycles and ambiguous declarations produce diagnostics and no executable topological order.
- A global build sequence is authoritative only when the applicable repository inventory is complete, every in-scope source declaration is verified at an exact SHA, graph validation succeeds, and the selected build policy is known.
- If those conditions are not met, show a **partial/local exploration** with its limitations; do not emit global parallel waves or imply that the displayed sequence is exhaustive.

Independent work can continue while a consumer is blocked. The UI should show that fact only when the independent node and its relevant evidence are actually observed.

## 5. Provenance envelope for a published projection

The Pages data adapter should publish one versioned projection envelope derived from a validated immutable snapshot. At minimum, the envelope needs:

- schema identifier and projection creation timestamp;
- canonical focal repository;
- graph snapshot identity/digest;
- coverage state and an explicit explanation of why it is partial or complete;
- authoritative inventory identity/revision/digest when available;
- observed source repository identities, exact source SHAs, source revisions, and accepted registration identities;
- repository nodes, typed directed edges, and explicit ADP clusters;
- validation diagnostics and excluded/rejected observations, without exposing secrets or private payloads;
- freshness policy and per-source freshness facts.

The graph snapshot exposes schema, focal repository, nodes, edges, observed source repositories, coverage state, inventory provenance (for `CompleteForInventory`), out-of-scope source diagnostics, and a first-class source manifest. Each manifest entry retains the canonical source repository, exact source SHA, source revision, accepted registration IDs, and observation timestamp; it excludes raw evidence packets and protected-workflow trust internals. The draft PR #135 stack now also introduces `CiAiEcosystemGraphProjectionEnvelope`: a versioned public-safe projection with explicit coverage explanation, inventory provenance when applicable, ordered graph/source facts, projection timestamp, and a SHA-256 semantic digest. The digest is derived from a stable JSON payload and deliberately excludes projection time, so identical graph semantics retain identity across publication times and renderer/layout changes. It is a deterministic identity/corruption check, not a signature or proof against an actor who can rewrite both payload and digest. Its reader rejects duplicate JSON properties recursively, unsupported schema identifiers, unknown JSON members, and digest mismatches; it validates source-manifest and inventory provenance shapes. Contract tests cover round-trip identity, time-independent digest, duplicate properties, unsupported schema, and tampering. This is the first envelope slice—not the full publication contract: deterministic validation diagnostics and freshness facts/policy were still outstanding at the initial envelope stage; the follow-on PR #136 candidate now adds derived, public-safe projection diagnostics and policy-bound freshness facts. Host-side revalidation orchestration remains outstanding. The follow-on PR #136 candidate now integrates the explicit freshness policy into the immutable projection envelope. The freshness-aware Create overload requires a caller-supplied policy and evaluation time; it emits one exact-source-bound fact per observed source, retains policy ID/maximum-age/evaluation time, serializes the facts, and includes them in the semantic digest. Current-observation readiness is explicit (`Fresh`, `Qualified`, `NoObservedSources`, or `NotEvaluated`) and remains separate from structural `Partial` / `CompleteForInventory` coverage. The legacy Create overload makes no freshness assertion (`NotEvaluated`); projection time is never substituted for observation or evaluation time. Envelope validation checks fact cardinality, unique/canonical source identity, exact source SHA/revision/observation binding, policy binding, enum validity, and readiness consistency. The latest follow-on hardening also validates every deserialized graph node and edge for required identity/display fields, supported node/edge kinds, repository URL and focal-node consistency, valid relationship ordering, endpoint references, uniqueness, and canonical collection order. Contract tests cover freshness-aware round-trip, projection-time-independent identity, policy-sensitive identity, and empty-source readiness. Exact-head PR-event validation for `5243672473486f215535cd5ea55aea45e9a11085` passed Contract Verification ([49459706388](https://github.com/TrentBest/TheSingularityWorkshop.CiAi/actions/runs/49459706388)), ADP First Live Loop ([49459706453](https://github.com/TrentBest/TheSingularityWorkshop.CiAi/actions/runs/49459706453)), and Cog Ecosystem Integration ([49459706379](https://github.com/TrentBest/TheSingularityWorkshop.CiAi/actions/runs/49459706379)); the Pages artifact build succeeded and deployment was skipped ([49459706385](https://github.com/TrentBest/TheSingularityWorkshop.CiAi/actions/runs/49459706385)). **Observation-time contract decision:** accepted source ledgers and their durable verification audits require a real, non-default `ObservedAt`; the public source manifest preserves that required timestamp. A missing timestamp therefore cannot enter the accepted graph projection and must never be synthesized from projection time, evaluation time, or file modification time. `CiAiEcosystemGraphFreshnessPolicy.Evaluate(..., observedAt: null, ...)` still returns `Unknown` as a defensive classification for callers evaluating an unaccepted observation, but `Unknown` is not currently a valid accepted-source manifest state. The PR #136 candidate now has a contract test for rejection of a default manifest timestamp. If the product later needs to retain unverified/undated observations, that must be a separate explicit input state and diagnostic—not a weakening of the verified-source audit invariant. The PR #136 candidate now emits deterministic diagnostics for partial coverage, unevaluated/no-source freshness, stale/unknown/future-dated source facts, and out-of-scope source ledgers. Each diagnostic has a stable code, severity, subject, fixed safe message, canonical code/subject ordering, and strict validation against accepted payload facts; diagnostics round-trip and participate in the semantic digest. This is a derived diagnostic set for accepted projection facts: malformed inputs still fail closed through validation exceptions rather than being converted into serialized diagnostic envelopes. Adversarial malformed-payload coverage and broader host-side revalidation remain outstanding; these changes are candidate-branch work and are not yet part of `development` or a deployed Atlas.

A digest must be computed from a documented canonical serialization of the complete projection envelope. Do not hash renderer output and call it graph identity: layout changes must not change semantic graph identity.

## 6. Pages interaction sequence

1. **Arrival:** retain the existing CiAi introduction and its explicit synthetic/demo labels.
2. **Atlas:** enter the observed ecosystem map; show coverage and the discovery frontier before inviting exploration.
3. **Repository story:** select a node to inspect declarations, accepted inbound registrations, exact source revisions, builds, and evidence in chronological order.
4. **Investigation:** select a blocked consumer and traverse its observed blocker path, with each edge opening its provenance.
5. **Parallel work:** reveal independently observed work without implying that it belongs to the blocked dependency chain.
6. **Terraces:** offer a local dependency build exploration first; expose a global sequence only when its inventory and graph prerequisites are satisfied.

The generic graph renderer remains GUI-owned. CiAi owns graph semantics, coverage, provenance, selection metadata, and the data adapter. The Pages site consumes the GUI renderer; it must not grow a second SVG layout engine.

## 7. Public-data and accessibility constraints

- Pages is read-only: no dispatch, repository mutation, approval, merge, package publication, release, or application deployment.
- Publish only safe public metadata. Never expose credentials, private prompts, raw logs, private issue text, or model reasoning.
- Every repository node links to its canonical repository; every evidence link opens the exact source/run/attempt where available.
- Distinguish required, optional, tooling, fallback, and ADP-membership relationships using labels and accessible semantics, not color alone.
- Provide keyboard navigation, descriptive accessible names, responsive layouts, reduced-motion behavior, and a useful static fallback.
- Animations may clarify traversal or selection, but must never imply fresh activity or live connectivity that the data does not establish.

## 8. Delivery sequence and honest status

1. **Contract and fixtures:** define the projection envelope, canonical digest, coverage rules, and deterministic fixtures for partial discovery, missing source ledgers, cycles, diamonds, explicit clusters, stale evidence, and blocker paths.
2. **Snapshot adapter:** produce the Pages JSON projection from accepted ledgers and verified inventory/evidence inputs. Do not use repository search results or a hand-maintained list as authoritative inventory.
3. **GUI integration:** consume the GUI-owned directed-graph renderer using the exact supported renderer contract; keep a static accessible fallback.
4. **Atlas UI:** implement focused/global scopes, frontier visualization, provenance details, and blocker investigation.
5. **Build terraces:** implement local planning, then global planning only after complete-inventory and graph-validity gates exist.
6. **Verification:** validate JSON schema, deterministic digest, safe public fields, fixture coverage, keyboard/reduced-motion behavior, and Pages artifact integrity in CI.
7. **Publication:** use the repository's trusted Pages workflow only after owner-reviewed integration. PR builds may validate and upload artifacts but must not deploy.

**Current truth:** inventory acquisition and inventory-to-graph coverage construction are implemented on the PR #133 candidate branch. The `GitHubInstallationRepositoryInventoryProvider` retrieves every page of a GitHub App installation inventory, reconciles `total_count`, rejects duplicate/invalid identities and incomplete pagination, and records a trusted monotonic inventory revision plus a SHA-256 digest of observed page payloads. `FromInventory(...)` then requires exactly one current-process verified ledger for every inventory source and carries inventory provenance into a `CompleteForInventory` graph snapshot. PR #133 exact-head CI passed; it remains a draft stacked on PR #131 and neither candidate is part of `development`. The initial immutable projection envelope and semantic digest are implemented on the PR #135 candidate branch; PR #136 now adds policy-bound per-source freshness facts and explicit current-observation readiness to that envelope. Deterministic serialized diagnostics, complete strict deserialization validation for every graph node/edge field and canonical collection ordering, host-side revalidation orchestration, GUI renderer integration, Atlas UI, global build planner, and live Atlas feed remain unimplemented or unvalidated. This contract does not claim a deployed Atlas.
