namespace TheSingularityWorkshop.CiAi;

/// <summary>
/// A receiver-side view of the latest complete dependency snapshot accepted for one source.
/// The revision is assigned by a trusted integration; it is not inferred from a Git SHA.
/// </summary>
public sealed record CiAiDependencyRegistrationLedger
{
    private CiAiDependencyRegistrationLedger(
        string sourceRepository,
        long sourceRevision,
        string sourceCommitSha,
        IReadOnlyList<CiAiDependencyRegistration> registrations,
        CiAiDependencyRegistrationVerificationAudit? verificationAudit,
        CiAiDependencyRegistrationVerificationStatus verificationStatus)
    {
        SourceRepository = sourceRepository;
        SourceRevision = sourceRevision;
        SourceCommitSha = sourceCommitSha;
        Registrations = Array.AsReadOnly(registrations.ToArray());
        VerificationAudit = verificationAudit;
        VerificationStatus = verificationStatus;
    }

    public string SourceRepository { get; }
    public long SourceRevision { get; }
    public string SourceCommitSha { get; }
    public CiAiDependencyRegistrationVerificationAudit? VerificationAudit { get; }

    /// <summary>
    /// Trust state for the current process. A durable audit record is not itself a trust credential:
    /// reloaded records require host revalidation, while schema-v1 records have no retained audit.
    /// </summary>
    public CiAiDependencyRegistrationVerificationStatus VerificationStatus { get; }

    /// <summary>
    /// The complete active registration set at SourceRevision.
    /// Absence from this set means withdrawn only because the accepted input was a complete snapshot.
    /// </summary>
    public IReadOnlyList<CiAiDependencyRegistration> Registrations { get; }

    /// <summary>
    /// Applies a complete snapshot after the caller has authenticated its source and verified that
    /// the snapshot's source SHA is the exact revision being accepted. SourceRevision must be a
    /// trusted, monotonically increasing sequence for that source; Git SHAs are not sortable.
    /// This method performs no authentication, network I/O, or persistence.
    /// </summary>
    public static CiAiDependencyRegistrationApplyResult ApplyVerifiedSnapshot(
        CiAiDependencyRegistrationLedger? current,
        CiAiDependencyRegistrationSnapshot snapshot,
        long sourceRevision)
        => ApplyVerifiedSnapshotCore(current, snapshot, sourceRevision, null);

    internal static CiAiDependencyRegistrationApplyResult ApplyVerifiedSnapshot(
        CiAiDependencyRegistrationLedger? current,
        CiAiDependencyRegistrationSnapshot snapshot,
        long sourceRevision,
        CiAiDependencyRegistrationVerificationAudit verificationAudit)
        => ApplyVerifiedSnapshotCore(current, snapshot, sourceRevision, verificationAudit);

    private static CiAiDependencyRegistrationApplyResult ApplyVerifiedSnapshotCore(
        CiAiDependencyRegistrationLedger? current,
        CiAiDependencyRegistrationSnapshot snapshot,
        long sourceRevision,
        CiAiDependencyRegistrationVerificationAudit? verificationAudit)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        if (sourceRevision < 1)
            throw new ArgumentOutOfRangeException(nameof(sourceRevision),
                "A verified source revision must be a positive, monotonically increasing value.");
        verificationAudit?.ValidateFor(snapshot, sourceRevision);

        if (current is not null &&
            !string.Equals(current.SourceRepository, snapshot.SourceRepository, StringComparison.OrdinalIgnoreCase))
            return new(CiAiDependencyRegistrationApplyStatus.SourceMismatch, current);

        if (current is not null)
        {
            if (sourceRevision < current.SourceRevision)
                return new(CiAiDependencyRegistrationApplyStatus.Stale, current);

            if (sourceRevision == current.SourceRevision)
            {
                var identical = string.Equals(current.SourceCommitSha, snapshot.SourceCommitSha,
                                   StringComparison.OrdinalIgnoreCase) &&
                               current.Registrations.SequenceEqual(snapshot.Registrations);
                if (!identical)
                    return new(CiAiDependencyRegistrationApplyStatus.Conflict, current);

                // A newly supplied, unforgeable verification may revalidate a durable or legacy
                // record with the same source revision. Do not let the persisted state itself
                // supply this transition.
                if (verificationAudit is not null &&
                    current.VerificationStatus != CiAiDependencyRegistrationVerificationStatus.VerifiedInCurrentProcess)
                {
                    var revalidated = new CiAiDependencyRegistrationLedger(
                        snapshot.SourceRepository, sourceRevision, snapshot.SourceCommitSha,
                        snapshot.Registrations, verificationAudit,
                        CiAiDependencyRegistrationVerificationStatus.VerifiedInCurrentProcess);
                    return new(CiAiDependencyRegistrationApplyStatus.Duplicate, revalidated);
                }

                return new(CiAiDependencyRegistrationApplyStatus.Duplicate, current);
            }
        }

        var next = new CiAiDependencyRegistrationLedger(
            snapshot.SourceRepository,
            sourceRevision,
            snapshot.SourceCommitSha,
            snapshot.Registrations,
            verificationAudit,
            verificationAudit is null
                ? CiAiDependencyRegistrationVerificationStatus.LegacyUnverified
                : CiAiDependencyRegistrationVerificationStatus.VerifiedInCurrentProcess);
        return new(CiAiDependencyRegistrationApplyStatus.Applied, next);
    }

    internal static CiAiDependencyRegistrationLedger RestoreFromDurableSnapshot(
        CiAiDependencyRegistrationSnapshot snapshot,
        long sourceRevision,
        CiAiDependencyRegistrationVerificationAudit? verificationAudit,
        CiAiDependencyRegistrationVerificationStatus verificationStatus)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        if (sourceRevision < 1) throw new ArgumentOutOfRangeException(nameof(sourceRevision));
        if (verificationStatus == CiAiDependencyRegistrationVerificationStatus.RequiresHostRevalidation &&
            verificationAudit is null)
            throw new ArgumentException("Host revalidation state requires a retained verification audit.", nameof(verificationAudit));
        if (verificationStatus == CiAiDependencyRegistrationVerificationStatus.LegacyUnverified &&
            verificationAudit is not null)
            throw new ArgumentException("Legacy-unverified state cannot carry a verification audit.", nameof(verificationAudit));
        verificationAudit?.ValidateFor(snapshot, sourceRevision);
        return new CiAiDependencyRegistrationLedger(snapshot.SourceRepository, sourceRevision,
            snapshot.SourceCommitSha, snapshot.Registrations, verificationAudit, verificationStatus);
    }
}

/// <summary>Describes whether source verification is current, must be repeated, or was never retained.</summary>
public enum CiAiDependencyRegistrationVerificationStatus
{
    VerifiedInCurrentProcess,
    RequiresHostRevalidation,
    LegacyUnverified
}

/// <summary>Outcome of applying a complete, externally verified source snapshot.</summary>
public sealed record CiAiDependencyRegistrationApplyResult(
    CiAiDependencyRegistrationApplyStatus Status,
    CiAiDependencyRegistrationLedger? Ledger);

/// <summary>Fail-closed receiver reconciliation outcomes.</summary>
public enum CiAiDependencyRegistrationApplyStatus
{
    Applied,
    Duplicate,
    Stale,
    Conflict,
    SourceMismatch
}
