namespace TheSingularityWorkshop.CiAi;

/// <summary>
/// One source-backed observation that a MicroBundle descriptor declares a provider identifier.
/// This records declaration metadata only; it does not imply typed resolution, semantic
/// compatibility, provider registration, or authorization.
/// </summary>
public sealed record CiAiCapabilityProviderDeclarationObservation
{
    public const string CurrentSchema = "ciai.capability-provider-declaration.v1";

    public CiAiCapabilityProviderDeclarationObservation(
        string sourceRepository,
        string sourceCommitSha,
        string sourcePath,
        string sourceBlobSha,
        ulong bundleId,
        string bundleVersion,
        string providerId,
        DateTimeOffset observedAtUtc,
        string? providerContractVersion = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sourceRepository);
        ArgumentException.ThrowIfNullOrWhiteSpace(sourceCommitSha);
        ArgumentException.ThrowIfNullOrWhiteSpace(sourcePath);
        ArgumentException.ThrowIfNullOrWhiteSpace(sourceBlobSha);
        ArgumentException.ThrowIfNullOrWhiteSpace(bundleVersion);
        ArgumentException.ThrowIfNullOrWhiteSpace(providerId);

        if (!RepositoryIdentity.IsValid(sourceRepository))
            throw new ArgumentException("Source repository must use canonical owner/repository identity.", nameof(sourceRepository));
        if (!IsGitSha(sourceCommitSha))
            throw new ArgumentException("Source commit must be a full 40-character hexadecimal SHA.", nameof(sourceCommitSha));
        if (!IsGitSha(sourceBlobSha))
            throw new ArgumentException("Source blob must be a full 40-character hexadecimal SHA.", nameof(sourceBlobSha));
        if (sourcePath.Length > 500 || sourcePath.StartsWith('/') ||
            sourcePath.Contains('\\') || sourcePath.Split('/').Any(x => x is "" or "." or "..") ||
            sourcePath.Any(char.IsControl))
            throw new ArgumentException("Source path must be a bounded repository-relative path.", nameof(sourcePath));
        if (bundleId == 0)
            throw new ArgumentOutOfRangeException(nameof(bundleId));
        if (!IsBoundedIdentifier(bundleVersion, 100))
            throw new ArgumentException("Bundle version must be a bounded non-empty value.", nameof(bundleVersion));
        if (!IsBoundedIdentifier(providerId, 200))
            throw new ArgumentException("Provider ID must be a bounded non-empty value.", nameof(providerId));
        if (providerContractVersion is not null && !IsBoundedIdentifier(providerContractVersion, 100))
            throw new ArgumentException("Provider contract version must be a bounded non-empty value when supplied.", nameof(providerContractVersion));
        if (observedAtUtc == default)
            throw new ArgumentException("Observation time is required.", nameof(observedAtUtc));

        SourceRepository = sourceRepository.Trim();
        SourceCommitSha = sourceCommitSha.ToLowerInvariant();
        SourcePath = sourcePath;
        SourceBlobSha = sourceBlobSha.ToLowerInvariant();
        BundleId = bundleId;
        BundleVersion = bundleVersion.Trim();
        ProviderId = providerId.Trim();
        ProviderContractVersion = providerContractVersion?.Trim();
        ObservedAtUtc = observedAtUtc.ToUniversalTime();
        Id = CreateStableId(SourceRepository, BundleId, BundleVersion, ProviderId, ProviderContractVersion);
    }

    public string SchemaVersion => CurrentSchema;
    public string Id { get; }
    public string EvidenceState => "declared";
    public string SourceRepository { get; }
    public string SourceCommitSha { get; }
    public string SourcePath { get; }
    public string SourceBlobSha { get; }
    public ulong BundleId { get; }
    public string BundleVersion { get; }
    public string ProviderId { get; }
    public string? ProviderContractVersion { get; }
    public bool IsVersionPinned => ProviderContractVersion is not null;
    public DateTimeOffset ObservedAtUtc { get; }

    private static bool IsGitSha(string value) =>
        value.Length == 40 && value.All(Uri.IsHexDigit);

    private static bool IsBoundedIdentifier(string value, int maximumLength) =>
        value.Length is > 0 && value.Length <= maximumLength &&
        !string.IsNullOrWhiteSpace(value) && !value.Any(char.IsControl);

    private static string CreateStableId(
        string repository, ulong bundleId, string bundleVersion, string providerId, string? contractVersion)
    {
        var identity = string.Join("\n",
            repository.ToUpperInvariant(),
            bundleId.ToString(System.Globalization.CultureInfo.InvariantCulture),
            bundleVersion,
            providerId,
            contractVersion ?? "<unversioned>");
        var digest = System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(identity));
        return "provider-declaration-" + Convert.ToHexString(digest.AsSpan(0, 12)).ToLowerInvariant();
    }
}
