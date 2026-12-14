using System.Security.Cryptography;
using System.Text;
using TheSingularityWorkshop.CiAi;

internal static class CiWorkflowEvidenceV2OutboxTests
{
    public static int Run()
    {
        var root = Path.Combine(Path.GetTempPath(), "ciai-v2-outbox-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            var bindings = new[]
            {
                new CiWorkflowRequiredCheckBinding("required-contract", "required contract job")
            };
            var packet = CreatePacket();
            var delivery = new CiWorkflowEvidenceV2Delivery("v2-outbox-delivery-1",
                CiWorkflowEvidencePacketV2.FromPacket(packet, bindings));
            var path = Path.Combine(root, "evidence.jsonl");
            var outbox = new FileCiWorkflowEvidenceV2Outbox(path);

            Assert(outbox.Enqueue(delivery) == CiWorkflowEvidenceV2EnqueueOutcome.Enqueued,
                "first v2 delivery was not persisted");
            Assert(outbox.Enqueue(delivery) == CiWorkflowEvidenceV2EnqueueOutcome.Duplicate,
                "identical v2 delivery retry was not deduplicated");
            var replay = outbox.ReadPending(bindings);
            Assert(replay.Count == 1 && replay[0].Payload == delivery.Payload &&
                replay[0].PayloadSha256 == delivery.PayloadSha256 &&
                !replay[0].Packet.WorkflowEvidence.WorkflowDefinitionTrusted,
                "v2 outbox did not replay exact bytes or improperly restored host trust");

            var tamperedMetadataPath = Path.Combine(root, "tampered-metadata.jsonl");
            File.WriteAllText(tamperedMetadataPath, File.ReadAllText(path).Replace(
                "\"JobName\":\"required contract job\"",
                "\"JobName\":\"tampered sibling metadata\"",
                StringComparison.Ordinal));
            AssertThrows<InvalidDataException>(() =>
                new FileCiWorkflowEvidenceV2Outbox(tamperedMetadataPath).ReadPending(bindings));

            var duplicatePropertyPath = Path.Combine(root, "duplicate-property.jsonl");
            File.WriteAllText(duplicatePropertyPath, File.ReadAllText(path).Replace(
                "\"DeliveryId\":\"v2-outbox-delivery-1\"",
                "\"DeliveryId\":\"v2-outbox-delivery-1\",\"DeliveryId\":\"shadow\"",
                StringComparison.Ordinal));
            AssertThrows<InvalidDataException>(() =>
                new FileCiWorkflowEvidenceV2Outbox(duplicatePropertyPath).ReadPending(bindings));

            var wrongHostBindings = new[]
            {
                new CiWorkflowRequiredCheckBinding("required-contract", "different provider job")
            };
            AssertThrows<InvalidDataException>(() => outbox.ReadPending(wrongHostBindings));

            Console.WriteLine("PASS: 6 v2 workflow evidence outbox consistency checks.");
            return 6;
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
        var provenanceJson = $$"""
        {
          "schema": "{{CiWorkflowProvenanceRecord.CurrentSchema}}",
          "repository": "TrentBest/SimpleDemos",
          "runId": 42,
          "runAttempt": 1,
          "workflow": {
            "ref": "TrentBest/SimpleDemos/.github/workflows/ci.yml@refs/heads/development",
            "sha": "{{workflowSha}}"
          },
          "event": {
            "name": "push",
            "ref": "refs/heads/development",
            "sha": "{{eventSha}}",
            "pullRequest": null
          },
          "checkout": {
            "ref": "refs/heads/development",
            "sha": "{{eventSha}}"
          }
        }
        """;
        var bytes = Encoding.UTF8.GetBytes(provenanceJson);
        var provenance = CiWorkflowProvenanceRecord.ParseAndValidate(
            bytes, "TrentBest/SimpleDemos", 42, 1,
            Convert.ToHexString(SHA256.HashData(bytes)));
        var job = new CiWorkflowJobObservation(100, 42, 1, "required contract job", "completed", "success",
            new Uri("https://github.com/TrentBest/SimpleDemos/actions/runs/42/job/100"),
            Array.AsReadOnly(new[]
            {
                new CiWorkflowStepObservation(1, "Build and test", "completed", "success", "2026-11-01T01:00:00Z")
            }))
        {
            StartedAt = DateTimeOffset.Parse("2026-11-01T01:00:00Z"),
            CompletedAt = DateTimeOffset.Parse("2026-11-01T01:01:00Z")
        };
        var observed = new CiWorkflowRunEvidenceObservation(
            "TrentBest/SimpleDemos", ".github/workflows/ci.yml", 42, 1,
            "refs/heads/development", eventSha, "push", "CI",
            CiRunStatus.Completed, CiRunConclusion.Success,
            new Uri("https://github.com/TrentBest/SimpleDemos/actions/runs/42"),
            DateTimeOffset.Parse("2026-11-01T01:01:00Z"),
            Array.AsReadOnly(new[] { job }), true, true);
        return CiWorkflowEvidencePacket.FromValidatedProvenance(observed, provenance,
            workflowDefinitionTrusted: true);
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
