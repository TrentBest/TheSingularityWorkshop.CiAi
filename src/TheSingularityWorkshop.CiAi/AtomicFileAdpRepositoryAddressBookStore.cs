using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace TheSingularityWorkshop.CiAi;

/// <summary>
/// Durable repository address book with exclusive file-lock serialization and one atomic capacity boundary per licensee.
/// The signed entitlement is verified while holding the global address-book lock so concurrent
/// reservations cannot both consume the final repository allowance. The verifier must be bounded
/// and local; a network-bound verifier would serialize all address-book operations.
/// </summary>
/// <remarks>
/// This is a local durable store implementation, not a distributed database. The lock uses exclusive
/// file sharing; current contract tests prove in-process concurrency, not separate-process contention.
/// Production hosts sharing an address book across machines must provide a transactional implementation
/// of <see cref="IAdpRepositoryAddressBookStore"/> with equivalent uniqueness and capacity guarantees.
/// </remarks>
public sealed class AtomicFileAdpRepositoryAddressBookStore : IAdpRepositoryAddressBookStore
{
    private const int CurrentStorageSchemaVersion = 1;
    private const int MaximumEntries = 100_000;
    private const int MaximumSnapshotBytes = 16 * 1024 * 1024;
    private static readonly JsonSerializerOptions JsonOptions = CreateJsonOptions();
    private readonly string _directory;
    private readonly string _snapshotPath;
    private readonly string _lockPath;
    private readonly ICiAiRepositoryEntitlementProofVerifier _entitlementVerifier;
    private readonly TimeProvider _timeProvider;

    public AtomicFileAdpRepositoryAddressBookStore(
        string directory,
        ICiAiRepositoryEntitlementProofVerifier entitlementVerifier,
        TimeProvider? timeProvider = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(directory);
        _directory = Path.GetFullPath(directory);
        _snapshotPath = Path.Combine(_directory, "address-book.json");
        _lockPath = Path.Combine(_directory, "address-book.lock");
        _entitlementVerifier = entitlementVerifier ?? throw new ArgumentNullException(nameof(entitlementVerifier));
        _timeProvider = timeProvider ?? TimeProvider.System;
    }

