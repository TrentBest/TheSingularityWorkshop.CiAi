using System.Security.Cryptography;
using System.Text;

namespace TheSingularityWorkshop.CiAi;

/// <summary>
/// Publishes the exact compact ciai.workflow-evidence payload. Implementations must store
/// the supplied bytes unchanged and return the immutable manifest for those bytes.
/// </summary>
public interface ICiWorkflowEvidenceDispatchBoundArtifactPublisher
{
    Task<ArtifactManifest> PublishAsync(
        CiWorkflowEvidenceDelivery delivery,
        CiAiArtifactDeliveryIdentity identity,
        ReadOnlyMemory<byte> canonicalEvidenceBytes,
        CancellationToken cancellationToken = default);
}

/// <summary>
/// Bridges one exact v1 workflow-run attempt to FSM_Execution using host dispatch identity.
/// The workflow-attempt scope prevents separate attempts from sharing an artifact idempotency key.
/// </summary>
public sealed class CiWorkflowEvidenceExecutionNoticeEnqueuer
{
    public const string CapabilityId = "ciai.workflow-evidence";
    public const string CapabilityVersion = "1";
    public const string MediaType = "application/json";

    private readonly ICiWorkflowEvidenceDispatchBoundArtifactPublisher _publisher;
    private readonly FileExecutionArtifactReadyNoticeOutbox _outbox;

    public CiWorkflowEvidenceExecutionNoticeEnqueuer(
        ICiWorkflowEvidenceDispatchBoundArtifactPublisher publisher,
        FileExecutionArtifactReadyNoticeOutbox outbox)
    {
        ArgumentNullException.ThrowIfNull(publisher);
        ArgumentNullException.ThrowIfNull(outbox);
        _publisher = publisher;
        _outbox = outbox;
    }

    public static string GetCapabilityScope(CiWorkflowEvidenceDelivery delivery)
    {
        ArgumentNullException.ThrowIfNull(delivery);
        return $"{CapabilityId}:run-{delivery.Packet.RunId}:attempt-{delivery.Packet.RunAttempt}";
    }

    public static string CreateStableNoticeId(
        CiAiArtifactDeliveryIdentity identity,
        CiWorkflowEvidenceDelivery delivery)
    {
        ArgumentNullException.ThrowIfNull(identity);
        ArgumentNullException.ThrowIfNull(delivery);
        var key = identity.DeriveIdempotencyKey(GetCapabilityScope(delivery));
        var digest = SHA256.HashData(Encoding.UTF8.GetBytes(key));
        return "ciai-workflow-evidence-" + Convert.ToHexString(digest).ToLowerInvariant();
    }

    public Task<ExecutionArtifactNoticeEnqueueOutcome> PublishAndEnqueueAsync(
        CiWorkflowEvidenceDelivery delivery,
        CiAiArtifactDeliveryIdentity identity,
        string recipientIdentity,
        DateTimeOffset notifiedAt,
        CancellationToken cancellationToken = default) =>
        PublishAndEnqueueAsync(delivery, identity, recipientIdentity,
            CreateStableNoticeId(identity, delivery), notifiedAt, cancellationToken);

