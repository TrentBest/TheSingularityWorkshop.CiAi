# CiAi human interaction surface

**Status:** The Pages experience includes an illustrative interaction prototype. The shared runtime contract, authenticated messaging transport, cross-device identity/session service, live repository telemetry, and host adapters are not implemented by this page.

## The declaration is host-neutral

The intended fluent declaration is illustrated by:

```csharp
CiAi.WithAutonomousDevelopmentPipeline("ExamplePipeline", "WorkshopCiAiGui");
```

**This exact fluent method is a target API, not a claim about the current implementation.** The current repository composition documentation describes the existing optional ADP declaration separately. The target GUI name identifies a presentation implementation. It does not require the GUI to run on the machine executing the pipeline, nor does it imply a local-only desktop application. A trusted host may route the same interaction contract to a WebApp, AnyApp desktop installation, or another enrolled device. The declaration alone does not establish identity, transport, permissions, or a connected client.

## One interaction surface, distinct intents

The human-facing experience should make these intents explicit:

1. **Direct agent conversation** — ordinary, unbranded conversation with the repository's CiAi agent. A message asks a question or provides context; it does not silently become a work order.
2. **Request AI work** — an explicit task request. The host converts it into a bounded, correlated proposal with repository, branch/base, scope, budget, and policy context. It remains a proposal until independently authorized.
3. **Review a decision** — inspect exact proposed changes, evidence, policy, and consequences; then approve, reject, or request changes through the trusted host's authorization boundary.
4. **Inspect evidence** — view build, test, error, artifact, and provenance records without confusing model interpretation with provider facts.
5. **Resume a session** — recover the active repository, conversation/task references, decisions, and relevant evidence from another enrolled host.

A visual label or mode switch is not an authorization mechanism. A message from a user, an LLM response, and a provider observation must remain distinguishable records with their own provenance.

## Minimum shared presentation contract

The GUI implementation should consume a host-neutral view model rather than own repository authority. Its first useful surface should expose:

- enrolled repositories and their current observed state;
- build, test, error, and exact-run evidence reports;
- a selected repository's direct conversation and explicit work-request mode;
- pending human decisions with exact scope and evidence;
- task/session continuity and a clear indication of what is local, remote, synchronized, stale, or unavailable.

The view model should carry stable IDs, repository identity, timestamps, source/provenance, completeness, and explicit unknown states. A missing feed is not a green state. The UI must label synthetic/demo content and never present it as live telemetry.

## Continuity and device handoff

A session should be represented by stable server-side identity and references, not by one browser tab's memory. The host-neutral session envelope should include a schema version, session ID, owner identity, active repository, conversation/task IDs, last acknowledged event cursor, and references to evidence and pending decisions. Credentials and provider tokens must not be embedded in an exportable session envelope.

The first Pages prototype offers a manual JSON export/import to demonstrate portable context. This is not cross-device synchronization, authentication, or a durable remote session service. A later host service must authenticate the user and device, authorize repository access independently on every host, persist events durably, and reconcile concurrent updates. A client must be able to reconnect from an acknowledged cursor without duplicating messages or losing decisions.

The first typed stream slice is intentionally smaller than a transport: `CiAiHumanInteractionEvent` binds an immutable attributed message to a session, conversation, host-assigned positive sequence, and event ID. `CiAiHumanInteractionAcknowledgement` records the highest contiguous sequence processed by that client, scoped to the same session and conversation. `FileCiAiHumanInteractionEventStore` now provides an append-only local durable store with event-ID idempotency, conflicting-ID and duplicate-sequence rejection, payload-digest verification, and ordered replay after a cursor. `FileCiAiHumanInteractionAcknowledgementStore` persists a monotonic cursor only when the event store proves every sequence through that cursor exists; it rejects gaps and backward movement. The trusted host still owns sequence allocation, authentication, authorization, delivery/retry scheduling, identity, and the decision to expose any stream to a client. These file stores are host-side primitives, not a network service or multi-device sync implementation. A reconnect can replay strictly after the last durably acknowledged contiguous sequence, and a client must not acknowledge across a gap.

## Human authority and trust boundaries

- CI providers remain authoritative for workflow execution and run evidence.
- CiAi correlates evidence, applies declared policy, and presents bounded work context.
- The LLM proposes text or work; its output is untrusted.
- The GUI renders and collects intent; it does not grant authority.
- The trusted host authenticates the human, checks entitlement and scope, and enforces approval before consequential operations.
- Device enrollment and session restoration do not transfer credentials or broaden permissions.
- Direct chat never implies permission to write, dispatch, merge, release, deploy, or delete.

## First implementation slice

The Pages prototype demonstrates repository selection, evidence tabs, direct-chat versus explicit-work-request modes, a human decision desk, and portable session export/import. All data is synthetic and all message actions are local-only. It deliberately does not pretend to connect to GitHub, an LLM, AnyApp, or a remote session service.

The next implementation slice is one authenticated host adapter with a durable event stream and explicit delivery/acknowledgement semantics. Keep the adapter narrow: one repository, one conversation stream, one identity provider, and no repository-write authority until the host's independent approval path is proven. Do not build a generalized multi-device messaging platform before a single host can safely deliver, acknowledge, resume, and audit one conversation/task stream.
