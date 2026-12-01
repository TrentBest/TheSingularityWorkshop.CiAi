using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Net;
using TheSingularityWorkshop.CiAi;

internal static class CiWorkflowEvidenceDeliveryTests
{
    private static readonly CiWorkflowRequiredCheckBinding[] RequiredChecks =
        { new("build", "build") };
    public static int Run()
    {
        var root = Path.Combine(Path.GetTempPath(), "ciai-initial-delivery-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            var packet = CreatePacket();
            var identity = new CiAiArtifactDeliveryIdentity(
                "initial-delivery-1", "operation-1", "idempotency-1");
            var delivery = new CiWorkflowEvidenceDelivery(identity, packet);
            Assert(delivery.DeliveryId == identity.RequestId &&
                delivery.OperationId == identity.OperationId &&
                delivery.IdempotencyKey == identity.DeriveIdempotencyKey(CiWorkflowEvidenceExecutionNoticeEnqueuer.CapabilityId),
                "initial delivery did not preserve the host-persisted dispatch identity");
            Assert(new CiWorkflowEvidenceDelivery(
                new CiAiArtifactDeliveryIdentity("initial-delivery-1", "operation-1", "idempotency-1"),
                packet).IdempotencyKey == delivery.IdempotencyKey,
                "same dispatch idempotency identity was not preserved across delivery projections");
            var outboxPath = Path.Combine(root, "initial-outbox.jsonl");
            var outbox = new FileCiWorkflowEvidenceOutbox(outboxPath);
            Assert(outbox.Enqueue(delivery) == CiWorkflowEvidenceEnqueueOutcome.Enqueued,
                "first initial enqueue was not persisted");
            Assert(outbox.Enqueue(delivery) == CiWorkflowEvidenceEnqueueOutcome.Duplicate,
                "identical initial delivery retry was not deduplicated");
            var separateRequest = new CiWorkflowEvidenceDelivery(
                new CiAiArtifactDeliveryIdentity("initial-delivery-alias", "operation-1", "idempotency-1"), packet);
            Assert(separateRequest.IdempotencyKey != delivery.IdempotencyKey &&
                outbox.Enqueue(separateRequest) == CiWorkflowEvidenceEnqueueOutcome.Enqueued,
                "distinct persisted request identities incorrectly shared a capability idempotency key");

            var replay = new FileCiWorkflowEvidenceOutbox(Path.Combine(root, "initial-outbox.jsonl")).ReadPending(RequiredChecks);
            Assert(replay.Count == 2 && replay[0].PayloadSha256 == delivery.PayloadSha256 &&
                replay[0].IdempotencyKey == delivery.IdempotencyKey,
                "initial outbox did not replay the exact payload and provenance identity");
            Assert(!replay[0].Packet.WorkflowDefinitionTrusted && !replay[0].Packet.IsSuccessful,
                "initial durable reload improperly restored host workflow trust");

            var persistedOutbox = File.ReadAllText(outboxPath);
            var invalidKeyPath = Path.Combine(root, "initial-outbox-uppercase.jsonl");
            File.WriteAllText(invalidKeyPath, persistedOutbox.Replace(
                delivery.IdempotencyKey, "invalid key", StringComparison.Ordinal));
            AssertThrows<InvalidDataException>(() =>
                new FileCiWorkflowEvidenceOutbox(invalidKeyPath).ReadPending(RequiredChecks));
            var nullKeyPath = Path.Combine(root, "initial-outbox-null-key.jsonl");
            File.WriteAllText(nullKeyPath, persistedOutbox.Replace(
                "\"IdempotencyKey\":\"" + delivery.IdempotencyKey + "\"",
                "\"IdempotencyKey\":null", StringComparison.Ordinal));
            AssertThrows<InvalidDataException>(() =>
                new FileCiWorkflowEvidenceOutbox(nullKeyPath).ReadPending(RequiredChecks));

            var changedPacket = CreatePacket(workflowName: "Different observed workflow label");
            var conflict = new CiWorkflowEvidenceDelivery(identity, changedPacket);
            Assert(outbox.Enqueue(conflict) == CiWorkflowEvidenceEnqueueOutcome.Conflict,
                "changed payload for the same workflow/checkout attempt did not conflict");

            var ledgerPath = Path.Combine(root, "initial-receipts.jsonl");
            var ledger = new FileCiWorkflowEvidenceReceiptLedger(ledgerPath);
            var accepted = new CiWorkflowEvidenceRemoteReceipt(
                CiWorkflowEvidenceRemoteReceipt.CurrentSchema, "remote-receipt-1", delivery.DeliveryId, delivery.IdempotencyKey,
                delivery.PayloadSha256, CiWorkflowEvidenceReceiptOutcome.Accepted,
                DateTimeOffset.Parse("2026-10-31T02:00:00Z"));
            Assert(ledger.Record(accepted, delivery) == CiWorkflowEvidenceReceiptRecordOutcome.Recorded,
                "matching initial acceptance receipt was not recorded");
            Assert(ledger.Record(accepted, delivery) == CiWorkflowEvidenceReceiptRecordOutcome.Duplicate,
                "identical initial receipt retry was not idempotent");
            Assert(ledger.ReadAcknowledgedDeliveryIds().Contains(delivery.DeliveryId),
                "accepted initial receipt did not acknowledge the exact delivery");
            var pendingAfterAcceptance = new FileCiWorkflowEvidenceOutbox(Path.Combine(root, "initial-outbox.jsonl"))
                .ReadPending(RequiredChecks, ledger.ReadAcknowledgedDeliveryIds());
            Assert(pendingAfterAcceptance.Count == 1 &&
                pendingAfterAcceptance[0].DeliveryId == separateRequest.DeliveryId,
                "accepted initial receipt did not suppress only its exact delivery while preserving the unacknowledged request");

            var rejectedDelivery = new CiWorkflowEvidenceDelivery(
                new CiAiArtifactDeliveryIdentity("initial-delivery-rejected", "operation-rejected", "idempotency-rejected"),
                CreatePacket(runId: 43));
            var rejected = new CiWorkflowEvidenceRemoteReceipt(
                CiWorkflowEvidenceRemoteReceipt.CurrentSchema, "remote-receipt-2", rejectedDelivery.DeliveryId, rejectedDelivery.IdempotencyKey,
                rejectedDelivery.PayloadSha256, CiWorkflowEvidenceReceiptOutcome.Rejected,
                DateTimeOffset.Parse("2026-10-31T02:01:00Z"), "policy.incomplete");
            Assert(ledger.Record(rejected, rejectedDelivery) == CiWorkflowEvidenceReceiptRecordOutcome.Recorded,
                "initial rejection receipt was not durably recorded");
            Assert(!ledger.ReadAcknowledgedDeliveryIds().Contains(rejectedDelivery.DeliveryId),
                "initial rejection incorrectly acknowledged and suppressed replay");

            // Reload must fail closed if a damaged journal contains two distinct terminal
            // acceptances for the same delivery, even if each individual receipt is valid.
            var conflictingLedgerPath = Path.Combine(root, "initial-receipts-conflicting.jsonl");
            File.Copy(ledgerPath, conflictingLedgerPath);
            var conflictingReceiptJson = JsonSerializer.Serialize(new
            {
                schema = CiWorkflowEvidenceRemoteReceipt.CurrentSchema,
                remoteReceiptId = "remote-receipt-forged-second-acceptance",
                deliveryId = delivery.DeliveryId,
                idempotencyKey = delivery.IdempotencyKey,
                payloadSha256 = delivery.PayloadSha256,
                outcome = "accepted",
                receivedAt = DateTimeOffset.Parse("2026-10-31T02:05:00Z")
            });
            var conflictingRecord = JsonSerializer.Serialize(new
            {
                RemoteReceiptId = "remote-receipt-forged-second-acceptance",
                DeliveryId = delivery.DeliveryId,
                Outcome = CiWorkflowEvidenceReceiptOutcome.Accepted,
                ReceiptJson = conflictingReceiptJson
            });
            File.AppendAllText(conflictingLedgerPath, conflictingRecord + "\n");
            AssertThrows<InvalidDataException>(() =>
                new FileCiWorkflowEvidenceReceiptLedger(conflictingLedgerPath).ReadAcknowledgedDeliveryIds());
            AssertThrows<ArgumentException>(() => ledger.Record(
                new CiWorkflowEvidenceRemoteReceipt(
                CiWorkflowEvidenceRemoteReceipt.CurrentSchema, "remote-receipt-3", delivery.DeliveryId, delivery.IdempotencyKey,
                    new string('0', 64), CiWorkflowEvidenceReceiptOutcome.Accepted,
                    DateTimeOffset.Parse("2026-10-31T02:02:00Z")), delivery));
            AssertThrows<ArgumentException>(() => new CiWorkflowEvidenceRemoteReceipt(
                CiWorkflowEvidenceRemoteReceipt.CurrentSchema, "remote-receipt-invalid-key", delivery.DeliveryId, "invalid key",
                delivery.PayloadSha256, CiWorkflowEvidenceReceiptOutcome.Accepted,
                DateTimeOffset.Parse("2026-10-31T02:03:00Z")));
            AssertThrows<ArgumentException>(() => new CiWorkflowEvidenceRemoteReceipt(
                CiWorkflowEvidenceRemoteReceipt.CurrentSchema, "remote-receipt-overlong-key", delivery.DeliveryId,
                new string('x', 129), delivery.PayloadSha256,
                CiWorkflowEvidenceReceiptOutcome.Accepted,
                DateTimeOffset.Parse("2026-10-31T02:04:00Z")));

            var receiptIdentityConflict = new CiWorkflowEvidenceRemoteReceipt(
                CiWorkflowEvidenceRemoteReceipt.CurrentSchema, "remote-receipt-1", delivery.DeliveryId, delivery.IdempotencyKey,
                delivery.PayloadSha256, CiWorkflowEvidenceReceiptOutcome.Accepted,
                DateTimeOffset.Parse("2026-10-31T02:06:00Z"));
            Assert(ledger.Record(receiptIdentityConflict, delivery) == CiWorkflowEvidenceReceiptRecordOutcome.Conflict,
                "reused remote receipt identity with changed receipt bytes was not rejected as a conflict");
            Assert(ledger.ReadReceipts().Count == 2,
                "receipt ledger did not reload both accepted and rejected receipt records");

            var mismatch = new CiWorkflowEvidenceRemoteReceipt(
                CiWorkflowEvidenceRemoteReceipt.CurrentSchema, "remote-receipt-mismatch", "different-delivery", delivery.IdempotencyKey,
                delivery.PayloadSha256, CiWorkflowEvidenceReceiptOutcome.Accepted,
                DateTimeOffset.Parse("2026-10-31T02:07:00Z"));
            Assert(mismatch.VerifyAgainst(delivery).Contains("deliveryId.mismatch"),
                "receipt verification did not detect a delivery identity mismatch");
            AssertThrows<ArgumentException>(() => ledger.Record(mismatch, delivery));

            var rejectionThenAcceptance = new CiWorkflowEvidenceDelivery(
                new CiAiArtifactDeliveryIdentity("initial-delivery-rejection-retry", "operation-rejection-retry", "idempotency-rejection-retry"),
                CreatePacket(runId: 44));
            var firstRejection = new CiWorkflowEvidenceRemoteReceipt(
                CiWorkflowEvidenceRemoteReceipt.CurrentSchema, "remote-receipt-rejection-retry", rejectionThenAcceptance.DeliveryId,
                rejectionThenAcceptance.IdempotencyKey, rejectionThenAcceptance.PayloadSha256,
                CiWorkflowEvidenceReceiptOutcome.Rejected, DateTimeOffset.Parse("2026-10-31T02:08:00Z"),
                "policy.retryable");
            Assert(ledger.Record(firstRejection, rejectionThenAcceptance) == CiWorkflowEvidenceReceiptRecordOutcome.Recorded,
                "initial rejection was not recorded");
            Assert(ledger.Record(firstRejection, rejectionThenAcceptance) == CiWorkflowEvidenceReceiptRecordOutcome.Duplicate,
                "identical rejection retry was not idempotent");
            var laterAcceptance = new CiWorkflowEvidenceRemoteReceipt(
                CiWorkflowEvidenceRemoteReceipt.CurrentSchema, "remote-receipt-later-acceptance", rejectionThenAcceptance.DeliveryId,
                rejectionThenAcceptance.IdempotencyKey, rejectionThenAcceptance.PayloadSha256,
                CiWorkflowEvidenceReceiptOutcome.Accepted, DateTimeOffset.Parse("2026-10-31T02:09:00Z"));
            Assert(ledger.Record(laterAcceptance, rejectionThenAcceptance) == CiWorkflowEvidenceReceiptRecordOutcome.Recorded,
                "a later valid acceptance was blocked by a prior rejection");
            Assert(ledger.ReadAcknowledgedDeliveryIds().Contains(rejectionThenAcceptance.DeliveryId),
                "later acceptance after rejection did not acknowledge the delivery");

            var blankLineLedgerPath = Path.Combine(root, "initial-receipts-blank-line.jsonl");
            File.WriteAllText(blankLineLedgerPath, File.ReadAllText(ledgerPath) + "\n");
            AssertThrows<InvalidDataException>(() =>
                new FileCiWorkflowEvidenceReceiptLedger(blankLineLedgerPath).ReadReceipts());

            var invalidUtf8LedgerPath = Path.Combine(root, "initial-receipts-invalid-utf8.jsonl");
            var validLedgerBytes = File.ReadAllBytes(ledgerPath);
            File.WriteAllBytes(invalidUtf8LedgerPath, validLedgerBytes[..^1].Concat(new byte[] { 0xFF, (byte)'\n' }).ToArray());
            AssertThrows<InvalidDataException>(() =>
                new FileCiWorkflowEvidenceReceiptLedger(invalidUtf8LedgerPath).ReadReceipts());

            var tornLedgerPath = Path.Combine(root, "initial-receipts-torn.jsonl");
            File.WriteAllText(tornLedgerPath, File.ReadAllText(ledgerPath).TrimEnd() + "{");
            AssertThrows<InvalidDataException>(() =>
                new FileCiWorkflowEvidenceReceiptLedger(tornLedgerPath).ReadReceipts());
            var duplicateReceiptIdPath = Path.Combine(root, "initial-receipts-duplicate-id.jsonl");
            var validReceiptRecord = File.ReadLines(ledgerPath).First();
            File.WriteAllText(duplicateReceiptIdPath, validReceiptRecord + "\n" + validReceiptRecord + "\n");
            AssertThrows<InvalidDataException>(() =>
                new FileCiWorkflowEvidenceReceiptLedger(duplicateReceiptIdPath).ReadReceipts());

            AssertThrows<ArgumentException>(() => new CiWorkflowEvidenceRemoteReceipt(
                CiWorkflowEvidenceRemoteReceipt.CurrentSchema, "remote-receipt-rejection-without-code", delivery.DeliveryId, delivery.IdempotencyKey,
                delivery.PayloadSha256, CiWorkflowEvidenceReceiptOutcome.Rejected,
                DateTimeOffset.Parse("2026-10-31T02:10:00Z")));
            AssertThrows<ArgumentException>(() => new CiWorkflowEvidenceRemoteReceipt(
                CiWorkflowEvidenceRemoteReceipt.CurrentSchema, "remote-receipt-accepted-with-code", delivery.DeliveryId, delivery.IdempotencyKey,
                delivery.PayloadSha256, CiWorkflowEvidenceReceiptOutcome.Accepted,
                DateTimeOffset.Parse("2026-10-31T02:11:00Z"), "not.allowed"));

            var reconciliationChecks = RunReceiptReconciliation(root);
            var handoffChecks = RunHandoffCycle(root);
            var totalChecks = 30 + reconciliationChecks + handoffChecks;
            Console.WriteLine($"PASS: {totalChecks} CI workflow evidence initial delivery and receipt checks.");
            return totalChecks;
        }
        finally
        {
            if (Directory.Exists(root)) Directory.Delete(root, recursive: true);
        }
    }

