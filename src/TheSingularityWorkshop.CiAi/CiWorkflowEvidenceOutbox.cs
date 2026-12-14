using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace TheSingularityWorkshop.CiAi;

/// <summary>Stable delivery identity for one exact workflow run attempt and checkout.</summary>
public sealed record CiWorkflowEvidenceDelivery : ICiWorkflowEvidenceDelivery
{
    public CiWorkflowEvidenceDelivery(string deliveryId, CiWorkflowEvidencePacket packet)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(deliveryId);
        ArgumentNullException.ThrowIfNull(packet);
        if (deliveryId.Length > 200 || deliveryId.Any(char.IsControl))
            throw new ArgumentException("Delivery ID is invalid.", nameof(deliveryId));

        DeliveryId = deliveryId;
        Packet = packet;
        Payload = packet.ToJson(indented: false);
        PayloadSha256 = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(Payload))).ToLowerInvariant();
        var provenance = packet.Provenance;
        // Hash a structured identity rather than delimiter-joining untrusted refs.
        // This keeps the key bounded and prevents ambiguous tuples if a workflow path
        // contains punctuation that would otherwise collide with the separator.
        var identity = JsonSerializer.SerializeToUtf8Bytes(new
        {
            schema = CiWorkflowEvidencePacket.CurrentSchema,
            repository = packet.ObservedRun.Repository,
            runId = packet.ObservedRun.RunId,
            runAttempt = packet.ObservedRun.RunAttempt,
            workflowRef = provenance.WorkflowRef,
            workflowSha = provenance.WorkflowSha,
            checkoutRef = provenance.CheckoutRef,
            checkoutSha = provenance.CheckoutSha,
            requiredChecks = packet.RequiredChecks.OrderBy(check => check.Key, StringComparer.Ordinal)
                .Select(check => new { check.Key, check.JobName }).ToArray()
        });
        IdempotencyKey = "sha256:" +
            Convert.ToHexString(SHA256.HashData(identity)).ToLowerInvariant();
    }

    public string DeliveryId { get; }
    public string IdempotencyKey { get; }
    public CiWorkflowEvidencePacket Packet { get; }
    public string Payload { get; }
    public string PayloadSha256 { get; }
}

public enum CiWorkflowEvidenceEnqueueOutcome
{
    Enqueued,
    Duplicate,
    Conflict
}

/// <summary>
/// The single append-only outbox for canonical V1 evidence packets. Reload verifies bytes and identity but never restores host trust.
/// Workflow-definition and tested-checkout identities both participate in the V1 idempotency boundary.
/// </summary>
public sealed class FileCiWorkflowEvidenceOutbox
{
    private readonly string _path;

    public FileCiWorkflowEvidenceOutbox(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        _path = Path.GetFullPath(path);
    }

    public CiWorkflowEvidenceEnqueueOutcome Enqueue(CiWorkflowEvidenceDelivery delivery)
    {
        ArgumentNullException.ThrowIfNull(delivery);
        Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
        using var fileLock = AcquireFileLock();
        var records = ReadRecords();

        var existing = records.FirstOrDefault(record =>
            string.Equals(record.DeliveryId, delivery.DeliveryId, StringComparison.Ordinal));
        if (existing is not null)
            return SamePayload(existing, delivery)
                ? CiWorkflowEvidenceEnqueueOutcome.Duplicate
                : CiWorkflowEvidenceEnqueueOutcome.Conflict;

        existing = records.FirstOrDefault(record =>
            string.Equals(record.IdempotencyKey, delivery.IdempotencyKey, StringComparison.Ordinal));
        if (existing is not null)
            return SamePayload(existing, delivery)
                ? CiWorkflowEvidenceEnqueueOutcome.Duplicate
                : CiWorkflowEvidenceEnqueueOutcome.Conflict;

        var record = new OutboxRecord(delivery.DeliveryId, delivery.IdempotencyKey,
            delivery.Packet.ObservedRun.Repository, delivery.Packet.ObservedRun.RunId,
            delivery.Packet.ObservedRun.RunAttempt,
            delivery.Packet.RequiredChecks.Select(check =>
                new CiWorkflowRequiredCheckBinding(check.Key, check.JobName)).ToArray(),
            delivery.Payload, delivery.PayloadSha256);
        Append(JsonSerializer.Serialize(record));
        return CiWorkflowEvidenceEnqueueOutcome.Enqueued;
    }

