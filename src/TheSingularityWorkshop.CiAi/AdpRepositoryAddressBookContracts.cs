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

/// <summary>Atomic store boundary. Implementations must enforce repository uniqueness and capacity in one transaction.</summary>
public interface IAdpRepositoryAddressBookStore
{
    /// <summary>
    /// Atomically inserts or returns an existing identical membership. Implementations must reject cross-ADP
    /// duplicates and enforce the supplied verified entitlement limit under concurrency. No work may be queued
    /// unless this operation returns Enrolled or AlreadyEnrolled.
    /// </summary>
    ValueTask<AdpRepositoryEnrollmentResult> TryEnrollAsync(
        AdpRepositoryEnrollment enrollment, CiAiRepositoryEntitlement entitlement, CancellationToken cancellationToken = default);

    ValueTask<AdpRepositoryEnrollment?> FindByGitHubRepositoryIdAsync(
        long githubRepositoryId, CancellationToken cancellationToken = default);

    ValueTask<IReadOnlyList<AdpRepositoryEnrollment>> ListByAdpAsync(
        AdpId adpId, CancellationToken cancellationToken = default);
}

public enum AdpRepositoryEnrollmentOutcome { Enrolled, AlreadyEnrolled, RepositoryConflict, UpgradeRequired, EntitlementUnavailable, StoreUnavailable }

/// <summary>Result of the durable atomic enrollment attempt.</summary>
public sealed record AdpRepositoryEnrollmentResult(
    AdpRepositoryEnrollmentOutcome Outcome, AdpRepositoryEnrollment? Enrollment,
    string ResultCode, string CorrelationId)
{
    public bool MayStartWork => Outcome is AdpRepositoryEnrollmentOutcome.Enrolled or AdpRepositoryEnrollmentOutcome.AlreadyEnrolled;
}
