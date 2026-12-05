namespace TheSingularityWorkshop.CiAi;

/// <summary>Lifecycle of a repository's membership in one ADP.</summary>
public enum AdpRepositoryEnrollmentState { PendingAuthorization, Active, Suspended, RemovalPending, Removed }

/// <summary>Stable, host-resolved ADP identity.</summary>
public readonly record struct AdpId
{
    public AdpId(string value) { ArgumentException.ThrowIfNullOrWhiteSpace(value); Value = value.Trim(); }
    public string Value { get; }
}

/// <summary>Repository membership record. Profile identifiers are opaque references, not credentials.</summary>
public sealed record AdpRepositoryEnrollment
{
    public AdpRepositoryEnrollment(AdpId adpId, string licenseeProfileId, long githubRepositoryId,
        string canonicalRepository, string enrolledByProfileId, AdpRepositoryEnrollmentState state,
        string authorizationEvidenceReference, DateTimeOffset enrolledAtUtc, long version)
    {
        if (string.IsNullOrWhiteSpace(adpId.Value)) throw new ArgumentException("A valid ADP identity is required.", nameof(adpId));
        ArgumentException.ThrowIfNullOrWhiteSpace(licenseeProfileId);
        ArgumentException.ThrowIfNullOrWhiteSpace(canonicalRepository);
        ArgumentException.ThrowIfNullOrWhiteSpace(enrolledByProfileId);
        ArgumentException.ThrowIfNullOrWhiteSpace(authorizationEvidenceReference);
        if (githubRepositoryId <= 0) throw new ArgumentOutOfRangeException(nameof(githubRepositoryId));
        if (!RepositoryIdentity.IsValid(canonicalRepository)) throw new ArgumentException("Expected owner/repository identity.", nameof(canonicalRepository));
        if (enrolledAtUtc.Offset != TimeSpan.Zero) throw new ArgumentException("Enrollment timestamp must be UTC.", nameof(enrolledAtUtc));
        if (version < 1) throw new ArgumentOutOfRangeException(nameof(version));
        if (!Enum.IsDefined(state)) throw new ArgumentOutOfRangeException(nameof(state));
        AdpId = adpId;
        LicenseeProfileId = licenseeProfileId.Trim();
        GitHubRepositoryId = githubRepositoryId;
        CanonicalRepository = canonicalRepository.Trim();
        EnrolledByProfileId = enrolledByProfileId.Trim();
        State = state;
        AuthorizationEvidenceReference = authorizationEvidenceReference.Trim();
        EnrolledAtUtc = enrolledAtUtc;
        Version = version;
    }
    public AdpId AdpId { get; }
    public string LicenseeProfileId { get; }
    public long GitHubRepositoryId { get; }
    public string CanonicalRepository { get; }
    public string EnrolledByProfileId { get; }
    public AdpRepositoryEnrollmentState State { get; }
    public string AuthorizationEvidenceReference { get; }
    public DateTimeOffset EnrolledAtUtc { get; }
    public long Version { get; }
}

/// <summary>
/// Verifies issuer-authenticated entitlement bytes. Implementations must validate signature,
/// issuer, audience, validity, revocation policy, and the licensee binding before returning
/// a verified snapshot. Return null for invalid, unavailable, or unverifiable evidence.
/// This verifier is a trusted host/store dependency, never a caller-selected request value.
/// </summary>
public interface ICiAiRepositoryEntitlementProofVerifier
{
    ValueTask<CiAiRepositoryEntitlement?> VerifyAsync(
        ReadOnlyMemory<byte> signedEntitlementProof, CancellationToken cancellationToken = default);
}

/// <summary>
/// Atomic store boundary. Implementations must validate signed entitlement evidence using a
/// trusted issuer verifier and enforce repository uniqueness and capacity in one transaction.
/// A caller-created CiAiRepositoryEntitlement snapshot is not cryptographic proof.
/// </summary>
public interface IAdpRepositoryAddressBookStore
{
    /// <summary>
    /// Atomically verifies the signed entitlement proof, binds it to enrollment.LicenseeProfileId,
    /// and inserts or returns an existing identical membership. The trusted verifier and durable
    /// transaction must enforce the licensee's repository allowance across all of its ADPs, not
    /// merely within the target ADP. Enforce global GitHub repository-ID uniqueness and reject
    /// cross-ADP duplicates. No work may be queued unless this operation returns Enrolled or
    /// AlreadyEnrolled. Never trust a caller-supplied entitlement snapshot as authority.
    /// </summary>
    ValueTask<AdpRepositoryEnrollmentResult> TryEnrollAsync(
        AdpRepositoryEnrollment enrollment, ReadOnlyMemory<byte> signedEntitlementProof,
        CancellationToken cancellationToken = default);

    ValueTask<AdpRepositoryEnrollment?> FindByGitHubRepositoryIdAsync(
        long githubRepositoryId, CancellationToken cancellationToken = default);

    ValueTask<IReadOnlyList<AdpRepositoryEnrollment>> ListByAdpAsync(
        AdpId adpId, CancellationToken cancellationToken = default);
}

public enum AdpRepositoryEnrollmentOutcome { Enrolled, AlreadyEnrolled, RepositoryConflict, UpgradeRequired, EntitlementUnavailable, StoreUnavailable, InvalidRequest }

/// <summary>Result of the durable atomic enrollment attempt.</summary>
public sealed record AdpRepositoryEnrollmentResult(
    AdpRepositoryEnrollmentOutcome Outcome, AdpRepositoryEnrollment? Enrollment,
    string ResultCode, string CorrelationId)
{
    public bool MayStartWork => Outcome is AdpRepositoryEnrollmentOutcome.Enrolled or AdpRepositoryEnrollmentOutcome.AlreadyEnrolled;
}
