using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace TheSingularityWorkshop.CiAi.ContractTests;

public static class GitHubActionsSourceFileCollectorTests
{
    public static async Task RunAsync()
    {
        const string repository = "TrentBest/SourceFixture";
        const string sourceSha = "1111111111111111111111111111111111111111";
        const string treeSha = "2222222222222222222222222222222222222222";
        const string path = "src/Capability.cs";
        var bytes = Encoding.UTF8.GetBytes("trusted immutable source bytes");
        var blobHeader = Encoding.UTF8.GetBytes($"blob {bytes.Length}\0");
        var gitObject = blobHeader.Concat(bytes).ToArray();
        var blobSha = Convert.ToHexString(SHA1.HashData(gitObject)).ToLowerInvariant();
        var commitJson = JsonSerializer.Serialize(new { sha = sourceSha, tree = new { sha = treeSha } });
        var treeJson = JsonSerializer.Serialize(new
        {
            sha = treeSha,
            truncated = false,
            tree = new[] { new { path, type = "blob", sha = blobSha } }
        });
        var blobJson = JsonSerializer.Serialize(new
        {
            sha = blobSha,
            size = bytes.Length,
            encoding = "base64",
            content = Convert.ToBase64String(bytes)
        });

        using var client = new HttpClient(new FixtureHandler(request =>
        {
            var uri = request.RequestUri!;
            if (uri.AbsolutePath.EndsWith("/git/commits/" + sourceSha, StringComparison.Ordinal))
                return Json(commitJson);
            if (uri.AbsolutePath.EndsWith("/git/trees/" + treeSha, StringComparison.Ordinal))
                return Json(treeJson);
            if (uri.AbsolutePath.EndsWith("/git/blobs/" + blobSha, StringComparison.Ordinal))
                return Json(blobJson);
            return new HttpResponseMessage(HttpStatusCode.NotFound);
        }));
        var collector = new GitHubActionsSourceFileCollector(client);
        var files = await collector.GetFilesAsync(repository, sourceSha, new[] { path });
        if (files.Count != 1 || !files.TryGetValue(path, out var file) ||
            !file.Content.Span.SequenceEqual(bytes))
            throw new InvalidOperationException("Exact commit source blob was not returned byte-for-byte.");

        using var mismatchedClient = new HttpClient(new FixtureHandler(request =>
        {
            var uri = request.RequestUri!;
            if (uri.AbsolutePath.EndsWith("/git/commits/" + sourceSha, StringComparison.Ordinal))
                return Json(JsonSerializer.Serialize(new { sha = new string('9', 40), tree = new { sha = treeSha } }));
            return new HttpResponseMessage(HttpStatusCode.NotFound);
        }));
        var mismatchCollector = new GitHubActionsSourceFileCollector(mismatchedClient);
        try
        {
            await mismatchCollector.GetFilesAsync(repository, sourceSha, new[] { path });
            throw new InvalidOperationException("Mismatched commit response was accepted.");
        }
        catch (InvalidDataException exception) when (exception.Message == "devcap.source-commit-response-mismatch")
        {
        }
    }

    private static HttpResponseMessage Json(string content) =>
        new(HttpStatusCode.OK) { Content = new StringContent(content, Encoding.UTF8, "application/json") };

    private sealed class FixtureHandler(Func<HttpRequestMessage, HttpResponseMessage> responder) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken) =>
            Task.FromResult(responder(request));
    }
}