    private static int RunReceiptReconciliation(string root)
    {
        var reconciliationRoot = Path.Combine(root, "receipt-reconciliation");
        Directory.CreateDirectory(reconciliationRoot);
        var evidenceOutbox = new FileCiWorkflowEvidenceOutbox(Path.Combine(reconciliationRoot, "evidence.jsonl"));
        var evidenceReceiptLedger = new FileCiWorkflowEvidenceReceiptLedger(
            Path.Combine(reconciliationRoot, "evidence-receipts.jsonl"));
        var noticeOutbox = new FileExecutionArtifactReadyNoticeOutbox(
            Path.Combine(reconciliationRoot, "notices.jsonl"));
        var ingressReceiptLedger = new FileExecutionArtifactIngressReceiptLedger(
            Path.Combine(reconciliationRoot, "ingress-receipts.jsonl"));

        var delivery = new CiWorkflowEvidenceDelivery(
            new CiAiArtifactDeliveryIdentity("reconcile-request-1", "reconcile-operation-1", "reconcile-key-1"),
            CreatePacket(runId: 42));
        Assert(evidenceOutbox.Enqueue(delivery) == CiWorkflowEvidenceEnqueueOutcome.Enqueued,
            "receipt reconciliation evidence delivery was not durably enqueued");

        var createdAt = DateTimeOffset.Parse("2026-10-31T01:10:00Z");
        var expiresAt = createdAt.AddDays(1);
        var manifest = CreateManifest(delivery, createdAt, expiresAt, delivery.PayloadSha256);
        var notice = new ArtifactReadyNotice(
            ArtifactReadyNotice.SupportedContractVersion,
            "notice-reconcile-1", "execution-production", manifest, createdAt.AddMinutes(1));
        var noticeDelivery = new ExecutionArtifactReadyNoticeDelivery(notice);
        Assert(noticeOutbox.Enqueue(noticeDelivery) == ExecutionArtifactNoticeEnqueueOutcome.Enqueued,
            "receipt reconciliation notice was not durably enqueued");

        var remoteReceipt = new ExecutionArtifactIngressReceipt(
            ExecutionArtifactReadyNoticeClient.Contract, "ingress-receipt-1", notice.NoticeId,
            delivery.IdempotencyKey, "accepted", createdAt.AddMinutes(2));
        Assert(ingressReceiptLedger.Record(remoteReceipt, noticeDelivery) ==
            ExecutionArtifactIngressReceiptRecordOutcome.Recorded,
            "authenticated notice receipt was not durably recorded before capability reconciliation");

        // Simulate process restart: a fresh coordinator discovers the already-persisted
        // remote receipt and closes the remote-accept/local-ack crash window.
        var restarted = new CiWorkflowEvidenceReceiptReconciliationCoordinator(
            new FileCiWorkflowEvidenceOutbox(Path.Combine(reconciliationRoot, "evidence.jsonl")),
            new FileCiWorkflowEvidenceReceiptLedger(Path.Combine(reconciliationRoot, "evidence-receipts.jsonl")),
            new FileExecutionArtifactReadyNoticeOutbox(Path.Combine(reconciliationRoot, "notices.jsonl")),
            new FileExecutionArtifactIngressReceiptLedger(Path.Combine(reconciliationRoot, "ingress-receipts.jsonl")));
        var reconciled = restarted.Reconcile(RequiredChecks);
        Assert(reconciled.AcknowledgementsRecorded == 1 &&
            evidenceReceiptLedger.ReadAcknowledgedDeliveryIds().Contains(delivery.DeliveryId),
            "restart reconciliation did not persist the exact evidence delivery acknowledgement");
        Assert(evidenceOutbox.ReadPending(RequiredChecks, evidenceReceiptLedger.ReadAcknowledgedDeliveryIds()).Count == 0,
            "accepted notice receipt did not suppress the exact evidence outbox delivery");

        var replayed = restarted.Reconcile(RequiredChecks);
        Assert(replayed.DuplicateAcknowledgements == 1,
            "reconciling the same persisted remote receipt was not idempotent");

        var mismatchedDelivery = new CiWorkflowEvidenceDelivery(
            new CiAiArtifactDeliveryIdentity("reconcile-request-mismatch", "reconcile-operation-mismatch", "reconcile-key-mismatch"),
            CreatePacket(runId: 43));
        Assert(evidenceOutbox.Enqueue(mismatchedDelivery) == CiWorkflowEvidenceEnqueueOutcome.Enqueued,
            "mismatched-digest evidence delivery was not enqueued for the negative test");
        var mismatchedManifest = CreateManifest(
            mismatchedDelivery, createdAt, expiresAt, new string('0', 64));
        var mismatchedNotice = new ArtifactReadyNotice(
            ArtifactReadyNotice.SupportedContractVersion,
            "notice-reconcile-mismatch", "execution-production", mismatchedManifest, createdAt.AddMinutes(1));
        var mismatchedNoticeDelivery = new ExecutionArtifactReadyNoticeDelivery(mismatchedNotice);
        Assert(noticeOutbox.Enqueue(mismatchedNoticeDelivery) == ExecutionArtifactNoticeEnqueueOutcome.Enqueued,
            "mismatched-digest notice was not enqueued for the negative test");
        Assert(ingressReceiptLedger.Record(new ExecutionArtifactIngressReceipt(
            ExecutionArtifactReadyNoticeClient.Contract, "ingress-receipt-mismatch",
            mismatchedNotice.NoticeId, mismatchedDelivery.IdempotencyKey, "accepted",
            createdAt.AddMinutes(2)), mismatchedNoticeDelivery) == ExecutionArtifactIngressReceiptRecordOutcome.Recorded,
            "mismatched-digest notice receipt was not recorded by the generic authenticated ledger");

        var mismatchResult = restarted.Reconcile(RequiredChecks);
        Assert(mismatchResult.Conflicts == 1 &&
            !evidenceReceiptLedger.ReadAcknowledgedDeliveryIds().Contains(mismatchedDelivery.DeliveryId),
            "a notice receipt with a mismatched artifact digest incorrectly acknowledged evidence");

        return 10;
    }

