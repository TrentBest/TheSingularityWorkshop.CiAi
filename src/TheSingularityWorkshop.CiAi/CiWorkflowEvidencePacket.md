<!-- The Singularity Workshop animated moniker -->
<p align="center"><a href="https://github.com/TrentBest"><img src="https://raw.githubusercontent.com/TrentBest/TheSingularityWorkshop.Visualize/development/docs/assets/moniker.svg" alt="The Singularity Workshop animated moniker" width="720" /></a></p>

# CiWorkflowEvidencePacket

**Contract:** `ciai.workflow-evidence.v1`

## Purpose

`CiWorkflowEvidencePacket` is the single canonical `ciai.workflow-evidence.v1` envelope for one exact GitHub Actions workflow run attempt. It binds provider-observed run/job facts to a separately validated `ciai.workflow-provenance.v1` record and can carry host-registered required-check observations in the same envelope. It is not a release authorization and it does not turn an LLM proposal into permission to write to a repository.

## Identity boundaries

The packet preserves three distinct identities:

- **Workflow definition:** `workflowPath`, `workflowDefinitionRef`, and `workflowDefinitionSha` identify the trusted workflow that executed.
- **Event:** `eventName`, `eventRef`, `eventSha`, and optional PR head/base fields identify the triggering event.
- **Candidate checkout:** `candidateRef` and `candidateSha` identify the code actually tested. For ordinary push/PR runs the checkout must match the event commit. A separately checked-out feature candidate requires explicit, verified checkout evidence from the trusted dispatch path.

The PR source head is not silently substituted for the PR merge-event SHA. The workflow-definition SHA is never treated as the candidate SHA.

## Construction and validation

Use `FromCollections` when run and job facts were collected from GitHub. Use `FromValidatedProvenance` only after the provenance bytes have been independently parsed and digest-checked. `FromJson` validates the exact repository, run ID, attempt, payload digest, and host workflow-trust decision.

A packet is successful only when discovery and job collection are complete, the run is terminal and successful, every observed job succeeded, the workflow definition is trusted, and candidate checkout identity is verified. Missing, duplicate, stale, mismatched, or incomplete evidence fails closed.

## Host-registered required checks

The same v1 envelope may include a `requiredChecks` array. Before dispatch,
the trusted host registers stable check keys and exact provider job names.
`WithRequiredChecks` matches those bindings against the observed run attempt:

- exactly one job match records its provider ID, status, conclusion, evidence
  URL, and timestamps;
- no match is retained as `missing`;
- multiple matches are retained as `ambiguous`.

Missing and ambiguous checks remain explicit and make the evidence incomplete.
On receipt or durable reload, the host must provide its expected bindings again.
The parser recomputes observations from the provider job list and rejects a
changed binding set or altered observation. A packet cannot define its own
trusted required-check set.

Legacy pre-release v1 packets without `requiredChecks` remain readable. New
dispatch-bound publication uses the same v1 envelope with required checks
included; there is no nested v1 packet or second evidence schema.

Schema: [ciai.workflow-evidence.v1.schema.json](../../schemas/ciai.workflow-evidence.v1.schema.json).

## Durable reload

The serialized packet contains evidence, not authority. Reloading from the outbox deliberately sets `WorkflowDefinitionTrusted = false`; the host must re-evaluate trust from current policy before acting on it. Required-check bindings are also re-supplied from the trusted dispatch record and verified against the packet. A valid SHA-256 digest proves byte integrity, not that the sender or workflow is trusted.

## Related implementation

- [CiWorkflowProvenanceRecord](CiWorkflowProvenanceRecord.md)
- [CiTestResultReport](CiTestResultReport.md)
- [CiWorkflowEvidenceOutbox](CiWorkflowEvidenceOutbox.md)

---

<p align="center"><img src="https://raw.githubusercontent.com/TrentBest/FSM_API/master/Documentation/Branding/TheSingularityWorkshop.png" alt="The Singularity Workshop" width="240" /></p>
