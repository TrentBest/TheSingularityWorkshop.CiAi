namespace TheSingularityWorkshop.CiAi;

/// <summary>
/// Records a proposed relationship between the independent Experiences and AnyApp manifest
/// contracts. It is index metadata only: it neither rewrites either document nor establishes
/// host compatibility, provider selection, admission, or execution authority.
/// </summary>
public sealed record CiAiManifestCorrespondenceObservation
{
    public const string CurrentSchema = "ciai.manifest-correspondence.v1";

    public CiAiManifestCorrespondenceObservation(
        string experiencesSourceCommitSha,
        string experiencesSourcePath,
        string experiencesSourceBlobSha,
        string anyAppSourceCommitSha,
        string anyAppSourcePath,
        string anyAppSourceBlobSha,
        ulong experiencesExperienceId,
        string experiencesVersion,
        ulong anyAppExperienceId,
        string anyAppVersion,
        ulong runtimeId,
        string identityState,
        IReadOnlyList<CiAiManifestFieldMapping> fieldMappings,
        DateTimeOffset observedAtUtc,
        string? verificationEvidence = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(experiencesSourceCommitSha);
        ArgumentException.ThrowIfNullOrWhiteSpace(experiencesSourcePath);
        ArgumentException.ThrowIfNullOrWhiteSpace(experiencesSourceBlobSha);
        ArgumentException.ThrowIfNullOrWhiteSpace(anyAppSourceCommitSha);
        ArgumentException.ThrowIfNullOrWhiteSpace(anyAppSourcePath);
        ArgumentException.ThrowIfNullOrWhiteSpace(anyAppSourceBlobSha);
        ArgumentException.ThrowIfNullOrWhiteSpace(experiencesVersion);
        ArgumentException.ThrowIfNullOrWhiteSpace(anyAppVersion);
        ArgumentException.ThrowIfNullOrWhiteSpace(identityState);
        ArgumentNullException.ThrowIfNull(fieldMappings);

        ValidateSha(experiencesSourceCommitSha, nameof(experiencesSourceCommitSha));
        ValidateSha(experiencesSourceBlobSha, nameof(experiencesSourceBlobSha));
        ValidateSha(anyAppSourceCommitSha, nameof(anyAppSourceCommitSha));
        ValidateSha(anyAppSourceBlobSha, nameof(anyAppSourceBlobSha));
        ValidatePath(experiencesSourcePath, nameof(experiencesSourcePath));
        ValidatePath(anyAppSourcePath, nameof(anyAppSourcePath));
        if (experiencesExperienceId == 0) throw new ArgumentOutOfRangeException(nameof(experiencesExperienceId));
        if (anyAppExperienceId == 0) throw new ArgumentOutOfRangeException(nameof(anyAppExperienceId));
        if (runtimeId == 0) throw new ArgumentOutOfRangeException(nameof(runtimeId));
        ValidateVersion(experiencesVersion, nameof(experiencesVersion));
        ValidateVersion(anyAppVersion, nameof(anyAppVersion));
        if (identityState is not ("unmatched" or "candidate" or "verified"))
            throw new ArgumentException("Identity state must be unmatched, candidate, or verified.", nameof(identityState));
        if (fieldMappings.Count > 100)
            throw new ArgumentOutOfRangeException(nameof(fieldMappings), "At most 100 field mappings are supported.");
        if (fieldMappings.Any(mapping => mapping is null))
            throw new ArgumentException("Field mappings cannot contain null entries.", nameof(fieldMappings));
        if (fieldMappings.Select(mapping => mapping.SourceContract + "." + mapping.SourceField)
            .Distinct(StringComparer.Ordinal).Count() != fieldMappings.Count)
            throw new ArgumentException("A source field can appear only once per source contract.", nameof(fieldMappings));
        if (identityState == "verified" && (experiencesExperienceId != anyAppExperienceId ||
            !string.Equals(experiencesVersion, anyAppVersion, StringComparison.Ordinal) ||
            fieldMappings.Any(mapping => mapping.State != "verified") ||
            string.IsNullOrWhiteSpace(verificationEvidence) || verificationEvidence.Length > 1000 ||
            verificationEvidence.Any(char.IsControl)))
            throw new ArgumentException("A verified identity requires equal identity values, every field mapping verified, and bounded verification evidence.", nameof(verificationEvidence));
        if (identityState != "verified" && verificationEvidence is not null)
            throw new ArgumentException("Verification evidence is only valid for a verified correspondence.", nameof(verificationEvidence));
        if (observedAtUtc == default) throw new ArgumentException("Observation time is required.", nameof(observedAtUtc));

        ExperiencesSourceCommitSha = experiencesSourceCommitSha.ToLowerInvariant();
        ExperiencesSourcePath = experiencesSourcePath;
        ExperiencesSourceBlobSha = experiencesSourceBlobSha.ToLowerInvariant();
        AnyAppSourceCommitSha = anyAppSourceCommitSha.ToLowerInvariant();
        AnyAppSourcePath = anyAppSourcePath;
        AnyAppSourceBlobSha = anyAppSourceBlobSha.ToLowerInvariant();
        ExperiencesExperienceId = experiencesExperienceId;
        ExperiencesVersion = experiencesVersion;
        AnyAppExperienceId = anyAppExperienceId;
        AnyAppVersion = anyAppVersion;
        RuntimeId = runtimeId;
        IdentityState = identityState;
        VerificationEvidence = verificationEvidence;
        FieldMappings = Array.AsReadOnly(fieldMappings.ToArray());
        ObservedAtUtc = observedAtUtc.ToUniversalTime();
        Id = CreateId(ExperiencesSourceCommitSha, ExperiencesSourceBlobSha,
            AnyAppSourceCommitSha, AnyAppSourceBlobSha, experiencesExperienceId, experiencesVersion,
            anyAppExperienceId, anyAppVersion, runtimeId);
    }