    /// <summary>Reloads pending packets with host trust deliberately unset; callers must re-evaluate it.</summary>
    public IReadOnlyList<CiWorkflowEvidenceDelivery> ReadPending(
        IReadOnlySet<string>? acknowledgedDeliveryIds = null) =>
        ReadPendingCore(expectedRequiredChecks: null, acknowledgedDeliveryIds: acknowledgedDeliveryIds);

    public IReadOnlyList<CiWorkflowEvidenceDelivery> ReadPending(
        IEnumerable<CiWorkflowRequiredCheckBinding> expectedRequiredChecks,
        IReadOnlySet<string>? acknowledgedDeliveryIds = null)
    {
        ArgumentNullException.ThrowIfNull(expectedRequiredChecks);
        var bindings = expectedRequiredChecks.ToArray();
        ValidateExpectedBindings(bindings);
        return ReadPendingCore(bindings, acknowledgedDeliveryIds);
    }

    private IReadOnlyList<CiWorkflowEvidenceDelivery> ReadPendingCore(
        IReadOnlyList<CiWorkflowRequiredCheckBinding>? expectedRequiredChecks,
        IReadOnlySet<string>? acknowledgedDeliveryIds)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
        using var fileLock = AcquireFileLock();
        var pending = ReadRecords()
            .Where(record => acknowledgedDeliveryIds is null ||
                !acknowledgedDeliveryIds.Contains(record.DeliveryId))
            .Select(record =>
            {
                var storedBindings = record.RequiredChecks ?? Array.Empty<CiWorkflowRequiredCheckBinding>();
                if (storedBindings.Length > 0 && expectedRequiredChecks is null)
                    throw new InvalidDataException("Trusted host required-check bindings are required to reload dispatch-bound evidence.");
                if (expectedRequiredChecks is not null &&
                    !storedBindings.OrderBy(x => x.Key, StringComparer.Ordinal)
                        .SequenceEqual(expectedRequiredChecks.OrderBy(x => x.Key, StringComparer.Ordinal)))
                    throw new InvalidDataException("Outbox required-check bindings do not match the trusted host registration.");
                var packet = CiWorkflowEvidencePacket.FromJson(
                    record.Payload, record.Repository, record.RunId, record.RunAttempt,
                    record.PayloadSha256, workflowDefinitionTrusted: false,
                    expectedRequiredChecks: expectedRequiredChecks);
                var delivery = new CiWorkflowEvidenceDelivery(record.DeliveryId, packet);
                if (!string.Equals(delivery.IdempotencyKey, record.IdempotencyKey, StringComparison.Ordinal) ||
                    !string.Equals(delivery.PayloadSha256, record.PayloadSha256, StringComparison.Ordinal))
                    throw new InvalidDataException("outbox record integrity or identity validation failed.");
                return delivery;
            }).ToArray();
        return Array.AsReadOnly(pending);
    }

    private static void ValidateExpectedBindings(IReadOnlyList<CiWorkflowRequiredCheckBinding> bindings)
    {
        if (bindings.Count == 0 || bindings.Any(item => item is null ||
            string.IsNullOrWhiteSpace(item.Key) || string.IsNullOrWhiteSpace(item.JobName)) ||
            bindings.Select(item => item.Key).Distinct(StringComparer.Ordinal).Count() != bindings.Count ||
            bindings.Select(item => item.JobName).Distinct(StringComparer.Ordinal).Count() != bindings.Count)
            throw new ArgumentException("Expected required-check bindings must be non-empty and unique.", nameof(bindings));
    }

    private bool SamePayload(OutboxRecord record, CiWorkflowEvidenceDelivery delivery) =>
        string.Equals(record.PayloadSha256, delivery.PayloadSha256, StringComparison.Ordinal) &&
        string.Equals(record.Payload, delivery.Payload, StringComparison.Ordinal) &&
        string.Equals(record.IdempotencyKey, delivery.IdempotencyKey, StringComparison.Ordinal);

    private FileStream AcquireFileLock() => new(_path + ".lock", FileMode.OpenOrCreate,
        FileAccess.ReadWrite, FileShare.None);

    private void Append(string line)
    {
        using var output = new FileStream(_path, FileMode.Append, FileAccess.Write, FileShare.Read);
        output.Write(Encoding.UTF8.GetBytes(line + "\n"));
        output.Flush(flushToDisk: true);
    }

    private OutboxRecord[] ReadRecords()
    {
        if (!File.Exists(_path)) return Array.Empty<OutboxRecord>();
        using var input = new FileStream(_path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        if (input.Length == 0) return Array.Empty<OutboxRecord>();
        if (input.Length > int.MaxValue)
            throw new InvalidDataException("Evidence outbox exceeds the supported 2 GiB scan limit.");
        var bytes = new byte[(int)input.Length];
        input.ReadExactly(bytes);
        if (bytes[^1] != (byte)'\n')
            throw new InvalidDataException("Evidence outbox ends with an incomplete record; refusing to discard evidence.");

        var records = new List<OutboxRecord>();
        foreach (var line in Encoding.UTF8.GetString(bytes).Split('\n', StringSplitOptions.RemoveEmptyEntries))
        {
            using var document = JsonDocument.Parse(line);
            ValidateNoDuplicateProperties(document.RootElement);
            var record = JsonSerializer.Deserialize<OutboxRecord>(line)
                ?? throw new InvalidDataException("Evidence outbox contains an empty record.");
            if (string.IsNullOrWhiteSpace(record.DeliveryId) ||
                !IsValidIdempotencyKey(record.IdempotencyKey) ||
                !RepositoryIdentity.IsValid(record.Repository) ||
                record.RunId <= 0 || record.RunAttempt <= 0 ||
                string.IsNullOrWhiteSpace(record.Payload) ||
                string.IsNullOrWhiteSpace(record.PayloadSha256) ||
                record.PayloadSha256.Length != 64 || !record.PayloadSha256.All(Uri.IsHexDigit))
                throw new InvalidDataException("Evidence outbox contains an invalid record.");
            var actual = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(record.Payload)));
            if (!CryptographicOperations.FixedTimeEquals(
                Convert.FromHexString(actual), Convert.FromHexString(record.PayloadSha256)))
                throw new InvalidDataException("Evidence outbox payload digest is invalid.");
            records.Add(record);
        }

        if (records.Select(record => record.DeliveryId).Distinct(StringComparer.Ordinal).Count() != records.Count ||
            records.Select(record => record.IdempotencyKey).Distinct(StringComparer.Ordinal).Count() != records.Count)
            throw new InvalidDataException("Evidence outbox contains duplicate delivery or attempt identities.");
        return records.ToArray();
    }


    private static void ValidateNoDuplicateProperties(JsonElement element)
    {
        if (element.ValueKind == JsonValueKind.Object)
        {
            var names = new HashSet<string>(StringComparer.Ordinal);
            foreach (var property in element.EnumerateObject())
            {
                if (!names.Add(property.Name))
                    throw new InvalidDataException($"Evidence outbox record contains duplicate property '{property.Name}'.");
                ValidateNoDuplicateProperties(property.Value);
            }
        }
        else if (element.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in element.EnumerateArray())
                ValidateNoDuplicateProperties(item);
        }
    }

    private static bool IsValidIdempotencyKey(string? value) =>
        value is { Length: 71 } &&
        value.StartsWith("sha256:", StringComparison.Ordinal) &&
        value.AsSpan(7).ToString().All(IsLowerHex);

    private static bool IsLowerHex(char value) =>
        value is >= '0' and <= '9' or >= 'a' and <= 'f';

    private sealed record OutboxRecord(
        string DeliveryId,
        string IdempotencyKey,
        string Repository,
        long RunId,
        int RunAttempt,
        CiWorkflowRequiredCheckBinding[]? RequiredChecks,
        string Payload,
        string PayloadSha256);
}
