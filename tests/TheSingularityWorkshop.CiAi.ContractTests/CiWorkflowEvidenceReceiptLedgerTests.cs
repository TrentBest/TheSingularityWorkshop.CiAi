using System.Security.Cryptography;
using System.Text;
using TheSingularityWorkshop.CiAi;

internal static class CiWorkflowEvidenceReceiptLedgerTests
{
    public static int Run()
    {
        var root = Path.Combine(Path.GetTempPath(), "ciai-unnumbered-receipts-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            var packet = CreatePacket().WithRequiredChecks(
                new[] { new CiWorkflowRequiredCheckBinding("required-contract", "required contract job") });
            var delivery = new CiWorkflowEvidenceDelivery("unnumbered-delivery-1", packet);
            ICiWorkflowEvidenceDelivery sharedDelivery = delivery;
            var ledger = new FileCiWorkflowEvidenceReceiptLedger(Path.Combine(root, "receipts.jsonl"));
            var receipt = new CiWorkflowEvidenceRemoteReceipt(CiWorkflowEvidenceRemoteReceipt.CurrentSchema, "remote-unnumbered-receipt-1", delivery.DeliveryId, delivery.IdempotencyKey,
                delivery.PayloadSha256, CiWorkflowEvidenceReceiptOutcome.Accepted,
                DateTimeOffset.Parse("2026-11-01T02:00:00Z"));

            Assert(ledger.Record(receipt, sharedDelivery) == CiWorkflowEvidenceReceiptRecordOutcome.Recorded,
                "unnumbered acceptance receipt was not recorded through the shared delivery contract");
            Assert(ledger.Record(receipt, delivery) == CiWorkflowEvidenceReceiptRecordOutcome.Duplicate,
                "unnumbered acceptance receipt retry was not idempotent");
            Assert(ledger.ReadAcknowledgedDeliveryIds().Contains(delivery.DeliveryId),
                "unnumbered acceptance did not acknowledge the exact delivery");
            Assert(ledger.ReadReceipts().Single().PayloadSha256 == delivery.PayloadSha256,
                "unnumbered receipt reload lost the exact payload digest");
            Console.WriteLine("PASS: 4 shared unnumbered workflow evidence receipt checks.");
            return 4;
        }
        finally
        {
            if (Directory.Exists(root)) Directory.Delete(root, recursive: true);
        }
    }

    private static CiWorkflowEvidencePacket CreatePacket()
    {
        const string eventSha = "bbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbb";
        const string workflowSha = "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa";
        var json = """
        {
          "schema": "__SCHEMA__",
          "repository": "TrentBest/SimpleDemos",
          "runId": 42,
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
            .Replace("__WORKFLOW_SHA__", workflowSha, StringComparison.Ordinal)
            .Replace("__EVENT_SHA__", eventSha, StringComparison.Ordinal);
        var bytes = Encoding.UTF8.GetBytes(json);
        var provenance = CiWorkflowProvenanceRecord.ParseAndValidate(
            bytes, "TrentBest/SimpleDemos", 42, 1,
            Convert.ToHexString(SHA256.HashData(bytes)));
        var job = new CiWorkflowJobObservation(100, 42, 1, "build", "completed", "success",
            new Uri("https://github.com/TrentBest/SimpleDemos/actions/runs/42/job/100"),
            Array.AsReadOnly(new[]
            {
                new CiWorkflowStepObservation(1, "Build and test", "completed", "success", "2026-10-31T01:00:00Z")
            }))
        {
            StartedAt = DateTimeOffset.Parse("2026-10-31T01:00:00Z"),
            CompletedAt = DateTimeOffset.Parse("2026-10-31T01:01:00Z")
        };
        var observed = new CiWorkflowRunEvidenceObservation(
            "TrentBest/SimpleDemos", ".github/workflows/ci.yml", 42, 1,
            "refs/heads/development", eventSha, "push", "CI",
            CiRunStatus.Completed, CiRunConclusion.Success,
            new Uri("https://github.com/TrentBest/SimpleDemos/actions/runs/42"),
            DateTimeOffset.Parse("2026-10-31T01:01:00Z"),
            Array.AsReadOnly(new[] { job }), true, true);
        return CiWorkflowEvidencePacket.FromValidatedProvenance(
            observed, provenance, workflowDefinitionTrusted: true);
    }

    private static void Assert(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
