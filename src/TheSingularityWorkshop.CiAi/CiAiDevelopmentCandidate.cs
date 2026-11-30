using System.Security.Cryptography;
using System.Text;

namespace TheSingularityWorkshop.CiAi;

/// <summary>
/// One immutable, not-yet-introduced source candidate produced by an isolated host sandbox.
/// This contract identifies content and provenance; it does not authorize repository mutation.
/// </summary>
public sealed class CiAiDevelopmentCandidate
{
    private CiAiDevelopmentCandidate(
        string candidateId,
        string repository,
        string baseSha,
        string taskId,
        string correlationId,
        string modelInvocationId,
        string artifactSha256,
        string manifestSha256,
        IReadOnlyList<CiAiCandidateFile> files,
        DateTimeOffset createdAt)
    {
        CandidateId = candidateId;
        Repository = repository;
        BaseSha = baseSha;
        TaskId = taskId;
        CorrelationId = correlationId;
        ModelInvocationId = modelInvocationId;
        ArtifactSha256 = artifactSha256;
        ManifestSha256 = manifestSha256;
        Files = files;
        CreatedAt = createdAt;
    }

    /// <summary>Stable content-and-provenance identity, prefixed with <c>candidate_</c>.</summary>
    public string CandidateId { get; }
    public string Repository { get; }
    public string BaseSha { get; }
    public string TaskId { get; }
    public string CorrelationId { get; }
    public string ModelInvocationId { get; }
    public string ArtifactSha256 { get; }
    public string ManifestSha256 { get; }
    public IReadOnlyList<CiAiCandidateFile> Files { get; }
    public DateTimeOffset CreatedAt { get; }

    /// <summary>
    /// Creates a validated immutable candidate identity from a host-produced sandbox artifact
    /// and its complete changed-file manifest. No branch, commit, or repository write is created.
    /// </summary>
    public static CiAiDevelopmentCandidate Create(
        string repository,
        string baseSha,
        string taskId,
        string correlationId,
        string modelInvocationId,
        string artifactSha256,
        IEnumerable<CiAiCandidateFile> files,
        DateTimeOffset createdAt)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(repository);
        ArgumentException.ThrowIfNullOrWhiteSpace(baseSha);
        ArgumentException.ThrowIfNullOrWhiteSpace(taskId);
        ArgumentException.ThrowIfNullOrWhiteSpace(correlationId);
        ArgumentException.ThrowIfNullOrWhiteSpace(modelInvocationId);
        ArgumentException.ThrowIfNullOrWhiteSpace(artifactSha256);
        ArgumentNullException.ThrowIfNull(files);

        if (!RepositoryIdentity.IsValid(repository))
            throw new ArgumentException("Candidate repository must use canonical owner/name identity.", nameof(repository));
        ValidateSha(baseSha, 40, nameof(baseSha));
        ValidateSha(artifactSha256, 64, nameof(artifactSha256));
        ValidateIdentity(taskId, nameof(taskId), 128);
        ValidateIdentity(correlationId, nameof(correlationId), 128);
        ValidateIdentity(modelInvocationId, nameof(modelInvocationId), 256);
        if (createdAt == default)
            throw new ArgumentException("Candidate creation time is required.", nameof(createdAt));

        var materialized = files.ToArray();
        if (materialized.Length is < 1 or > 512 || materialized.Any(file => file is null))
            throw new ArgumentException("A candidate must contain between 1 and 512 changed files.", nameof(files));

        var normalized = materialized
            .Select(file => file.Validate())
            .OrderBy(file => file.Path, StringComparer.Ordinal)
            .ToArray();
        if (normalized.Select(file => file.Path).Distinct(StringComparer.Ordinal).Count() != normalized.Length)
            throw new ArgumentException("Candidate manifest paths must be unique.", nameof(files));

        var manifestDigest = Hash(string.Join("\n", normalized.Select(file =>
            $"{file.Path}\0{file.ContentSha256}")));
        var normalizedBaseSha = baseSha.ToLowerInvariant();
        var normalizedArtifactSha = artifactSha256.ToLowerInvariant();
        var identity = string.Join("\n",
            "ciai.development-candidate.v1",
            repository,
            normalizedBaseSha,
            taskId,
            correlationId,
            modelInvocationId,
            normalizedArtifactSha,
            manifestDigest);
        var candidateDigest = Hash(identity);

        return new CiAiDevelopmentCandidate(
            $"candidate_{candidateDigest}",
            repository,
            normalizedBaseSha,
            taskId,
            correlationId,
            modelInvocationId,
            normalizedArtifactSha,
            manifestDigest,
            Array.AsReadOnly(normalized),
            createdAt);
    }

    /// <summary>Recomputes the content-and-provenance identity to detect altered in-memory data.</summary>
    public bool HasValidIdentity()
    {
        try
        {
            var rebuilt = Create(Repository, BaseSha, TaskId, CorrelationId, ModelInvocationId,
                ArtifactSha256, Files, CreatedAt);
            return string.Equals(CandidateId, rebuilt.CandidateId, StringComparison.Ordinal) &&
                string.Equals(ManifestSha256, rebuilt.ManifestSha256, StringComparison.Ordinal);
        }
        catch (ArgumentException)
        {
            return false;
        }
    }

    private static void ValidateIdentity(string value, string parameterName, int maximumLength)
    {
        if (value.Length > maximumLength || value.Any(char.IsControl))
            throw new ArgumentException("Candidate provenance identifiers must be bounded and control-free.", parameterName);
    }

    private static void ValidateSha(string value, int length, string parameterName)
    {
        if (value.Length != length || !value.All(Uri.IsHexDigit))
            throw new ArgumentException($"A full {length}-character hexadecimal digest is required.", parameterName);
    }

    private static string Hash(string value) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value))).ToLowerInvariant();
}

/// <summary>A repository-relative changed file and the SHA-256 digest of its exact content bytes.</summary>
public sealed record CiAiCandidateFile(string Path, string ContentSha256)
{
    public CiAiCandidateFile Validate()
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(Path);
        ArgumentException.ThrowIfNullOrWhiteSpace(ContentSha256);
        if (Path.Length > 512 || Path.StartsWith('/') || Path.Contains('\\') || Path.Contains(':') ||
            Path.Any(char.IsControl) ||
            Path.Split('/').Any(segment => segment.Length == 0 || segment is "." or ".."))
            throw new ArgumentException("Candidate file path must be a safe, bounded repository-relative path.", nameof(Path));
        if (ContentSha256.Length != 64 || !ContentSha256.All(Uri.IsHexDigit))
            throw new ArgumentException("Candidate file content digest must be a full 64-character SHA-256 value.", nameof(ContentSha256));
        return this with { ContentSha256 = ContentSha256.ToLowerInvariant() };
    }
}
