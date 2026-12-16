# ADP repository address book and admission

**Status:** the pure admission evaluator, typed enrollment contracts, and single-host file-store reference implementation are present on `development` and covered by the CiAi contract harness. This is not a production ADP admission service. The authenticated host, production signed-proof verifier, shared transactional store, and end-to-end no-side-effect proof remain integration gates.

## Product boundary

CiAi is the control plane and evidence/policy component. The commercial product is access to a governed Autonomous Development Pipeline (ADP): a durable pipeline coordinating work across an explicitly enrolled set of repositories.

An ADP is a CiAi-owned product entity with one authenticated licensee owner and an authoritative address book of participating repositories. It is not a GitHub organization, GitHub App installation, Profile, or repository manifest.

A repository does not become a member because it appears in a dependency graph, manifest, workflow event, webhook payload, GitHub App installation, or discovery result. Each repository requires an explicit, authorized enrollment.

## Identity and authorization

The consumer integration should be minimally intrusive:

1. The user authenticates with GitHub through the authenticated host.
2. The host obtains the provider issuer and immutable GitHub subject ID from the authenticated provider response, never from caller-supplied fields.
3. The host resolves the verified external identity binding through Profiles to a stable opaque ProfileId. Profiles owns provider-neutral identity, claims/provenance metadata, and disclosure. It does not own credentials, authentication, account-link authorization, or entitlements.
4. The host verifies the user's current GitHub permission for the exact repository and requested operation. Do not rely on cached write access as a permanent grant.
5. The host resolves the ADP and licensee owner from trusted CiAi state, verifies the caller's ADP role, and asks CiAi to evaluate entitlement and capacity.
6. Only after admission does the host issue narrow, short-lived, audience-bound execution capabilities and compose work for FSM_Execution.

GitHub App installation authorization and human authorization are distinct. The installation token limits the app's repository scope; it does not identify the initiating human. The host binds the authenticated human request to the installation and enforces the intersection of installation permissions, current human permissions, ADP role, operation policy, and required human approval.

A repository collaborator is not automatically an ADP owner. Repository write access does not grant billing authority, ADP ownership, capacity changes, unrelated repository enrollment, or release/merge/deployment approval.

### CiAi operating on TrentBest's repositories

CiAi uses the same model as every consumer. The owner's verified GitHub subject is linked through Profiles to the owner's stable ProfileId. The host authorizes delegated operations against the owner's current GitHub permissions and the configured GitHub App installation. No shared password, personal access token in model context, or implicit owner mode is permitted.

Delegation is narrow and revocable. Prefer GitHub App installation permissions and short-lived installation/user tokens held only by the host. Never place provider tokens in Profiles, repository manifests, model prompts, evidence artifacts, or execution journals. Revocation, unlinking, lost repository access, or reduced permissions blocks new operations.

## The ADP address book

The address book is the authoritative membership registry for repositories participating in an ADP. CiAi owns its policy; a trusted host-side adapter persists it. It is not a mutable file in a participating repository.

Each enrollment record contains only what is needed to identify, authorize, operate, and audit membership:

- stable ADP identifier and opaque licensee ProfileId;
- canonical GitHub repository identity (owner/name, normalized case-insensitively);
- immutable GitHub repository ID (names can change);
- enrollment state: PendingAuthorization, Active, Suspended, RemovalPending, or Removed;
- enrollment actor ProfileId and verified GitHub subject reference;
- authorization evidence reference, source, observed time, and permission scope;
- timestamps, concurrency version, and audit/event references.

Do not store access tokens, refresh tokens, passwords, private keys, full Profiles, email addresses by default, or copied organization rosters. Repository transfers and renames require revalidation against the immutable GitHub repository ID and current owner/permissions.

The address book supports lookup by ADP, licensee, canonical repository identity, and immutable repository ID. Enforce uniqueness so a repository cannot silently belong to multiple ADPs. Repository allowance is licensee-wide across all ADPs, while ADP count is a separate licensee-wide capacity dimension. Initial policy: one ADP membership per repository. Any future exception must be explicit product policy.

