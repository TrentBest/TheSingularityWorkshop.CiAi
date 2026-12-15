namespace TheSingularityWorkshop.CiAi;

/// <summary>Explicit, deterministic source-observation freshness policy. Evaluation never reads the system clock.</summary>
public sealed record CiAiEcosystemGraphFreshnessPolicy
{
    public CiAiEcosystemGraphFreshnessPolicy(string policyId, TimeSpan maximumObservationAge)
    {
        if (string.IsNullOrWhiteSpace(policyId) || policyId.Length > 128 ||
            policyId.Any(character => !(char.IsAsciiLetterOrDigit(character) || character is '.' or '-' or '_')))
            throw new ArgumentException("Freshness policy identity must be a stable ASCII identifier.", nameof(policyId));
        if (maximumObservationAge <= TimeSpan.Zero)
            throw new ArgumentOutOfRangeException(nameof(maximumObservationAge),
                "Maximum observation age must be positive.");
        PolicyId = policyId;
        MaximumObservationAgeTicks = maximumObservationAge.Ticks;
    }

    public string PolicyId { get; }
    public long MaximumObservationAgeTicks { get; }
    public TimeSpan MaximumObservationAge => TimeSpan.FromTicks(MaximumObservationAgeTicks);

    public CiAiEcosystemGraphSourceFreshnessFact Evaluate(
        string sourceRepository,
        string sourceCommitSha,
        long sourceRevision,
        DateTimeOffset? observedAt,
        DateTimeOffset evaluatedAt)
    {
        if (!RepositoryIdentity.IsValid(sourceRepository))
            throw new ArgumentException("Source repository must use canonical owner/repository identity.", nameof(sourceRepository));
        if (sourceCommitSha is not { Length: 40 } || !sourceCommitSha.All(Uri.IsHexDigit))
            throw new ArgumentException("Source commit must be a full 40-character hexadecimal SHA.", nameof(sourceCommitSha));
        if (sourceRevision < 1)
            throw new ArgumentOutOfRangeException(nameof(sourceRevision));
        if (evaluatedAt == default)
            throw new ArgumentException("Freshness evaluation time is required.", nameof(evaluatedAt));

        var normalizedEvaluation = evaluatedAt.ToUniversalTime();
        var normalizedObservation = observedAt?.ToUniversalTime();
        var status = normalizedObservation switch
        {
            null => CiAiEcosystemGraphSourceFreshnessStatus.Unknown,
            var value when value.Value > normalizedEvaluation =>
                CiAiEcosystemGraphSourceFreshnessStatus.FutureDated,
            var value when normalizedEvaluation - value.Value > MaximumObservationAge =>
                CiAiEcosystemGraphSourceFreshnessStatus.Stale,
            _ => CiAiEcosystemGraphSourceFreshnessStatus.Fresh
        };

        return new CiAiEcosystemGraphSourceFreshnessFact(
            sourceRepository, sourceCommitSha.ToLowerInvariant(), sourceRevision,
            normalizedObservation, normalizedEvaluation, PolicyId, MaximumObservationAgeTicks, status);
    }
}

/// <summary>Freshness classification for a source observation; this does not independently authenticate the source.</summary>
public enum CiAiEcosystemGraphSourceFreshnessStatus
{
    Fresh,
    Stale,
    Unknown,
    FutureDated
}

/// <summary>Immutable freshness result bound to one exact source revision and explicit policy evaluation.</summary>
public sealed record CiAiEcosystemGraphSourceFreshnessFact
{
    internal CiAiEcosystemGraphSourceFreshnessFact(
        string sourceRepository,
        string sourceCommitSha,
        long sourceRevision,
        DateTimeOffset? observedAt,
        DateTimeOffset evaluatedAt,
        string policyId,
        long maximumObservationAgeTicks,
        CiAiEcosystemGraphSourceFreshnessStatus status)
    {
        SourceRepository = sourceRepository;
        SourceCommitSha = sourceCommitSha;
        SourceRevision = sourceRevision;
        ObservedAt = observedAt;
        EvaluatedAt = evaluatedAt;
        PolicyId = policyId;
        MaximumObservationAgeTicks = maximumObservationAgeTicks;
        Status = status;
    }

    public string SourceRepository { get; }
    public string SourceCommitSha { get; }
    public long SourceRevision { get; }
    public DateTimeOffset? ObservedAt { get; }
    public DateTimeOffset EvaluatedAt { get; }
    public string PolicyId { get; }
    public long MaximumObservationAgeTicks { get; }
    public CiAiEcosystemGraphSourceFreshnessStatus Status { get; }
}
