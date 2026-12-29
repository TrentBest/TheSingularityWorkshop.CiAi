<!-- The Singularity Workshop animated moniker -->
<p align="center"><a href="https://github.com/TrentBest"><img src="https://raw.githubusercontent.com/TrentBest/TheSingularityWorkshop.Visualize/development/docs/assets/moniker.svg" alt="The Singularity Workshop animated moniker" width="720" /></a></p>

# CiAi semantic stack: ProtocolAi and GrammarAi

## Purpose

CiAi owns the semantics of continuous integration. ProtocolAi supplies stable integer-backed identities for those semantics; GrammarAi supplies generic grammar and structure representations. CiAi composes the two into a CI-specific vocabulary, a production grammar, and a versioned workflow-plan structure.

The dependency direction is intentional:

- **ProtocolAi** defines vocabulary identities and immutable protocol definitions. It does not own CI policy, provider communication, command execution, or authorization.
- **GrammarAi** represents generic productions and typed structures, validates graph shape, and encodes/decodes bounded integer-first proposals. Its resolver is supplied by the host; GrammarAi does not load ProtocolAi or interpret CI meaning.
- **CiAi** owns the CI vocabulary, grammar, workflow-domain catalog, plan validation, evidence semantics, and CI-specific constraints.
- **CommandAi** represents bounded atomic-command intent. A valid CI grammar or command proposal does not prove permission or execution.
- **FSM_Execution/host** owns live-state validation, approval, authorization, replay/delivery, dispatch, and execution control.
- **Provider adapters/runners** remain authoritative for provider-side execution and observed run facts.

## Protocol vocabulary

`CiWorkflowProtocolCatalog` creates a set of CiAi-owned `ProtocolDefinition` instances. **Each definition is one semantic category**; its `ProtocolSymbol` IDs are local to that category, and `ProtocolReference` carries both the definition ID and member ID. The categories cover workflow fields, repositories, triggers, workflow steps, conditions, workflow domains, evidence kinds, actions, outcome states, and the typed references used by the workflow structure.

Known vocabulary values encode as integer references. Unrecognized application data remains a literal; it is not silently promoted into a new stable symbol. Symbol IDs are owned by CiAi and must not be reassigned to a different meaning.

The request-scoped `CiWorkflowVocabularySnapshot` provides a digest-bound view of exposed members. Disabled members are omitted from its model-facing description and rejected by the resolver; unknown categories and unknown members remain distinguishable. The snapshot is a vocabulary boundary, not an authorization grant.

The vocabulary is descriptive. The identity `publish` does not grant publication permission; `succeeded` does not establish that a provider run succeeded; and an `approval-requirement` identity is not an approval receipt.

## Workflow grammar

`CiWorkflowGrammarCatalog` builds a GrammarAi `GrammarDefinition` over protocol-qualified terminals from multiple semantic categories. The grammar represents recipe token composition: workflow fields, trigger values, a sequence of step kinds, conditions, workflow domains, dependencies, evidence kinds, and action kinds.

GrammarAi does not parse arbitrary text. The production grammar is a structural contract over known vocabulary terminals; dynamic values and CI-specific rules remain CiAi-owned. The host supplies the resolver that checks references against the exact active category set. A missing category or member identity is reported as unresolved; successful identity resolution does not prove semantic compatibility, session exposure, or permission.

## Versioned workflow structure — implemented vertical slice

`CiWorkflowGrammarMap` defines a separate GrammarAi `GrammarStructureDefinition` for a versioned CI workflow plan. It models a workflow root, repeated ordered steps, triggers, dependencies, typed input/output declaration nodes, required action and condition references, declared capabilities, side effects, expected evidence roles, and outcome roles.

`CreateProposal` first applies CiAi's semantic `CiWorkflowPlanValidator`, then maps the accepted plan into a bounded GrammarAi graph and serializes it with `GrammarStructureProposalCodec`. `ValidateProposal` invokes GrammarAi deserialization/structural validation and additionally checks the active schema identity/version, codec wire version, vocabulary snapshot digest, step correlation, graph ownership, dependency references, and acyclic dependency constraints. Schema identity/version, codec wire version, and vocabulary snapshot digest are distinct values.

The AI-facing proposal is integer-first for registered vocabulary references and is resolved against the exact active versioned definition and request snapshot. The deterministic contract fixture exercises a real restore → build → test → package proposal. Tests cover graph composition, ordered repeated steps, typed declarations, category-qualified references, exposure rejection, wrong-category references, stale schema and wire versions, malformed/oversized payloads, orphan steps, dependency cycles, and deterministic round trips.

This slice validates a structured representation of a CiAi workflow plan. It does **not yet** provide a general inverse mapper from arbitrary GrammarAi graphs into `CiWorkflowPlanDraft`, translate a grammar proposal directly into a CommandAi atomic command, or execute provider operations. The separate AiCi CommandAi/1 builder composes bounded repository-operation intent; it does not confer host authorization. Existing GitHub Actions workflows remain authoritative.

## CiAi semantic validation

`CiWorkflowPlanValidator` remains responsible for concrete plan values and domain semantics, including stable plan/step IDs, known workflow domains, valid conditions, dependency references, duplicate/self-dependencies, and cycles. GrammarAi structural validity is necessary for a well-formed graph but is not a substitute for this semantic validation. Neither layer emits execution authority.

## Source revisions

CiAi pins the ProtocolAi and GrammarAi source revisions as Git submodules so development and CI consume explicit commits rather than an unbounded floating dependency:

| Dependency | Exact source commit | Purpose |
|---|---|---|
| ProtocolAi | `ba3eeda371f43b272d470181ed7268dde749b34c` | Stable CI vocabulary identities |
| GrammarAi | `028b1d1f707e3e0614c680d6fc4a556424e2e02a` | Production grammar, typed structure, and proposal codec |

The pins are visible in `CiWorkflowGrammarMap`, the submodule gitlinks, and contract verification. The integration harness executes the portable ProtocolAi manifest against its exact submodule checkout. The project and package-consumer smoke test reference the source dependencies. CI packs the source dependencies and CiAi into an isolated local feed before restoring the external CiAi package consumer; package creation is not publication.

## Trust boundary

Protocol identity resolution, grammar construction, graph validation, and plan validation are not authorization. A publish/deploy proposal remains untrusted intent. The host must revalidate the exact repository and source revision, apply owner policy, obtain any required candidate-bound approval, and record the actual provider outcome. Missing, unknown, skipped, cancelled, blocked, failed, and successful evidence remain distinct.

---

<p align="center"><img src="https://raw.githubusercontent.com/TrentBest/FSM_API/master/Documentation/Branding/TheSingularityWorkshop.png" alt="The Singularity Workshop" width="200" /></p>
