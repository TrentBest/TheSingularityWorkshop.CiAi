using System.Text;

namespace TheSingularityWorkshop.CiAi;

public sealed record CiWorkflowEvidenceReceiptReconciliationAttempt(
    string NoticeId,
    string? DeliveryId,
    CiWorkflowEvidenceReceiptRecordOutcome? Outcome,
    string? ErrorCode);

public sealed record CiWorkflowEvidenceReceiptReconciliationBatch(
    int ReceiptsExamined,
    int AcknowledgementsRecorded,
    int DuplicateAcknowledgements,
    int Conflicts,
    int Unmatched,
    IReadOnlyList<CiWorkflowEvidenceReceiptReconciliationAttempt> Attempts);

/// <summary>
/// Reconciles authenticated FSM_Execution ingress receipts into the capability-specific
/// CiAi evidence receipt ledger. This closes the crash window between remote notice acceptance
/// and local evidence-delivery acknowledgement.
/// </summary>
public sealed class CiWorkflowEvidenceReceiptReconciliationCoordinator
{
    private const int MaximumBatchSize = 1000;
    private readonly FileCiWorkflowEvidenceOutbox _evidenceOutbox;
    private readonly FileCiWorkflowEvidenceReceiptLedger _evidenceReceiptLedger;
    private readonly FileExecutionArtifactReadyNoticeOutbox _noticeOutbox;
    private readonly FileExecutionArtifactIngressReceiptLedger _ingressReceiptLedger;

    public CiWorkflowEvidenceReceiptReconciliationCoordinator(
        FileCiWorkflowEvidenceOutbox evidenceOutbox,
        FileCiWorkflowEvidenceReceiptLedger evidenceReceiptLedger,
        FileExecutionArtifactReadyNoticeOutbox noticeOutbox,
        FileExecutionArtifactIngressReceiptLedger ingressReceiptLedger)
    {
        ArgumentNullException.ThrowIfNull(evidenceOutbox);
        ArgumentNullException.ThrowIfNull(evidenceReceiptLedger);
        ArgumentNullException.ThrowIfNull(noticeOutbox);
        ArgumentNullException.ThrowIfNull(ingressReceiptLedger);
        _evidenceOutbox = evidenceOutbox;
        _evidenceReceiptLedger = evidenceReceiptLedger;
        _noticeOutbox = noticeOutbox;
        _ingressReceiptLedger = ingressReceiptLedger;
    }