    private static ArtifactManifest CreateManifest(
        CiWorkflowEvidenceDelivery delivery,
        DateTimeOffset createdAt,
        DateTimeOffset expiresAt,
        string digest) =>
        new(
            delivery.DeliveryId,
            delivery.OperationId,
            delivery.IdempotencyKey,
            delivery.Packet.ObservedRun.Repository,
            CiWorkflowEvidenceExecutionNoticeEnqueuer.CapabilityId,
            CiWorkflowEvidenceExecutionNoticeEnqueuer.CapabilityVersion,
            delivery.Packet.Provenance.WorkflowSha,
            "workflow-evidence-" + delivery.Packet.ObservedRun.RunId,
            "artifact-1",
            delivery.Packet.CandidateSha,
            "SHA-256",
            digest,
            CiWorkflowEvidenceExecutionNoticeEnqueuer.MediaType,
            Encoding.UTF8.GetByteCount(delivery.Payload),
            new Uri("https://artifacts.example.test/workflow-evidence"),
            createdAt,
            expiresAt,
            "ci-evidence",
            "execution-production",
            delivery.Packet.ObservedRun.RunId);

    private static int RunHandoffCycle(string root)
    {
        var handoffRoot = Path.Combine(root, "handoff-cycle");
        Directory.CreateDirectory(handoffRoot);
        var evidenceOutbox = new FileCiWorkflowEvidenceOutbox(Path.Combine(handoffRoot, "evidence.jsonl"));
        var evidenceReceipts = new FileCiWorkflowEvidenceReceiptLedger(Path.Combine(handoffRoot, "evidence-receipts.jsonl"));
        var noticeOutbox = new FileExecutionArtifactReadyNoticeOutbox(Path.Combine(handoffRoot, "notices.jsonl"));
        var ingressReceipts = new FileExecutionArtifactIngressReceiptLedger(Path.Combine(handoffRoot, "ingress-receipts.jsonl"));
        var delivery = new CiWorkflowEvidenceDelivery(
            new CiAiArtifactDeliveryIdentity("handoff-request-1", "handoff-operation-1", "handoff-key-1"),
            CreatePacket(runId: 45));
        Assert(evidenceOutbox.Enqueue(delivery) == CiWorkflowEvidenceEnqueueOutcome.Enqueued,
            "handoff-cycle evidence delivery was not durably enqueued");

        var recipient = "execution-production";
        var notifiedAt = DateTimeOffset.Parse("2026-10-31T01:20:00Z");
        var publisher = new TestEvidencePublisher(recipient, notifiedAt);
        var enqueuer = new CiWorkflowEvidenceExecutionNoticeEnqueuer(publisher, noticeOutbox);
        var handler = new AcceptingNoticeHandler();
        using var httpClient = new HttpClient(handler);
        var noticeClient = new ExecutionArtifactReadyNoticeClient(
            httpClient,
            new Uri("https://execution.example.test" + ExecutionArtifactReadyNoticeClient.EndpointPath),
            new TestIngressCredentials());
        var noticeDelivery = new ExecutionArtifactReadyNoticeDeliveryCoordinator(
            noticeOutbox, ingressReceipts, noticeClient);
        var receiptReconciliation = new CiWorkflowEvidenceReceiptReconciliationCoordinator(
            evidenceOutbox, evidenceReceipts, noticeOutbox, ingressReceipts);
        var handoff = new CiWorkflowEvidenceHandoffCoordinator(
            evidenceOutbox, evidenceReceipts, enqueuer, noticeDelivery, receiptReconciliation);

        var first = handoff.RunOnceAsync(RequiredChecks, recipient, notifiedAt).GetAwaiter().GetResult();
        Assert(first.Enqueued.Enqueued == 1,
            "handoff cycle did not publish and enqueue exactly one evidence notice");
        Assert(first.NoticeDelivery.Acknowledged == 1 && handler.Calls == 1,
            "handoff cycle did not obtain and persist one authenticated receiver acknowledgement");
        Assert(first.ReceiptReconciliation.AcknowledgementsRecorded == 1 &&
            first.RemainingEvidenceDeliveries == 0,
            "handoff cycle did not bridge the receiver receipt into the evidence outbox acknowledgement");
        Assert(evidenceOutbox.ReadPending(RequiredChecks, evidenceReceipts.ReadAcknowledgedDeliveryIds()).Count == 0,
            "completed handoff left its exact evidence delivery pending");

        var second = handoff.RunOnceAsync(RequiredChecks, recipient, notifiedAt.AddMinutes(1)).GetAwaiter().GetResult();
        Assert(second.PriorReceiptReconciliation.DuplicateAcknowledgements == 1,
            "restarted handoff cycle did not idempotently reconcile the persisted remote receipt");
        Assert(second.Enqueued.Attempted == 0 && second.NoticeDelivery.Attempted == 0 &&
            second.RemainingEvidenceDeliveries == 0 && handler.Calls == 1,
            "replayed handoff cycle republished or resent an already acknowledged evidence delivery");

        return 9;
    }

