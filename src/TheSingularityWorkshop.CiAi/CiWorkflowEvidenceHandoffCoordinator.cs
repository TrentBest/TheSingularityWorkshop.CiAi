namespace TheSingularityWorkshop.CiAi;

/// <summary>One explicit, bounded producer-to-receiver evidence handoff cycle.</summary>
public sealed record CiWorkflowEvidenceHandoffCycle(
    CiWorkflowEvidenceReceiptReconciliationBatch PriorReceiptReconciliation,
    CiWorkflowEvidenceNoticeEnqueueBatch Enqueued,
    ExecutionArtifactReadyNoticeDeliveryBatch NoticeDelivery,
    CiWorkflowEvidenceReceiptReconciliationBatch ReceiptReconciliation,
    int RemainingEvidenceDeliveries);

/// <summary>
/// Composes durable evidence publication, metadata-only notice delivery, authenticated receipt
/// persistence, and capability-specific acknowledgement reconciliation into one host-invoked cycle.
/// No timers, credentials, provider clients, or network listeners are owned by this coordinator.
/// </summary>
public sealed class CiWorkflowEvidenceHandoffCoordinator
{
    private readonly FileCiWorkflowEvidenceOutbox _evidenceOutbox;
    private readonly FileCiWorkflowEvidenceReceiptLedger _evidenceReceiptLedger;
    private readonly CiWorkflowEvidenceExecutionNoticeEnqueuer _evidenceEnqueuer;
    private readonly ExecutionArtifactReadyNoticeDeliveryCoordinator _noticeDelivery;
    private readonly CiWorkflowEvidenceReceiptReconciliationCoordinator _receiptReconciliation;

    public CiWorkflowEvidenceHandoffCoordinator(
        FileCiWorkflowEvidenceOutbox evidenceOutbox,
        FileCiWorkflowEvidenceReceiptLedger evidenceReceiptLedger,
        CiWorkflowEvidenceExecutionNoticeEnqueuer evidenceEnqueuer,
        ExecutionArtifactReadyNoticeDeliveryCoordinator noticeDelivery,
        CiWorkflowEvidenceReceiptReconciliationCoordinator receiptReconciliation)
    {
        ArgumentNullException.ThrowIfNull(evidenceOutbox);
        ArgumentNullException.ThrowIfNull(evidenceReceiptLedger);
        ArgumentNullException.ThrowIfNull(evidenceEnqueuer);
        ArgumentNullException.ThrowIfNull(noticeDelivery);
        ArgumentNullException.ThrowIfNull(receiptReconciliation);
        _evidenceOutbox = evidenceOutbox;
        _evidenceReceiptLedger = evidenceReceiptLedger;
        _evidenceEnqueuer = evidenceEnqueuer;
        _noticeDelivery = noticeDelivery;
        _receiptReconciliation = receiptReconciliation;
    }

    /// <summary>
    /// Reconciles receipts from an earlier process lifetime, publishes/enqueues pending exact
    /// evidence, attempts one bounded notice-delivery pass, then reconciles newly persisted receipts.
    /// A crash at any point is recoverable by invoking this method again with the same durable stores.
    /// </summary>
    public async Task<CiWorkflowEvidenceHandoffCycle> RunOnceAsync(
        IEnumerable<CiWorkflowRequiredCheckBinding> expectedRequiredChecks,
        string recipientIdentity,
        DateTimeOffset notifiedAt,
        int maximumEvidenceDeliveries = 20,
        int maximumNoticeDeliveries = 20,
        int maximumReceiptReconciliations = 100,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(expectedRequiredChecks);
        var requiredChecks = expectedRequiredChecks.ToArray();
        if (requiredChecks.Length == 0 || requiredChecks.Any(item => item is null))
            throw new ArgumentException("At least one host-registered required check is required.", nameof(expectedRequiredChecks));
        if (maximumReceiptReconciliations is < 1 or > 1000)
            throw new ArgumentOutOfRangeException(nameof(maximumReceiptReconciliations));

        cancellationToken.ThrowIfCancellationRequested();
        var priorReconciliation = _receiptReconciliation.Reconcile(
            requiredChecks, maximumReceiptReconciliations, cancellationToken);

        var enqueue = await _evidenceEnqueuer.PublishPendingAndEnqueueAsync(
            _evidenceOutbox,
            requiredChecks,
            _evidenceReceiptLedger.ReadAcknowledgedDeliveryIds(),
            recipientIdentity,
            notifiedAt,
            maximumEvidenceDeliveries,
            cancellationToken).ConfigureAwait(false);

        var noticeDelivery = await _noticeDelivery.DeliverPendingAsync(
            maximumNoticeDeliveries, cancellationToken).ConfigureAwait(false);

        var reconciliation = _receiptReconciliation.Reconcile(
            requiredChecks, maximumReceiptReconciliations, cancellationToken);
        var remaining = _evidenceOutbox.ReadPending(
            requiredChecks, _evidenceReceiptLedger.ReadAcknowledgedDeliveryIds()).Count;

        return new CiWorkflowEvidenceHandoffCycle(
            priorReconciliation, enqueue, noticeDelivery, reconciliation, remaining);
    }
}
