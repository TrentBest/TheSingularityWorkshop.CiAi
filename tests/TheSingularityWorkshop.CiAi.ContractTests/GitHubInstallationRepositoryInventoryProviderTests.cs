using System.Net;
using System.Reflection;
using System.Text;
using System.Text.Json;
using TheSingularityWorkshop.CiAi;

internal static class GitHubInstallationRepositoryInventoryProviderTests
{
    public static async Task RunAsync()
    {
        var repositories = Enumerable.Range(0, 100).Select(index => $"Org/Repo{index:000}").ToArray();
        var token = new StubTokenProvider();
        var revision = new StubRevisionProvider();
        var requests = new List<string>();

        using (var client = new HttpClient(new StubHandler((request, _) =>
        {
            var requestUri = request.RequestUri ?? throw new InvalidOperationException("inventory request URI is missing");
            requests.Add(requestUri.AbsoluteUri);
            Assert(request.Method == HttpMethod.Get, "inventory observation must use GET");
            Assert(requestUri.AbsoluteUri ==
                "https://api.github.com/installation/repositories?per_page=100&page=1",
                "inventory request must target the installation repository endpoint");
            var authorization = request.Headers.Authorization;
            Assert(authorization is { Scheme: "Bearer", Parameter: "installation-token" },
                "inventory request must use the installation-scoped bearer token");
            Assert(request.Headers.Accept.Any(value => value.MediaType == "application/vnd.github+json"),
                "inventory request must request the GitHub JSON media type");
            Assert(request.Headers.UserAgent.Any(), "inventory request must identify the client");
            var hasApiVersion = request.Headers.TryGetValues("X-GitHub-Api-Version", out var versions);
            Assert(hasApiVersion && versions is not null && versions.Single() == "2022-11-28",
                "inventory request must pin the GitHub API version");
            return Task.FromResult(JsonResponse(Page(1, new[] { "Org/Repo000" })));
        })))
        {
            var provider = CreateProvider(client, token, revision, installationId: 42);
            var snapshot = await provider.GetCompleteInventoryAsync();
            Assert(snapshot is not null, "a valid one-page inventory must produce a snapshot");
            Assert(token.Calls == 1 && revision.Calls == 1,
                "a complete inventory must acquire one token and one trusted revision");
            Assert(requests.Count == 1, "one-page inventory must make exactly one request");
        }

        var twoPageRequests = new List<int>();
        using (var client = new HttpClient(new StubHandler((request, _) =>
        {
            var page = ParsePageNumber(request);
            twoPageRequests.Add(page);
            return Task.FromResult(JsonResponse(page == 1
                ? Page(101, repositories)
                : Page(101, new[] { "Org/FinalRepo" })));
        })))
        {
            var provider = CreateProvider(client, new StubTokenProvider(), new StubRevisionProvider(), 42);
            var snapshot = await provider.GetCompleteInventoryAsync();
            Assert(snapshot is not null && twoPageRequests.SequenceEqual(new[] { 1, 2 }),
                "inventory pagination must retrieve every page until total_count is reconciled");
        }

        using (var client = new HttpClient(new StubHandler((request, _) =>
        {
            var page = ParsePageNumber(request);
            return Task.FromResult(JsonResponse(page == 1
                ? Page(101, repositories)
                : Page(102, new[] { "Org/FinalRepo" })));
        })))
        {
            var revisions = new StubRevisionProvider();
            await ThrowsAsync<InvalidDataException>(() =>
                CreateProvider(client, new StubTokenProvider(), revisions, 42).GetCompleteInventoryAsync().AsTask());
            Assert(revisions.Calls == 0, "a changing total must not allocate a trusted inventory revision");
        }

        using (var client = new HttpClient(new StubHandler((request, _) =>
        {
            var page = ParsePageNumber(request);
            return Task.FromResult(JsonResponse(page == 1
                ? Page(101, repositories)
                : Page(101, new[] { repositories[0] })));
        })))
        {
            await ThrowsAsync<InvalidDataException>(() =>
                CreateProvider(client, new StubTokenProvider(), new StubRevisionProvider(), 42)
                    .GetCompleteInventoryAsync().AsTask());
        }

        using (var client = new HttpClient(new StubHandler((_, _) =>
            Task.FromResult(JsonResponse(Page(100, repositories.Take(99)))))))
        {
            await ThrowsAsync<InvalidDataException>(() =>
                CreateProvider(client, new StubTokenProvider(), new StubRevisionProvider(), 42)
                    .GetCompleteInventoryAsync().AsTask());
        }

        using (var client = new HttpClient(new StubHandler((_, _) =>
            Task.FromResult(JsonResponse(Page(101, repositories))))))
        {
            await ThrowsAsync<InvalidDataException>(() =>
                CreateProvider(client, new StubTokenProvider(), new StubRevisionProvider(), 42, maximumPages: 1)
                    .GetCompleteInventoryAsync().AsTask());
        }

        using (var client = new HttpClient(new StubHandler((_, _) =>
            Task.FromResult(JsonResponse("{}")))))
        {
            await ThrowsAsync<InvalidDataException>(() =>
                CreateProvider(client, new StubTokenProvider(), new StubRevisionProvider(), 42)
                    .GetCompleteInventoryAsync().AsTask());
        }

        using (var client = new HttpClient(new StubHandler((_, _) =>
            Task.FromResult(JsonResponse(Page(1, new[] { "Org/../Repo" }))))))
        {
            await ThrowsAsync<InvalidDataException>(() =>
                CreateProvider(client, new StubTokenProvider(), new StubRevisionProvider(), 42)
                    .GetCompleteInventoryAsync().AsTask());
        }

        using (var client = new HttpClient(new StubHandler((_, _) =>
            Task.FromResult(JsonResponse("{}", HttpStatusCode.Forbidden)))))
        {
            await ThrowsAsync<HttpRequestException>(() =>
                CreateProvider(client, new StubTokenProvider(), new StubRevisionProvider(), 42)
                    .GetCompleteInventoryAsync().AsTask());
        }

        using (var client = new HttpClient(new StubHandler((_, cancellationToken) =>
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult(JsonResponse(Page(1, new[] { "Org/Repo000" })));
        })))
        using (var cancellation = new CancellationTokenSource())
        {
            cancellation.Cancel();
            var revisions = new StubRevisionProvider();
            await ThrowsAsync<OperationCanceledException>(() =>
                CreateProvider(client, new StubTokenProvider(), revisions, 42)
                    .GetCompleteInventoryAsync(cancellation.Token).AsTask());
            Assert(revisions.Calls == 0, "cancelled inventory observation must not allocate a revision");
        }