    private sealed class TestEvidencePublisher(
        string recipientIdentity,
        DateTimeOffset notifiedAt) : ICiWorkflowEvidenceArtifactPublisher
    {
        public Task<ArtifactManifest> PublishAsync(
            CiWorkflowEvidenceDelivery delivery,
            ReadOnlyMemory<byte> canonicalPacketBytes,
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var packet = delivery.Packet;
            var digest = Convert.ToHexString(SHA256.HashData(canonicalPacketBytes.Span)).ToLowerInvariant();
            var createdAt = notifiedAt.AddMinutes(-1);
            var manifest = new ArtifactManifest(
                delivery.DeliveryId,
                delivery.OperationId,
                delivery.IdempotencyKey,
                packet.ObservedRun.Repository,
                CiWorkflowEvidenceExecutionNoticeEnqueuer.CapabilityId,
                CiWorkflowEvidenceExecutionNoticeEnqueuer.CapabilityVersion,
                packet.Provenance.WorkflowSha,
                "workflow-evidence-" + packet.ObservedRun.RunId,
                "artifact-" + digest[..12],
                packet.CandidateSha,
                "SHA-256",
                digest,
                CiWorkflowEvidenceExecutionNoticeEnqueuer.MediaType,
                canonicalPacketBytes.Length,
                new Uri("https://artifacts.example.test/workflow-evidence/" + packet.ObservedRun.RunId),
                createdAt,
                notifiedAt.AddDays(1),
                "ci-evidence",
                recipientIdentity,
                packet.ObservedRun.RunId);
            return Task.FromResult(manifest);
        }
    }