    /// <summary>
    /// Replays persisted authenticated ingress receipts against the exact notice and evidence
    /// outboxes. A receipt suppresses evidence replay only after both immutable payload digests
    /// and all delivery identities match.
    /// </summary>
    public CiWorkflowEvidenceReceiptReconciliationBatch Reconcile(
        IEnumerable<CiWorkflowRequiredCheckBinding> expectedRequiredChecks,
        int maximumReceipts = 100,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(expectedRequiredChecks);
        if (maximumReceipts is < 1 or > MaximumBatchSize)
            throw new ArgumentOutOfRangeException(nameof(maximumReceipts),
                $"Receipt reconciliation batch size must be between 1 and {MaximumBatchSize}.");

        var evidence = _evidenceOutbox.ReadPending(expectedRequiredChecks, acknowledgedDeliveryIds: null);
        var notices = _noticeOutbox.ReadPending(acknowledgedNoticeIds: null);
        var noticeReceipts = _ingressReceiptLedger.ReadReceiptBindings();
        var attempts = new List<CiWorkflowEvidenceReceiptReconciliationAttempt>();
        var recorded = 0;
        var duplicates = 0;
        var conflicts = 0;
        var unmatched = 0;
        var examined = 0;

        foreach (var binding in noticeReceipts.Take(maximumReceipts))
        {
            cancellationToken.ThrowIfCancellationRequested();
            examined++;
            var receipt = binding.Receipt;
            var matchingNotices = notices.Where(item =>
                string.Equals(item.NoticeId, receipt.NoticeId, StringComparison.Ordinal)).ToArray();
            if (matchingNotices.Length != 1)
            {
                conflicts++;
                attempts.Add(new(receipt.NoticeId, null, null, "notice.identity-missing-or-ambiguous"));
                continue;
            }

            var notice = matchingNotices[0];
            if (!string.Equals(notice.PayloadSha256, binding.NoticePayloadSha256, StringComparison.Ordinal))
            {
                conflicts++;
                attempts.Add(new(receipt.NoticeId, null, null, "notice.payload-digest-mismatch"));
                continue;
            }

            var manifest = notice.Notice.Manifest;
            if (!string.Equals(manifest.CapabilityId, CiWorkflowEvidenceExecutionNoticeEnqueuer.CapabilityId, StringComparison.Ordinal))
            {
                // The generic notice ledger can contain other capabilities. They are not this
                // coordinator's responsibility and must not be treated as failed evidence.
                continue;
            }

            var matchingEvidence = evidence.Where(item =>
                string.Equals(item.DeliveryId, manifest.RequestId, StringComparison.Ordinal)).ToArray();
            if (matchingEvidence.Length != 1)
            {
                unmatched++;
                attempts.Add(new(receipt.NoticeId, manifest.RequestId, null, "evidence.delivery-missing-or-ambiguous"));
                continue;
            }

            var delivery = matchingEvidence[0];
            var identityMatches =
                string.Equals(receipt.Contract, ExecutionArtifactReadyNoticeClient.Contract, StringComparison.Ordinal) &&
                receipt.Outcome is "accepted" or "duplicate" &&
                string.Equals(receipt.NoticeId, notice.NoticeId, StringComparison.Ordinal) &&
                string.Equals(receipt.IdempotencyKey, notice.IdempotencyKey, StringComparison.Ordinal) &&
                string.Equals(receipt.IdempotencyKey, delivery.IdempotencyKey, StringComparison.Ordinal) &&
                string.Equals(manifest.RequestId, delivery.DeliveryId, StringComparison.Ordinal) &&
                string.Equals(manifest.OperationId, delivery.OperationId, StringComparison.Ordinal) &&
                string.Equals(manifest.IdempotencyKey, delivery.IdempotencyKey, StringComparison.Ordinal) &&
                string.Equals(manifest.ProviderRepository, delivery.Packet.ObservedRun.Repository, StringComparison.OrdinalIgnoreCase) &&
                string.Equals(manifest.CapabilityVersion, CiWorkflowEvidenceExecutionNoticeEnqueuer.CapabilityVersion, StringComparison.Ordinal) &&
                string.Equals(manifest.ImplementationRevision, delivery.Packet.Provenance.WorkflowSha, StringComparison.OrdinalIgnoreCase) &&
                string.Equals(manifest.SourceSha, delivery.Packet.CandidateSha, StringComparison.OrdinalIgnoreCase) &&
                string.Equals(manifest.DigestAlgorithm, "SHA-256", StringComparison.Ordinal) &&
                string.Equals(manifest.Digest, delivery.PayloadSha256, StringComparison.OrdinalIgnoreCase) &&
                string.Equals(manifest.MediaType, CiWorkflowEvidenceExecutionNoticeEnqueuer.MediaType, StringComparison.OrdinalIgnoreCase) &&
                manifest.SizeBytes == Encoding.UTF8.GetByteCount(delivery.Payload) &&
                string.Equals(manifest.ClientIdentity, notice.Notice.RecipientIdentity, StringComparison.Ordinal) &&
                manifest.ProviderRunId == delivery.Packet.ObservedRun.RunId &&
                receipt.AcceptedAt >= manifest.CreatedAt && receipt.AcceptedAt < manifest.ExpiresAt;

            if (!identityMatches)
            {
                conflicts++;
                attempts.Add(new(receipt.NoticeId, delivery.DeliveryId, null, "evidence.notice-receipt-identity-mismatch"));
                continue;
            }

            var outcome = receipt.Outcome == "accepted"
                ? CiWorkflowEvidenceReceiptOutcome.Accepted
                : CiWorkflowEvidenceReceiptOutcome.Duplicate;
            var evidenceReceipt = new CiWorkflowEvidenceRemoteReceipt(
                CiWorkflowEvidenceRemoteReceipt.CurrentSchema,
                receipt.ReceiptId,
                delivery.DeliveryId,
                delivery.IdempotencyKey,
                delivery.PayloadSha256,
                outcome,
                receipt.AcceptedAt);
            var recordOutcome = _evidenceReceiptLedger.Record(evidenceReceipt, delivery);
            switch (recordOutcome)
            {
                case CiWorkflowEvidenceReceiptRecordOutcome.Recorded:
                    recorded++;
                    break;
                case CiWorkflowEvidenceReceiptRecordOutcome.Duplicate:
                    duplicates++;
                    break;
                case CiWorkflowEvidenceReceiptRecordOutcome.Conflict:
                    conflicts++;
                    break;
            }
            attempts.Add(new(receipt.NoticeId, delivery.DeliveryId, recordOutcome, null));
        }

        return new CiWorkflowEvidenceReceiptReconciliationBatch(
            examined, recorded, duplicates, conflicts, unmatched, Array.AsReadOnly(attempts.ToArray()));
    }
}
