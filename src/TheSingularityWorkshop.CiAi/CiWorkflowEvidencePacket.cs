using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace TheSingularityWorkshop.CiAi;

/// <summary>
/// Canonical v1 evidence envelope. This contract requires a separately parsed,
/// repository/run/attempt-bound workflow provenance artifact. The legacy packet is retained
/// only as unversioned raw run/job observations owned by this envelope; workflow/candidate
/// identity is authoritative only in the separately validated provenance artifact.
/// </summary>
public sealed record CiWorkflowEvidencePacket
{
    public const int CurrentContractVersion = 1;
    public const string CurrentSchema = "ciai.workflow-evidence.v1";

    private CiWorkflowEvidencePacket(
        CiWorkflowRunEvidenceObservation observedRun,
        CiWorkflowProvenanceRecord provenance,
        bool workflowDefinitionTrusted,
        bool checkoutVerified)
    {
        ObservedRun = observedRun;
        Provenance = provenance;
        WorkflowDefinitionTrusted = workflowDefinitionTrusted;
        CheckoutVerified = checkoutVerified;
        CandidateRef = provenance.CheckoutRef;
        CandidateSha = provenance.CheckoutSha;
        BlockingReasons = Array.AsReadOnly(BuildBlockingReasons().ToArray());
    }

    /// <summary>
    /// Creates v1 only from exact-run provenance already parsed by the trusted artifact retriever.
    /// The host must set workflowDefinitionTrusted only after independently matching WorkflowRef
    /// and WorkflowSha against its protected control-plane policy. This flag is not a substitute
    /// for that host-side verification.
    /// </summary>
    /// <summary>
    /// Builds v1 from the exact collected run/job attempt and a separately validated provenance
    /// artifact. The caller must obtain provenance through the trusted provider artifact boundary
    /// and apply protected workflow-definition policy before setting the trust argument.
    /// </summary>
    /// <summary>
    /// Builds evidence only after the caller has evaluated the exact workflow bytes against
    /// a protected control-plane revision. The decision must identify this exact provenance.
    /// </summary>
    public static CiWorkflowEvidencePacket FromCollections(
        CiWorkflowRunCollection runCollection,
        CiWorkflowJobCollection jobCollection,
        long runId,
        int runAttempt,
        DateTimeOffset observedAt,
        CiWorkflowProvenanceRecord provenance,
        CiWorkflowDefinitionTrustDecision trustDecision,
        CiWorkflowCandidateCheckoutEvidence? candidateCheckoutEvidence = null,
        IReadOnlyList<Uri>? artifactReferences = null,
        CiPullRequestProviderIdentity? pullRequestIdentity = null)
    {
        ArgumentNullException.ThrowIfNull(trustDecision);
        ArgumentNullException.ThrowIfNull(provenance);
        if (!trustDecision.IsFor(provenance))
            throw new InvalidDataException("Workflow trust decision does not identify this exact provenance record.");
        return FromCollections(
            runCollection, jobCollection, runId, runAttempt, observedAt, provenance,
            trustDecision.IsTrusted, candidateCheckoutEvidence, artifactReferences, pullRequestIdentity);
    }

