using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace TheSingularityWorkshop.CiAi;

/// <summary>
/// Reads source files from an immutable Git commit through GitHub's Git database API.
/// The commit, tree path, blob identity, Git object hash, and decoded byte count are all checked.
/// </summary>
public sealed class GitHubActionsSourceFileCollector
{
    private const int MaximumTreeBytes = 16 * 1024 * 1024;
    private const int MaximumBlobBytes = 8 * 1024 * 1024;
    private const int MaximumFiles = 128;
    private readonly HttpClient _httpClient;
    private readonly string? _token;

    public GitHubActionsSourceFileCollector(HttpClient httpClient, string? token = null)
    {
        _httpClient = httpClient ?? throw new ArgumentNullException(nameof(httpClient));
        _token = string.IsNullOrWhiteSpace(token) ? null : token;
    }

    public async Task<IReadOnlyDictionary<string, CiAiTrustedSourceFile>> GetFilesAsync(
        string repository,
        string sourceSha,
        IReadOnlyList<string> expectedPaths,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(repository);
        ArgumentNullException.ThrowIfNull(expectedPaths);
        if (!RepositoryIdentity.IsValid(repository))
            throw new ArgumentException("Repository must use canonical owner/repository identifiers.", nameof(repository));
        if (sourceSha is not { Length: 40 } || !sourceSha.All(Uri.IsHexDigit))
            throw new ArgumentException("Source identity must be a full commit SHA.", nameof(sourceSha));
        if (expectedPaths.Count is < 1 or > MaximumFiles ||
            expectedPaths.Any(path => !IsSafeRepositoryPath(path)) ||
            expectedPaths.Distinct(StringComparer.Ordinal).Count() != expectedPaths.Count)
            throw new ArgumentException("Expected source paths must be unique, safe repository-relative paths.", nameof(expectedPaths));

        var parts = repository.Split('/');
        var prefix = $"https://api.github.com/repos/{Uri.EscapeDataString(parts[0])}/{Uri.EscapeDataString(parts[1])}/git";
        using var commitDocument = await GetJsonAsync($"{prefix}/commits/{sourceSha.ToLowerInvariant()}", MaximumTreeBytes, cancellationToken)
            .ConfigureAwait(false);
        var commit = commitDocument.RootElement;
        Ensure(ReadString(commit, "sha").Equals(sourceSha, StringComparison.OrdinalIgnoreCase),
            "devcap.source-commit-response-mismatch");
        var tree = ReadObject(commit, "tree");
        var treeSha = ReadString(tree, "sha");
        Ensure(treeSha.Length == 40 && treeSha.All(Uri.IsHexDigit), "devcap.source-tree-sha-invalid");

        using var treeDocument = await GetJsonAsync($"{prefix}/trees/{treeSha}?recursive=1", MaximumTreeBytes, cancellationToken)
            .ConfigureAwait(false);
        var treeRoot = treeDocument.RootElement;
        Ensure(ReadString(treeRoot, "sha").Equals(treeSha, StringComparison.OrdinalIgnoreCase),
            "devcap.source-tree-response-mismatch");
        Ensure(treeRoot.TryGetProperty("truncated", out var truncated) &&
            truncated.ValueKind == JsonValueKind.False, "devcap.source-tree-truncated");
        if (!treeRoot.TryGetProperty("tree", out var entries) || entries.ValueKind != JsonValueKind.Array)
            throw new InvalidDataException("devcap.source-tree-entries-missing");

        var wanted = new HashSet<string>(expectedPaths, StringComparer.Ordinal);
        var blobs = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var entry in entries.EnumerateArray())
        {
            var path = ReadString(entry, "path");
            if (!wanted.Contains(path)) continue;
            Ensure(ReadString(entry, "type") == "blob", "devcap.source-path-not-blob:" + path);
            var blobSha = ReadString(entry, "sha");
            Ensure(blobSha.Length == 40 && blobSha.All(Uri.IsHexDigit), "devcap.source-blob-sha-invalid:" + path);
            Ensure(blobs.TryAdd(path, blobSha.ToLowerInvariant()), "devcap.source-path-duplicate:" + path);
        }
        Ensure(blobs.Count == wanted.Count, "devcap.source-file-missing-from-exact-tree");

