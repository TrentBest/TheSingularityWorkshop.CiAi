<!-- The Singularity Workshop animated moniker -->
<p align="center"><a href="https://github.com/TrentBest"><img src="https://raw.githubusercontent.com/TrentBest/TheSingularityWorkshop.Visualize/development/docs/assets/moniker.svg" alt="The Singularity Workshop animated moniker" width="720" /></a></p>

# Workflow evidence outboxes and receipt ledger

## Purpose

The current `development` implementation has two distinct append-only workflow-evidence outboxes and one shared transport receipt ledger:

- `FileCiWorkflowEvidenceOutbox` persists the provider-observed `ciai.workflow-evidence.v1` envelope.
- `FileCiWorkflowEvidenceV2Outbox` persists the dispatch-bound `ciai.workflow-evidence.v2` envelope, including the host-registered required-check observations.
- `FileCiWorkflowEvidenceReceiptLedger` records receiver receipts for deliveries through the shared `ICiWorkflowEvidenceDelivery` abstraction.

These are currently parallel v1/v2 packet and outbox paths, not one consolidated writer. The v2 packet wraps the independently observed v1 run/provenance facts; it is not a replacement parser for existing v1 outbox records. The pre-release contract-consolidation issue [#128](https://github.com/TrentBest/TheSingularityWorkshop.CiAi/issues/128) tracks the required consumer inventory and safe migration.

## Delivery identity

Each delivery stores:

- Stable delivery ID
- Exact compact packet payload
- SHA-256 payload digest
- Structured SHA-256 idempotency key

The v1 idempotency identity is derived from repository, run ID, attempt, workflow ref/SHA, and checkout ref/SHA. The v2 identity additionally includes the v2 schema identity and exact candidate/workflow identity. Repeating the same attempt and bytes is a duplicate; changing the payload for the same identity is a conflict.

## Persistence and reload

Both file outboxes use append-only JSONL, exclusive file locking, disk flush, and strict checks for incomplete trailing records, malformed records, invalid payload digests, duplicate delivery IDs, and duplicate idempotency identities.

On v1 reload, the packet is reparsed against the stored repository/run/attempt and digest. On v2 reload, the caller must additionally supply the host's expected, non-empty required-check bindings; the v2 parser compares those bindings with the packet and recomputes every required-check observation from the nested provider-observed jobs. Neither outbox restores workflow-definition trust. A matching payload digest is not a substitute for current host policy.

The v2 outbox record also stores a sibling copy of the required-check binding identities. On reload, the reader now compares that copy with the identities inside the hashed packet (order-independently) and rejects any mismatch. It also recursively rejects duplicate JSON properties in the outer journal record before deserialization, preventing ambiguous last-property-wins wrapper parsing. The packet digest and host-supplied expected bindings remain authoritative; the sibling copy is a consistency check, not an independent trust source.

## Receipt semantics

The shared receipt ledger binds the receiver's receipt ID, delivery ID, idempotency key, payload digest, outcome, and receive time. Only an authenticated `Accepted` or `Duplicate` receipt that matches the exact delivery acknowledges it and suppresses replay. A `Rejected` receipt is recorded for diagnosis but does not acknowledge the delivery. Conflicting or mismatched receipts fail closed.

## Migration boundary

There is no current compatibility reader that loads a persisted v2 outbox record through the v1 outbox, or a migration utility that converts persisted v2 payloads to a successor envelope. Do not remove or rename either writer/reader until legacy payload fixtures, exact original payload-byte/digest preservation, idempotency and receipt replay, and all producer/consumer pins are covered by tests. In particular, do not deserialize and reserialize a stored payload as a substitute for preserving its original bytes.

The v2 execution-notice path currently uses capability `ciai.workflow-evidence` version `2`; changing that identity also requires coordinated host registration, durable notice, and downstream consumer migration.

## Operational boundary

The queues are durable local-filesystem journals intended for a single host process. They do not themselves authenticate the remote receiver, schedule timers, or grant repository-write authority. Transport retries must reuse the same delivery and idempotency identity.

---

<p align="center"><img src="https://raw.githubusercontent.com/TrentBest/FSM_API/master/Documentation/Branding/TheSingularityWorkshop.png" alt="The Singularity Workshop" width="240" /></p>