    public async ValueTask<AdpRepositoryEnrollmentResult> TryEnrollAsync(
        AdpRepositoryEnrollment enrollment,
        ReadOnlyMemory<byte> signedEntitlementProof,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(enrollment);
        var correlationId = Guid.NewGuid().ToString("N");
        if (enrollment.State != AdpRepositoryEnrollmentState.Active ||
            signedEntitlementProof.IsEmpty)
            return Result(AdpRepositoryEnrollmentOutcome.InvalidRequest, enrollment,
                "CIAI_ENROLLMENT_INVALID_REQUEST", correlationId);

        try
        {
            Directory.CreateDirectory(_directory);
            using var addressBookLock = await AcquireLockAsync(cancellationToken).ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();

            CiAiRepositoryEntitlement? entitlement;
            try
            {
                entitlement = await _entitlementVerifier.VerifyAsync(
                    signedEntitlementProof, cancellationToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch
            {
                return Result(AdpRepositoryEnrollmentOutcome.EntitlementUnavailable, enrollment,
                    "CIAI_ENTITLEMENT_UNAVAILABLE", correlationId);
            }

            var now = _timeProvider.GetUtcNow();
            if (entitlement is null ||
                entitlement.VerificationStatus != CiAiEntitlementVerificationStatus.Verified ||
                !string.Equals(entitlement.LicenseeProfileId, enrollment.LicenseeProfileId, StringComparison.Ordinal) ||
                now < entitlement.ValidFromUtc ||
                (entitlement.ValidUntilUtc is not null && now >= entitlement.ValidUntilUtc.Value))
                return Result(AdpRepositoryEnrollmentOutcome.EntitlementUnavailable, enrollment,
                    "CIAI_ENTITLEMENT_UNAVAILABLE", correlationId);

            var entries = ReadSnapshot();
            var existingById = entries.SingleOrDefault(item =>
                item.GitHubRepositoryId == enrollment.GitHubRepositoryId);
            if (existingById is not null)
            {
                if (existingById.State != AdpRepositoryEnrollmentState.Removed)
                {
                    if (existingById.AdpId != enrollment.AdpId ||
                        !string.Equals(existingById.LicenseeProfileId, enrollment.LicenseeProfileId, StringComparison.Ordinal))
                        return Result(AdpRepositoryEnrollmentOutcome.RepositoryConflict, existingById,
                            "CIAI_REPOSITORY_ALREADY_ASSIGNED", correlationId);

                    if (existingById.State != AdpRepositoryEnrollmentState.Active)
                        return Result(AdpRepositoryEnrollmentOutcome.RepositoryConflict, existingById,
                            "CIAI_REPOSITORY_NOT_ACTIVE", correlationId);

                    if (string.Equals(existingById.CanonicalRepository, enrollment.CanonicalRepository,
                        StringComparison.OrdinalIgnoreCase))
                        return Result(AdpRepositoryEnrollmentOutcome.AlreadyEnrolled, existingById,
                            "CIAI_REPOSITORY_ALREADY_ENROLLED", correlationId);

                    if (entries.Any(item =>
                        item.State != AdpRepositoryEnrollmentState.Removed &&
                        item.GitHubRepositoryId != enrollment.GitHubRepositoryId &&
                        string.Equals(item.CanonicalRepository, enrollment.CanonicalRepository,
                            StringComparison.OrdinalIgnoreCase)))
                        return Result(AdpRepositoryEnrollmentOutcome.RepositoryConflict, existingById,
                            "CIAI_REPOSITORY_NAME_ALREADY_ASSIGNED", correlationId);

                    var renamed = new AdpRepositoryEnrollment(
                        existingById.AdpId, existingById.LicenseeProfileId, existingById.GitHubRepositoryId,
                        enrollment.CanonicalRepository, enrollment.EnrolledByProfileId,
                        AdpRepositoryEnrollmentState.Active, enrollment.AuthorizationEvidenceReference,
                        now, checked(existingById.Version + 1));
                    ReplaceAndPersist(entries, existingById, renamed);
                    return Result(AdpRepositoryEnrollmentOutcome.Enrolled, renamed,
                        "CIAI_REPOSITORY_RENAMED", correlationId);
                }

                if (existingById.AdpId != enrollment.AdpId ||
                    !string.Equals(existingById.LicenseeProfileId, enrollment.LicenseeProfileId, StringComparison.Ordinal))
                    return Result(AdpRepositoryEnrollmentOutcome.RepositoryConflict, existingById,
                        "CIAI_REPOSITORY_REENROLLMENT_OWNER_CONFLICT", correlationId);
            }

            var canonicalConflict = entries.FirstOrDefault(item =>
                item.State != AdpRepositoryEnrollmentState.Removed &&
                string.Equals(item.CanonicalRepository, enrollment.CanonicalRepository,
                    StringComparison.OrdinalIgnoreCase) &&
                item.GitHubRepositoryId != enrollment.GitHubRepositoryId);
            if (canonicalConflict is not null)
                return Result(AdpRepositoryEnrollmentOutcome.RepositoryConflict, canonicalConflict,
                    "CIAI_REPOSITORY_NAME_ALREADY_ASSIGNED", correlationId);

            var configuredCount = entries.Count(item =>
                item.State != AdpRepositoryEnrollmentState.Removed &&
                string.Equals(item.LicenseeProfileId, enrollment.LicenseeProfileId, StringComparison.Ordinal));
            var isReactivation = existingById is not null;
            if (configuredCount >= entitlement.MaximumConfiguredRepositories)
                return Result(AdpRepositoryEnrollmentOutcome.UpgradeRequired, null,
                    "CIAI_LICENSE_REPOSITORY_LIMIT_EXCEEDED", correlationId);

            if (entries.Count >= MaximumEntries && !isReactivation)
                return Result(AdpRepositoryEnrollmentOutcome.StoreUnavailable, null,
                    "CIAI_ADDRESS_BOOK_CAPACITY_REACHED", correlationId);

            var accepted = new AdpRepositoryEnrollment(
                enrollment.AdpId, enrollment.LicenseeProfileId, enrollment.GitHubRepositoryId,
                enrollment.CanonicalRepository, enrollment.EnrolledByProfileId,
                AdpRepositoryEnrollmentState.Active, enrollment.AuthorizationEvidenceReference,
                now, isReactivation ? checked(existingById!.Version + 1) : 1);

            if (isReactivation)
                ReplaceAndPersist(entries, existingById!, accepted);
            else
            {
                entries.Add(accepted);
                PersistSnapshot(entries);
            }

            return Result(AdpRepositoryEnrollmentOutcome.Enrolled, accepted,
                isReactivation ? "CIAI_REPOSITORY_REENROLLED" : "CIAI_REPOSITORY_ENROLLED", correlationId);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (IOException)
        {
            return Result(AdpRepositoryEnrollmentOutcome.StoreUnavailable, null,
                "CIAI_ADDRESS_BOOK_STORE_UNAVAILABLE", correlationId);
        }
        catch (UnauthorizedAccessException)
        {
            return Result(AdpRepositoryEnrollmentOutcome.StoreUnavailable, null,
                "CIAI_ADDRESS_BOOK_STORE_UNAVAILABLE", correlationId);
        }
    }

    public async ValueTask<AdpRepositoryEnrollment?> FindByGitHubRepositoryIdAsync(
        long githubRepositoryId, CancellationToken cancellationToken = default)
    {
        if (githubRepositoryId <= 0)
            throw new ArgumentOutOfRangeException(nameof(githubRepositoryId));
        cancellationToken.ThrowIfCancellationRequested();
        Directory.CreateDirectory(_directory);
        using var addressBookLock = await AcquireLockAsync(cancellationToken).ConfigureAwait(false);
        var result = ReadSnapshot().SingleOrDefault(item => item.GitHubRepositoryId == githubRepositoryId);
        return result;
    }

    public async ValueTask<IReadOnlyList<AdpRepositoryEnrollment>> ListByAdpAsync(
        AdpId adpId, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(adpId.Value))
            throw new ArgumentException("A valid ADP identity is required.", nameof(adpId));
        cancellationToken.ThrowIfCancellationRequested();
        Directory.CreateDirectory(_directory);
        using var addressBookLock = await AcquireLockAsync(cancellationToken).ConfigureAwait(false);
        return Array.AsReadOnly(ReadSnapshot()
            .Where(item => item.AdpId == adpId)
            .OrderBy(item => item.CanonicalRepository, StringComparer.OrdinalIgnoreCase)
            .ToArray());
    }

    private static JsonSerializerOptions CreateJsonOptions()
    {
        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web);
        options.Converters.Add(new AdpIdJsonConverter());
        return options;
    }

    private sealed class AdpIdJsonConverter : JsonConverter<AdpId>
    {
        public override AdpId Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        {
            if (reader.TokenType != JsonTokenType.String)
                throw new JsonException("Stored ADP identity must be a string.");
            var value = reader.GetString();
            if (string.IsNullOrWhiteSpace(value))
                throw new JsonException("Stored ADP identity cannot be empty.");
            try { return new AdpId(value); }
            catch (ArgumentException exception)
            {
                throw new JsonException("Stored ADP identity is invalid.", exception);
            }
        }

        public override void Write(Utf8JsonWriter writer, AdpId value, JsonSerializerOptions options)
        {
            if (string.IsNullOrWhiteSpace(value.Value))
                throw new JsonException("Default ADP identity cannot be persisted.");
            writer.WriteStringValue(value.Value);
        }
    }

    private FileStream AcquireLock() =>
        new(_lockPath, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);

    private async ValueTask<FileStream> AcquireLockAsync(CancellationToken cancellationToken)
    {
        for (var attempt = 0; ; attempt++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            try { return AcquireLock(); }
            catch (IOException) when (attempt < 999)
            {
                await Task.Delay(TimeSpan.FromMilliseconds(10), cancellationToken).ConfigureAwait(false);
            }
        }
    }

    private List<AdpRepositoryEnrollment> ReadSnapshot()
    {
        if (!File.Exists(_snapshotPath))
            return new List<AdpRepositoryEnrollment>();

        var info = new FileInfo(_snapshotPath);
        if (info.Length is <= 0 or > MaximumSnapshotBytes)
            throw new InvalidDataException("ADP repository address-book snapshot is empty or exceeds its safety bound.");

        using var input = new FileStream(_snapshotPath, FileMode.Open, FileAccess.Read, FileShare.Read);
        var stored = JsonSerializer.Deserialize<StoredAddressBook>(input, JsonOptions)
            ?? throw new InvalidDataException("ADP repository address-book snapshot is empty.");
        if (stored.StorageSchemaVersion != CurrentStorageSchemaVersion ||
            string.IsNullOrWhiteSpace(stored.PayloadJson) ||
            stored.PayloadSha256 is not { Length: 64 } || !stored.PayloadSha256.All(Uri.IsHexDigit))
            throw new InvalidDataException("ADP repository address-book envelope is invalid.");

        var digest = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(stored.PayloadJson))).ToLowerInvariant();
        if (!CryptographicOperations.FixedTimeEquals(
            Convert.FromHexString(digest), Convert.FromHexString(stored.PayloadSha256)))
            throw new InvalidDataException("ADP repository address-book snapshot digest is invalid.");

