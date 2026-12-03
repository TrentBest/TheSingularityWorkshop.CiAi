using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using TheSingularityWorkshop.CiAi;

internal static class HttpCiAiArtifactPublisherTests
{
    private static readonly DateTimeOffset ObservedAt = DateTimeOffset.Parse("2026-11-27T20:00:00Z");
    private const string Recipient = "fsm-execution-host";
    private const string RequestId = "evidence-request-42-1";

    private sealed class FixedCredentials : ICiAiArtifactUploadCredentialProvider
    {
        public ValueTask<string> GetBearerTokenAsync(CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return ValueTask.FromResult("test-upload-token");
        }
    }

    private sealed class UploadHandler : HttpMessageHandler
    {
        public HttpRequestMessage? Request { get; private set; }
        public byte[]? UploadedBytes { get; private set; }
        public bool CorruptDigest { get; init; }
        public HttpStatusCode StatusCode { get; init; } = HttpStatusCode.Created;
        public DateTimeOffset CreatedAt { get; init; } = ObservedAt.AddSeconds(-30);
        public DateTimeOffset ExpiresAt { get; init; } = ObservedAt.AddHours(24);

        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Request = request;
            UploadedBytes = await request.Content!.ReadAsByteArrayAsync(cancellationToken);
            var digest = Convert.ToHexString(SHA256.HashData(UploadedBytes)).ToLowerInvariant();
            var responseDigest = CorruptDigest ? new string('f', 64) : digest;
            var artifactId = new string('e', 64);
            var requestId = request.RequestUri!.AbsolutePath.Split('/').Last();
            var retrievalUri = "https://artifacts.example.test" +
                HttpCiAiArtifactPublisher.EndpointPath + "/" + requestId + "/" + artifactId;
            var receipt = JsonSerializer.Serialize(new
            {
                requestId,
                artifactId,
                artifactVersion = HttpCiAiArtifactPublisher.ArtifactVersion,
                digestAlgorithm = "SHA-256",
                digest = responseDigest,
                mediaType = HttpCiAiArtifactPublisher.MediaType,
                sizeBytes = UploadedBytes.Length,
                retrievalUri,
                createdAt = CreatedAt,
                expiresAt = ExpiresAt
            });
            return new HttpResponseMessage(StatusCode)
            {
                Content = new StringContent(receipt, Encoding.UTF8, "application/json")
            };
        }
    }

    public static async Task<int> RunAsync()
    {
        var observedPacket = CreatePacket();
        var packet = CiWorkflowEvidencePacketV2.FromPacket(observedPacket,
            new[] { new CiWorkflowRequiredCheckBinding("build", "build") });
        var delivery = new CiWorkflowEvidenceV2Delivery("evidence-delivery-42-1", packet);
        var identity = new CiAiArtifactDeliveryIdentity(
            RequestId, "evidence-operation-42-1", "evidence-idempotency-42-1");
        var bytes = Encoding.UTF8.GetBytes(delivery.Payload);
        var handler = new UploadHandler();
        using var http = new HttpClient(handler);
        var publisher = new HttpCiAiArtifactPublisher(
            http, new Uri("https://artifacts.example.test/"), new FixedCredentials(),
            Recipient, "ci-evidence");

        var manifest = await publisher.PublishAsync(delivery, identity, bytes);
        var uploadedBytes = handler.UploadedBytes ??
            throw new InvalidOperationException("HTTP publisher did not send an artifact body.");
        var sentRequest = handler.Request ??
            throw new InvalidOperationException("HTTP publisher did not send an HTTP request.");
        Assert(uploadedBytes.SequenceEqual(bytes),
            "HTTP publisher did not upload the exact canonical packet bytes");
        Assert(sentRequest.Method == HttpMethod.Post &&
            sentRequest.RequestUri!.AbsolutePath ==
                HttpCiAiArtifactPublisher.EndpointPath + "/" + RequestId,
            "HTTP publisher used an unexpected upload route");
        Assert(sentRequest.Headers.Authorization?.Scheme == "Bearer" &&
            sentRequest.Headers.Authorization.Parameter == "test-upload-token",
            "HTTP publisher did not use the host-supplied bearer credential");
        Assert(manifest.RequestId == identity.RequestId &&
            manifest.OperationId == identity.OperationId &&
            manifest.IdempotencyKey == identity.DeriveIdempotencyKey(
                CiWorkflowEvidenceV2ExecutionNoticeEnqueuer.GetCapabilityScope(delivery)),
            "HTTP publisher changed the exact dispatch identity");
        Assert(manifest.CapabilityId == CiWorkflowEvidenceV2ExecutionNoticeEnqueuer.CapabilityId &&
            manifest.CapabilityVersion == CiWorkflowEvidenceV2ExecutionNoticeEnqueuer.CapabilityVersion &&
            manifest.SourceSha == packet.CandidateSha &&
            manifest.ProviderRunId == packet.RunId &&
            manifest.ImplementationRevision == packet.WorkflowEvidence.Provenance.WorkflowSha,
            "HTTP publisher lost the canonical evidence provenance");
        Assert(manifest.Digest == delivery.PayloadSha256 &&
            manifest.SizeBytes == bytes.Length &&
            manifest.RetrievalUri.AbsolutePath.EndsWith("/" + manifest.ArtifactId, StringComparison.Ordinal),
            "HTTP publisher manifest does not bind the exact uploaded bytes");

        await AssertThrowsAsync<InvalidDataException>(() =>
            publisher.PublishAsync(delivery, identity, bytes.AsMemory(0, bytes.Length - 1)));

        var wrongOriginHandler = new UploadHandler();
        using var wrongOriginHttp = new HttpClient(wrongOriginHandler);
        var wrongOriginPublisher = new HttpCiAiArtifactPublisher(
            wrongOriginHttp, new Uri("https://other.example.test/"), new FixedCredentials(),
            Recipient, "ci-evidence");
        await AssertThrowsAsync<InvalidDataException>(() =>
            wrongOriginPublisher.PublishAsync(delivery, identity, bytes));

        var badHandler = new UploadHandler { CorruptDigest = true };
        using var badHttp = new HttpClient(badHandler);
        var badPublisher = new HttpCiAiArtifactPublisher(
            badHttp, new Uri("https://artifacts.example.test/"), new FixedCredentials(),
            Recipient, "ci-evidence");
        await AssertThrowsAsync<InvalidDataException>(() => badPublisher.PublishAsync(delivery, identity, bytes));

        var redirectHandler = new UploadHandler { StatusCode = HttpStatusCode.TemporaryRedirect };
        using var redirectHttp = new HttpClient(redirectHandler);
        var redirectPublisher = new HttpCiAiArtifactPublisher(
            redirectHttp, new Uri("https://artifacts.example.test/"), new FixedCredentials(),
            Recipient, "ci-evidence");
        await AssertThrowsAsync<InvalidDataException>(() => redirectPublisher.PublishAsync(delivery, identity, bytes));

        var report = CiTestResultReportTests.CreateSampleReport();
        var reportIdentity = new CiAiArtifactDeliveryIdentity(
            "report-request-42-1", "report-operation-42-1", "report-idempotency-42-1");
        var reportBytes = report.ToCanonicalUtf8Bytes();
        var reportHandler = new UploadHandler
        {
            CreatedAt = report.ObservedAt.AddSeconds(-30),
            ExpiresAt = report.ObservedAt.AddHours(24)
        };
        using var reportHttp = new HttpClient(reportHandler);
        var reportPublisher = new HttpCiAiArtifactPublisher(
            reportHttp, new Uri("https://artifacts.example.test/"), new FixedCredentials(),
            "foundry-host", "ci-diagnostics");
        var reportManifest = await reportPublisher.PublishAsync(report, reportIdentity, reportBytes);
        Assert(reportHandler.UploadedBytes is not null &&
            reportHandler.UploadedBytes.SequenceEqual(reportBytes),
            "HTTP publisher did not upload exact canonical test-results bytes");
        Assert(reportManifest.RequestId == reportIdentity.RequestId &&
            reportManifest.OperationId == reportIdentity.OperationId &&
            reportManifest.IdempotencyKey == reportIdentity.DeriveIdempotencyKey(CiTestResultExecutionNoticeEnqueuer.CapabilityId),
            "test-results publisher changed the dispatch identity or capability-scoped idempotency key");
        Assert(reportManifest.CapabilityId == CiTestResultExecutionNoticeEnqueuer.CapabilityId &&
            reportManifest.CapabilityVersion == CiTestResultExecutionNoticeEnqueuer.CapabilityVersion &&
            reportManifest.SourceSha == report.CandidateSha &&
            reportManifest.ProviderRunId == report.RunId &&
            reportManifest.ImplementationRevision == report.WorkflowDefinitionSha,
            "test-results publisher lost candidate, run, or workflow provenance");
        Assert(reportManifest.Digest == report.ReportSha256 &&
            reportManifest.SizeBytes == reportBytes.Length &&
            reportManifest.ArtifactId != reportManifest.Digest,
            "test-results publisher did not separate request-bound object ID from payload digest");

        Console.WriteLine("PASS: 14 HTTP CiAi artifact publisher checks.");
        return 14;
    }

    private static CiWorkflowEvidencePacket CreatePacket()
    {
        const long runId = 42;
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
            bytes, "TrentBest/SimpleDemos", runId, 1,
            Convert.ToHexString(SHA256.HashData(bytes)));
        var job = new CiWorkflowJobObservation(100, runId, 1, "build", "completed", "success",
            new Uri($"https://github.com/TrentBest/SimpleDemos/actions/runs/{runId}/job/100"),
            Array.AsReadOnly(new[]
            {
                new CiWorkflowStepObservation(1, "Build and test", "completed", "success", ObservedAt.ToString("O"))
            }))
        {
            StartedAt = ObservedAt.AddMinutes(-2),
            CompletedAt = ObservedAt.AddMinutes(-1)
        };
        var observed = new CiWorkflowRunEvidenceObservation(
            "TrentBest/SimpleDemos", ".github/workflows/ci.yml", runId, 1,
            "refs/heads/development", eventSha, "push", "CI",
            CiRunStatus.Completed, CiRunConclusion.Success,
            new Uri($"https://github.com/TrentBest/SimpleDemos/actions/runs/{runId}"),
            ObservedAt,
            Array.AsReadOnly(new[] { job }), true, true);
        return CiWorkflowEvidencePacket.FromValidatedProvenance(
            observed, provenance, workflowDefinitionTrusted: true);
    }

    private static void Assert(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    private static async Task AssertThrowsAsync<TException>(Func<Task> action) where TException : Exception
    {
        try { await action().ConfigureAwait(false); }
        catch (TException) { return; }
        throw new InvalidOperationException("Expected " + typeof(TException).Name + ".");
    }
}
