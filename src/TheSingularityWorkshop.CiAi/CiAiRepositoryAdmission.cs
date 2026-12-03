namespace TheSingularityWorkshop.CiAi;

/// <summary>Verification state returned by the trusted entitlement provider.</summary>
public enum CiAiEntitlementVerificationStatus { Verified, Unavailable }

/// <summary>Pure repository admission result. This is not an atomic reservation.</summary>
public enum CiAiRepositoryAdmissionOutcome { Admitted, UpgradeRequired, EntitlementUnavailable, InvalidRequest }

/// <summary>Issuer-verified capacity snapshot. Never construct this from a client plan label.</summary>
public sealed record CiAiRepositoryEntitlement
{
    public CiAiRepositoryEntitlement(string licenseeProfileId, string entitlementId, int maximumConfiguredRepositories,
        DateTimeOffset validFromUtc, DateTimeOffset? validUntilUtc, CiAiEntitlementVerificationStatus verificationStatus)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(licenseeProfileId);
        ArgumentException.ThrowIfNullOrWhiteSpace(entitlementId);
        if (maximumConfiguredRepositories < 1) throw new ArgumentOutOfRangeException(nameof(maximumConfiguredRepositories));
        if (validFromUtc.Offset != TimeSpan.Zero || (validUntilUtc is not null && validUntilUtc.Value.Offset != TimeSpan.Zero))
            throw new ArgumentException("Entitlement timestamps must be UTC.");
        if (validUntilUtc is not null && validUntilUtc.Value <= validFromUtc) throw new ArgumentException("Entitlement expiry must follow its start.");
        if (!Enum.IsDefined(verificationStatus)) throw new ArgumentOutOfRangeException(nameof(verificationStatus));
        LicenseeProfileId = licenseeProfileId.Trim();
        EntitlementId = entitlementId.Trim();
        MaximumConfiguredRepositories = maximumConfiguredRepositories;
        ValidFromUtc = validFromUtc;
        ValidUntilUtc = validUntilUtc;
        VerificationStatus = verificationStatus;
    }
    public string LicenseeProfileId { get; }
    public string EntitlementId { get; }
    public int MaximumConfiguredRepositories { get; }
    public DateTimeOffset ValidFromUtc { get; }
    public DateTimeOffset? ValidUntilUtc { get; }
    public CiAiEntitlementVerificationStatus VerificationStatus { get; }
}

/// <summary>Immutable input snapshot for the deterministic evaluator.</summary>
public sealed record CiAiRepositoryAdmissionRequest
{
    public CiAiRepositoryAdmissionRequest(string candidateRepository, IEnumerable<string> configuredRepositories,
        DateTimeOffset requestedAtUtc, string correlationId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(candidateRepository);
        ArgumentNullException.ThrowIfNull(configuredRepositories);
        ArgumentException.ThrowIfNullOrWhiteSpace(correlationId);
        if (requestedAtUtc.Offset != TimeSpan.Zero) throw new ArgumentException("Admission time must be UTC.");
        CandidateRepository = candidateRepository.Trim();
        ConfiguredRepositories = Array.AsReadOnly(configuredRepositories.ToArray());
        RequestedAtUtc = requestedAtUtc;
        CorrelationId = correlationId.Trim();
    }
    public string CandidateRepository { get; }
    public IReadOnlyList<string> ConfiguredRepositories { get; }
    public DateTimeOffset RequestedAtUtc { get; }
    public string CorrelationId { get; }
}

/// <summary>Machine-readable result. An admitted result still requires atomic address-book reservation.</summary>
public sealed record CiAiRepositoryAdmissionReport(
    CiAiRepositoryAdmissionOutcome Outcome, string ResultCode, string LicenseeProfileId,
    string CandidateRepository, int ConfiguredRepositoryCount, int ProjectedConfiguredRepositoryCount,
    int MaximumAuthorizedRepositories, string EntitlementId, DateTimeOffset EvaluatedAtUtc,
    string CorrelationId)
{
    public bool MayProceedToReservation => Outcome == CiAiRepositoryAdmissionOutcome.Admitted;
    public bool WorkHasStarted => false; // Admission evaluation never queues or executes work.
}

/// <summary>Deterministic policy evaluation only; it does not reserve capacity or authorize a GitHub operation.</summary>
public static class CiAiRepositoryAdmissionEvaluator
{
    public const int FreeRepositoryLimit = 5;
    public static CiAiRepositoryAdmissionReport Evaluate(CiAiRepositoryAdmissionRequest request, CiAiRepositoryEntitlement entitlement)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(entitlement);
        var configured = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (!RepositoryIdentity.IsValid(request.CandidateRepository) ||
            request.ConfiguredRepositories.Any(repository => !RepositoryIdentity.IsValid(repository)))
            return Create(CiAiRepositoryAdmissionOutcome.InvalidRequest, "CIAI_ADMISSION_INVALID_REQUEST", 0, 0);
        foreach (var repository in request.ConfiguredRepositories) configured.Add(repository);
        var count = configured.Count;
        var valid = entitlement.VerificationStatus == CiAiEntitlementVerificationStatus.Verified &&
            request.RequestedAtUtc >= entitlement.ValidFromUtc &&
            (entitlement.ValidUntilUtc is null || request.RequestedAtUtc < entitlement.ValidUntilUtc.Value);
        if (!valid)
            return Create(CiAiRepositoryAdmissionOutcome.EntitlementUnavailable, "CIAI_ENTITLEMENT_UNAVAILABLE", count, count);
        if (configured.Contains(request.CandidateRepository))
            return Create(CiAiRepositoryAdmissionOutcome.Admitted, "CIAI_REPOSITORY_ALREADY_ENROLLED", count, count);
        if (count >= entitlement.MaximumConfiguredRepositories)
            return Create(CiAiRepositoryAdmissionOutcome.UpgradeRequired, "CIAI_LICENSE_REPOSITORY_LIMIT_EXCEEDED", count, count);
        return Create(CiAiRepositoryAdmissionOutcome.Admitted, "CIAI_REPOSITORY_ADMISSION_ELIGIBLE", count, count + 1);

        CiAiRepositoryAdmissionReport Create(CiAiRepositoryAdmissionOutcome outcome, string code, int current, int projected) =>
            new(outcome, code, entitlement.LicenseeProfileId, request.CandidateRepository, current, projected,
                entitlement.MaximumConfiguredRepositories, entitlement.EntitlementId, request.RequestedAtUtc, request.CorrelationId);
    }
}
