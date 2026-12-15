namespace TheSingularityWorkshop.CiAi;

/// <summary>
/// Public-safe source manifest facts retained from a host-revalidated dependency ledger.
/// It deliberately excludes raw workflow packets, trust-decision internals, and provider credentials.
/// </summary>
public sealed record CiAiEcosystemGraphSourceManifestEntry
{
    public CiAiEcosystemGraphSourceManifestEntry(
        string sourceRepository,
        string sourceCommitSha,
        long sourceRevision,
        IEnumerable<string> acceptedRegistrationIds,
        DateTimeOffset observedAt)
    {
        if (!RepositoryIdentity.IsValid(sourceRepository))
            throw new ArgumentException("Source repository must use canonical owner/repository identity.", nameof(sourceRepository));
        if (sourceCommitSha is not { Length: 40 } || !sourceCommitSha.All(Uri.IsHexDigit))
            throw new ArgumentException("Source commit must be a full 40-character hexadecimal SHA.", nameof(sourceCommitSha));
        if (sourceRevision < 1)
            throw new ArgumentOutOfRangeException(nameof(sourceRevision));
        ArgumentNullException.ThrowIfNull(acceptedRegistrationIds);
        var ids = acceptedRegistrationIds.ToArray();
        if (ids.Any(string.IsNullOrWhiteSpace) ||
            ids.Distinct(StringComparer.Ordinal).Count() != ids.Length)
            throw new ArgumentException("Accepted registration identities must be non-empty and unique.", nameof(acceptedRegistrationIds));
        if (observedAt == default)
            throw new ArgumentException("Source observation time is required.", nameof(observedAt));

        SourceRepository = sourceRepository;
        SourceCommitSha = sourceCommitSha.ToLowerInvariant();
        SourceRevision = sourceRevision;
        AcceptedRegistrationIds = Array.AsReadOnly(ids.OrderBy(id => id, StringComparer.Ordinal).ToArray());
        ObservedAt = observedAt.ToUniversalTime();
    }

    public string SourceRepository { get; }
    public string SourceCommitSha { get; }
    public long SourceRevision { get; }
    public IReadOnlyList<string> AcceptedRegistrationIds { get; }
    public DateTimeOffset ObservedAt { get; }
}
