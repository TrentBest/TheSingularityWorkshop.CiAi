using System.Net;
using System.Text.Json;
using TheSingularityWorkshop.CiAi;

internal static class GitHubActionsWorkflowDispatchTransportTests
{
    public static async Task<int> RunAsync()
    {
        var passed = 0;

        await Check("dispatch uses trusted development workflow and passes exact candidate identity as inputs", async () =>
        {
            HttpMethod? capturedMethod = null;
            Uri? capturedUri = null;
            string? capturedAuthorization = null;
            string? capturedBody = null;
            var handler = new StubHandler(async (request, _) =>
            {
                capturedMethod = request.Method;
                capturedUri = request.RequestUri;
                capturedAuthorization = request.Headers.Authorization?.ToString();
                capturedBody = await request.Content!.ReadAsStringAsync();
                return new HttpResponseMessage(HttpStatusCode.NoContent);
            });
            using var client = new HttpClient(handler);
            var tokenProvider = new StubTokenProvider("short-lived-installation-token");
            var transport = new GitHubActionsWorkflowDispatchTransport(client, tokenProvider);
            var result = await transport.DispatchAsync(ValidRequest());

            Assert(result.Disposition == CiGitHubWorkflowDispatchDisposition.Queued &&
                result.OutcomeCode == "github.workflow-dispatch-queued", "204 response was not classified as queued");
            Assert(capturedMethod == HttpMethod.Post, "dispatch did not use POST");
            Assert(capturedUri?.AbsoluteUri ==
                "https://api.github.com/repos/TrentBest/raWWar/actions/workflows/ci.yml/dispatches",
                "dispatch endpoint did not bind the repository and workflow file");
            Assert(capturedAuthorization == "Bearer short-lived-installation-token",
                "repository installation token was not supplied as bearer authorization");
            var body = capturedBody ?? throw new InvalidOperationException("No dispatch payload was captured.");
            using var json = JsonDocument.Parse(body);
            var root = json.RootElement;
            Assert(root.GetProperty("ref").GetString() == "development",
                "workflow definition was not dispatched from development");
            var inputs = root.GetProperty("inputs");
            Assert(inputs.GetProperty("candidate_ref").GetString() ==
                "refs/heads/integration/autonomous-development-pipeline", "candidate ref was not preserved");
            Assert(inputs.GetProperty("candidate_sha").GetString() ==
                "cccccccccccccccccccccccccccccccccccccccc", "candidate SHA was not preserved");
            Assert(inputs.GetProperty("request_id").GetString() == "request-17", "request identity was not preserved");
            Assert(inputs.GetProperty("operation_id").GetString() == "operation-9", "operation identity was not preserved");
            Assert(inputs.GetProperty("idempotency_key").GetString() == "idempotency-9",
                "idempotency identity was not preserved");
            Assert(!body.Contains("short-lived-installation-token", StringComparison.Ordinal),
                "credential leaked into the request body");
            Assert(tokenProvider.LastRepository == "TrentBest/raWWar",
                "installation token was not scoped to the target repository");
        });

        await Check("workflow definition outside development is rejected before obtaining credentials", async () =>
        {
            var handler = new StubHandler((_, _) => throw new InvalidOperationException("HTTP must not be called"));
            using var client = new HttpClient(handler);
            var tokenProvider = new StubTokenProvider("token");
            var transport = new GitHubActionsWorkflowDispatchTransport(client, tokenProvider);
            await AssertThrows<ArgumentException>(() => transport.DispatchAsync(
                ValidRequest() with { WorkflowDefinitionRef = "refs/heads/feature/untrusted-workflow" }).AsTask());
            Assert(tokenProvider.CallCount == 0, "invalid workflow ref requested a credential");
        });

        await Check("protected candidate refs are rejected before dispatch", async () =>
        {
            var handler = new StubHandler((_, _) => throw new InvalidOperationException("HTTP must not be called"));
            using var client = new HttpClient(handler);
            var transport = new GitHubActionsWorkflowDispatchTransport(client, new StubTokenProvider("token"));
            await AssertThrows<ArgumentException>(() => transport.DispatchAsync(
                ValidRequest() with { CandidateRef = "refs/heads/development" }).AsTask());
        });

        await Check("short or malformed candidate SHA is rejected", async () =>
        {
            var handler = new StubHandler((_, _) => throw new InvalidOperationException("HTTP must not be called"));
            using var client = new HttpClient(handler);
            var transport = new GitHubActionsWorkflowDispatchTransport(client, new StubTokenProvider("token"));
            await AssertThrows<ArgumentException>(() => transport.DispatchAsync(
                ValidRequest() with { CandidateSha = "abc123" }).AsTask());
        });

        await Check("server error is outcome-unknown rather than safe to replay", async () =>
        {
            var handler = new StubHandler((_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.InternalServerError)));
            using var client = new HttpClient(handler);
            var transport = new GitHubActionsWorkflowDispatchTransport(client, new StubTokenProvider("token"));
            var result = await transport.DispatchAsync(ValidRequest());
            Assert(result.Disposition == CiGitHubWorkflowDispatchDisposition.OutcomeUnknown,
                "server error was incorrectly classified as a definite rejection");
        });