        var entries = JsonSerializer.Deserialize<List<AdpRepositoryEnrollment>>(stored.PayloadJson, JsonOptions)
            ?? throw new InvalidDataException("ADP repository address-book payload is invalid.");
        if (entries.Count > MaximumEntries ||
            entries.Select(item => item.GitHubRepositoryId).Distinct().Count() != entries.Count ||
            entries.Where(item => item.State != AdpRepositoryEnrollmentState.Removed)
                .Select(item => item.CanonicalRepository).Distinct(StringComparer.OrdinalIgnoreCase).Count() !=
                entries.Count(item => item.State != AdpRepositoryEnrollmentState.Removed))
            throw new InvalidDataException("ADP repository address-book contains duplicate or excessive identities.");
        return entries;
    }

    private void ReplaceAndPersist(
        List<AdpRepositoryEnrollment> entries,
        AdpRepositoryEnrollment existing,
        AdpRepositoryEnrollment replacement)
    {
        var index = entries.IndexOf(existing);
        if (index < 0)
            throw new InvalidDataException("ADP repository address-book entry disappeared during a locked update.");
        entries[index] = replacement;
        PersistSnapshot(entries);
    }

    private void PersistSnapshot(List<AdpRepositoryEnrollment> entries)
    {
        var payload = JsonSerializer.Serialize(entries, JsonOptions);
        var payloadBytes = Encoding.UTF8.GetBytes(payload);
        if (payloadBytes.Length > MaximumSnapshotBytes)
            throw new InvalidOperationException("ADP repository address-book snapshot exceeds its safety bound.");

        var stored = new StoredAddressBook(
            CurrentStorageSchemaVersion,
            payload,
            Convert.ToHexString(SHA256.HashData(payloadBytes)).ToLowerInvariant());
        var temporaryPath = _snapshotPath + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            using (var output = new FileStream(
                temporaryPath, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                JsonSerializer.Serialize(output, stored, JsonOptions);
                output.Flush(flushToDisk: true);
            }
            File.Move(temporaryPath, _snapshotPath, overwrite: true);
        }
        finally
        {
            if (File.Exists(temporaryPath))
                File.Delete(temporaryPath);
        }
    }

    private static AdpRepositoryEnrollmentResult Result(
        AdpRepositoryEnrollmentOutcome outcome,
        AdpRepositoryEnrollment? enrollment,
        string resultCode,
        string correlationId) =>
        new(outcome, enrollment, resultCode, correlationId);

    private sealed record StoredAddressBook(
        int StorageSchemaVersion,
        string PayloadJson,
        string PayloadSha256);
}
