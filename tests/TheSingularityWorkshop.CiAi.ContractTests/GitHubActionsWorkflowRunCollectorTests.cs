using System.Net;
using System.Text;
using TheSingularityWorkshop.CiAi;

internal static class GitHubActionsWorkflowRunCollectorTests
{
    private const string Sha = "abcdef0123456789abcdef0123456789abcdef01";

    public static async Task RunAsync()
    {
        var mutablePullRequestNumbers = new List<int> { 35 };
        var mutablePullRequestIdentities = new List<CiProviderPullRequestObservation>
        {
            new(35, "feature/fix", "1111111111111111111111111111111111111111",
                "development", "2222222222222222222222222222222222222222")
        };
        var snapshot = new CiRunSnapshot(
            "TrentBest/SimpleDemos", 42, "CI", Sha,
            CiRunStatus.Completed, CiRunConclusion.Success,
            new Uri("https://github.com/TrentBest/SimpleDemos/actions/runs/42"),
            DateTimeOffset.Parse("2026-10-24T04:00:00Z"));
        var observation = new CiWorkflowRunObservation(
            snapshot, 1, ".github/workflows/ci.yml", "pull_request", mutablePullRequestNumbers)
        {
            PullRequestIdentities = mutablePullRequestIdentities
        };
        var mutableRuns = new List<CiWorkflowRunObservation> { observation };
        var immutableCollection = new CiWorkflowRunCollection(
            "TrentBest/SimpleDemos", Sha, mutableRuns, 1, 1, false);
        mutablePullRequestNumbers.Clear();
        mutablePullRequestIdentities.Clear();
        mutableRuns.Clear();
        Assert(immutableCollection.Runs.Count == 1 &&
            immutableCollection.Runs[0].PullRequestNumbers.SequenceEqual(new[] { 35 }) &&
            immutableCollection.Runs[0].PullRequestIdentities.Count == 1 &&
            immutableCollection.Runs[0].PullRequestIdentitiesComplete,
            "run observations and collections must snapshot caller-owned lists");

        var page = """
        {
          "total_count": 1,
          "workflow_runs": [{
            "id": 42, "name": "Pack and publish", "path": ".github/workflows/package.yml@refs/heads/development",
            "head_sha": "abcdef0123456789abcdef0123456789abcdef01",
            "status": "completed", "conclusion": "failure", "run_attempt": 2,
            "event": "push", "head_branch": "development", "html_url": "https://github.com/TrentBest/SimpleDemos/actions/runs/42",
            "updated_at": "2026-10-24T04:00:00Z",
            "repository": { "full_name": "TrentBest/SimpleDemos" },
            "pull_requests": [{
              "number": 35,
              "head": { "ref": "feature/pull-request", "sha": "1111111111111111111111111111111111111111" },
              "base": { "ref": "development", "sha": "2222222222222222222222222222222222222222" }
            }]
          }]
        }
        """;

        var apiPathWithoutWorkflowRef = page
            .Replace(".yml@refs/heads/development", ".yml", StringComparison.Ordinal)
            .Replace("\"event\": \"push\"", "\"event\": \"push\"", StringComparison.Ordinal);
        using (var client = new HttpClient(new StubHandler((_, _) => Task.FromResult(JsonResponse(apiPathWithoutWorkflowRef)))))
        {
            var collection = await new GitHubActionsWorkflowRunCollector(client)
                .GetRunsForCommitAsync("TrentBest/SimpleDemos", Sha);
            Assert(collection.Runs[0].EventRef == "refs/heads/development",
                "event ref was not derived from provider head_branch when REST omitted the path suffix");
            Assert(collection.Runs[0].WorkflowRef is null,
                "event head_branch was incorrectly substituted for the workflow-definition ref");
        }

        var dispatchPage = page
            .Replace("\"event\": \"push\"", "\"event\": \"workflow_dispatch\"", StringComparison.Ordinal)
            .Replace("\"head_branch\": \"development\"", "\"head_branch\": \"feature/isolated-candidate\"", StringComparison.Ordinal);
        using (var client = new HttpClient(new StubHandler((_, _) => Task.FromResult(JsonResponse(dispatchPage)))))
        {
            var collection = await new GitHubActionsWorkflowRunCollector(client)
                .GetRunsForCommitAsync("TrentBest/SimpleDemos", Sha);
            Assert(collection.Runs[0].WorkflowRef == "refs/heads/development",
                "workflow-definition ref was not retained from the workflow path suffix");
            Assert(collection.Runs[0].EventRef == "refs/heads/feature/isolated-candidate",
                "workflow_dispatch event ref was not independently derived from provider head_branch");
        }

        var pullRequestEventPage = page.Replace("\"event\": \"push\"", "\"event\": \"pull_request\"", StringComparison.Ordinal);
        using (var client = new HttpClient(new StubHandler((_, _) => Task.FromResult(JsonResponse(pullRequestEventPage)))))
        {
            var collection = await new GitHubActionsWorkflowRunCollector(client)
                .GetRunsForCommitAsync("TrentBest/SimpleDemos", Sha);
            Assert(collection.Runs[0].PullRequestIdentitiesComplete &&
                collection.Runs[0].PullRequestIdentities.Count == 1,
                "complete PR event did not retain its provider head/base identities");
        }

        var incompletePullRequestPage = pullRequestEventPage
            .Replace("\"head\": { \"ref\": \"feature/pull-request\", \"sha\": \"1111111111111111111111111111111111111111\" },",
                string.Empty, StringComparison.Ordinal)
            .Replace("\"base\": { \"ref\": \"development\", \"sha\": \"2222222222222222222222222222222222222222\" }",
                string.Empty, StringComparison.Ordinal);
        incompletePullRequestPage = incompletePullRequestPage.Replace(
            "\"number\": 35,", "\"number\": 35", StringComparison.Ordinal);
        using (var client = new HttpClient(new StubHandler((_, _) => Task.FromResult(JsonResponse(incompletePullRequestPage)))))
        {
            var collection = await new GitHubActionsWorkflowRunCollector(client)
                .GetRunsForCommitAsync("TrentBest/SimpleDemos", Sha);
            Assert(!collection.Runs[0].PullRequestIdentitiesComplete &&
                collection.Runs[0].PullRequestIdentities.Count == 0,
                "incomplete PR provider metadata was incorrectly marked complete");
        }

        var invalidProviderBranch = apiPathWithoutWorkflowRef.Replace(
            "\"head_branch\": \"development\"", "\"head_branch\": \"bad..branch\"", StringComparison.Ordinal);
        using (var client = new HttpClient(new StubHandler((_, _) => Task.FromResult(JsonResponse(invalidProviderBranch)))))
        {
            await ThrowsAsync<InvalidDataException>(() => new GitHubActionsWorkflowRunCollector(client)
                .GetRunsForCommitAsync("TrentBest/SimpleDemos", Sha));
        }

        using (var client = new HttpClient(new StubHandler((request, _) =>
        {
            Assert(request.Method == HttpMethod.Get, "collector must be read-only");
            Assert(request.RequestUri!.AbsolutePath == "/repos/TrentBest/SimpleDemos/actions/runs",
                "unexpected collection endpoint");
            Assert(request.RequestUri.Query.Contains("head_sha=" + Sha, StringComparison.Ordinal),
                "query must be pinned to the requested SHA");
            Assert(request.RequestUri.Query.Contains("per_page=100", StringComparison.Ordinal),
                "page size must be explicit");
            return Task.FromResult(JsonResponse(page));
        })))
        {
            var collection = await new GitHubActionsWorkflowRunCollector(client)
                .GetRunsForCommitAsync("TrentBest/SimpleDemos", Sha);
            Assert(collection.Runs.Count == 1 && collection.TotalCount == 1, "matching run was not collected");
            Assert(!collection.IsTruncated && collection.PagesRead == 1, "single page was marked incomplete");
            Assert(collection.Runs[0].Run.RunId == 42 && collection.Runs[0].RunAttempt == 2,
                "run ID or attempt was not retained");
            Assert(collection.Runs[0].WorkflowPath == ".github/workflows/package.yml",
                "workflow path was not retained");
            Assert(collection.Runs[0].PullRequestNumbers.SequenceEqual(new[] { 35 }),
                "PR correlation was not retained");
            Assert(collection.Runs[0].PullRequestIdentities.Single().HeadSha ==
                "1111111111111111111111111111111111111111" &&
                collection.Runs[0].PullRequestIdentities.Single().BaseRef == "development" &&
                collection.Runs[0].PullRequestIdentitiesComplete,
                "provider-observed PR head/base identities were not retained independently");
            Assert(collection.Runs[0].Run.Conclusion == CiRunConclusion.Failure,
                "failed conclusion was not preserved");
            Assert(collection.Runs[0].WorkflowRef == "refs/heads/development",
                "provider-observed workflow-definition ref was not preserved independently");
        }

        using (var client = new HttpClient(new StubHandler((_, _) =>
            Task.FromResult(JsonResponse(page.Replace("\"id\": 42", "\"id\": \"42\"", StringComparison.Ordinal))))))
        {
            await ThrowsAsync<InvalidDataException>(() => new GitHubActionsWorkflowRunCollector(client)
                .GetRunsForCommitAsync("TrentBest/SimpleDemos", Sha));
        }

        using (var client = new HttpClient(new StubHandler((_, _) =>
            Task.FromResult(JsonResponse(page.Replace("\"run_attempt\": 2", "\"run_attempt\": \"2\"", StringComparison.Ordinal))))))
        {
            await ThrowsAsync<InvalidDataException>(() => new GitHubActionsWorkflowRunCollector(client)
                .GetRunsForCommitAsync("TrentBest/SimpleDemos", Sha));
        }

        using (var client = new HttpClient(new StubHandler((request, _) =>
        {
            var wrongRepo = page.Replace("\"full_name\": \"TrentBest/SimpleDemos\"", "\"full_name\": \"Other/Repo\"");
            return Task.FromResult(JsonResponse(wrongRepo));
        })))
        {
            await ThrowsAsync<InvalidDataException>(() => new GitHubActionsWorkflowRunCollector(client)
                .GetRunsForCommitAsync("TrentBest/SimpleDemos", Sha));
        }

        using (var client = new HttpClient(new StubHandler((request, _) =>
        {
            var wrongSha = page.Replace(Sha, "123456789abcdef0123456789abcdef012345678");
            return Task.FromResult(JsonResponse(wrongSha));
        })))
        {
            await ThrowsAsync<InvalidDataException>(() => new GitHubActionsWorkflowRunCollector(client)
                .GetRunsForCommitAsync("TrentBest/SimpleDemos", Sha));
        }

        using (var client = new HttpClient(new StubHandler((request, _) =>
            Task.FromResult(JsonResponse(page.Replace("\"run_attempt\": 2", "\"run_attempt\": 0"))))))
        {
            await ThrowsAsync<InvalidDataException>(() => new GitHubActionsWorkflowRunCollector(client)
                .GetRunsForCommitAsync("TrentBest/SimpleDemos", Sha));
        }

        var pagesRequested = new List<int>();
        using (var client = new HttpClient(new StubHandler((request, _) =>
        {
            var query = request.RequestUri!.Query;
            var pageNumber = query.Contains("page=2", StringComparison.Ordinal) ? 2 : 1;
            pagesRequested.Add(pageNumber);
            var fullPage = JsonResponse(page.Replace("\"total_count\": 1", "\"total_count\": 2")
                .Replace("\"id\": 42", pageNumber == 1 ? "\"id\": 42" : "\"id\": 43"));
            return Task.FromResult(fullPage);
        })))
        {
            var collection = await new GitHubActionsWorkflowRunCollector(client)
                .GetRunsForCommitAsync("TrentBest/SimpleDemos", Sha, maxPages: 1, perPage: 1);
            Assert(collection.IsTruncated && collection.PagesRead == 1,
                "page cap did not clearly report incomplete collection");
        }

        await ThrowsAsync<ArgumentOutOfRangeException>(() => new GitHubActionsWorkflowRunCollector(new HttpClient())
            .GetRunsForCommitAsync("TrentBest/SimpleDemos", Sha, maxPages: 11));
        await ThrowsAsync<ArgumentException>(() => new GitHubActionsWorkflowRunCollector(new HttpClient())
            .GetRunsForCommitAsync("TrentBest/SimpleDemos", "short"));

        using (var client = new HttpClient(new StubHandler((_, _) =>
        {
            var pending = page.Replace("\"status\": \"completed\", \"conclusion\": \"failure\"",
                "\"status\": \"pending\", \"conclusion\": null");
            return Task.FromResult(JsonResponse(pending));
        })))
        {
            var collection = await new GitHubActionsWorkflowRunCollector(client)
                .GetRunsForCommitAsync("TrentBest/SimpleDemos", Sha);
            Assert(collection.Runs[0].Run.Status == CiRunStatus.Pending,
                "pending provider status was not represented as nonterminal");
            Assert(collection.Runs[0].ProviderStatus == "pending",
                "raw pending provider status was not preserved");
            Assert(collection.Runs[0].Run.Conclusion == CiRunConclusion.None,
                "pending run must not be assigned a final conclusion");
        }

        using (var client = new HttpClient(new StubHandler((_, _) =>
        {
            var unknown = page.Replace("\"status\": \"completed\", \"conclusion\": \"failure\"",
                "\"status\": \"future_provider_state\", \"conclusion\": null");
            return Task.FromResult(JsonResponse(unknown));
        })))
        {
            var collection = await new GitHubActionsWorkflowRunCollector(client)
                .GetRunsForCommitAsync("TrentBest/SimpleDemos", Sha);
            Assert(collection.Runs[0].Run.Status == CiRunStatus.Unknown,
                "unknown provider status should remain explicit instead of crashing discovery");
            Assert(collection.Runs[0].ProviderStatus == "future_provider_state",
                "raw unknown provider status was not preserved for diagnosis");
        }

        var terminalConclusions = new[]
        {
            ("cancelled", CiRunConclusion.Cancelled),
            ("skipped", CiRunConclusion.Skipped),
            ("stale", CiRunConclusion.Stale),
            ("timed_out", CiRunConclusion.TimedOut),
            ("action_required", CiRunConclusion.ActionRequired),
            ("neutral", CiRunConclusion.Neutral)
        };
        foreach (var (providerConclusion, expectedConclusion) in terminalConclusions)
        {
            using var client = new HttpClient(new StubHandler((_, _) =>
                Task.FromResult(JsonResponse(page.Replace("\"conclusion\": \"failure\"",
                    "\"conclusion\": \"" + providerConclusion + "\"", StringComparison.Ordinal)))));
            var result = await new GitHubActionsWorkflowRunCollector(client)
                .GetRunsForCommitAsync("TrentBest/SimpleDemos", Sha);
            Assert(result.Runs[0].Run.Status == CiRunStatus.Completed &&
                result.Runs[0].Run.Conclusion == expectedConclusion &&
                !result.Runs[0].Run.IsSuccessful,
                $"terminal provider conclusion '{providerConclusion}' was not preserved as non-success");
        }

        foreach (var (providerStatus, expectedStatus) in new[]
        {
            ("queued", CiRunStatus.Queued),
            ("in_progress", CiRunStatus.InProgress),
            ("pending", CiRunStatus.Pending)
        })
        {
            using var client = new HttpClient(new StubHandler((_, _) =>
                Task.FromResult(JsonResponse(page.Replace(
                    "\"status\": \"completed\", \"conclusion\": \"failure\"",
                    "\"status\": \"" + providerStatus + "\", \"conclusion\": null", StringComparison.Ordinal)))));
            var result = await new GitHubActionsWorkflowRunCollector(client)
                .GetRunsForCommitAsync("TrentBest/SimpleDemos", Sha);
            Assert(result.Runs[0].Run.Status == expectedStatus &&
                result.Runs[0].Run.Conclusion == CiRunConclusion.None &&
                !result.Runs[0].Run.IsSuccessful,
                $"nonterminal provider status '{providerStatus}' was not failed closed");
        }

        using (var client = new HttpClient(new StubHandler((_, _) =>
            Task.FromResult(JsonResponse(page.Replace(
                ".yml@refs/heads/development", ".yml@not-a-ref", StringComparison.Ordinal))))))
        {
            await ThrowsAsync<InvalidDataException>(() => new GitHubActionsWorkflowRunCollector(client)
                .GetRunsForCommitAsync("TrentBest/SimpleDemos", Sha));
        }

        using (var client = new HttpClient(new StubHandler((_, _) =>
            Task.FromResult(JsonResponse(page.Replace(
                "https://github.com/TrentBest/SimpleDemos/actions/runs/42",
                "https://evil.example/TrentBest/SimpleDemos/actions/runs/42", StringComparison.Ordinal))))))
        {
            await ThrowsAsync<ArgumentException>(() => new GitHubActionsWorkflowRunCollector(client)
                .GetRunsForCommitAsync("TrentBest/SimpleDemos", Sha));
        }

        using (var client = new HttpClient(new StubHandler((_, _) =>
            Task.FromResult(JsonResponse(page.Replace(
                "\"updated_at\": \"2026-10-24T04:00:00Z\"",
                "\"updated_at\": \"not-a-timestamp\"", StringComparison.Ordinal))))))
        {
            await ThrowsAsync<InvalidDataException>(() => new GitHubActionsWorkflowRunCollector(client)
                .GetRunsForCommitAsync("TrentBest/SimpleDemos", Sha));
        }

        using (var client = new HttpClient(new StubHandler((_, _) =>
            Task.FromResult(JsonResponse(page.Replace(
                "\"conclusion\": \"failure\"", "\"conclusion\": null", StringComparison.Ordinal))))))
        {
            await ThrowsAsync<InvalidDataException>(() => new GitHubActionsWorkflowRunCollector(client)
                .GetRunsForCommitAsync("TrentBest/SimpleDemos", Sha));
        }

        using (var client = new HttpClient(new StubHandler((_, _) =>
            Task.FromResult(JsonResponse("{\"total_count\":0,\"workflow_runs\":[]}")))))
        {
            var empty = await new GitHubActionsWorkflowRunCollector(client)
                .GetRunsForCommitAsync("TrentBest/SimpleDemos", Sha);
            Assert(empty.Runs.Count == 0 && empty.TotalCount == 0 && !empty.IsTruncated,
                "zero-run discovery was not represented as a complete empty collection");
        }

        Console.WriteLine("PASS: expanded GitHub Actions workflow collector checks.");
    }

    private static HttpResponseMessage JsonResponse(string json) => new(HttpStatusCode.OK)
    {
        Content = new StringContent(json, Encoding.UTF8, "application/json")
    };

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

    private sealed class StubHandler(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> handler) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            => handler(request, cancellationToken);
    }
}