    public string SchemaVersion => CurrentSchema;
    public string Id { get; }
    public string EvidenceState => IdentityState;
    public string ExperiencesRepository => "TrentBest/TheSingularityWorkshop.Experiences";
    public string ExperiencesSchema => "workshop.experience-manifest.v1";
    public string AnyAppRepository => "TrentBest/AnyApp";
    public string AnyAppSchema => "anyapp.portable-experience.v1";
    public string ExperiencesSourceCommitSha { get; }
    public string ExperiencesSourcePath { get; }
    public string ExperiencesSourceBlobSha { get; }
    public string AnyAppSourceCommitSha { get; }
    public string AnyAppSourcePath { get; }
    public string AnyAppSourceBlobSha { get; }
    public ulong ExperiencesExperienceId { get; }
    public string ExperiencesVersion { get; }
    public ulong AnyAppExperienceId { get; }
    public string AnyAppVersion { get; }
    public ulong RuntimeId { get; }
    public string IdentityState { get; }
    public string? VerificationEvidence { get; }
    public IReadOnlyList<CiAiManifestFieldMapping> FieldMappings { get; }
    public DateTimeOffset ObservedAtUtc { get; }

    private static void ValidateSha(string value, string parameterName)
    {
        if (value.Length != 40 || !value.All(Uri.IsHexDigit))
            throw new ArgumentException("Source commit and blob identities must be full 40-character hexadecimal SHAs.", parameterName);
    }

    private static void ValidateVersion(string value, string parameterName)
    {
        if (value.Length > 100 || value != value.Trim() || value.Any(char.IsControl))
            throw new ArgumentException("Manifest version must be a bounded, exact value.", parameterName);
    }

    private static void ValidatePath(string value, string parameterName)
    {
        if (value.Length > 500 || value.StartsWith('/') || value.Contains('\\') ||
            value.Split('/').Any(part => part is "" or "." or "..") || value.Any(char.IsControl))
            throw new ArgumentException("Source path must be a bounded repository-relative path.", parameterName);
    }

    private static string CreateId(string experiencesCommit, string experiencesBlob,
        string anyAppCommit, string anyAppBlob, ulong experiencesExperienceId, string experiencesVersion,
        ulong anyAppExperienceId, string anyAppVersion, ulong runtimeId)
    {
        var identity = string.Join("\n", experiencesCommit, experiencesBlob, anyAppCommit,
            anyAppBlob, experiencesExperienceId.ToString(System.Globalization.CultureInfo.InvariantCulture),
            experiencesVersion, anyAppExperienceId.ToString(System.Globalization.CultureInfo.InvariantCulture),
            anyAppVersion, runtimeId.ToString(System.Globalization.CultureInfo.InvariantCulture));
        var digest = System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(identity));
        return "manifest-correspondence-" + Convert.ToHexString(digest.AsSpan(0, 12)).ToLowerInvariant();
    }
}

/// <summary>
/// One explicit field-level mapping decision. A null target field means the source field
/// remains unmapped; it must not be silently discarded. SourceContract is experiences or anyapp.
/// </summary>
public sealed record CiAiManifestFieldMapping
{
    public CiAiManifestFieldMapping(string sourceContract, string sourceField, string? targetField, string state)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sourceContract);
        ArgumentException.ThrowIfNullOrWhiteSpace(sourceField);
        ArgumentException.ThrowIfNullOrWhiteSpace(state);
        if (sourceContract is not ("experiences" or "anyapp"))
            throw new ArgumentException("Source contract must be experiences or anyapp.", nameof(sourceContract));
        if (sourceField.Length > 200 || sourceField.Any(char.IsControl))
            throw new ArgumentException("Source field must be a bounded field path.", nameof(sourceField));
        if (targetField is not null &&
            (string.IsNullOrWhiteSpace(targetField) || targetField.Length > 200 || targetField.Any(char.IsControl)))
            throw new ArgumentException("Target field must be null or a bounded field path.", nameof(targetField));
        if (state is not ("unmapped" or "candidate" or "verified"))
            throw new ArgumentException("Mapping state must be unmapped, candidate, or verified.", nameof(state));
        if ((targetField is null) != (state == "unmapped"))
            throw new ArgumentException("Unmapped fields require a null target; mapped fields require a target.", nameof(targetField));

        SourceContract = sourceContract;
        SourceField = sourceField;
        TargetField = targetField;
        State = state;
    }

    public string SourceContract { get; }
    public string SourceField { get; }
    public string? TargetField { get; }
    public string State { get; }
}