    private sealed class TestIngressCredentials : IExecutionIngressCredentialProvider
    {
        public ValueTask<string> GetBearerTokenAsync(CancellationToken cancellationToken = default) =>
            ValueTask.FromResult("test-ingress-token");
    }

    private sealed class AcceptingNoticeHandler : HttpMessageHandler
    {
        public int Calls { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            Calls++;
            if (request.Method != HttpMethod.Post ||
                request.Headers.Authorization?.Scheme != "Bearer" ||
                request.Headers.Authorization.Parameter != "test-ingress-token")
                throw new HttpRequestException("Notice sender did not use the host-supplied ingress credential.");

            var payload = await request.Content!.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
            using var document = JsonDocument.Parse(payload);
            var root = document.RootElement;
            var noticeId = root.GetProperty("noticeId").GetString()
                ?? throw new InvalidDataException("Notice ID is missing.");
            var idempotencyKey = root.GetProperty("manifest").GetProperty("idempotencyKey").GetString()
                ?? throw new InvalidDataException("Notice idempotency key is missing.");
            var responseJson = JsonSerializer.Serialize(new
            {
                contract = ExecutionArtifactReadyNoticeClient.Contract,
                receiptId = "ingress-receipt-" + noticeId,
                noticeId,
                idempotencyKey,
                outcome = "accepted",
                acceptedAt = "2026-10-31T01:21:00Z"
            });
            return new HttpResponseMessage(HttpStatusCode.Accepted)
            {
                Content = new StringContent(responseJson, Encoding.UTF8, "application/json")
            };
        }
    }