        var results = new Dictionary<string, CiAiTrustedSourceFile>(StringComparer.Ordinal);
        foreach (var path in expectedPaths)
        {
            cancellationToken.ThrowIfCancellationRequested();
            using var blobDocument = await GetJsonAsync($"{prefix}/blobs/{blobs[path]}", MaximumBlobBytes + 4096, cancellationToken)
                .ConfigureAwait(false);
            var blob = blobDocument.RootElement;
            Ensure(ReadString(blob, "sha").Equals(blobs[path], StringComparison.OrdinalIgnoreCase),
                "devcap.source-blob-response-mismatch:" + path);
            Ensure(ReadString(blob, "encoding") == "base64", "devcap.source-blob-encoding-invalid:" + path);
            var declaredSize = ReadInt64(blob, "size");
            Ensure(declaredSize is > 0 and <= MaximumBlobBytes, "devcap.source-blob-size-invalid:" + path);
            var encoded = ReadString(blob, "content");
            byte[] bytes;
            try { bytes = Convert.FromBase64String(string.Concat(encoded.Where(character => !char.IsWhiteSpace(character)))); }
            catch (FormatException) { throw new InvalidDataException("devcap.source-blob-base64-invalid:" + path); }
            Ensure(bytes.LongLength == declaredSize, "devcap.source-blob-content-size-mismatch:" + path);
            var gitObject = new byte[Encoding.UTF8.GetByteCount($"blob {bytes.Length}\0") + bytes.Length];
            var header = Encoding.UTF8.GetBytes($"blob {bytes.Length}\0");
            header.CopyTo(gitObject, 0);
            bytes.CopyTo(gitObject, header.Length);
            var actualGitSha = Convert.ToHexString(SHA1.HashData(gitObject)).ToLowerInvariant();
            Ensure(actualGitSha == blobs[path], "devcap.source-blob-content-hash-mismatch:" + path);
            results.Add(path, new CiAiTrustedSourceFile(path, bytes));
        }

        return results;
    }

    private async Task<JsonDocument> GetJsonAsync(string url, int maximumBytes, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, url);
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/vnd.github+json"));
        request.Headers.UserAgent.ParseAdd("TheSingularityWorkshop-CiAi/0.1");
        request.Headers.Add("X-GitHub-Api-Version", "2022-11-28");
        if (_token is not null)
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _token);
        using var response = await _httpClient.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken)
            .ConfigureAwait(false);
        response.EnsureSuccessStatusCode();
        if (response.Content.Headers.ContentLength is long length && length > maximumBytes)
            throw new InvalidDataException("devcap.source-api-response-too-large");
        await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
        using var buffer = new MemoryStream();
        var chunk = new byte[81920];
        while (true)
        {
            var read = await stream.ReadAsync(chunk, cancellationToken).ConfigureAwait(false);
            if (read == 0) break;
            if (buffer.Length + read > maximumBytes)
                throw new InvalidDataException("devcap.source-api-response-too-large");
            buffer.Write(chunk, 0, read);
        }
        return JsonDocument.Parse(buffer.ToArray(), new JsonDocumentOptions { MaxDepth = 32 });
    }

    private static bool IsSafeRepositoryPath(string path) =>
        !string.IsNullOrWhiteSpace(path) &&
        path.Length <= 1024 &&
        !path.StartsWith("/", StringComparison.Ordinal) &&
        !path.Contains('\\') &&
        !path.Contains(':') &&
        path.Split('/').All(segment => segment.Length > 0 && segment != "." && segment != "..");

    private static JsonElement ReadObject(JsonElement root, string property)
    {
        if (!root.TryGetProperty(property, out var value) || value.ValueKind != JsonValueKind.Object)
            throw new InvalidDataException("devcap.source-object-missing:" + property);
        return value;
    }

    private static string ReadString(JsonElement root, string property)
    {
        if (!root.TryGetProperty(property, out var value) || value.ValueKind != JsonValueKind.String ||
            string.IsNullOrWhiteSpace(value.GetString()))
            throw new InvalidDataException("devcap.source-string-missing:" + property);
        return value.GetString()!;
    }

    private static long ReadInt64(JsonElement root, string property)
    {
        if (!root.TryGetProperty(property, out var value) || !value.TryGetInt64(out var result))
            throw new InvalidDataException("devcap.source-integer-missing:" + property);
        return result;
    }

    private static void Ensure(bool condition, string errorCode)
    {
        if (!condition) throw new InvalidDataException(errorCode);
    }
}
