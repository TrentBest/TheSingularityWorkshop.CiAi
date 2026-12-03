using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text.Json;

namespace TheSingularityWorkshop.CiAi;

/// <summary>
/// HTTP artifact publisher for the dispatch-bound workflow-evidence and test-results producers.
/// It uploads the exact canonical JSON bytes to the registered Execution artifact endpoint and
/// projects the server's immutable content-addressed receipt into CiAi's ArtifactManifest.
/// Credentials and the HTTP client remain host supplied.
/// </summary>
/// <remarks>
/// The supplied HttpClient must disable automatic redirects. Use CreateHttpClient for a direct
/// handler with redirects, cookies, and proxy routing disabled. The artifact origin is trusted
/// host configuration, never a value read from an artifact notice.
/// </remarks>
public sealed class HttpCiAiArtifactPublisher :
    ICiWorkflowEvidenceDispatchBoundArtifactPublisher,
    ICiTestResultDispatchBoundArtifactPublisher
{
    public const string EndpointPath = "/api/v1/integrations/ciai/artifacts";
    public const string ArtifactVersion = "1";
    public const string MediaType = "application/json";
    private const int MaximumReceiptBytes = 16 * 1024;

    private readonly HttpClient _httpClient;
    private readonly Uri _artifactOrigin;
    private readonly ICiAiArtifactUploadCredentialProvider _credentials;
    private readonly string _receiverIdentity;
    private readonly string _retentionClass;
    private readonly TimeSpan _timeout;

    public HttpCiAiArtifactPublisher(
        HttpClient httpClient,
        Uri artifactOrigin,
        ICiAiArtifactUploadCredentialProvider credentials,
        string receiverIdentity,
        string retentionClass,
        TimeSpan? timeout = null)
    {
        ArgumentNullException.ThrowIfNull(httpClient);
        ArgumentNullException.ThrowIfNull(artifactOrigin);
        ArgumentNullException.ThrowIfNull(credentials);
        if (!artifactOrigin.IsAbsoluteUri ||
            !string.Equals(artifactOrigin.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase) ||
            artifactOrigin.Port != 443 || artifactOrigin.AbsolutePath != "/" ||
            !string.IsNullOrEmpty(artifactOrigin.UserInfo) ||
            !string.IsNullOrEmpty(artifactOrigin.Query) ||
            !string.IsNullOrEmpty(artifactOrigin.Fragment))
            throw new ArgumentException("CiAi artifact origin must be a credential-free HTTPS origin on port 443.", nameof(artifactOrigin));
        ArgumentException.ThrowIfNullOrWhiteSpace(receiverIdentity);
        ArgumentException.ThrowIfNullOrWhiteSpace(retentionClass);
        if (receiverIdentity.Length > 128 || receiverIdentity.Any(char.IsControl) ||
            receiverIdentity.Any(char.IsWhiteSpace))
            throw new ArgumentException("Receiver identity must be a bounded token-free identity.", nameof(receiverIdentity));
        if (retentionClass.Length > 100 || retentionClass.Any(char.IsControl) ||
            retentionClass.Any(char.IsWhiteSpace))
            throw new ArgumentException("Retention class must be a bounded identifier.", nameof(retentionClass));

        _timeout = timeout ?? TimeSpan.FromSeconds(30);
        if (_timeout <= TimeSpan.Zero || _timeout > TimeSpan.FromMinutes(5))
            throw new ArgumentOutOfRangeException(nameof(timeout));
        _httpClient = httpClient;
        _artifactOrigin = artifactOrigin;
        _credentials = credentials;
        _receiverIdentity = receiverIdentity;
        _retentionClass = retentionClass;
    }

    /// <summary>
    /// Creates a direct HTTP client for the configured artifact origin. No automatic redirects,
    /// proxy routing, cookies, or automatic decompression are enabled.
    /// </summary>
    public static HttpClient CreateHttpClient(TimeSpan? timeout = null)
    {
        var effectiveTimeout = timeout ?? TimeSpan.FromSeconds(30);
        if (effectiveTimeout <= TimeSpan.Zero || effectiveTimeout > TimeSpan.FromMinutes(5))
            throw new ArgumentOutOfRangeException(nameof(timeout));
        return new HttpClient(new SocketsHttpHandler
        {
            AllowAutoRedirect = false,
            UseCookies = false,
            UseProxy = false,
            AutomaticDecompression = DecompressionMethods.None,
            ConnectTimeout = TimeSpan.FromSeconds(10)
        }, disposeHandler: true)
        {
            Timeout = effectiveTimeout
        };
    }

    public async Task<ArtifactManifest> PublishAsync(
        CiWorkflowEvidenceDelivery delivery,
        CiAiArtifactDeliveryIdentity identity,
        ReadOnlyMemory<byte> canonicalEvidenceBytes,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(delivery);
        ArgumentNullException.ThrowIfNull(identity);
        identity.Validate();
        if (!string.Equals(delivery.Packet.Schema, CiWorkflowEvidencePacket.CurrentSchema, StringComparison.Ordinal))
            throw new InvalidDataException("Only the canonical ciai.workflow-evidence.v1 envelope can be published.");
        if (delivery.Packet.RequiredChecks.Count == 0 || !delivery.Packet.EvidenceComplete)
            throw new InvalidDataException("Dispatch-bound workflow evidence requires complete host-registered required-check observations.");
        var expectedBytes = System.Text.Encoding.UTF8.GetBytes(delivery.Payload);
        if (!canonicalEvidenceBytes.Span.SequenceEqual(expectedBytes))
            throw new InvalidDataException("Workflow evidence publisher received bytes that differ from the exact canonical outbox payload.");
        var receipt = await UploadAsync(identity.RequestId, canonicalEvidenceBytes, cancellationToken).ConfigureAwait(false);
        var packet = delivery.Packet;
        return CreateManifest(identity.RequestId, identity.OperationId,
            identity.DeriveIdempotencyKey(CiWorkflowEvidenceExecutionNoticeEnqueuer.GetCapabilityScope(delivery)),
            packet.Repository, CiWorkflowEvidenceExecutionNoticeEnqueuer.CapabilityId,
            CiWorkflowEvidenceExecutionNoticeEnqueuer.CapabilityVersion,
            packet.Provenance.WorkflowSha, packet.CandidateSha, packet.RunId, receipt);
    }

    public async Task<ArtifactManifest> PublishAsync(
        CiTestResultReport report,
        CiAiArtifactDeliveryIdentity identity,
        ReadOnlyMemory<byte> canonicalReportBytes,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(report);
        ArgumentNullException.ThrowIfNull(identity);
        identity.Validate();
        if (!string.Equals(report.Schema, CiTestResultReport.CurrentSchema, StringComparison.Ordinal) ||
            report.ContractVersion != CiTestResultReport.CurrentContractVersion)
            throw new InvalidDataException("Only the canonical ciai.test-results.v1 report can be published.");
        var expectedBytes = report.ToCanonicalUtf8Bytes();
        if (!canonicalReportBytes.Span.SequenceEqual(expectedBytes))
            throw new InvalidDataException("Test-results publisher received bytes that differ from the exact canonical report.");

        var receipt = await UploadAsync(identity.RequestId, canonicalReportBytes, cancellationToken)
            .ConfigureAwait(false);
        return CreateManifest(
            identity.RequestId,
            identity.OperationId,
            identity.DeriveIdempotencyKey(CiTestResultExecutionNoticeEnqueuer.CapabilityId),
            report.Repository,
            CiTestResultExecutionNoticeEnqueuer.CapabilityId,
            CiTestResultExecutionNoticeEnqueuer.CapabilityVersion,
            report.WorkflowDefinitionSha,
            report.CandidateSha,
            report.RunId,
            receipt);
    }

    private async Task<UploadReceipt> UploadAsync(
        string requestId,
        ReadOnlyMemory<byte> exactBytes,
        CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(requestId);
        if (exactBytes.IsEmpty || exactBytes.Length > 1024 * 1024)
            throw new ArgumentOutOfRangeException(nameof(exactBytes), "CiAi artifact payload must contain between one byte and one MiB.");

        var expectedDigest = Convert.ToHexString(SHA256.HashData(exactBytes.Span)).ToLowerInvariant();
        var endpoint = new Uri(_artifactOrigin,
            EndpointPath + "/" + Uri.EscapeDataString(requestId));

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(_timeout);
        var token = await _credentials.GetBearerTokenAsync(timeout.Token).ConfigureAwait(false);
        if (string.IsNullOrWhiteSpace(token) || token.Length > 8192 ||
            token.Any(character => char.IsControl(character) || char.IsWhiteSpace(character)))
            throw new UnauthorizedAccessException("The host credential provider returned an invalid artifact upload token.");

        using var request = new HttpRequestMessage(HttpMethod.Post, endpoint);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        request.Content = new ByteArrayContent(exactBytes.ToArray());
        request.Content.Headers.ContentType = new MediaTypeHeaderValue(MediaType);

        using var response = await _httpClient.SendAsync(
            request, HttpCompletionOption.ResponseHeadersRead, timeout.Token).ConfigureAwait(false);
        if ((int)response.StatusCode is >= 300 and < 400)
            throw new InvalidDataException("CiAi artifact upload endpoint returned a redirect; redirects are not accepted.");
        if (response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
            throw new UnauthorizedAccessException("CiAi artifact upload was not authorized by the registered host.");
        if (response.StatusCode != HttpStatusCode.Created)
            throw new HttpRequestException(
                $"CiAi artifact upload failed with HTTP {(int)response.StatusCode}.",
                inner: null, response.StatusCode);

        if (!string.Equals(response.Content.Headers.ContentType?.MediaType, MediaType,
            StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("CiAi artifact upload receipt must use application/json.");

        var receiptBytes = await ReadBoundedAsync(response.Content, MaximumReceiptBytes, timeout.Token)
            .ConfigureAwait(false);
        using var document = JsonDocument.Parse(receiptBytes);
        var root = document.RootElement;
        if (root.ValueKind != JsonValueKind.Object ||
            root.EnumerateObject().Select(property => property.Name).Distinct(StringComparer.Ordinal).Count() !=
                root.EnumerateObject().Count())
            throw new InvalidDataException("CiAi artifact upload receipt must be an object with unique property names.");
        var receiptRequestId = RequiredString(root, "requestId");
        var artifactId = RequiredString(root, "artifactId");
        var artifactVersion = RequiredString(root, "artifactVersion");
        var digestAlgorithm = RequiredString(root, "digestAlgorithm");
        var digest = RequiredString(root, "digest");
        var mediaType = RequiredString(root, "mediaType");
        var sizeBytes = RequiredInt64(root, "sizeBytes");
        var retrievalUriText = RequiredString(root, "retrievalUri");
        var createdAt = RequiredTimestamp(root, "createdAt");
        var expiresAt = RequiredTimestamp(root, "expiresAt");

        if (!string.Equals(receiptRequestId, requestId, StringComparison.Ordinal) ||
            artifactId.Length != 64 || !artifactId.All(Uri.IsHexDigit) ||
            !string.Equals(digest, expectedDigest, StringComparison.OrdinalIgnoreCase) ||
            !string.Equals(digestAlgorithm, "SHA-256", StringComparison.Ordinal) ||
            !string.Equals(artifactVersion, ArtifactVersion, StringComparison.Ordinal) ||
            !string.Equals(mediaType, MediaType, StringComparison.OrdinalIgnoreCase) ||
            sizeBytes != exactBytes.Length || createdAt == default || expiresAt <= createdAt)
            throw new InvalidDataException("CiAi artifact upload receipt does not preserve the exact request, bytes, or initial artifact contract.");

        if (!Uri.TryCreate(retrievalUriText, UriKind.Absolute, out var retrievalUri) ||
            !string.Equals(retrievalUri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase) ||
            retrievalUri.Port != 443 || !string.IsNullOrEmpty(retrievalUri.UserInfo) ||
            !string.IsNullOrEmpty(retrievalUri.Query) || !string.IsNullOrEmpty(retrievalUri.Fragment) ||
            !string.Equals(retrievalUri.GetLeftPart(UriPartial.Authority),
                _artifactOrigin.GetLeftPart(UriPartial.Authority), StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("CiAi artifact upload receipt returned a retrieval URI outside the registered HTTPS origin.");

        var expectedPath = EndpointPath + "/" + Uri.EscapeDataString(requestId) + "/" + artifactId;
        if (!string.Equals(retrievalUri.AbsolutePath, expectedPath, StringComparison.Ordinal))
            throw new InvalidDataException("CiAi artifact retrieval URI does not identify the exact uploaded request and content digest.");

        return new UploadReceipt(
            artifactId, artifactVersion, digest, sizeBytes, retrievalUri, createdAt, expiresAt);
    }

    private ArtifactManifest CreateManifest(
        string requestId,
        string operationId,
        string idempotencyKey,
        string repository,
        string capabilityId,
        string capabilityVersion,
        string implementationRevision,
        string sourceSha,
        long providerRunId,
        UploadReceipt receipt) =>
        new(
            requestId,
            operationId,
            idempotencyKey,
            repository,
            capabilityId,
            capabilityVersion,
            implementationRevision,
            receipt.ArtifactId,
            receipt.ArtifactVersion,
            sourceSha,
            "SHA-256",
            receipt.Digest,
            MediaType,
            receipt.SizeBytes,
            receipt.RetrievalUri,
            receipt.CreatedAt,
            receipt.ExpiresAt,
            _retentionClass,
            _receiverIdentity,
            providerRunId);

    private static string RequiredString(JsonElement root, string name)
    {
        if (root.ValueKind != JsonValueKind.Object ||
            !root.TryGetProperty(name, out var value) ||
            value.ValueKind != JsonValueKind.String ||
            string.IsNullOrWhiteSpace(value.GetString()) ||
            value.GetString()!.Length > 2048 ||
            value.GetString()!.Any(char.IsControl))
            throw new InvalidDataException($"CiAi artifact receipt field '{name}' is missing or invalid.");
        return value.GetString()!;
    }

    private static long RequiredInt64(JsonElement root, string name)
    {
        if (root.ValueKind != JsonValueKind.Object ||
            !root.TryGetProperty(name, out var value) ||
            value.ValueKind != JsonValueKind.Number || !value.TryGetInt64(out var number))
            throw new InvalidDataException($"CiAi artifact receipt field '{name}' must be an integer.");
        return number;
    }

    private static DateTimeOffset RequiredTimestamp(JsonElement root, string name)
    {
        var value = RequiredString(root, name);
        if (!DateTimeOffset.TryParse(value, CultureInfo.InvariantCulture,
            DateTimeStyles.RoundtripKind, out var timestamp))
            throw new InvalidDataException($"CiAi artifact receipt field '{name}' must be an ISO-8601 timestamp.");
        return timestamp;
    }

    private static async Task<byte[]> ReadBoundedAsync(
        HttpContent content, int maximumBytes, CancellationToken cancellationToken)
    {
        if (content.Headers.ContentLength is { } length && length > maximumBytes)
            throw new InvalidDataException("CiAi artifact upload receipt exceeds the response size limit.");
        await using var source = await content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
        using var output = new MemoryStream();
        var buffer = new byte[4096];
        while (true)
        {
            var read = await source.ReadAsync(buffer.AsMemory(), cancellationToken).ConfigureAwait(false);
            if (read == 0) break;
            if (output.Length + read > maximumBytes)
                throw new InvalidDataException("CiAi artifact upload receipt exceeds the response size limit.");
            await output.WriteAsync(buffer.AsMemory(0, read), cancellationToken).ConfigureAwait(false);
        }
        return output.ToArray();
    }

    private sealed record UploadReceipt(
        string ArtifactId,
        string ArtifactVersion,
        string Digest,
        long SizeBytes,
        Uri RetrievalUri,
        DateTimeOffset CreatedAt,
        DateTimeOffset ExpiresAt);
}