    public async Task<ExecutionArtifactNoticeEnqueueOutcome> PublishAndEnqueueAsync(
        CiWorkflowEvidenceDelivery delivery,
        CiAiArtifactDeliveryIdentity identity,
        string recipientIdentity,
        string noticeId,
        DateTimeOffset notifiedAt,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(delivery);
        ArgumentNullException.ThrowIfNull(identity);
        identity.Validate();
        ArgumentException.ThrowIfNullOrWhiteSpace(recipientIdentity);
        ArgumentException.ThrowIfNullOrWhiteSpace(noticeId);
        if (notifiedAt == default)
            throw new ArgumentException("Notice timestamp is required.", nameof(notifiedAt));

        var packet = delivery.Packet;
        if (packet.RequiredChecks.Count == 0 || !packet.EvidenceComplete ||
            !packet.WorkflowDefinitionTrusted || !packet.CheckoutVerified ||
            !(packet.IsSuccessful || packet.HasActionableDiagnostics))
            throw new InvalidDataException("Dispatch requires complete V1 evidence with trusted workflow, verified checkout, and host-registered required checks.");
        var bytes = Encoding.UTF8.GetBytes(delivery.Payload);
        var digest = SHA256.HashData(bytes);
        var expectedIdempotencyKey = identity.DeriveIdempotencyKey(GetCapabilityScope(delivery));
        var existing = _outbox.ReadPending()
            .FirstOrDefault(item => string.Equals(item.NoticeId, noticeId, StringComparison.Ordinal));
        if (existing is not null)
        {
            try
            {
                ValidateManifest(packet, identity, existing.Notice.Manifest, recipientIdentity,
                    expectedIdempotencyKey, bytes.Length, digest, existing.Notice.NotifiedAt);
                return ExecutionArtifactNoticeEnqueueOutcome.Duplicate;
            }
            catch (Exception exception) when (exception is InvalidDataException or UnauthorizedAccessException)
            {
                return ExecutionArtifactNoticeEnqueueOutcome.Conflict;
            }
        }

        var manifest = await _publisher.PublishAsync(
            delivery, identity, new ReadOnlyMemory<byte>(bytes.ToArray()), cancellationToken).ConfigureAwait(false);
        ValidateManifest(packet, identity, manifest, recipientIdentity,
            expectedIdempotencyKey, bytes.Length, digest, notifiedAt);

        var notice = new ArtifactReadyNotice(
            ArtifactReadyNotice.SupportedContractVersion, noticeId,
            recipientIdentity, manifest, notifiedAt);
        return _outbox.Enqueue(new ExecutionArtifactReadyNoticeDelivery(notice));
    }

    private static void ValidateManifest(
        CiWorkflowEvidencePacket packet,
        CiAiArtifactDeliveryIdentity identity,
        ArtifactManifest manifest,
        string recipientIdentity,
        string expectedIdempotencyKey,
        int expectedSize,
        byte[] expectedDigest,
        DateTimeOffset notifiedAt)
    {
        ArgumentNullException.ThrowIfNull(manifest);
        if (!string.Equals(manifest.RequestId, identity.RequestId, StringComparison.Ordinal) ||
            !string.Equals(manifest.OperationId, identity.OperationId, StringComparison.Ordinal) ||
            !string.Equals(manifest.IdempotencyKey, expectedIdempotencyKey, StringComparison.Ordinal))
            throw new InvalidDataException("Workflow evidence manifest does not preserve the host dispatch identity and exact run-attempt scope.");
        if (!string.Equals(manifest.ProviderRepository, packet.Repository, StringComparison.OrdinalIgnoreCase) ||
            !string.Equals(manifest.SourceSha, packet.CandidateSha, StringComparison.OrdinalIgnoreCase) ||
            manifest.ProviderRunId != packet.RunId)
            throw new UnauthorizedAccessException("Workflow evidence manifest is not bound to the exact repository, candidate SHA, and provider run.");
        if (!string.Equals(manifest.CapabilityId, CapabilityId, StringComparison.Ordinal) ||
            !string.Equals(manifest.CapabilityVersion, CapabilityVersion, StringComparison.Ordinal) ||
            !string.Equals(manifest.MediaType, MediaType, StringComparison.OrdinalIgnoreCase) ||
            !string.Equals(manifest.ClientIdentity, recipientIdentity, StringComparison.Ordinal))
            throw new InvalidDataException("Workflow evidence manifest has an unexpected capability, version, media type, or recipient.");
        if (string.IsNullOrWhiteSpace(manifest.ArtifactId) ||
            string.IsNullOrWhiteSpace(manifest.ArtifactVersion) ||
            !string.Equals(manifest.ImplementationRevision,
                packet.Provenance.WorkflowSha, StringComparison.Ordinal))
            throw new InvalidDataException("Workflow evidence manifest does not identify the exact workflow-definition revision.");
        if (!string.Equals(manifest.DigestAlgorithm, "SHA-256", StringComparison.Ordinal) ||
            manifest.SizeBytes != expectedSize || manifest.Digest.Length != 64 ||
            !CryptographicOperations.FixedTimeEquals(
                expectedDigest, Convert.FromHexString(manifest.Digest)))
            throw new InvalidDataException("Workflow evidence manifest does not preserve the exact canonical v1 evidence bytes.");
        if (manifest.CreatedAt < packet.ObservedAt ||
            notifiedAt < manifest.CreatedAt || notifiedAt >= manifest.ExpiresAt)
            throw new InvalidDataException("Workflow evidence artifact or notice timestamp is outside the evidence availability window.");
    }
}