        await Check("transport failure is outcome-unknown rather than an automatic retry", async () =>
        {
            var handler = new StubHandler((_, _) => throw new HttpRequestException("connection lost after send"));
            using var client = new HttpClient(handler);
            var transport = new GitHubActionsWorkflowDispatchTransport(client, new StubTokenProvider("token"));
            var result = await transport.DispatchAsync(ValidRequest());
            Assert(result.Disposition == CiGitHubWorkflowDispatchDisposition.OutcomeUnknown,
                "ambiguous transport failure was incorrectly classified as retryable");
        });

        await Check("coordinator consumes one authorization immediately before dispatch and rejects replay", async () =>
        {
            var now = new DateTimeOffset(2026, 11, 29, 18, 0, 0, TimeSpan.Zero);
            var subject = new CiWorkflowDispatchAuthorizationSubject(
                "request-17",
                new string('a', 64),
                "TrentBest/raWWar",
                ".github/workflows/ci.yml",
                "refs/heads/development",
                new string('b', 40),
                "refs/heads/integration/autonomous-development-pipeline",
                new string('c', 40),
                12345,
                1,
                2,
                now.AddMinutes(-3),
                now.AddMinutes(10));
            var observation = new CiWorkflowDispatchHostObservation(
                subject.Repository, subject.WorkflowPath, subject.WorkflowDefinitionRef,
                subject.WorkflowDefinitionSha, subject.CandidateRef, subject.CandidateSha,
                subject.SourceRunId, subject.SourceRunAttempt, true, now.AddSeconds(-3));
            var authorization = new CiWorkflowDispatchAuthorization(
                CiWorkflowDispatchAuthorizationEvaluator.ExpectedAuthorizationSchema,
                "authorization-17", "trusted-human:trent", subject.RequestId, subject.RequestDigest,
                subject.Repository, subject.WorkflowPath, subject.WorkflowDefinitionRef,
                subject.WorkflowDefinitionSha, subject.CandidateRef, subject.CandidateSha,
                subject.SourceRunId, subject.SourceRunAttempt, 1,
                now.AddSeconds(-2), now.AddMinutes(5), observation.ComputeDigest());
            var ledgerPath = Path.Combine(Path.GetTempPath(), $"ciai-dispatch-{Guid.NewGuid():N}.jsonl");
            var ledger = new FileCiWorkflowDispatchAuthorizationReplayLedger(ledgerPath);
            var sendCount = 0;
            var handler = new StubHandler((_, _) =>
            {
                sendCount++;
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.NoContent));
            });
            using var client = new HttpClient(handler);
            var transport = new GitHubActionsWorkflowDispatchTransport(client, new StubTokenProvider("token"));
            var trustedAuthorities = new HashSet<string>(StringComparer.Ordinal) { "trusted-human:trent" };

