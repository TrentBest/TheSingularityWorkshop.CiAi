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
        ulong experienceId,
        string experienceVersion,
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
        ArgumentException.ThrowIfNullOrWhiteSpace(experienceVersion);
        ArgumentException.ThrowIfNullOrWhiteSpace(identityState);
        ArgumentNullException.ThrowIfNull(fieldMappings);

        ValidateSha(experiencesSourceCommitSha, nameof(experiencesSourceCommitSha));
        ValidateSha(experiencesSourceBlobSha, nameof(experiencesSourceBlobSha));
        ValidateSha(anyAppSourceCommitSha, nameof(anyAppSourceCommitSha));
        ValidateSha(anyAppSourceBlobSha, nameof(anyAppSourceBlobSha));
        ValidatePath(experiencesSourcePath, nameof(experiencesSourcePath));
        ValidatePath(anyAppSourcePath, nameof(anyAppSourcePath));
        if (experienceId == 0) throw new ArgumentOutOfRangeException(nameof(experienceId));
        if (runtimeId == 0) throw new ArgumentOutOfRangeException(nameof(runtimeId));
        if (experienceVersion.Length > 100 || experienceVersion != experienceVersion.Trim() ||
            experienceVersion.Any(char.IsControl))
            throw new ArgumentException("Experience version must be a bounded, exact value.", nameof(experienceVersion));
        if (identityState is not ("unmatched" or "candidate" or "verified"))
            throw new ArgumentException("Identity state must be unmatched, candidate, or verified.", nameof(identityState));
        if (fieldMappings.Count > 100)
            throw new ArgumentOutOfRangeException(nameof(fieldMappings), "At most 100 field mappings are supported.");
        if (fieldMappings.Any(mapping => mapping is null))
            throw new ArgumentException("Field mappings cannot contain null entries.", nameof(fieldMappings));
        if (fieldMappings.Select(mapping => mapping.SourceField).Distinct(StringComparer.Ordinal).Count() != fieldMappings.Count)
            throw new ArgumentException("A source field can appear only once in a correspondence.", nameof(fieldMappings));
        if (identityState == "verified" && (fieldMappings.Any(mapping => mapping.State != "verified") ||
            string.IsNullOrWhiteSpace(verificationEvidence) || verificationEvidence.Length > 1000 ||
            verificationEvidence.Any(char.IsControl)))
            throw new ArgumentException("A verified identity requires every field mapping to be verified and bounded verification evidence.", nameof(verificationEvidence));
        if (identityState != "verified" && verificationEvidence is not null)
            throw new ArgumentException("Verification evidence is only valid for a verified correspondence.", nameof(verificationEvidence));
        if (observedAtUtc == default) throw new ArgumentException("Observation time is required.", nameof(observedAtUtc));

        ExperiencesSourceCommitSha = experiencesSourceCommitSha.ToLowerInvariant();
        ExperiencesSourcePath = experiencesSourcePath;
        ExperiencesSourceBlobSha = experiencesSourceBlobSha.ToLowerInvariant();
        AnyAppSourceCommitSha = anyAppSourceCommitSha.ToLowerInvariant();
        AnyAppSourcePath = anyAppSourcePath;
        AnyAppSourceBlobSha = anyAppSourceBlobSha.ToLowerInvariant();
        ExperienceId = experienceId;
        ExperienceVersion = experienceVersion;
        RuntimeId = runtimeId;
        IdentityState = identityState;
        VerificationEvidence = verificationEvidence;
        FieldMappings = Array.AsReadOnly(fieldMappings.ToArray());
        ObservedAtUtc = observedAtUtc.ToUniversalTime();
        Id = CreateId(ExperiencesSourceCommitSha, ExperiencesSourceBlobSha,
            AnyAppSourceCommitSha, AnyAppSourceBlobSha, experienceId, experienceVersion, runtimeId);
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
    public ulong ExperienceId { get; }
    public string ExperienceVersion { get; }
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

    private static void ValidatePath(string value, string parameterName)
    {
        if (value.Length > 500 || value.StartsWith('/') || value.Contains('\\') ||
            value.Split('/').Any(part => part is "" or "." or "..") || value.Any(char.IsControl))
            throw new ArgumentException("Source path must be a bounded repository-relative path.", parameterName);
    }

    private static string CreateId(string experiencesCommit, string experiencesBlob,
        string anyAppCommit, string anyAppBlob, ulong experienceId, string version, ulong runtimeId)
    {
        var identity = string.Join("\n", experiencesCommit, experiencesBlob, anyAppCommit,
            anyAppBlob, experienceId.ToString(System.Globalization.CultureInfo.InvariantCulture),
            version, runtimeId.ToString(System.Globalization.CultureInfo.InvariantCulture));
        var digest = System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(identity));
        return "manifest-correspondence-" + Convert.ToHexString(digest.AsSpan(0, 12)).ToLowerInvariant();
    }
}

/// <summary>
/// One explicit field-level mapping decision. A null target field means the source field
/// remains unmapped; it must not be silently discarded.
/// </summary>
public sealed record CiAiManifestFieldMapping
{
    public CiAiManifestFieldMapping(string sourceField, string? targetField, string state)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sourceField);
        ArgumentException.ThrowIfNullOrWhiteSpace(state);
        if (sourceField.Length > 200 || sourceField.Any(char.IsControl))
            throw new ArgumentException("Source field must be a bounded field path.", nameof(sourceField));
        if (targetField is not null &&
            (string.IsNullOrWhiteSpace(targetField) || targetField.Length > 200 || targetField.Any(char.IsControl)))
            throw new ArgumentException("Target field must be null or a bounded field path.", nameof(targetField));
        if (state is not ("unmapped" or "candidate" or "verified"))
            throw new ArgumentException("Mapping state must be unmapped, candidate, or verified.", nameof(state));
        if ((targetField is null) != (state == "unmapped"))
            throw new ArgumentException("Unmapped fields require a null target; mapped fields require a target.", nameof(targetField));

        SourceField = sourceField;
        TargetField = targetField;
        State = state;
    }

    public string SourceField { get; }
    public string? TargetField { get; }
    public string State { get; }
}
