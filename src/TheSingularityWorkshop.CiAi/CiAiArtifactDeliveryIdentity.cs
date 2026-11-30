using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace TheSingularityWorkshop.CiAi;

/// <summary>
/// Dispatch identity copied from the host-persisted request mapping. These values are protocol
/// identity, not locally regenerated packet hashes; the execution host validates them against
/// the exact mapping created before workflow dispatch.
/// </summary>
public sealed record CiAiArtifactDeliveryIdentity(
    string RequestId,
    string OperationId,
    string IdempotencyKey)
{
    public CiAiArtifactDeliveryIdentity Validate()
    {
        static bool Clean(string? value) =>
            !string.IsNullOrWhiteSpace(value) && value.Length <= 128 &&
            !value.Any(character => char.IsControl(character) || char.IsWhiteSpace(character));
        if (!Clean(RequestId) || !Clean(OperationId) || !Clean(IdempotencyKey))
            throw new ArgumentException("Dispatch request, operation, and idempotency identities must be bounded and non-empty.");
        return this;
    }

    /// <summary>
    /// Derives a capability-scoped idempotency key from the host's original dispatch key.
    /// This allows separate evidence and test-result artifacts for one dispatch without
    /// reusing an idempotency key in the execution receipt ledger.
    /// </summary>
    public string DeriveIdempotencyKey(string capabilityIdentity)
    {
        Validate();
        ArgumentException.ThrowIfNullOrWhiteSpace(capabilityIdentity);
        if (capabilityIdentity.Length > 128 || capabilityIdentity.Any(character =>
            char.IsControl(character) || char.IsWhiteSpace(character)))
            throw new ArgumentException("Capability identity must be bounded and contain no whitespace.", nameof(capabilityIdentity));
        var material = JsonSerializer.SerializeToUtf8Bytes(new
        {
            requestId = RequestId,
            operationId = OperationId,
            dispatchIdempotencyKey = IdempotencyKey,
            capabilityIdentity
        });
        return "sha256:" + Convert.ToHexString(SHA256.HashData(material)).ToLowerInvariant();
    }
}
