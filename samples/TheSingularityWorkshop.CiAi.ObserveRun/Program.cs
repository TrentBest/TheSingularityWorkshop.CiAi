using System.Text.Json;
using TheSingularityWorkshop.CiAi;

if (args.Length != 2 && args.Length != 3)
{
    PrintUsage();
    return 64;
}

var repository = args[0];
var target = args[1];
var outputPath = args.Length == 3 ? args[2] : null;
using var httpClient = new HttpClient();
var token = Environment.GetEnvironmentVariable("CIAI_GITHUB_TOKEN");

try
{
    if (long.TryParse(target, out var runId) && runId > 0)
    {
        var run = await new GitHubActionsRunClient(httpClient, token)
            .GetRunAsync(repository, runId, CancellationToken.None);
        Console.WriteLine($"Repository:  {run.Repository}");
        Console.WriteLine($"Run ID:      {run.RunId}");
        Console.WriteLine($"Workflow:    {run.WorkflowName}");
        Console.WriteLine($"Commit:      {run.HeadSha}");
        Console.WriteLine($"Status:      {run.Status}");
        Console.WriteLine($"Conclusion:  {run.Conclusion}");
        Console.WriteLine($"Updated UTC: {run.UpdatedAt:O}");
        Console.WriteLine($"Evidence:    {run.EvidenceUrl}");
        Console.WriteLine($"Successful:  {run.IsSuccessful}");
        return run.IsSuccessful ? 0 : 2;
    }

    if (target.Length != 40 || !target.All(Uri.IsHexDigit))
    {
        PrintUsage();
        return 64;
    }

    var headSha = target.ToLowerInvariant();
    var runCollector = new GitHubActionsWorkflowRunCollector(httpClient, token);
    var jobCollector = new GitHubActionsWorkflowJobCollector(httpClient, token);
    var runCollection = await runCollector.GetRunsForCommitAsync(
        repository, headSha, maxPages: 10, perPage: 100, cancellationToken: CancellationToken.None);

    var profileId = Environment.GetEnvironmentVariable("CIAI_OBSERVER_PROFILE");
    var observerProfile = CiWorkflowObserverProfile.Resolve(
        string.IsNullOrWhiteSpace(profileId) ? "ciai-default" : profileId);
    var requiredWorkflowPaths = (Environment.GetEnvironmentVariable("CIAI_REQUIRED_WORKFLOW_PATHS") ?? string.Empty)
        .Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
    var expectedWorkflowRef = Environment.GetEnvironmentVariable("CIAI_EXPECTED_WORKFLOW_REF");
    var expectedWorkflowEvent = Environment.GetEnvironmentVariable("CIAI_EXPECTED_WORKFLOW_EVENT");
    var provenanceRequired = string.Equals(
        Environment.GetEnvironmentVariable("CIAI_REQUIRE_WORKFLOW_PROVENANCE"), "true", StringComparison.OrdinalIgnoreCase);
    CiWorkflowProvenanceArtifactEvidence? workflowProvenance = null;
    if (provenanceRequired)
    {
        var archivePath = Environment.GetEnvironmentVariable("CIAI_WORKFLOW_PROVENANCE_ARCHIVE_PATH");
        var expectedWorkflowSha = Environment.GetEnvironmentVariable("CIAI_EXPECTED_WORKFLOW_SHA");
        if (requiredWorkflowPaths.Length != 1 ||
            string.IsNullOrWhiteSpace(expectedWorkflowRef) ||
            string.IsNullOrWhiteSpace(expectedWorkflowEvent) ||
            string.IsNullOrWhiteSpace(archivePath) ||
            string.IsNullOrWhiteSpace(expectedWorkflowSha))
            throw new InvalidDataException("Required workflow provenance policy is incomplete.");

        var identity = requiredWorkflowPaths[0].Split('#');
        if (identity.Length != 3 ||
            !string.Equals(identity[0], observerProfile.WorkflowPath, StringComparison.Ordinal) ||
            !long.TryParse(identity[1], out var provenanceRunId) || provenanceRunId <= 0 ||
            !int.TryParse(identity[2], out var provenanceRunAttempt) || provenanceRunAttempt <= 0)
            throw new InvalidDataException($"Required workflow identity must bind {observerProfile.WorkflowPath} to one exact run ID and attempt.");

        var exactRun = runCollection.Runs
            .Where(item => item.Run.RunId == provenanceRunId && item.RunAttempt == provenanceRunAttempt)
            .ToArray();
        if (exactRun.Length != 1)
            throw new InvalidDataException("Workflow provenance requires exactly one independently observed source run attempt.");

        var artifactName = observerProfile.ProvenanceArtifactName(provenanceRunId, provenanceRunAttempt);
        var providerArtifact = await new GitHubActionsArtifactCollector(httpClient, token)
            .GetRequiredArtifactAsync(repository, provenanceRunId, headSha, artifactName,
                cancellationToken: CancellationToken.None);
        var archiveBytes = await File.ReadAllBytesAsync(archivePath);
        workflowProvenance = CiWorkflowProvenanceArtifactReader.Read(
            archiveBytes, providerArtifact, observerProfile,
            repository, provenanceRunId, provenanceRunAttempt, headSha, headSha, headSha,
            expectedWorkflowRef, expectedWorkflowSha, expectedWorkflowEvent, expectedWorkflowRef);
    }

    CiWorkflowDefinitionTrustDecision? workflowTrustDecision = null;
    if (provenanceRequired)
    {
        if (workflowProvenance is null)
            throw new InvalidDataException("Workflow provenance is required before workflow-definition trust can be evaluated.");
        var approvedWorkflowRef = Environment.GetEnvironmentVariable("CIAI_APPROVED_WORKFLOW_REF");
        var approvedWorkflowSha = Environment.GetEnvironmentVariable("CIAI_APPROVED_WORKFLOW_SHA");
        if (string.IsNullOrWhiteSpace(approvedWorkflowRef) || string.IsNullOrWhiteSpace(approvedWorkflowSha))
            throw new InvalidDataException("Protected workflow trust policy is missing. Supply approved ref and immutable revision from trusted host configuration.");
        var trustPolicy = new CiWorkflowDefinitionTrustPolicy(
            repository, observerProfile.WorkflowPath, approvedWorkflowRef, approvedWorkflowSha);
        var runWorkflowBytes = await FetchWorkflowDefinitionAsync(
            httpClient, repository, observerProfile.WorkflowPath,
            workflowProvenance.Provenance.WorkflowSha, token);
        var approvedWorkflowBytes = await FetchWorkflowDefinitionAsync(
            httpClient, repository, observerProfile.WorkflowPath, approvedWorkflowSha, token);
        workflowTrustDecision = trustPolicy.Evaluate(
            workflowProvenance.Provenance, runWorkflowBytes, approvedWorkflowBytes);
    }

    var observedRuns = new List<object>();
    var policyEvidence = new List<CiRequiredWorkflowRunEvidence>();
    CiWorkflowJobCollection? requiredJobCollection = null;
    foreach (var observation in runCollection.Runs)
    {
        // Only collect jobs for configured required workflow identities. Unrelated workflows
        // are still listed as run observations, but malformed/skipped jobs in them cannot
        // invalidate the exact required-check evidence.
        var requiresJobEvidence = requiredWorkflowPaths.Any(required =>
        {
            var identity = required.Split('#');
            if (identity.Length == 1)
                return string.Equals(identity[0], observation.WorkflowPath, StringComparison.Ordinal);
            return identity.Length == 3 &&
                string.Equals(identity[0], observation.WorkflowPath, StringComparison.Ordinal) &&
                long.TryParse(identity[1], out var requiredRunId) &&
                int.TryParse(identity[2], out var requiredAttempt) &&
                requiredRunId == observation.Run.RunId &&
                requiredAttempt == observation.RunAttempt;
        });
        CiWorkflowJobCollection? jobs = null;
        if (requiresJobEvidence)
        {
            // Each job query is tied to the exact attempt reported for this run; retries are not blended.
            jobs = await jobCollector.GetJobsForAttemptAsync(
                repository, observation.Run.RunId, observation.RunAttempt,
                maxPages: 10, perPage: 100, cancellationToken: CancellationToken.None);
            if (provenanceRequired)
                requiredJobCollection = jobs;
        }

        var jobsComplete = jobs is not null && !jobs.IsTruncated &&
            jobs.TotalCount == jobs.Jobs.Count &&
            jobs.Jobs.Count > 0;
        var jobRows = jobs is null
            ? Array.Empty<object>()
            : jobs.Jobs.Select(job => (object)new
            {
                job.JobId,
                job.RunId,
                job.RunAttempt,
                job.StartedAt,
                job.CompletedAt,
                job.Name,
                job.Status,
                job.Conclusion,
                evidenceUrl = job.EvidenceUrl.ToString(),
                steps = job.Steps.Select(step => new
                {
                    step.Number,
                    step.Name,
                    step.Status,
                    step.Conclusion,
                    step.CompletedAt
                })
            }).ToArray();
        // Keep optional same-SHA observations in the diagnostic report, but only
        // feed explicitly selected workflow identities into the required-evidence evaluator.
        if (requiresJobEvidence)
            policyEvidence.Add(new CiRequiredWorkflowRunEvidence(
                observation.WorkflowPath, observation.Run.RunId, observation.RunAttempt,
                observation.Run.Status, observation.Run.Conclusion, jobsComplete));
        observedRuns.Add(new
        {
            run = new
            {
                observation.Run.Repository,
                observation.Run.RunId,
                observation.Run.WorkflowName,
                observation.Run.HeadSha,
                normalizedStatus = observation.Run.Status.ToString(),
                providerStatus = observation.ProviderStatus,
                normalizedConclusion = observation.Run.Conclusion.ToString(),
                observation.Run.UpdatedAt,
                evidenceUrl = observation.Run.EvidenceUrl.ToString(),
                observation.RunAttempt,
                observation.WorkflowPath,
                observation.WorkflowRef,
                observation.Event,
                observation.PullRequestNumbers
            },
            jobs = jobRows,
            jobsPagesRead = jobs?.PagesRead ?? 0,
            jobsTotalCount = jobs?.TotalCount ?? 0,
            jobsReturnedCount = jobs?.Jobs.Count ?? 0,
            jobsTruncated = jobs?.IsTruncated ?? false,
            jobsComplete
        });
    }

    CiTestResultReport? testResultReport = null;
    CiWorkflowEvidencePacketV2? workflowEvidenceV2 = null;
    if (provenanceRequired && workflowTrustDecision?.IsTrusted == true)
    {
        if (workflowProvenance is null || requiredJobCollection is null)
            throw new InvalidDataException("Exact source test-result evidence requires the trusted provenance packet and required job collection.");
        var identity = requiredWorkflowPaths[0].Split('#');
        if (identity.Length != 3 ||
            !long.TryParse(identity[1], out var sourceRunId) ||
            !int.TryParse(identity[2], out var sourceRunAttempt))
            throw new InvalidDataException("Source test-result policy does not identify one exact run attempt.");

        var testArchivePath = Environment.GetEnvironmentVariable("CIAI_TEST_RESULTS_ARCHIVE_PATH");
        if (string.IsNullOrWhiteSpace(testArchivePath))
            throw new InvalidDataException("Required source test-result archive path is not configured.");
        var testArtifactName = observerProfile.TestArtifactName(sourceRunId, sourceRunAttempt);
        var sourceProviderArtifact = await new GitHubActionsArtifactCollector(httpClient, token)
            .GetRequiredArtifactAsync(repository, sourceRunId, headSha, testArtifactName,
                cancellationToken: CancellationToken.None);
        var sourceArchiveBytes = await File.ReadAllBytesAsync(testArchivePath);
        var requiredJobPolicy = new CiRequiredJobPolicy(new[]
        {
            new CiRequiredJobDefinition(observerProfile.WorkflowPath, observerProfile.RequiredJobKey, observerProfile.RequiredJobName, testArtifactName)
        });
        var observedAt = DateTimeOffset.UtcNow;
        var evidencePacket = CiWorkflowEvidencePacket.FromCollections(
            runCollection, requiredJobCollection, sourceRunId, sourceRunAttempt,
            observedAt, workflowProvenance.Provenance, workflowTrustDecision!,
            artifactReferences: new[]
            {
                new Uri($"https://github.com/{repository}/actions/runs/{sourceRunId}/artifacts/{workflowProvenance.ProviderArtifact.ArtifactId}"),
                new Uri($"https://github.com/{repository}/actions/runs/{sourceRunId}/artifacts/{sourceProviderArtifact.ArtifactId}")
            });
        workflowEvidenceV2 = CiWorkflowEvidencePacketV2.FromPacket(
            evidencePacket,
            new[] { new CiWorkflowRequiredCheckBinding(observerProfile.RequiredJobKey, observerProfile.RequiredJobName) });
        Directory.CreateDirectory("artifacts");
        await File.WriteAllTextAsync(
            "artifacts/commit-observation.workflow-evidence-v2.json",
            workflowEvidenceV2.ToJson());
        var requiredJob = requiredJobCollection.Jobs.Single(job =>
            job.RunId == sourceRunId && job.RunAttempt == sourceRunAttempt &&
            string.Equals(job.Name, observerProfile.RequiredJobName, StringComparison.Ordinal));
        var providerBinding = CiTestResultProviderArtifactBinding.FromObservedArtifact(
            sourceProviderArtifact, evidencePacket, requiredJobPolicy, requiredJob.JobId, observerProfile.RequiredJobKey);
        var sourceArchive = CiTestResultArtifactArchive.Read(
            sourceArchiveBytes, providerBinding, observerProfile.TrxEntryName, "provenance.json");
        var source = CiTestResultArtifactSource.FromVerifiedProviderObservation(
            evidencePacket, requiredJobPolicy, providerBinding, sourceArchive, observerProfile.TestProviderLabel);
        testResultReport = CiTestResultReport.ParseAndValidate(
            sourceArchive, evidencePacket, source, requiredJobPolicy, DateTimeOffset.UtcNow);
        Directory.CreateDirectory("artifacts");
        await File.WriteAllBytesAsync("artifacts/test-results-report.json", testResultReport.ToCanonicalUtf8Bytes());
    }

    var exactRunBindingConfigured = !string.IsNullOrWhiteSpace(expectedWorkflowRef) ||
        !string.IsNullOrWhiteSpace(expectedWorkflowEvent);
    var exactRunBindingValid = !exactRunBindingConfigured ||
        CiExactWorkflowRunBindingEvaluator.IsValid(
            requiredWorkflowPaths, runCollection.Runs, repository, headSha, expectedWorkflowRef, expectedWorkflowEvent);
    var discoveryComplete = !runCollection.IsTruncated &&
        runCollection.Runs.Count == runCollection.TotalCount;
    var requiredWorkflowResults = requiredWorkflowPaths.Length == 0
        ? Array.Empty<CiRequiredWorkflowResult>()
        : CiRequiredWorkflowEvidenceEvaluator.Evaluate(requiredWorkflowPaths, policyEvidence).ToArray();
    var requiredEvidenceComplete = requiredWorkflowResults.Length > 0 &&
        requiredWorkflowResults.All(result => result.EvidenceComplete);
    var requiredWorkflowsTerminal = requiredWorkflowResults.Length > 0 &&
        requiredWorkflowResults.All(result => result.Terminal);
    var requiredWorkflowsSuccessful = requiredWorkflowResults.Length > 0 &&
        requiredWorkflowResults.All(result => result.Successful);
    var workflowProvenanceValid = !provenanceRequired || workflowProvenance is not null;
    var testResultReportValid = !provenanceRequired || testResultReport is not null;
    var requiredEvidenceDiscoveryComplete = CiRequiredWorkflowEvidenceEvaluator.IsDiscoverySufficient(
        discoveryComplete, requiredWorkflowPaths);
    var requiredWorkflowPolicyPassing = CiRequiredWorkflowEvidenceEvaluator.IsPassing(
        discoveryComplete, requiredWorkflowPaths, requiredWorkflowResults);
    var complete = requiredWorkflowPolicyPassing &&
        exactRunBindingValid && workflowProvenanceValid && testResultReportValid &&
        (!provenanceRequired || workflowEvidenceV2?.EvidenceComplete == true);
    JsonElement? workflowEvidenceV2Json = null;
    if (workflowEvidenceV2 is not null)
    {
        using var v2Document = JsonDocument.Parse(workflowEvidenceV2.ToJson());
        workflowEvidenceV2Json = v2Document.RootElement.Clone();
    }
    var workflowEvidenceV2Complete = workflowEvidenceV2?.EvidenceComplete ?? false;
    var workflowEvidenceV2Successful = workflowEvidenceV2?.IsSuccessful ?? false;
    var workflowEvidenceV2HasActionableDiagnostics = workflowEvidenceV2?.HasActionableDiagnostics ?? false;

    var report = new
    {
        schema = "ciai.commit-observation.v2",
        reportType = "read-only-workflow-observation",
        observerProfile = observerProfile.Id,
        repository,
        headSha,
        retrievedAtUtc = DateTimeOffset.UtcNow,
        discovery = new
        {
            runCollection.PagesRead,
            runCollection.TotalCount,
            runCollection.IsTruncated,
            returnedRuns = runCollection.Runs.Count
        },
        discoveryComplete,
        requiredEvidenceDiscoveryComplete,
        requiredWorkflowPolicyPassing,
        requiredWorkflowPolicy = new { configured = requiredWorkflowPaths.Length > 0, workflowIdentities = requiredWorkflowPaths },
        requiredWorkflowResults,
        exactRunBindingConfigured,
        exactRunBindingValid,
        workflowProvenance = new
        {
            required = provenanceRequired,
            valid = workflowProvenance is not null,
            providerArtifactId = workflowProvenance?.ProviderArtifact.ArtifactId,
            providerArchiveDigest = workflowProvenance?.ProviderArtifact.ProviderArchiveDigest,
            payloadSha256 = workflowProvenance?.PayloadSha256,
            payloadSizeBytes = workflowProvenance?.PayloadSizeBytes,
            workflowRef = workflowProvenance?.Provenance.WorkflowRef,
            workflowSha = workflowProvenance?.Provenance.WorkflowSha,
            eventName = workflowProvenance?.Provenance.EventName,
            eventRef = workflowProvenance?.Provenance.EventRef,
            eventSha = workflowProvenance?.Provenance.EventSha,
            checkoutRef = workflowProvenance?.Provenance.CheckoutRef,
            checkoutSha = workflowProvenance?.Provenance.CheckoutSha
        },
        workflowProvenanceValid,
        workflowEvidenceV2 = workflowEvidenceV2Json,
        workflowEvidenceV2Sha256 = workflowEvidenceV2?.PayloadSha256,
        workflowEvidenceV2Complete,
        workflowEvidenceV2Successful,
        workflowEvidenceV2HasActionableDiagnostics,
        workflowDefinitionTrust = new
        {
            evaluated = workflowTrustDecision is not null,
            trusted = workflowTrustDecision?.IsTrusted ?? false,
            reasonCode = workflowTrustDecision?.ReasonCode,
            approvedProtectedRef = workflowTrustDecision?.ApprovedProtectedRef,
            approvedProtectedRevisionSha = workflowTrustDecision?.ApprovedProtectedRevisionSha,
            observedWorkflowSha = workflowTrustDecision?.ObservedWorkflowSha,
            observedContentSha256 = workflowTrustDecision?.ObservedContentSha256,
            approvedContentSha256 = workflowTrustDecision?.ApprovedContentSha256
        },
        testResultReport = new
        {
            required = provenanceRequired,
            valid = testResultReport is not null,
            verdict = testResultReport?.Verdict.ToString(),
            reportIdentity = testResultReport?.ReportIdentity,
            reportSha256 = testResultReport?.ReportSha256,
            sourceArtifactId = testResultReport?.SourceArtifactId,
            sourceArtifactName = testResultReport?.SourceArtifactName,
            providerArchiveDigest = testResultReport?.ProviderArchiveDigest,
            archiveSizeBytes = testResultReport?.ArchiveSizeBytes,
            payloadSha256 = testResultReport?.PayloadSha256,
            payloadSizeBytes = testResultReport?.PayloadSizeBytes,
            total = testResultReport?.Total,
            passed = testResultReport?.Passed,
            failed = testResultReport?.Failed,
            skipped = testResultReport?.Skipped,
            other = testResultReport?.Other,
            reasonCodes = testResultReport?.ReasonCodes
        },
        testResultReportValid,
        requiredEvidenceComplete,
        requiredWorkflowsTerminal,
        requiredWorkflowsSuccessful,
        complete,
        note = "Observation only: this report does not certify release readiness, inspect package contents, interpret security findings, or authorize publication. API discovery completeness, required evidence completeness, required-workflow terminality, and required-workflow success are separate facts. Only explicitly required workflow identities block the policy; missing, ambiguous, non-terminal, unsuccessful, or incomplete required evidence fails closed. Set CIAI_REQUIRED_WORKFLOW_PATHS to a semicolon-separated list of exact .github/workflows/ paths, optionally suffixed with #<run-id>#<attempt>. When CIAI_EXPECTED_WORKFLOW_REF and CIAI_EXPECTED_WORKFLOW_EVENT are configured, each exact required run must also match that provider-observed workflow ref and event. Without a configured required-workflow policy, complete is false.",
        runs = observedRuns
    };

    var json = JsonSerializer.Serialize(report, new JsonSerializerOptions { WriteIndented = true });
    Console.WriteLine(json);
    if (outputPath is not null)
    {
        await File.WriteAllTextAsync(outputPath, json + Environment.NewLine);
        var markdownPath = Path.ChangeExtension(outputPath, ".md");
        var markdown = CommitObservationMarkdownRenderer.Render(json);
        await File.WriteAllTextAsync(markdownPath, markdown + Environment.NewLine);
        Console.Error.WriteLine($"JSON report written to: {Path.GetFullPath(outputPath)}");
        Console.Error.WriteLine($"Markdown report written to: {Path.GetFullPath(markdownPath)}");
    }

    // Exact required run/attempt evidence can be sufficient without complete optional inventory;
    // incomplete required evidence still fails closed. A complete observation is not a release approval.
    return complete ? 0 : 3;
}
catch (Exception exception) when (exception is HttpRequestException or InvalidDataException or ArgumentException or JsonException or IOException)
{
    Console.Error.WriteLine($"CiAi could not complete the requested observation: {exception.Message}");
    return 1;
}