### Current reference implementation and its boundary

`development` now includes `AtomicFileAdpRepositoryAddressBookStore`, a durable single-host reference implementation. It uses an exclusive file-sharing lock around entitlement verification, global repository-ID/name uniqueness, licensee-wide capacity evaluation, and atomic checksummed snapshot replacement. The store delegates signed-proof verification to the injected `ICiAiRepositoryEntitlementProofVerifier`; caller-created entitlement snapshots are never accepted as proof. Repository renames preserve the immutable GitHub ID and advance the membership version. Corrupt snapshots fail closed.

The contract harness covers the fifth/sixth boundary across ADPs, idempotency, cross-ADP conflicts, rename/version preservation, restart persistence, invalid/expired/unavailable or mismatched verifier results, empty proof, in-process concurrent enrollment, and snapshot tampering. The concurrency test does **not** launch separate processes, so cross-process contention is not yet independently proven by the test suite. The verifier currently runs while the global lock is held; production implementations must keep it bounded and local rather than perform network I/O in the critical section.

This implementation is suitable as a local reference and contract-test target, not as a multi-node production database. A horizontally scaled ServerApp deployment must provide a shared transactional store with equivalent serializable uniqueness and capacity enforcement. The file store does not yet implement suspension/removal transitions, ADP-count reservation, audit-event outbox delivery, or production issuer key/revocation infrastructure. Its current verifier is an injected seam; contract tests use a deterministic fake, not a production cryptographic verifier. Do not treat this class alone as a production admission service.

## Atomic enrollment transaction

1. Authenticate the caller and resolve the stable ProfileId.
2. Validate the repository identity and fetch its current immutable GitHub repository ID.
3. Verify current GitHub permission for the enrollment operation and the caller's ADP role.
4. Resolve ADP ownership from trusted state; never accept a caller-selected ProfileId as owner.
5. If the repository is already active in the same ADP, return the existing record idempotently without consuming capacity.
6. If it belongs to another ADP, refuse with a distinct conflict.
7. Verify the signed entitlement proof with a configured trusted issuer verifier. A caller-created CiAiRepositoryEntitlement object or a client-supplied verification flag is never proof. Bind the verified licensee ProfileId to the trusted ADP owner and enrollment record, and verify explicit repository and ADP limits plus validity interval.
8. Atomically reserve capacity and insert the enrollment record under a transaction, serializable reservation, or equivalent compare-and-swap. Repository allowance is aggregated across every ADP owned by the licensee; it is not reset for each ADP. Global GitHub repository-ID uniqueness is enforced in the same transaction.
9. Commit an audit event and return a minimal admission result.
10. Only then permit discovery, observer scheduling, pipeline planning, queue insertion, or execution.

If authority, entitlement, capacity, or persistence is unavailable, reject new enrollment without side effects. Existing admitted repositories continue under the documented expiry/suspension policy. An n+1 rejection never tears down existing membership or work.

## The n+1 boundary

Count distinct active/configured repository identities in the licensee's address books, not currently executing jobs. Count public and private repositories equally. A configured fork is a separate GitHub repository ID. A rename does not consume another slot. Re-adding the same repository is idempotent. Removal releases capacity only after the removal transition is durably committed and retention/export policy is satisfied.

The free evaluation allowance is currently five distinct repositories per licensee. The sixth is refused unless a verified paid entitlement explicitly authorizes it. This is an admission boundary, not a runtime usage meter.

Paid entitlement values come from the trusted issuer. Do not encode plan names, employee bands, or provisional price points as authority. The intended commercial philosophy is progressive cross-subsidy: Indies should receive an exceptionally useful pipeline with almost no arbitrary product-imposed usage limits, while larger organizations pay a modestly higher contribution that helps sustain access for independent developers. The exact tiers and amounts remain undecided. Price segmentation is not a proxy for execution authorization or a hidden compute meter. Operational safety, abuse prevention, provider limits, and infrastructure capacity still apply to everyone.