    public static CiWorkflowEvidencePacket FromCollections(
        CiWorkflowRunCollection runCollection,
        CiWorkflowJobCollection jobCollection,
        long runId,
        int runAttempt,
        DateTimeOffset observedAt,
        CiWorkflowProvenanceRecord provenance,
        bool workflowDefinitionTrusted,
        CiWorkflowCandidateCheckoutEvidence? candidateCheckoutEvidence = null,
        IReadOnlyList<Uri>? artifactReferences = null,
        CiPullRequestProviderIdentity? pullRequestIdentity = null)
    {
        ArgumentNullException.ThrowIfNull(runCollection);
        ArgumentNullException.ThrowIfNull(jobCollection);
        ArgumentNullException.ThrowIfNull(provenance);
        if (runId <= 0) throw new ArgumentOutOfRangeException(nameof(runId));
        if (runAttempt <= 0) throw new ArgumentOutOfRangeException(nameof(runAttempt));

        if (!string.Equals(runCollection.Repository, jobCollection.Repository, StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Run and job collections belong to different repositories.");
        if (jobCollection.RunId != runId || jobCollection.RunAttempt != runAttempt)
            throw new InvalidDataException("Job collection does not identify the requested run attempt.");

        var matchingRuns = runCollection.Runs
            .Where(item => item.Run.RunId == runId && item.RunAttempt == runAttempt)
            .ToArray();
        if (matchingRuns.Length != 1)
            throw new InvalidDataException("Run collection must contain exactly one observation for the requested run attempt.");

        var observation = matchingRuns[0];
        if (!string.Equals(observation.Run.Repository, runCollection.Repository, StringComparison.OrdinalIgnoreCase) ||
            !string.Equals(observation.Run.HeadSha, runCollection.HeadSha, StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Run observation does not match the collection repository and exact provider head SHA.");

        var workflowRefSeparator = provenance.WorkflowRef.LastIndexOf('@');
        if (workflowRefSeparator <= 0)
            throw new InvalidDataException("Validated workflow provenance does not contain a full workflow ref.");
        var provenanceWorkflowRef = provenance.WorkflowRef[(workflowRefSeparator + 1)..];
        var providerWorkflowRef = matchingRuns[0].WorkflowRef;
        if (string.IsNullOrWhiteSpace(providerWorkflowRef) ||
            !string.Equals(providerWorkflowRef, provenanceWorkflowRef, StringComparison.Ordinal))
            throw new InvalidDataException("Workflow provenance ref does not match the independently observed GitHub workflow ref.");
        var jobsComplete = !jobCollection.IsTruncated && jobCollection.TotalCount == jobCollection.Jobs.Count;
        // This packet is scoped to the uniquely selected run ID + attempt above. The
        // completeness of the optional same-SHA workflow inventory is reported separately;
        // an unrelated in-progress observer run must not invalidate this exact run's evidence.
        var discoveryComplete = matchingRuns.Length == 1;
        var observedRun = new CiWorkflowRunEvidenceObservation(
            observation.Run.Repository,
            observation.WorkflowPath,
            observation.Run.RunId,
            observation.RunAttempt,
            providerWorkflowRef!,
            observation.Run.HeadSha,
            observation.Event,
            observation.Run.WorkflowName,
            observation.Run.Status,
            observation.Run.Conclusion,
            observation.Run.EvidenceUrl,
            observedAt,
            jobCollection.Jobs,
            discoveryComplete,
            jobsComplete,
            artifactReferences,
            candidateCheckoutEvidence);

        if (provenance.PullRequest is not null)
        {
            var providerPullRequests = observation.PullRequestIdentities
                .Where(item => item.Number == provenance.PullRequest.Number).ToArray();
            if (observation.PullRequestIdentitiesComplete && providerPullRequests.Length == 1)
                observedRun = observedRun with { ProviderPullRequestObservation = providerPullRequests[0] };

            if (pullRequestIdentity is not null)
            {
                if (!observation.PullRequestIdentitiesComplete ||
                    !pullRequestIdentity.Matches(provenance) ||
                    providerPullRequests.Length != 1 ||
                    !pullRequestIdentity.Matches(providerPullRequests[0]))
                    throw new InvalidDataException("Supplied pull-request merge identity does not match the provider's exact head/base observation.");
                observedRun = observedRun with { ProviderPullRequestIdentity = pullRequestIdentity };
            }
        }
        else if (pullRequestIdentity is not null)
            throw new InvalidDataException("Pull-request provider identity was supplied for a non-pull-request run.");

        return FromValidatedProvenance(
            observedRun,
            provenance,
            workflowDefinitionTrusted,
            candidateCheckoutEvidence);
    }

    /// <summary>Builds evidence using a trust decision produced by the protected workflow-definition policy.</summary>
    public static CiWorkflowEvidencePacket FromValidatedProvenance(
        CiWorkflowRunEvidenceObservation observedRun,
        CiWorkflowProvenanceRecord provenance,
        CiWorkflowDefinitionTrustDecision trustDecision,
        CiPullRequestProviderIdentity? pullRequestIdentity = null,
        CiWorkflowCandidateCheckoutEvidence? candidateCheckoutEvidence = null)
    {
        ArgumentNullException.ThrowIfNull(trustDecision);
        ArgumentNullException.ThrowIfNull(provenance);
        if (!trustDecision.IsFor(provenance))
            throw new InvalidDataException("Workflow trust decision does not identify this exact provenance record.");
        if (provenance.PullRequest is not null && pullRequestIdentity is not null)
        {
            if (!pullRequestIdentity.Matches(provenance) ||
                observedRun.ProviderPullRequestObservation is null ||
                !pullRequestIdentity.Matches(observedRun.ProviderPullRequestObservation))
                throw new InvalidDataException("Pull-request merge identity does not match the independently observed provider head/base facts.");
            observedRun = observedRun with { ProviderPullRequestIdentity = pullRequestIdentity };
        }
        else if (provenance.PullRequest is null && pullRequestIdentity is not null)
            throw new InvalidDataException("Pull-request provider identity was supplied for a non-pull-request run.");

        var pullRequestIdentityVerified = provenance.PullRequest is null ||
            observedRun.ProviderPullRequestObservation is not null &&
            observedRun.ProviderPullRequestIdentity is not null &&
            observedRun.ProviderPullRequestIdentity.Matches(provenance) &&
            observedRun.ProviderPullRequestIdentity.Matches(observedRun.ProviderPullRequestObservation);
        if (trustDecision.IsTrusted && !pullRequestIdentityVerified)
            throw new InvalidDataException("A trusted pull-request verdict requires independently verified head, base, merge commit, and merge-parent identities.");
        return FromValidatedProvenance(observedRun, provenance, trustDecision.IsTrusted, candidateCheckoutEvidence);
    }

    public static CiWorkflowEvidencePacket FromValidatedProvenance(
        CiWorkflowRunEvidenceObservation observedRun,
        CiWorkflowProvenanceRecord provenance,
        bool workflowDefinitionTrusted,
        CiWorkflowCandidateCheckoutEvidence? candidateCheckoutEvidence = null)
    {
        ArgumentNullException.ThrowIfNull(observedRun);
        ArgumentNullException.ThrowIfNull(provenance);

        if (!string.Equals(observedRun.Repository, provenance.Repository, StringComparison.OrdinalIgnoreCase) ||
            observedRun.RunId != provenance.RunId ||
            observedRun.RunAttempt != provenance.RunAttempt)
            throw new InvalidDataException("Workflow provenance does not identify the exact observed repository, run, and attempt.");

        // GitHub reports the PR source head in workflow-run head_sha, while a pull_request
        // workflow executes against the synthetic merge commit. Preserve both provider identities.
        var providerPullRequestMatches = provenance.PullRequest is null ||
            observedRun.ProviderPullRequestObservation is not null &&
            observedRun.ProviderPullRequestObservation.Number == provenance.PullRequest.Number &&
            string.Equals(observedRun.ProviderPullRequestObservation.HeadRef, provenance.PullRequest.HeadRef, StringComparison.Ordinal) &&
            string.Equals(observedRun.ProviderPullRequestObservation.HeadSha, provenance.PullRequest.HeadSha, StringComparison.OrdinalIgnoreCase) &&
            string.Equals(observedRun.ProviderPullRequestObservation.BaseRef, provenance.PullRequest.BaseRef, StringComparison.Ordinal) &&
            string.Equals(observedRun.ProviderPullRequestObservation.BaseSha, provenance.PullRequest.BaseSha, StringComparison.OrdinalIgnoreCase);
        var providerHeadMatches = provenance.PullRequest is null
            ? string.Equals(observedRun.WorkflowSha, provenance.EventSha, StringComparison.OrdinalIgnoreCase)
            : providerPullRequestMatches &&
              string.Equals(observedRun.WorkflowSha, provenance.PullRequest.HeadSha, StringComparison.OrdinalIgnoreCase);
        if (provenance.PullRequest is null && !providerHeadMatches)
            throw new InvalidDataException("Workflow provenance does not match the independently observed provider head identity.");

        var pullRequestIdentityVerified = provenance.PullRequest is null ||
            providerPullRequestMatches &&
            observedRun.ProviderPullRequestIdentity is not null &&
            observedRun.ProviderPullRequestIdentity.Matches(provenance) &&
            observedRun.ProviderPullRequestObservation is not null &&
            observedRun.ProviderPullRequestIdentity.Matches(observedRun.ProviderPullRequestObservation);

        if (!string.Equals(observedRun.WorkflowPath, provenance.WorkflowPath, StringComparison.Ordinal))
            throw new InvalidDataException("Workflow provenance path does not match the observed workflow path.");

        if (!string.Equals(observedRun.Event, provenance.EventName, StringComparison.Ordinal))
            throw new InvalidDataException("Workflow provenance event name does not match the observed run event.");

        bool checkoutVerified;
        if (string.Equals(provenance.EventName, "workflow_dispatch", StringComparison.Ordinal) &&
            candidateCheckoutEvidence is not null)
        {
            if (!string.Equals(candidateCheckoutEvidence.CandidateRef, provenance.CheckoutRef, StringComparison.Ordinal) ||
                !string.Equals(candidateCheckoutEvidence.CandidateSha, provenance.CheckoutSha, StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("Candidate checkout evidence does not match the independently recorded checkout ref and SHA.");

            // The internal job observation is used only to corroborate the named resolution and
            // verification steps. The actual ref/SHA comes exclusively from the v1 provenance artifact.
            checkoutVerified = observedRun.CandidateCheckoutVerified;
        }
        else
        {
            if (candidateCheckoutEvidence is not null)
                throw new InvalidDataException("Separate candidate checkout evidence is valid only for workflow_dispatch.");

            // For ordinary push/PR runs the actual checkout must equal the event commit.
            // PR event SHA is normally the merge commit, not the PR source head SHA.
            checkoutVerified =
                string.Equals(provenance.CheckoutRef, provenance.EventRef, StringComparison.Ordinal) &&
                string.Equals(provenance.CheckoutSha, provenance.EventSha, StringComparison.OrdinalIgnoreCase);
        }

        if (provenance.PullRequest is not null)
            checkoutVerified = checkoutVerified && providerHeadMatches && pullRequestIdentityVerified;

        return new CiWorkflowEvidencePacket(
            observedRun, provenance, workflowDefinitionTrusted, checkoutVerified);
    }

    public int ContractVersion => CurrentContractVersion;
    public string Schema => CurrentSchema;
    public CiWorkflowRunEvidenceObservation ObservedRun { get; }
    public CiWorkflowProvenanceRecord Provenance { get; }
    public bool WorkflowDefinitionTrusted { get; }
    public string CandidateRef { get; }
    public string CandidateSha { get; }
    public bool CheckoutVerified { get; }
    public bool PullRequestIdentityVerified => Provenance.PullRequest is null ||
        ObservedRun.ProviderPullRequestObservation is not null &&
        ObservedRun.ProviderPullRequestIdentity is not null &&
        ObservedRun.ProviderPullRequestIdentity.Matches(Provenance) &&
        ObservedRun.ProviderPullRequestIdentity.Matches(ObservedRun.ProviderPullRequestObservation);
    public bool EvidenceComplete => ObservedRun.EvidenceComplete;
    public bool IsSuccessful =>
        WorkflowDefinitionTrusted &&
        CheckoutVerified &&
        EvidenceComplete &&
        ObservedRun.Conclusion == CiRunConclusion.Success &&
        ObservedRun.Jobs.All(job => job.Status == "completed" && job.Conclusion == "success");

    public IReadOnlyList<string> BlockingReasons { get; }

    /// <summary>
    /// Serializes the v1 envelope without persisting the host's workflow-trust decision.
    /// Trust must be re-evaluated by the host whenever the durable packet is reloaded.
    /// </summary>
    public string ToJson(bool indented = true)
    {
        var pullRequest = Provenance.PullRequest is null ? null : new
        {
            number = Provenance.PullRequest.Number,
            head = new { @ref = Provenance.PullRequest.HeadRef, sha = Provenance.PullRequest.HeadSha },
            @base = new { @ref = Provenance.PullRequest.BaseRef, sha = Provenance.PullRequest.BaseSha }
        };
        var provenance = new
        {
            schema = CiWorkflowProvenanceRecord.CurrentSchema,
            repository = Provenance.Repository,
            runId = Provenance.RunId,
            runAttempt = Provenance.RunAttempt,
            workflow = new { @ref = Provenance.WorkflowRef, sha = Provenance.WorkflowSha },
            @event = new
            {
                name = Provenance.EventName,
                @ref = Provenance.EventRef,
                sha = Provenance.EventSha,
                pullRequest
            },
            checkout = new { @ref = Provenance.CheckoutRef, sha = Provenance.CheckoutSha }
        };
        var observedRun = JsonSerializer.SerializeToElement(ObservedRun, ObservationJsonOptions);
        var envelope = new
        {
            contractVersion = CurrentContractVersion,
            schema = CurrentSchema,
            observedRun,
            provenance
        };
        return JsonSerializer.Serialize(envelope, new JsonSerializerOptions { WriteIndented = indented });
    }

    /// <summary>
    /// Reloads v1 evidence after revalidating the embedded provenance payload. The caller must
    /// independently re-check protected workflow-definition policy and supply that result;
    /// the trust decision is deliberately not serialized as self-authenticating evidence.
    /// </summary>
    public static CiWorkflowEvidencePacket FromJson(
        string json,
        string expectedRepository,
        long expectedRunId,
        int expectedRunAttempt,
        string expectedPacketSha256,
        bool workflowDefinitionTrusted)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(json);
        ArgumentException.ThrowIfNullOrWhiteSpace(expectedPacketSha256);
        if (expectedPacketSha256.Length != 64 || !expectedPacketSha256.All(Uri.IsHexDigit))
            throw new ArgumentException("Expected packet digest must be a full SHA-256 hexadecimal value.", nameof(expectedPacketSha256));
        var jsonBytes = System.Text.Encoding.UTF8.GetBytes(json);
        var actualPacketDigest = SHA256.HashData(jsonBytes);
        if (!CryptographicOperations.FixedTimeEquals(
            actualPacketDigest, Convert.FromHexString(expectedPacketSha256)))
            throw new InvalidDataException("Evidence packet v1 content digest does not match the trusted durable-store value.");

        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;
        ValidateNoDuplicateProperties(root);
        if (root.ValueKind != JsonValueKind.Object ||
            !root.TryGetProperty("contractVersion", out var version) ||
            !version.TryGetInt32(out var parsedVersion) ||
            parsedVersion != CurrentContractVersion ||
            !root.TryGetProperty("schema", out var schema) ||
            schema.ValueKind != JsonValueKind.String ||
            !string.Equals(schema.GetString(), CurrentSchema, StringComparison.Ordinal) ||
            !root.TryGetProperty("observedRun", out var observedRunElement) ||
            observedRunElement.ValueKind != JsonValueKind.Object ||
            !root.TryGetProperty("provenance", out var provenanceElement) ||
            provenanceElement.ValueKind != JsonValueKind.Object)
            throw new InvalidDataException("Evidence packet v1 contract version or schema is unsupported.");

        var observedRun = JsonSerializer.Deserialize<CiWorkflowRunEvidenceObservation>(
            observedRunElement.GetRawText(), ObservationJsonOptions)
            ?? throw new InvalidDataException("Evidence packet v1 observed-run data produced no observation.");
        var provenanceBytes = JsonSerializer.SerializeToUtf8Bytes(provenanceElement);
        var provenance = CiWorkflowProvenanceRecord.ParseAndValidate(
            provenanceBytes,
            expectedRepository,
            expectedRunId,
            expectedRunAttempt,
            Convert.ToHexString(SHA256.HashData(provenanceBytes)));

        return FromValidatedProvenance(
            observedRun,
            provenance,
            workflowDefinitionTrusted,
            observedRun.CandidateCheckoutEvidence);
    }

    /// <summary>Reloads evidence using a host-issued protected workflow trust decision.</summary>
    public static CiWorkflowEvidencePacket FromJson(
        string json,
        string expectedRepository,
        long expectedRunId,
        int expectedRunAttempt,
        string expectedPacketSha256,
        CiWorkflowDefinitionTrustDecision trustDecision,
        CiPullRequestProviderIdentity? pullRequestIdentity = null)
    {
        ArgumentNullException.ThrowIfNull(trustDecision);
        var observed = FromJson(
            json, expectedRepository, expectedRunId, expectedRunAttempt,
            expectedPacketSha256, workflowDefinitionTrusted: false);
        return FromValidatedProvenance(
            observed.ObservedRun,
            observed.Provenance,
            trustDecision,
            pullRequestIdentity,
            observed.ObservedRun.CandidateCheckoutEvidence);
    }

    private static JsonSerializerOptions ObservationJsonOptions => new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) }
    };

    private static void ValidateNoDuplicateProperties(JsonElement element)
    {
        if (element.ValueKind == JsonValueKind.Object)
        {
            var names = new HashSet<string>(StringComparer.Ordinal);
            foreach (var property in element.EnumerateObject())
            {
                if (!names.Add(property.Name))
                    throw new InvalidDataException($"Evidence packet v1 contains duplicate property '{property.Name}'.");
                ValidateNoDuplicateProperties(property.Value);
            }
        }
        else if (element.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in element.EnumerateArray())
                ValidateNoDuplicateProperties(item);
        }
    }

    private IEnumerable<string> BuildBlockingReasons()
    {
        foreach (var reason in ObservedRun.BlockingReasons)
        {
            // the observation's candidate checkout bit is not authoritative for v1; replace it with
            // the independently checked provenance result below.
            if (!string.Equals(reason, "candidate.checkout-unverified", StringComparison.Ordinal))
                yield return reason;
        }

        if (!WorkflowDefinitionTrusted)
            yield return "workflow.definition-untrusted";
        if (Provenance.PullRequest is not null && !PullRequestIdentityVerified)
            yield return "pull-request.provider-identity-unverified";
        if (!CheckoutVerified)
            yield return "candidate.checkout-unverified";
    }
}