static async Task<byte[]> FetchWorkflowDefinitionAsync(
    HttpClient httpClient, string repository, string workflowPath, string revision, string? token)
{
    var encodedPath = string.Join("/", workflowPath.Split('/').Select(Uri.EscapeDataString));
    using var request = new HttpRequestMessage(
        HttpMethod.Get,
        $"https://api.github.com/repos/{repository}/contents/{encodedPath}?ref={Uri.EscapeDataString(revision)}");
    request.Headers.Accept.ParseAdd("application/vnd.github+json");
    request.Headers.UserAgent.ParseAdd("TheSingularityWorkshop-CiAi-Observer");
    if (!string.IsNullOrWhiteSpace(token))
        request.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", token);
    using var response = await httpClient.SendAsync(request, CancellationToken.None);
    response.EnsureSuccessStatusCode();
    using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
    var root = document.RootElement;
    if (!root.TryGetProperty("encoding", out var encoding) ||
        !string.Equals(encoding.GetString(), "base64", StringComparison.Ordinal) ||
        !root.TryGetProperty("content", out var contentElement) ||
        string.IsNullOrWhiteSpace(contentElement.GetString()))
        throw new InvalidDataException($"GitHub did not return base64 workflow content for {repository}/{workflowPath}@{revision}.");
    var compactBase64 = string.Concat(contentElement.GetString()!.Where(character => !char.IsWhiteSpace(character)));
    return Convert.FromBase64String(compactBase64);
}

static void PrintUsage()
{
    Console.Error.WriteLine("Usage:");
    Console.Error.WriteLine("  dotnet run --project samples/TheSingularityWorkshop.CiAi.ObserveRun -- <owner/repository> <run-id>");
    Console.Error.WriteLine("  dotnet run --project samples/TheSingularityWorkshop.CiAi.ObserveRun -- <owner/repository> <full-40-character-commit-sha> [output.json]");
}
