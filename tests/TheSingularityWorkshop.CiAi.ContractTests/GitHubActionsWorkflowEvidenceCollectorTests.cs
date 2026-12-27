using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using TheSingularityWorkshop.CiAi;

internal static class GitHubActionsWorkflowEvidenceCollectorTests
{
    private const string CheckoutSha = "abcdef0123456789abcdef0123456789abcdef01";
    private const string LogText = """
        Syncing repository: TrentBest/SimpleDemos
        [command]/usr/bin/git log -1 --format=%H
        abcdef0123456789abcdef0123456789abcdef01
        """;

    public static async Task RunAsync()
    {
        var logRequests = 0;
        using (var client = new HttpClient(new StubHandler((request, _) =>
        {
            var host = request.RequestUri?.Host
                ?? throw new InvalidOperationException("Evidence request URI is missing.");
            if (host == "raw.githubusercontent.com")
                return Task.FromResult(Response(HttpStatusCode.OK, "name: contract\n"));
            if (host == "api.github.com")
            {
                logRequests++;
                return Task.FromResult(logRequests == 1
                    ? ServiceUnavailable()
                    : Response(HttpStatusCode.OK, LogText));
            }

            throw new InvalidOperationException("Unexpected evidence host.");
        })))
        {
            var (run, job) = CreateObservation();
            var evidence = await new GitHubActionsWorkflowEvidenceCollector(client).CollectAsync(
                "TrentBest/SimpleDemos", run, job, "TrentBest/SimpleDemos", "TrentBest/SimpleDemos");
            Assert(logRequests == 2, "A transient 503 was not retried exactly once.");
            Assert(evidence.TestedCheckoutSha == CheckoutSha,
                "Retry changed or lost the checkout SHA recovered from the provider log.");
            Assert(evidence.WorkflowDefinitionSha256 == Digest("name: contract\n") &&
                evidence.EvidenceSha256 == Digest(LogText),
                "Retry changed the exact workflow or log evidence bytes.");
        }

        var exhaustedLogRequests = 0;
        using (var client = new HttpClient(new StubHandler((request, _) =>
        {
            if (request.RequestUri!.Host == "raw.githubusercontent.com")
                return Task.FromResult(Response(HttpStatusCode.OK, "name: contract\n"));
            exhaustedLogRequests++;
            return Task.FromResult(ServiceUnavailable());
        })))
        {
            var (run, job) = CreateObservation();
            await ThrowsAsync<HttpRequestException>(() => new GitHubActionsWorkflowEvidenceCollector(client).CollectAsync(
                "TrentBest/SimpleDemos", run, job, "TrentBest/SimpleDemos", "TrentBest/SimpleDemos"));
            Assert(exhaustedLogRequests == 3,
                "Transient failures must stop after the configured maximum request attempts.");
        }

        var permanentFailureRequests = 0;
        using (var client = new HttpClient(new StubHandler((request, _) =>
        {
            permanentFailureRequests++;
            return Task.FromResult(Response(HttpStatusCode.NotFound, "not found"));
        })))
        {
            var (run, job) = CreateObservation();
            await ThrowsAsync<HttpRequestException>(() => new GitHubActionsWorkflowEvidenceCollector(client).CollectAsync(
                "TrentBest/SimpleDemos", run, job, "TrentBest/SimpleDemos", "TrentBest/SimpleDemos"));
            Assert(permanentFailureRequests == 1,
                "A permanent 404 must fail immediately rather than being retried.");
        }

        Console.WriteLine("PASS: 3 GitHub Actions workflow evidence collector retry checks.");
    }

    private static (CiWorkflowRunObservation Run, CiWorkflowJobObservation Job) CreateObservation()
    {
        var now = DateTimeOffset.Parse("2026-12-26T00:00:00Z");
        var snapshot = new CiRunSnapshot(
            "TrentBest/SimpleDemos", 42, "Contract verification", CheckoutSha,
            CiRunStatus.Completed, CiRunConclusion.Success,
            new Uri("https://github.com/TrentBest/SimpleDemos/actions/runs/42"), now);
        var run = new CiWorkflowRunObservation(
            snapshot, 2, ".github/workflows/ci.yml", "push", Array.Empty<int>());
        var job = new CiWorkflowJobObservation(
            1201, 42, 2, "build-and-test", "completed", "success",
            new Uri("https://github.com/TrentBest/SimpleDemos/actions/runs/42/job/1201"),
            Array.Empty<CiWorkflowStepObservation>());
        return (run, job);
    }

    private static HttpResponseMessage ServiceUnavailable()
    {
        var response = Response(HttpStatusCode.ServiceUnavailable, "transient");
        response.Headers.RetryAfter = new RetryConditionHeaderValue(TimeSpan.FromMilliseconds(1));
        return response;
    }

    private static HttpResponseMessage Response(HttpStatusCode status, string content)
        => new(status) { Content = new StringContent(content, Encoding.UTF8) };

    private static string Digest(string value)
        => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value))).ToLowerInvariant();

    private static void Assert(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    private static async Task ThrowsAsync<TException>(Func<Task> action) where TException : Exception
    {
        try { await action(); }
        catch (TException) { return; }
        throw new InvalidOperationException($"Expected {typeof(TException).Name}.");
    }

    private sealed class StubHandler(
        Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> handler) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
            => handler(request, cancellationToken);
    }
}
