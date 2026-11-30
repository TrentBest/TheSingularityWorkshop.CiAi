using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;

namespace TheSingularityWorkshop.CiAi;

/// <summary>
/// Immutable inputs for one GitHub Actions workflow_dispatch request. The workflow definition
/// is always loaded from development; candidate source is checked out separately by candidate SHA.
/// </summary>
public sealed record CiGitHubWorkflowDispatchRequest(
    string Repository,
    string WorkflowPath,
    string WorkflowDefinitionRef,
    string CandidateRef,
    string CandidateSha,
    string RequestId,
    string OperationId,
    string IdempotencyKey);

public enum CiGitHubWorkflowDispatchDisposition
{
    Queued,
    Rejected,
    OutcomeUnknown
}

public sealed record CiGitHubWorkflowDispatchResult(
    CiGitHubWorkflowDispatchDisposition Disposition,
    int? HttpStatusCode,
    string OutcomeCode);

/// <summary>
/// Dispatches a trusted workflow using a repository-scoped, short-lived GitHub App installation token.
/// Callers must perform fresh authorization evaluation and atomically consume the authorization ID
/// in the durable replay ledger immediately before invoking this transport.
/// </summary>
public sealed class GitHubActionsWorkflowDispatchTransport
{
    private readonly HttpClient _httpClient;
    private readonly ICiAiGitHubInstallationTokenProvider _tokenProvider;

    public GitHubActionsWorkflowDispatchTransport(
        HttpClient httpClient,
        ICiAiGitHubInstallationTokenProvider tokenProvider)
    {
        _httpClient = httpClient ?? throw new ArgumentNullException(nameof(httpClient));
        _tokenProvider = tokenProvider ?? throw new ArgumentNullException(nameof(tokenProvider));
    }

    public async ValueTask<CiGitHubWorkflowDispatchResult> DispatchAsync(
        CiGitHubWorkflowDispatchRequest dispatch,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(dispatch);
        Validate(dispatch);

        var parts = dispatch.Repository.Split('/');
        var workflowFile = dispatch.WorkflowPath[".github/workflows/".Length..];
        var token = await _tokenProvider.GetInstallationTokenAsync(dispatch.Repository, cancellationToken)
            .ConfigureAwait(false);
        if (string.IsNullOrWhiteSpace(token))
            throw new InvalidOperationException("GitHub installation token provider returned no token.");

        var endpoint = new Uri(
            $"https://api.github.com/repos/{Uri.EscapeDataString(parts[0])}/" +
            $"{Uri.EscapeDataString(parts[1])}/actions/workflows/{Uri.EscapeDataString(workflowFile)}/dispatches");
        var payload = JsonSerializer.Serialize(new
        {
            // The workflow definition is trusted from development. Candidate source is an explicit input.
            @ref = "development",
            inputs = new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["candidate_ref"] = dispatch.CandidateRef,
                ["candidate_sha"] = dispatch.CandidateSha.ToLowerInvariant(),
                ["request_id"] = dispatch.RequestId,
                ["operation_id"] = dispatch.OperationId,
                ["idempotency_key"] = dispatch.IdempotencyKey
            }
        });

        using var request = new HttpRequestMessage(HttpMethod.Post, endpoint);
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/vnd.github+json"));
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        request.Headers.UserAgent.ParseAdd("TheSingularityWorkshop-CiAi/1.0");
        request.Headers.Add("X-GitHub-Api-Version", "2022-11-28");
        request.Content = new StringContent(payload, Encoding.UTF8, "application/json");

        HttpResponseMessage response;
        try
        {
            response = await _httpClient.SendAsync(
                request, HttpCompletionOption.ResponseHeadersRead, cancellationToken).ConfigureAwait(false);
        }
        catch (HttpRequestException)
        {
            // The request may have reached GitHub. Never silently retry with the same authorization.
            return new(CiGitHubWorkflowDispatchDisposition.OutcomeUnknown, null,
                "github.workflow-dispatch-outcome-unknown");
        }

        using (response)
        {
            var status = (int)response.StatusCode;
            if (response.StatusCode == HttpStatusCode.NoContent)
                return new(CiGitHubWorkflowDispatchDisposition.Queued, status,
                    "github.workflow-dispatch-queued");
            if (response.StatusCode == HttpStatusCode.TooManyRequests)
                return new(CiGitHubWorkflowDispatchDisposition.Rejected, status,
                    "github.workflow-dispatch-rate-limited");
            if (status >= 500)
                return new(CiGitHubWorkflowDispatchDisposition.OutcomeUnknown, status,
                    "github.workflow-dispatch-server-outcome-unknown");
            return new(CiGitHubWorkflowDispatchDisposition.Rejected, status,
                "github.workflow-dispatch-rejected");
        }
    }

    private static void Validate(CiGitHubWorkflowDispatchRequest dispatch)
    {
        if (!RepositoryIdentity.IsValid(dispatch.Repository))
            throw new ArgumentException("Dispatch repository must be a canonical owner/repository identity.", nameof(dispatch));
        const string workflowPrefix = ".github/workflows/";
        if (string.IsNullOrWhiteSpace(dispatch.WorkflowPath) ||
            !dispatch.WorkflowPath.StartsWith(workflowPrefix, StringComparison.Ordinal) ||
            dispatch.WorkflowPath.Length <= workflowPrefix.Length ||
            dispatch.WorkflowPath.Contains("..", StringComparison.Ordinal) ||
            dispatch.WorkflowPath.Contains('\\') ||
            dispatch.WorkflowPath.Contains(':') ||
            !(dispatch.WorkflowPath.EndsWith(".yml", StringComparison.Ordinal) ||
              dispatch.WorkflowPath.EndsWith(".yaml", StringComparison.Ordinal)))
            throw new ArgumentException("Dispatch workflow path must identify a workflow file under .github/workflows.", nameof(dispatch));
        if (!string.Equals(dispatch.WorkflowDefinitionRef, "refs/heads/development", StringComparison.Ordinal))
            throw new ArgumentException("Workflow definition must be dispatched from the trusted development ref.", nameof(dispatch));
        if (!IsCandidateRef(dispatch.CandidateRef))
            throw new ArgumentException("Candidate ref must identify an isolated, non-protected feature branch.", nameof(dispatch));
        if (!IsSha(dispatch.CandidateSha))
            throw new ArgumentException("Candidate SHA must be a full 40-character commit SHA.", nameof(dispatch));
        ValidateIdentity(dispatch.RequestId, nameof(dispatch.RequestId));
        ValidateIdentity(dispatch.OperationId, nameof(dispatch.OperationId));
        ValidateIdentity(dispatch.IdempotencyKey, nameof(dispatch.IdempotencyKey));
    }

    private static bool IsCandidateRef(string? value) =>
        value is { Length: > 11 } &&
        value.StartsWith("refs/heads/", StringComparison.Ordinal) &&
        !string.Equals(value, "refs/heads/development", StringComparison.Ordinal) &&
        !string.Equals(value, "refs/heads/master", StringComparison.Ordinal) &&
        !value.Contains("..", StringComparison.Ordinal) &&
        !value.Contains('\\') &&
        !value.Contains(' ');

    private static bool IsSha(string? value) =>
        value is { Length: 40 } && value.All(Uri.IsHexDigit);

    private static void ValidateIdentity(string? value, string parameterName)
    {
        if (string.IsNullOrWhiteSpace(value) || value.Length > 256 || value.Any(char.IsControl))
            throw new ArgumentException("Dispatch correlation identities must be non-empty, bounded, and contain no control characters.", parameterName);
    }
}