    private static CiWorkflowEvidencePacket CreatePacket(long runId = 42, string workflowName = "CI")
    {
        const string eventSha = "bbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbb";
        const string workflowSha = "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa";
        var json = """
        {
          "schema": "__SCHEMA__",
          "repository": "TrentBest/SimpleDemos",
          "runId": __RUN_ID__,
          "runAttempt": 1,
          "workflow": {
            "ref": "TrentBest/SimpleDemos/.github/workflows/ci.yml@refs/heads/development",
            "sha": "__WORKFLOW_SHA__"
          },
          "event": {
            "name": "push",
            "ref": "refs/heads/development",
            "sha": "__EVENT_SHA__",
            "pullRequest": null
          },
          "checkout": {
            "ref": "refs/heads/development",
            "sha": "__EVENT_SHA__"
          }
        }
        """;
        json = json.Replace("__SCHEMA__", CiWorkflowProvenanceRecord.CurrentSchema, StringComparison.Ordinal)
            .Replace("__RUN_ID__", runId.ToString(System.Globalization.CultureInfo.InvariantCulture), StringComparison.Ordinal)
            .Replace("__WORKFLOW_SHA__", workflowSha, StringComparison.Ordinal)
            .Replace("__EVENT_SHA__", eventSha, StringComparison.Ordinal);
        var bytes = Encoding.UTF8.GetBytes(json);
        var provenance = CiWorkflowProvenanceRecord.ParseAndValidate(
            bytes, "TrentBest/SimpleDemos", runId, 1,
            Convert.ToHexString(SHA256.HashData(bytes)));
        var job = new CiWorkflowJobObservation(100, runId, 1, "build", "completed", "success",
            new Uri($"https://github.com/TrentBest/SimpleDemos/actions/runs/{runId}/job/100"),
            Array.AsReadOnly(new[]
            {
                new CiWorkflowStepObservation(1, "Build and test", "completed", "success", "2026-10-31T01:00:00Z")
            }))
        {
            StartedAt = DateTimeOffset.Parse("2026-10-31T00:59:00Z"),
            CompletedAt = DateTimeOffset.Parse("2026-10-31T01:00:30Z")
        };
        var observed = new CiWorkflowRunEvidenceObservation(
            "TrentBest/SimpleDemos", ".github/workflows/ci.yml", runId, 1,
            "refs/heads/development", eventSha, "push", workflowName,
            CiRunStatus.Completed, CiRunConclusion.Success,
            new Uri($"https://github.com/TrentBest/SimpleDemos/actions/runs/{runId}"),
            DateTimeOffset.Parse("2026-10-31T01:01:00Z"),
            Array.AsReadOnly(new[] { job }), true, true);
        return CiWorkflowEvidencePacket.FromValidatedProvenance(
            observed, provenance, workflowDefinitionTrusted: true,
            new[] { new CiWorkflowRequiredCheckBinding("build", "build") });
    }

    private static void Assert(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    private static void AssertThrows<TException>(Action action) where TException : Exception
    {
        try { action(); }
        catch (TException) { return; }
        throw new InvalidOperationException("Expected " + typeof(TException).Name + ".");
    }
}