        var digestOne = await ReadDigestAsync(Page(1, new[] { "Org/Repo000" }));
        var digestTwo = await ReadDigestAsync(Page(1, new[] { "Org/Repo000" }));
        Assert(digestOne == digestTwo && digestOne.Length == 64 &&
            digestOne.All(Uri.IsHexDigit), "identical observed page payloads must produce a stable SHA-256 digest");

        var invalidInstallationRejected = false;
        try
        {
            using var unusedClient = new HttpClient();
            _ = new GitHubInstallationRepositoryInventoryProvider(
                unusedClient, new StubTokenProvider(), new StubRevisionProvider(), 0);
        }
        catch (ArgumentOutOfRangeException)
        {
            invalidInstallationRejected = true;
        }
        Assert(invalidInstallationRejected, "installation IDs below one must be rejected at construction time");

        Console.WriteLine("PASS: GitHub installation repository inventory provider contract checks.");
    }

    private static GitHubInstallationRepositoryInventoryProvider CreateProvider(
        HttpClient client,
        StubTokenProvider token,
        StubRevisionProvider revision,
        long installationId,
        int maximumPages = 1000) =>
        new(client, token, revision, installationId, maximumPages);

    private static async Task<string> ReadDigestAsync(string page)
    {
        using var client = new HttpClient(new StubHandler((_, _) =>
            Task.FromResult(JsonResponse(page))));
        var snapshot = await CreateProvider(client, new StubTokenProvider(), new StubRevisionProvider(), 42)
            .GetCompleteInventoryAsync();
        var digest = snapshot.GetType().GetProperties(BindingFlags.Public | BindingFlags.Instance)
            .Where(property => property.PropertyType == typeof(string) &&
                property.Name.Contains("Sha256", StringComparison.OrdinalIgnoreCase))
            .Select(property => property.GetValue(snapshot) as string)
            .SingleOrDefault(value => !string.IsNullOrWhiteSpace(value));
        return digest ?? throw new InvalidOperationException(
            "trusted inventory snapshot did not expose its evidence SHA-256 digest");
    }

    private static int ParsePageNumber(HttpRequestMessage request)
    {
        var query = request.RequestUri!.Query;
        return query.Contains("page=2", StringComparison.Ordinal) ? 2 : 1;
    }

    private static string Page(int total, IEnumerable<string> names) =>
        JsonSerializer.Serialize(new
        {
            total_count = total,
            repositories = names.Select(name => new { full_name = name }).ToArray()
        });

    private static HttpResponseMessage JsonResponse(string json, HttpStatusCode status = HttpStatusCode.OK) =>
        new(status) { Content = new StringContent(json, Encoding.UTF8, "application/json") };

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

    private sealed class StubTokenProvider : ICiAiGitHubInstallationInventoryTokenProvider
    {
        public int Calls { get; private set; }

        public ValueTask<string> GetInstallationTokenAsync(CancellationToken cancellationToken = default)
        {
            Calls++;
            return ValueTask.FromResult("installation-token");
        }
    }

    private sealed class StubRevisionProvider : ICiAiRepositoryInventoryRevisionProvider
    {
        public int Calls { get; private set; }

        public ValueTask<long> GetNextRevisionAsync(CancellationToken cancellationToken = default)
        {
            Calls++;
            return ValueTask.FromResult((long)Calls);
        }
    }

    private sealed class StubHandler(
        Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> handler) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken) => handler(request, cancellationToken);
    }
}
