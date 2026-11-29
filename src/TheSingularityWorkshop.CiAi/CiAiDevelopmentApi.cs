namespace TheSingularityWorkshop.CiAi;

/// <summary>The only source-introduction operation exposed by the governed development API.</summary>
public enum CiAiCandidateApprovalOperation
{
    IntroduceToIsolatedFeatureBranch = 1
}

/// <summary>
/// Host-issued approval receipt. The signature is opaque to CiAi; the trusted execution host
/// authenticates its issuer, consumes it once, and rechecks live repository state before writing.
/// </summary>
public sealed record CiAiCandidateApprovalReceipt(
    string SchemaVersion,
    string ReceiptId,
    string Issuer,
    string Approver,
    string CandidateId,
    string Repository,
    string BaseSha,
    string ManifestSha256,
    CiAiCandidateApprovalOperation Operation,
    IReadOnlyList<string> AllowedPaths,
    DateTimeOffset IssuedAt,
    DateTimeOffset ExpiresAt,
    string Signature)
{
    public const string CurrentSchemaVersion = "ciai.candidate-approval.v1";

    /// <summary>Checks structural binding only; this does not authenticate the signature or authorize a write.</summary>
    public bool IsBoundTo(CiAiDevelopmentCandidate candidate, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(candidate);
        return candidate.HasValidIdentity() &&
            SchemaVersion == CurrentSchemaVersion &&
            !string.IsNullOrWhiteSpace(ReceiptId) && ReceiptId.Length <= 128 &&
            !string.IsNullOrWhiteSpace(Issuer) && Issuer.Length <= 128 &&
            !string.IsNullOrWhiteSpace(Approver) && Approver.Length <= 128 &&
            !string.IsNullOrWhiteSpace(Signature) && Signature.Length <= 4096 &&
            !Signature.Any(char.IsControl) &&
            Operation == CiAiCandidateApprovalOperation.IntroduceToIsolatedFeatureBranch &&
            CandidateId == candidate.CandidateId &&
            string.Equals(Repository, candidate.Repository, StringComparison.OrdinalIgnoreCase) &&
            string.Equals(BaseSha, candidate.BaseSha, StringComparison.OrdinalIgnoreCase) &&
            string.Equals(ManifestSha256, candidate.ManifestSha256, StringComparison.OrdinalIgnoreCase) &&
            AllowedPaths is not null && AllowedPaths.Count == candidate.Files.Count &&
            AllowedPaths.SequenceEqual(candidate.Files.Select(file => file.Path), StringComparer.Ordinal) &&
            IssuedAt != default && ExpiresAt > IssuedAt && IssuedAt <= now && ExpiresAt > now;
    }
}

public enum CiAiCandidateApprovalState
{
    AwaitingHumanApproval = 0,
    AlreadyAwaitingHumanApproval = 1
}

/// <summary>Durable approval-queue reference returned by the trusted host after candidate admission.</summary>
public sealed record CiAiCandidateApprovalRequest(
    string CandidateId,
    string ApprovalItemId,
    CiAiCandidateApprovalState State,
    DateTimeOffset RecordedAt);

public enum CiAiCandidateIntroductionState
{
    IntroducedToIsolatedFeatureBranch = 0,
    AlreadyIntroduced = 1
}

/// <summary>Authoritative host result for the one permitted candidate-introduction operation.</summary>
public sealed record CiAiCandidateIntroductionResult(
    string CandidateId,
    string Repository,
    string Branch,
    string IntroducedSha,
    CiAiCandidateIntroductionState State,
    DateTimeOffset IntroducedAt);

/// <summary>
/// Trusted host boundary. Implementations own durable storage, authenticated human approval,
/// signature verification, one-shot receipt consumption, live base-revision checks, and Git writes.
/// The introduction method must be the only host path that can introduce a CiAi candidate.
/// </summary>
public interface ICiAiDevelopmentHost
{
    /// <summary>Durably stores the immutable candidate and creates/reuses its pending human approval item; performs no Git write.</summary>
    Task<CiAiCandidateApprovalRequest> StageCandidateForApprovalAsync(
        CiAiDevelopmentCandidate candidate,
        CancellationToken cancellationToken);

    /// <summary>Loads the authoritative persisted candidate by its immutable identity.</summary>
    Task<CiAiDevelopmentCandidate?> GetCandidateAsync(
        string candidateId,
        CancellationToken cancellationToken);

    /// <summary>
    /// Authenticates and consumes the exact host-issued receipt, rechecks base drift and scope,
    /// then introduces the candidate to an isolated feature branch. Never targets master or development.
    /// </summary>
    Task<CiAiCandidateIntroductionResult> IntroduceApprovedCandidateAsync(
        CiAiDevelopmentCandidate candidate,
        CiAiCandidateApprovalReceipt receipt,
        CancellationToken cancellationToken);
}

/// <summary>
/// Public, provider-neutral development API consumed by agents and applications.
/// CiAi validates candidate identity and approval binding; the trusted host remains authoritative
/// for persistence, human authentication, receipt consumption, and repository mutation.
/// </summary>
public sealed class CiAiDevelopmentApi
{
    private readonly ICiAiDevelopmentHost _host;

    public CiAiDevelopmentApi(ICiAiDevelopmentHost host) =>
        _host = host ?? throw new ArgumentNullException(nameof(host));

    /// <summary>Admits a sandbox candidate into the durable human-approval queue without introducing it.</summary>
    public Task<CiAiCandidateApprovalRequest> SubmitCandidateAsync(
        CiAiDevelopmentCandidate candidate,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(candidate);
        if (!candidate.HasValidIdentity())
            throw new ArgumentException("Candidate identity or manifest integrity is invalid.", nameof(candidate));
        return _host.StageCandidateForApprovalAsync(candidate, cancellationToken);
    }

    /// <summary>
    /// Introduces only the exact persisted candidate covered by a structurally valid approval receipt.
    /// The host must independently authenticate and consume the receipt before performing the write.
    /// </summary>
    public async Task<CiAiCandidateIntroductionResult> IntroduceApprovedCandidateAsync(
        string candidateId,
        CiAiCandidateApprovalReceipt receipt,
        DateTimeOffset now,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(candidateId);
        ArgumentNullException.ThrowIfNull(receipt);
        if (now == default)
            throw new ArgumentException("A current authorization-check time is required.", nameof(now));

        var candidate = await _host.GetCandidateAsync(candidateId, cancellationToken).ConfigureAwait(false)
            ?? throw new KeyNotFoundException($"Candidate '{candidateId}' is not registered.");
        if (!candidate.HasValidIdentity() ||
            !string.Equals(candidate.CandidateId, candidateId, StringComparison.Ordinal) ||
            !receipt.IsBoundTo(candidate, now))
            throw new UnauthorizedAccessException("Approval receipt is not valid for this exact candidate, scope, operation, or time window.");

        return await _host.IntroduceApprovedCandidateAsync(candidate, receipt, cancellationToken)
            .ConfigureAwait(false);
    }
}
