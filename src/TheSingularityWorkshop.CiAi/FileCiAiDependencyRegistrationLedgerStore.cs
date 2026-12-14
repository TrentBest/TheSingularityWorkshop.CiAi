using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace TheSingularityWorkshop.CiAi;

/// <summary>
/// Durable receiver-side store for the latest complete dependency snapshot from each source.
/// Persisted verification is retained as audit evidence, but every reload requires host revalidation.
/// </summary>
public sealed class FileCiAiDependencyRegistrationLedgerStore : ICiAiDependencyRegistrationLedgerStore
{
    private const int LegacySchemaVersion = 1;
    private const int CurrentSchemaVersion = 2;
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };
    private readonly string _directory;

    public FileCiAiDependencyRegistrationLedgerStore(string directory)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(directory);
        _directory = Path.GetFullPath(directory);
    }

    /// <summary>
    /// Applies and persists a complete snapshot after external source authentication and exact-SHA
    /// verification. The durable audit retains the exact run evidence and trust-decision facts;
    /// it is not a credential and must be revalidated by the host after reload.
    /// </summary>
    public CiAiDependencyRegistrationApplyResult ApplyVerifiedSnapshot(
        CiAiDependencyRegistrationSourceVerification verification)
    {
        ArgumentNullException.ThrowIfNull(verification);
        var snapshot = verification.Snapshot;
        var sourceRevision = verification.SourceRevision;
        var audit = CiAiDependencyRegistrationVerificationAudit.FromVerification(verification);
        var path = GetPath(snapshot.SourceRepository);
        Directory.CreateDirectory(_directory);
        using var fileLock = new FileStream(path + ".lock", FileMode.OpenOrCreate,
            FileAccess.ReadWrite, FileShare.None);

        var current = File.Exists(path) ? Read(path) : null;
        var result = CiAiDependencyRegistrationLedger.ApplyVerifiedSnapshot(
            current, snapshot, sourceRevision, audit);
        var isExplicitRevalidation = result.Status == CiAiDependencyRegistrationApplyStatus.Duplicate &&
            current?.VerificationStatus != CiAiDependencyRegistrationVerificationStatus.VerifiedInCurrentProcess &&
            result.Ledger?.VerificationStatus == CiAiDependencyRegistrationVerificationStatus.VerifiedInCurrentProcess;
        if (result.Status != CiAiDependencyRegistrationApplyStatus.Applied && !isExplicitRevalidation)
            return result;

        var payload = snapshot.ToJson();
        var digest = Digest(payload);
        var auditJson = JsonSerializer.Serialize(audit, JsonOptions);
        var auditDigest = Digest(auditJson);
        var stored = new StoredLedger(CurrentSchemaVersion, snapshot.SourceRepository,
            sourceRevision, snapshot.SourceCommitSha, payload, digest, auditJson, auditDigest);
        var temporaryPath = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            using (var output = new FileStream(temporaryPath, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                JsonSerializer.Serialize(output, stored, JsonOptions);
                output.Flush(flushToDisk: true);
            }
            File.Move(temporaryPath, path, overwrite: true);
        }
        finally
        {
            if (File.Exists(temporaryPath)) File.Delete(temporaryPath);
        }

        return result;
    }

    /// <summary>
    /// Loads the accepted source snapshot. Schema-v2 records require host revalidation;
    /// schema-v1 records are explicitly marked legacy and unverified.
    /// </summary>
    public CiAiDependencyRegistrationLedger? Load(string sourceRepository)
    {
        var path = GetPath(sourceRepository);
        if (!File.Exists(path)) return null;
        using var fileLock = new FileStream(path + ".lock", FileMode.OpenOrCreate,
            FileAccess.ReadWrite, FileShare.None);
        return Read(path);
    }

    /// <summary>Loads all source ledgers in deterministic source-repository order.</summary>
    public IReadOnlyList<CiAiDependencyRegistrationLedger> ReadAll()
    {
        if (!Directory.Exists(_directory)) return Array.Empty<CiAiDependencyRegistrationLedger>();
        var ledgers = new List<CiAiDependencyRegistrationLedger>();
        foreach (var path in Directory.EnumerateFiles(_directory, "*.json").OrderBy(value => value, StringComparer.Ordinal))
        {
            using var fileLock = new FileStream(path + ".lock", FileMode.OpenOrCreate,
                FileAccess.ReadWrite, FileShare.None);
            ledgers.Add(Read(path));
        }
        return Array.AsReadOnly(ledgers.OrderBy(item => item.SourceRepository, StringComparer.OrdinalIgnoreCase)
            .ToArray());
    }

    private string GetPath(string sourceRepository)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sourceRepository);
        if (!RepositoryIdentity.IsValid(sourceRepository))
            throw new ArgumentException("Source repository must be canonical owner/repository.", nameof(sourceRepository));
        var key = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(sourceRepository.ToUpperInvariant())));
        return Path.Combine(_directory, key + ".json");
    }

    private static CiAiDependencyRegistrationLedger Read(string path)
    {
        using var input = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
        var stored = JsonSerializer.Deserialize<StoredLedger>(input)
            ?? throw new InvalidDataException("Dependency registration ledger is empty.");
        if (stored.SchemaVersion is not (LegacySchemaVersion or CurrentSchemaVersion) ||
            string.IsNullOrWhiteSpace(stored.SourceRepository) ||
            stored.SourceRevision < 1 ||
            stored.SourceCommitSha is not { Length: 40 } ||
            !stored.SourceCommitSha.All(Uri.IsHexDigit) ||
            string.IsNullOrWhiteSpace(stored.SnapshotJson) ||
            stored.SnapshotSha256 is not { Length: 64 } ||
            !stored.SnapshotSha256.All(Uri.IsHexDigit))
            throw new InvalidDataException("Dependency registration ledger envelope is invalid.");

        if (!string.Equals(Digest(stored.SnapshotJson), stored.SnapshotSha256, StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Dependency registration ledger snapshot digest is invalid.");

        try
        {
            var snapshot = CiAiDependencyRegistrationSnapshot.FromJson(stored.SnapshotJson);
            if (!string.Equals(snapshot.SourceRepository, stored.SourceRepository, StringComparison.OrdinalIgnoreCase) ||
                !string.Equals(snapshot.SourceCommitSha, stored.SourceCommitSha, StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("Dependency registration ledger identity does not match its snapshot.");

            if (stored.SchemaVersion == LegacySchemaVersion)
            {
                if (stored.VerificationAuditJson is not null || stored.VerificationAuditSha256 is not null)
                    throw new InvalidDataException("Legacy dependency ledger unexpectedly contains verification audit fields.");
                return CiAiDependencyRegistrationLedger.RestoreFromDurableSnapshot(
                    snapshot, stored.SourceRevision, null,
                    CiAiDependencyRegistrationVerificationStatus.LegacyUnverified);
            }

            if (string.IsNullOrWhiteSpace(stored.VerificationAuditJson) ||
                stored.VerificationAuditSha256 is not { Length: 64 } ||
                !stored.VerificationAuditSha256.All(Uri.IsHexDigit) ||
                !string.Equals(Digest(stored.VerificationAuditJson), stored.VerificationAuditSha256,
                    StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("Dependency registration verification audit digest is missing or invalid.");

            var audit = JsonSerializer.Deserialize<CiAiDependencyRegistrationVerificationAudit>(
                stored.VerificationAuditJson)
                ?? throw new InvalidDataException("Dependency registration verification audit is empty.");
            audit.ValidateFor(snapshot, stored.SourceRevision);
            return CiAiDependencyRegistrationLedger.RestoreFromDurableSnapshot(
                snapshot, stored.SourceRevision, audit,
                CiAiDependencyRegistrationVerificationStatus.RequiresHostRevalidation);
        }
        catch (JsonException exception)
        {
            throw new InvalidDataException("Dependency registration ledger snapshot or audit is malformed.", exception);
        }
        catch (ArgumentException exception)
        {
            throw new InvalidDataException("Dependency registration ledger snapshot violates its contract.", exception);
        }
    }

    private static string Digest(string payload)
        => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(payload))).ToLowerInvariant();

    private sealed record StoredLedger(
        int SchemaVersion,
        string SourceRepository,
        long SourceRevision,
        string SourceCommitSha,
        string SnapshotJson,
        string SnapshotSha256,
        string? VerificationAuditJson = null,
        string? VerificationAuditSha256 = null);
}
