using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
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

            Console.WriteLine("PASS: 30 CI workflow evidence initial delivery and receipt checks.");
            return 30;
        }
        finally
        {
            if (Directory.Exists(root)) Directory.Delete(root, recursive: true);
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