Repository capacity, ADP capacity, concurrent execution, agent-turn budgets, provider API rate limits, and infrastructure resource budgets are separate dimensions. Do not disguise one as another or silently introduce quotas under an unlimited plan.

## Current CiAi enrollment outcomes

The current `AdpRepositoryEnrollmentOutcome` enum is deliberately bounded to `Enrolled`, `AlreadyEnrolled`, `RepositoryConflict`, `UpgradeRequired`, `EntitlementUnavailable`, `StoreUnavailable`, and `InvalidRequest`. The pure evaluator separately reports `Admitted`, `UpgradeRequired`, `EntitlementUnavailable`, or `InvalidRequest`; an `Admitted` result means only that a trusted snapshot is eligible to proceed to atomic reservation.

The following are **future host/API denial categories**, not current values of the CiAi enrollment enum: `AdpLimitExceeded`, `AuthorizationDenied`, and `RepositoryUnavailable`. The authenticated host must report these when its own ADP-role, ADP-capacity, or live GitHub repository checks fail. Map persistence failures to the current `StoreUnavailable` result at the CiAi store boundary.

Every denial should return a structured result with stable code, correlation ID, candidate repository reference, safe current/maximum capacity values, and an explicit `NoWorkStarted` fact. Do not expose private organization data, entitlement secrets, or tokens.

Every denial returns a structured result with stable code, correlation ID, candidate repository reference, safe current/maximum capacity values, and an explicit NoWorkStarted fact. Do not expose private organization data, entitlement secrets, or tokens.

## Consumer integration: define only the host seam

A consumer does not need to adopt CiAi's identity implementation or expose its full Profile model. The onboarding guide should ask the consumer to implement a small host adapter that can authenticate the provider principal, authorize account linking, resolve issuer/subject to its Profiles ProfileId, query current GitHub permissions and repository ID, provide durable atomic address-book/reservation storage, configure a trusted implementation of `ICiAiRepositoryEntitlementProofVerifier` to validate signed issuer evidence, and issue scoped execution capabilities. The verifier must validate issuer, signature, audience, validity, revocation policy, and licensee binding; it must not be selected or replaced by request data.

Document each interface with a reference implementation, test fixture, threat model, and explicit failure behavior. Do not require Workshop membership. A consumer may use Profiles independently and implement only the host integration required to connect its identity system to CiAi/ADP.

## Acceptance tests

- Authenticated GitHub subject resolves to exactly one verified ProfileId; spoofed request identity fails.
- GitHub App installation alone does not establish initiating human identity.
- Current user repository permission is checked for each requested operation.
- Repository write permission does not grant ADP ownership, billing, unrelated enrollment, or release approval.
- CiAi's delegated operations are limited by current owner authorization, app installation scope, and host policy.
- A rename retains the same repository ID and membership; a transfer requires owner/permission revalidation.
- Duplicate enrollment is idempotent; cross-ADP duplicate membership is rejected.
- First five distinct repositories pass under the free entitlement; sixth fails before discovery or queueing.
- Paid entitlement grants only the explicit issuer-supplied limit.
- Concurrent requests at the boundary cannot exceed capacity across multiple ADPs owned by the same licensee.
- A caller-created entitlement snapshot or forged Verified flag cannot pass the durable enrollment boundary without valid issuer-signed proof verified by the trusted store dependency.
- A default/empty ADP identity cannot be persisted.
- Expired, revoked, or unavailable entitlement fails closed for new enrollment without deleting existing memberships.
- Failed authorization, reservation, or persistence creates no pipeline work.
- Tokens and full Profiles never enter address-book records, reports, prompts, or execution journals.

## Related contracts

- Responsibility boundaries: RESPONSIBILITY_BOUNDARIES.md
- Commercial licensing and repository admission: COMMERCIAL_LICENSING_AND_ADMISSION.md (provisional model; billing not activated)
- CiAi issues #93, #95, and #96
- Profiles issue #8
- FSM_Execution issues #51 and #52
