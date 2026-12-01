using System.Security.Cryptography;
using System.Text;
using TheSingularityWorkshop.CiAi;

internal static class CiWorkflowEvidenceV2ExecutionNoticeEnqueuerTests
{
    public static async Task<int> RunAsync()
    {
        var root = Path.Combine(Path.GetTempPath(), "ciai-v2-execution-notices-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            var delivery = CreateDelivery();
            var identity = new CiAiArtifactDeliveryIdentity("request-v2-42", "operation-v2-42", "dispatch-v2-42");
            const string recipient = "fsm-execution-host";
            var notifiedAt = delivery.Packet.ObservedAt.AddMinutes(2);
            var publisher = new FakePublisher((value, dispatch, bytes) =>
                CreateManifest(value, dispatch, bytes.Span, recipient, null, null));
            var outbox = new FileExecutionArtifactReadyNoticeOutbox(Path.Combine(root, "notices.jsonl"));
            var enqueuer = new CiWorkflowEvidenceV2ExecutionNoticeEnqueuer(publisher, outbox);

            var first = await enqueuer.PublishAndEnqueueAsync(delivery, identity, recipient, notifiedAt);
            Assert(first == ExecutionArtifactNoticeEnqueueOutcome.Enqueued,
                "v2 workflow evidence was not durably enqueued");
            var canonical = Encoding.UTF8.GetBytes(delivery.Payload);
            Assert(publisher.PublishedBytes is not null && publisher.PublishedBytes.SequenceEqual(canonical),
                "publisher did not receive the exact compact v2 payload bytes");
            var notice = outbox.ReadPending().Single().Notice;
            Assert(notice.NoticeId == CiWorkflowEvidenceV2ExecutionNoticeEnqueuer.CreateStableNoticeId(identity, delivery) &&
                notice.Manifest.RequestId == identity.RequestId &&
                notice.Manifest.OperationId == identity.OperationId &&
                notice.Manifest.IdempotencyKey == identity.DeriveIdempotencyKey(
                    CiWorkflowEvidenceV2ExecutionNoticeEnqueuer.GetCapabilityScope(delivery)) &&
                notice.Manifest.ProviderRepository == delivery.Packet.Repository &&
                notice.Manifest.SourceSha == delivery.Packet.CandidateSha &&
                notice.Manifest.ProviderRunId == delivery.Packet.RunId &&
                notice.Manifest.ImplementationRevision == delivery.Packet.WorkflowEvidence.Provenance.WorkflowSha,
                "notice did not preserve dispatch, run, candidate, and workflow-definition identity");

            var duplicate = await enqueuer.PublishAndEnqueueAsync(
                delivery, identity, recipient, notifiedAt.AddMinutes(1));
            Assert(duplicate == ExecutionArtifactNoticeEnqueueOutcome.Duplicate && publisher.PublishCount == 1,
                "same run-attempt retry republished instead of reusing its durable notice");

            var badOutbox = new FileExecutionArtifactReadyNoticeOutbox(Path.Combine(root, "bad.jsonl"));
            var badPublisher = new FakePublisher((value, dispatch, bytes) =>
                CreateManifest(value, dispatch, bytes.Span, recipient, new string('0', 64), null));
            var badEnqueuer = new CiWorkflowEvidenceV2ExecutionNoticeEnqueuer(badPublisher, badOutbox);
            await ThrowsAsync<InvalidDataException>(() => badEnqueuer.PublishAndEnqueueAsync(
                delivery, identity, recipient, "notice-bad-digest", notifiedAt));
            Assert(badOutbox.ReadPending().Count == 0,
                "invalid v2 payload digest was persisted as a deliverable notice");

            var wrongRevisionOutbox = new FileExecutionArtifactReadyNoticeOutbox(Path.Combine(root, "wrong-revision.jsonl"));
            var wrongRevisionPublisher = new FakePublisher((value, dispatch, bytes) =>
                CreateManifest(value, dispatch, bytes.Span, recipient, null, new string('f', 40)));
            var wrongRevisionEnqueuer = new CiWorkflowEvidenceV2ExecutionNoticeEnqueuer(wrongRevisionPublisher, wrongRevisionOutbox);
            await ThrowsAsync<InvalidDataException>(() => wrongRevisionEnqueuer.PublishAndEnqueueAsync(
                delivery, identity, recipient, "notice-wrong-revision", notifiedAt));
            Assert(wrongRevisionOutbox.ReadPending().Count == 0,
                "manifest for another workflow definition was persisted");

            Console.WriteLine("PASS: 8 dispatch-bound v2 workflow-evidence handoff checks.");
            return 8;
        }
        finally
        {
            if (Directory.Exists(root)) Directory.Delete(root, recursive: true);
        }
    }