            try
            {
                var first = await CiWorkflowDispatchCoordinator.AuthorizeAndDispatchAsync(
                    subject, authorization, observation, "trusted-human:trent", trustedAuthorities,
                    ledger, transport, now);
                var second = await CiWorkflowDispatchCoordinator.AuthorizeAndDispatchAsync(
                    subject, authorization, observation, "trusted-human:trent", trustedAuthorities,
                    ledger, transport, now);

                Assert(first.Disposition == CiWorkflowDispatchCoordinatorDisposition.DispatchQueued,
                    "first authorized dispatch was not queued");
                Assert(second.Disposition == CiWorkflowDispatchCoordinatorDisposition.AuthorizationDenied &&
                    second.OutcomeCode == "dispatch.authorization-replayed",
                    "replayed authorization was not denied");
                Assert(sendCount == 1, "replayed authorization caused a second GitHub request");
                Assert(ledger.ReadConsumedAuthorizationIds().Contains(authorization.AuthorizationId),
                    "authorization was not durably consumed");
            }
            finally
            {
                if (File.Exists(ledgerPath)) File.Delete(ledgerPath);
                if (File.Exists(ledgerPath + ".lock")) File.Delete(ledgerPath + ".lock");
            }
        });

        await Check("coordinator retains consumed authorization after ambiguous dispatch outcome", async () =>
        {
            var now = new DateTimeOffset(2026, 11, 29, 18, 0, 0, TimeSpan.Zero);
            var subject = new CiWorkflowDispatchAuthorizationSubject(
                "request-18", new string('a', 64), "TrentBest/raWWar",
                ".github/workflows/ci.yml", "refs/heads/development", new string('b', 40),
                "refs/heads/integration/autonomous-development-pipeline", new string('c', 40),
                12346, 1, 2, now.AddMinutes(-3), now.AddMinutes(10));
            var observation = new CiWorkflowDispatchHostObservation(
                subject.Repository, subject.WorkflowPath, subject.WorkflowDefinitionRef,
                subject.WorkflowDefinitionSha, subject.CandidateRef, subject.CandidateSha,
                subject.SourceRunId, subject.SourceRunAttempt, true, now.AddSeconds(-3));
            var authorization = new CiWorkflowDispatchAuthorization(
                CiWorkflowDispatchAuthorizationEvaluator.ExpectedAuthorizationSchema,
                "authorization-18", "trusted-human:trent", subject.RequestId, subject.RequestDigest,
                subject.Repository, subject.WorkflowPath, subject.WorkflowDefinitionRef,
                subject.WorkflowDefinitionSha, subject.CandidateRef, subject.CandidateSha,
                subject.SourceRunId, subject.SourceRunAttempt, 1,
                now.AddSeconds(-2), now.AddMinutes(5), observation.ComputeDigest());
            var ledgerPath = Path.Combine(Path.GetTempPath(), $"ciai-dispatch-{Guid.NewGuid():N}.jsonl");
            var ledger = new FileCiWorkflowDispatchAuthorizationReplayLedger(ledgerPath);
            var handler = new StubHandler((_, _) => throw new HttpRequestException("response lost"));
            using var client = new HttpClient(handler);
            var transport = new GitHubActionsWorkflowDispatchTransport(client, new StubTokenProvider("token"));
            try
            {
                var result = await CiWorkflowDispatchCoordinator.AuthorizeAndDispatchAsync(
                    subject, authorization, observation, "trusted-human:trent",
                    new HashSet<string>(StringComparer.Ordinal) { "trusted-human:trent" },
                    ledger, transport, now);
                Assert(result.Disposition == CiWorkflowDispatchCoordinatorDisposition.DispatchOutcomeUnknown,
                    "ambiguous dispatch was not surfaced as unknown");
                Assert(ledger.ReadConsumedAuthorizationIds().Contains(authorization.AuthorizationId),
                    "ambiguous dispatch authorization was incorrectly released for replay");
            }
            finally
            {
                if (File.Exists(ledgerPath)) File.Delete(ledgerPath);
                if (File.Exists(ledgerPath + ".lock")) File.Delete(ledgerPath + ".lock");
            }
        });

        return passed;

        async Task Check(string name, Func<Task> action)
        {
            await action();
            passed++;
            Console.WriteLine($"PASS GitHub Actions workflow dispatch {passed}: {name}");
        }
    }

    private static CiGitHubWorkflowDispatchRequest ValidRequest() => new(
        "TrentBest/raWWar",
        ".github/workflows/ci.yml",
        "refs/heads/development",
        "refs/heads/integration/autonomous-development-pipeline",
        "cccccccccccccccccccccccccccccccccccccccc",
        "request-17",
        "operation-9",
        "idempotency-9");

    private static void Assert(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    private static async Task AssertThrows<TException>(Func<Task> action) where TException : Exception
    {
        try
        {
            await action();
        }
        catch (TException)
        {
            return;
        }
        throw new InvalidOperationException($"Expected {typeof(TException).Name}.");
    }

    private sealed class StubTokenProvider(string token) : ICiAiGitHubInstallationTokenProvider
    {
        public int CallCount { get; private set; }
        public string? LastRepository { get; private set; }

        public ValueTask<string> GetInstallationTokenAsync(
            string targetRepository, CancellationToken cancellationToken = default)
        {
            CallCount++;
            LastRepository = targetRepository;
            return ValueTask.FromResult(token);
        }
    }

    private sealed class StubHandler(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> send)
        : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request, CancellationToken cancellationToken) => send(request, cancellationToken);
    }
}