    private static CiWorkflowEvidenceV2Delivery CreateDelivery()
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
            "name": "workflow_dispatch",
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
        var provenanceBytes = Encoding.UTF8.GetBytes(provenanceJson);
        var provenance = CiWorkflowProvenanceRecord.ParseAndValidate(
            provenanceBytes, "TrentBest/SimpleDemos", 42, 1,
            Convert.ToHexString(SHA256.HashData(provenanceBytes)));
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
            "refs/heads/development", eventSha, "workflow_dispatch", "CI",
            CiRunStatus.Completed, CiRunConclusion.Success,
            new Uri("https://github.com/TrentBest/SimpleDemos/actions/runs/42"),
            DateTimeOffset.Parse("2026-11-01T01:01:00Z"),
            Array.AsReadOnly(new[] { job }), true, true);
        var packet = CiWorkflowEvidencePacket.FromValidatedProvenance(
            observed, provenance, workflowDefinitionTrusted: true);
        var v2 = CiWorkflowEvidencePacketV2.FromPacket(packet,
            new[] { new CiWorkflowRequiredCheckBinding("required-contract", "required contract job") });
        return new CiWorkflowEvidenceV2Delivery("run-42-attempt-1", v2);
    }

    private static ArtifactManifest CreateManifest(
        CiWorkflowEvidenceV2Delivery delivery,
        CiAiArtifactDeliveryIdentity identity,
        ReadOnlySpan<byte> bytes,
        string recipient,
        string? digestOverride,
        string? revisionOverride)
    {
        var packet = delivery.Packet;
        return new ArtifactManifest(
            identity.RequestId, identity.OperationId,
            identity.DeriveIdempotencyKey(CiWorkflowEvidenceV2ExecutionNoticeEnqueuer.GetCapabilityScope(delivery)),
            packet.Repository, CiWorkflowEvidenceV2ExecutionNoticeEnqueuer.CapabilityId,
            CiWorkflowEvidenceV2ExecutionNoticeEnqueuer.CapabilityVersion,
            revisionOverride ?? packet.WorkflowEvidence.Provenance.WorkflowSha,
            "ciai-workflow-evidence-42-1", "1", packet.CandidateSha,
            "SHA-256",
            digestOverride ?? Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant(),
            CiWorkflowEvidenceV2ExecutionNoticeEnqueuer.MediaType, bytes.Length,
            new Uri("https://artifacts.example.com/ciai/workflow-evidence/evidence.json"),
            packet.ObservedAt.AddSeconds(1), packet.ObservedAt.AddHours(24),
            "ci-diagnostics", recipient, packet.RunId);
    }

    private sealed class FakePublisher(
        Func<CiWorkflowEvidenceV2Delivery, CiAiArtifactDeliveryIdentity, ReadOnlyMemory<byte>, ArtifactManifest> createManifest)
        : ICiWorkflowEvidenceV2DispatchBoundArtifactPublisher
    {
        public byte[]? PublishedBytes { get; private set; }
        public int PublishCount { get; private set; }

        public Task<ArtifactManifest> PublishAsync(
            CiWorkflowEvidenceV2Delivery delivery,
            CiAiArtifactDeliveryIdentity identity,
            ReadOnlyMemory<byte> canonicalEvidenceBytes,
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            PublishedBytes = canonicalEvidenceBytes.ToArray();
            PublishCount++;
            return Task.FromResult(createManifest(delivery, identity, canonicalEvidenceBytes));
        }
    }

    private static void Assert(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    private static async Task ThrowsAsync<TException>(Func<Task> action) where TException : Exception
    {
        try { await action().ConfigureAwait(false); }
        catch (TException) { return; }
        throw new InvalidOperationException("Expected " + typeof(TException).Name + ".");
    }
}
