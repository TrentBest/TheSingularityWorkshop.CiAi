using System.Security.Cryptography;
using System.Text;
using TheSingularityWorkshop.CiAi;

internal static class CiWorkflowEvidencePacketTests
{
    private const string EventSha = "bbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbb";
    private const string ProviderHeadSha = "cccccccccccccccccccccccccccccccccccccccc";
    private const string CheckoutSha = EventSha;
    private const string WorkflowSha = "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa";

    public static int Run()
    {
        var provenanceBytes = Encoding.UTF8.GetBytes(CreateProvenance());
        var provenance = CiWorkflowProvenanceRecord.ParseAndValidate(
            provenanceBytes, "TrentBest/CiAi", 42, 2,
            Convert.ToHexString(SHA256.HashData(provenanceBytes)));

        var trusted = CiWorkflowEvidencePacket.FromValidatedProvenance(
            CreateObservedRun(), provenance, workflowDefinitionTrusted: true);
        Assert(trusted.ContractVersion == 1 && trusted.Schema == CiWorkflowEvidencePacket.CurrentSchema,
            "V1 workflow-evidence schema identity was not emitted");
        Assert(trusted.Provenance.WorkflowSha == WorkflowSha &&
            trusted.Provenance.EventSha == EventSha &&
            trusted.Provenance.CheckoutSha == CheckoutSha &&
            trusted.CandidateSha == CheckoutSha && trusted.CheckoutVerified && trusted.IsSuccessful,
            "V1 contract did not preserve independent workflow, event, and checkout identities");

        var serialized = trusted.ToJson();
        var serializedAgain = trusted.ToJson();
        var compactSerialized = trusted.ToJson(indented: false);
        var compactSerializedAgain = trusted.ToJson(indented: false);
        Assert(string.Equals(serialized, serializedAgain, StringComparison.Ordinal) &&
            string.Equals(compactSerialized, compactSerializedAgain, StringComparison.Ordinal),
            "V1 packet serialization is not deterministic for an unchanged observation");
        var expectedPayloadDigest = Convert.ToHexString(SHA256.HashData(
            Encoding.UTF8.GetBytes(compactSerialized))).ToLowerInvariant();
        Assert(string.Equals(trusted.PayloadSha256, expectedPayloadDigest, StringComparison.Ordinal),
            "V1 packet digest does not match the canonical compact UTF-8 serialization");
        using (var document = System.Text.Json.JsonDocument.Parse(serialized))
        {
            var observedRun = document.RootElement.GetProperty("observedRun");
            Assert(!observedRun.TryGetProperty("schema", out _) &&
                !observedRun.TryGetProperty("contractVersion", out _),
                "raw run/job observations exposed a second independently versioned contract");
            Assert(observedRun.TryGetProperty("jobs", out _) &&
                observedRun.TryGetProperty("runId", out _),
                "canonical V1 envelope omitted raw run/job observation facts");
        }
        var serializedBytes = Encoding.UTF8.GetBytes(serialized);
        var packetDigest = Convert.ToHexString(SHA256.HashData(serializedBytes));
        var trustPolicy = new CiWorkflowDefinitionTrustPolicy(
            "TrentBest/CiAi", ".github/workflows/ci.yml",
            "refs/heads/development", "dddddddddddddddddddddddddddddddddddddddd");
        var approvedWorkflow = Encoding.UTF8.GetBytes("name: CI\\non: [push]\\n");
        var trustDecision = trustPolicy.Evaluate(provenance, approvedWorkflow, approvedWorkflow);
        var wrongWorkflowRefBytes = Encoding.UTF8.GetBytes(CreateProvenance().Replace(
            "TrentBest/CiAi/.github/workflows/ci.yml@refs/heads/development",
            "TrentBest/CiAi/.github/workflows/ci.yml@refs/heads/master",
            StringComparison.Ordinal));
        var wrongWorkflowRefProvenance = CiWorkflowProvenanceRecord.ParseAndValidate(
            wrongWorkflowRefBytes, "TrentBest/CiAi", 42, 2,
            Convert.ToHexString(SHA256.HashData(wrongWorkflowRefBytes)));
        var wrongWorkflowRefDecision = trustPolicy.Evaluate(
            wrongWorkflowRefProvenance, approvedWorkflow, approvedWorkflow);
        Assert(!wrongWorkflowRefDecision.IsTrusted &&
            wrongWorkflowRefDecision.ReasonCode == "workflow-definition.identity-mismatch",
            "protected workflow policy trusted provenance from a ref other than its configured protected ref");
        var roundTrip = CiWorkflowEvidencePacket.FromJson(
            serialized, "TrentBest/CiAi", 42, 2, packetDigest, trustDecision,
            new CiPullRequestProviderIdentity(
                17, "feature/fix", ProviderHeadSha,
                "development", "dddddddddddddddddddddddddddddddddddddddd",
                EventSha, new[] { ProviderHeadSha, "dddddddddddddddddddddddddddddddddddddddd" }));
        Assert(roundTrip.IsSuccessful && roundTrip.Provenance.WorkflowSha == WorkflowSha &&
            roundTrip.CandidateSha == CheckoutSha && roundTrip.PullRequestIdentityVerified,
            "V1 durable round-trip lost host-issued trust or independently verified PR identity");

        var (runCollection, jobCollection) = CreateCollections();
        var factoryPacket = CiWorkflowEvidencePacket.FromCollections(
            runCollection, jobCollection, 42, 2, DateTimeOffset.Parse("2026-10-31T01:02:00Z"),
            provenance, trustDecision,
            pullRequestIdentity: new CiPullRequestProviderIdentity(
                17, "feature/fix", ProviderHeadSha,
                "development", "dddddddddddddddddddddddddddddddddddddddd",
                EventSha, new[] { ProviderHeadSha, "dddddddddddddddddddddddddddddddddddddddd" }));
        Assert(factoryPacket.IsSuccessful && factoryPacket.Provenance.WorkflowSha == WorkflowSha,
            "V1 collection factory did not preserve the independently observed workflow ref");

        // A uniquely selected exact run remains complete even when the optional same-SHA
        // inventory is truncated and contains an unrelated in-progress observer run.
        var observerSnapshot = new CiRunSnapshot(
            "TrentBest/CiAi", 99, "CiAi exact-commit observer", ProviderHeadSha,
            CiRunStatus.InProgress, CiRunConclusion.None,
            new Uri("https://github.com/TrentBest/CiAi/actions/runs/99"),
            DateTimeOffset.Parse("2026-10-31T01:01:30Z"));
        var observerObservation = runCollection.Runs[0] with
        {
            Run = observerSnapshot,
            RunAttempt = 1,
            WorkflowPath = ".github/workflows/ciai-evidence.yml",
            Event = "push",
            PullRequestNumbers = Array.Empty<int>(),
            WorkflowRef = "refs/heads/development",
            PullRequestIdentities = Array.Empty<CiProviderPullRequestObservation>()
        };
        var partialInventory = runCollection with
        {
            Runs = new[] { runCollection.Runs[0], observerObservation },
            TotalCount = 3,
            IsTruncated = true
        };
        var exactRunPacket = CiWorkflowEvidencePacket.FromCollections(
            partialInventory, jobCollection, 42, 2,
            DateTimeOffset.Parse("2026-10-31T01:02:00Z"),
            provenance, trustDecision,
            pullRequestIdentity: new CiPullRequestProviderIdentity(
                17, "feature/fix", ProviderHeadSha,
                "development", "dddddddddddddddddddddddddddddddddddddddd",
                EventSha, new[] { ProviderHeadSha, "dddddddddddddddddddddddddddddddddddddddd" }));
        Assert(exactRunPacket.ObservedRun.DiscoveryComplete && exactRunPacket.IsSuccessful,
            "an unrelated in-progress observer and truncated optional inventory must not invalidate exact source-run evidence");

        var exactRunObservation = CiWorkflowRunEvidenceObservation.FromCollections(
            partialInventory, jobCollection, 42, 2,
            DateTimeOffset.Parse("2026-10-31T01:02:00Z"));
        Assert(exactRunObservation.DiscoveryComplete && exactRunObservation.IsSuccessful,
            "raw exact-run observation must remain complete when unrelated optional inventory is incomplete");
        var requiredCheckBindings = new[]
        {
            new CiWorkflowRequiredCheckBinding("build-and-test", "build-and-test")
        };
        var boundPacket = factoryPacket.WithRequiredChecks(requiredCheckBindings);
        Assert(boundPacket.Schema == CiWorkflowEvidencePacket.CurrentSchema &&
            boundPacket.EvidenceComplete && boundPacket.IsSuccessful &&
            boundPacket.RequiredChecks.Single().State == "observed",
            "canonical V1 did not bind the registered required check to exact provider-observed job evidence");

        var boundJson = boundPacket.ToJson(indented: false);
        var boundReloaded = CiWorkflowEvidencePacket.FromJson(
            boundJson, "TrentBest/CiAi", 42, 2, boundPacket.PayloadSha256,
            workflowDefinitionTrusted: false, expectedRequiredChecks: requiredCheckBindings);
        Assert(boundReloaded.RequiredChecks.SequenceEqual(boundPacket.RequiredChecks) &&
            !boundReloaded.WorkflowDefinitionTrusted && !boundReloaded.IsSuccessful,
            "V1 durable round-trip restored workflow trust or changed required-check observations");

        var missingRequiredCheck = factoryPacket.WithRequiredChecks(
            new[] { new CiWorkflowRequiredCheckBinding("required-build", "required-build") });
        Assert(!missingRequiredCheck.EvidenceComplete && !missingRequiredCheck.IsSuccessful &&
            missingRequiredCheck.RequiredChecks.Single().State == "missing",
            "V1 missing required-check evidence did not fail closed");

        var outboxDirectory = Path.Combine(Path.GetTempPath(), "ciai-V1-outbox-" + Guid.NewGuid().ToString("N"));
        try
        {
            var outbox = new FileCiWorkflowEvidenceOutbox(Path.Combine(outboxDirectory, "evidence.jsonl"));
            var delivery = new CiWorkflowEvidenceDelivery("run-42-attempt-2", boundPacket);
            Assert(outbox.Enqueue(delivery) == CiWorkflowEvidenceEnqueueOutcome.Enqueued &&
                outbox.Enqueue(delivery) == CiWorkflowEvidenceEnqueueOutcome.Duplicate,
                "V1 outbox did not durably deduplicate the exact delivery");
            var pending = outbox.ReadPending(requiredCheckBindings);
            Assert(pending.Count == 1 && !pending[0].Packet.WorkflowDefinitionTrusted &&
                outbox.ReadPending(requiredCheckBindings,
                    new HashSet<string>(StringComparer.Ordinal) { delivery.DeliveryId }).Count == 0,
                "V1 outbox reload restored trust or ignored the acknowledged-delivery filter");
            Throws<InvalidDataException>(() => outbox.ReadPending(
                new[] { new CiWorkflowRequiredCheckBinding("changed-policy", "different required job") }));
        }
        finally
        {
            if (Directory.Exists(outboxDirectory)) Directory.Delete(outboxDirectory, recursive: true);
        }
        var structuralFactoryPacket = CiWorkflowEvidencePacket.FromCollections(
            runCollection, jobCollection, 42, 2, DateTimeOffset.Parse("2026-10-31T01:02:00Z"),
            provenance, workflowDefinitionTrusted: false);
        Assert(!structuralFactoryPacket.IsSuccessful && !structuralFactoryPacket.CheckoutVerified &&
            !structuralFactoryPacket.PullRequestIdentityVerified &&
            structuralFactoryPacket.BlockingReasons.Contains("pull-request.provider-identity-unverified"),
            "PR collection without merge-parent verification was not retained as structural, non-actionable evidence");
        var mismatchedWorkflowRefCollection = runCollection with
        {
            Runs = new[]
            {
                runCollection.Runs[0] with { WorkflowRef = "refs/heads/master" }
            }
        };
        Throws<InvalidDataException>(() => CiWorkflowEvidencePacket.FromCollections(
            mismatchedWorkflowRefCollection, jobCollection, 42, 2,
            DateTimeOffset.Parse("2026-10-31T01:02:00Z"),
            provenance, workflowDefinitionTrusted: true));
        var missingWorkflowRefCollection = runCollection with
        {
            Runs = new[]
            {
                runCollection.Runs[0] with { WorkflowRef = null }
            }
        };
        Throws<InvalidDataException>(() => CiWorkflowEvidencePacket.FromCollections(
            missingWorkflowRefCollection, jobCollection, 42, 2,
            DateTimeOffset.Parse("2026-10-31T01:02:00Z"),
            provenance, workflowDefinitionTrusted: true));
        var missingProviderRefTrustedPacket = CiWorkflowEvidencePacket.FromCollections(
            missingWorkflowRefCollection, jobCollection, 42, 2,
            DateTimeOffset.Parse("2026-10-31T01:02:00Z"),
            provenance, trustDecision,
            pullRequestIdentity: new CiPullRequestProviderIdentity(
                17, "feature/fix", ProviderHeadSha,
                "development", "dddddddddddddddddddddddddddddddddddddddd",
                EventSha, new[] { ProviderHeadSha, "dddddddddddddddddddddddddddddddddddddddd" }));
        Assert(missingProviderRefTrustedPacket.IsSuccessful &&
            missingProviderRefTrustedPacket.ObservedRun.WorkflowRef == "refs/heads/development",
            "provider omission of path@ref was not resolved from the matching protected-ref trust decision");

        var dispatchBytes = Encoding.UTF8.GetBytes(CreateDispatchProvenance());
        var dispatchProvenance = CiWorkflowProvenanceRecord.ParseAndValidate(
            dispatchBytes, "TrentBest/CiAi", 42, 2,
            Convert.ToHexString(SHA256.HashData(dispatchBytes)));
        var candidateEvidence = new CiWorkflowCandidateCheckoutEvidence(
            "refs/heads/feature/candidate", "ffffffffffffffffffffffffffffffffffffffff",
            "contract", "Resolve optional branch target to an immutable commit",
            "Verify checkout provenance");
        var dispatchPacket = CiWorkflowEvidencePacket.FromValidatedProvenance(
            CreateDispatchObservedRun(candidateEvidence), dispatchProvenance,
            workflowDefinitionTrusted: true, candidateCheckoutEvidence: candidateEvidence);
        Assert(dispatchPacket.IsSuccessful &&
            dispatchPacket.CandidateRef == "refs/heads/feature/candidate" &&
            dispatchPacket.CandidateSha == "ffffffffffffffffffffffffffffffffffffffff",
            "trusted dispatch candidate checkout was not independently retained");
        var reloadedWithoutTrust = CiWorkflowEvidencePacket.FromJson(
            serialized, "TrentBest/CiAi", 42, 2, packetDigest, workflowDefinitionTrusted: false);
        Assert(!reloadedWithoutTrust.IsSuccessful,
            "durable packet restored workflow trust without a host policy decision");
        Throws<InvalidDataException>(() => CiWorkflowEvidencePacket.FromJson(
            serialized, "TrentBest/CiAi", 42, 2, new string('0', 64), workflowDefinitionTrusted: true));

        var untrusted = CiWorkflowEvidencePacket.FromValidatedProvenance(
            CreateObservedRun(), provenance, workflowDefinitionTrusted: false);
        Assert(!untrusted.IsSuccessful &&
            untrusted.BlockingReasons.Contains("workflow.definition-untrusted"),
            "untrusted workflow definition was accepted as successful");

        var wrongEventShaJson = CreateProvenance();
        var eventStart = wrongEventShaJson.IndexOf("\"event\": {", StringComparison.Ordinal);
        var eventShaToken = "\"sha\": \"" + EventSha + "\"";
        var eventShaStart = wrongEventShaJson.IndexOf(eventShaToken, eventStart, StringComparison.Ordinal);
        wrongEventShaJson = wrongEventShaJson.Remove(eventShaStart, eventShaToken.Length)
            .Insert(eventShaStart, "\"sha\": \"eeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeee\"");
        var wrongEventShaBytes = Encoding.UTF8.GetBytes(wrongEventShaJson);
        var wrongEventShaProvenance = CiWorkflowProvenanceRecord.ParseAndValidate(
            wrongEventShaBytes, "TrentBest/CiAi", 42, 2,
            Convert.ToHexString(SHA256.HashData(wrongEventShaBytes)));
        var wrongEventShaPacket = CiWorkflowEvidencePacket.FromValidatedProvenance(
            CreateObservedRun(), wrongEventShaProvenance, workflowDefinitionTrusted: true);
        Assert(!wrongEventShaPacket.CheckoutVerified && !wrongEventShaPacket.IsSuccessful &&
            wrongEventShaPacket.BlockingReasons.Contains("pull-request.provider-identity-unverified"),
            "a mismatched PR merge/event SHA was not retained as structurally observed but non-actionable");

        Throws<InvalidDataException>(() => CiWorkflowEvidencePacket.FromValidatedProvenance(
            CreateObservedRun(runId: 43), provenance, workflowDefinitionTrusted: true));
        Throws<InvalidDataException>(() => CiWorkflowEvidencePacket.FromValidatedProvenance(
            CreateObservedRun(workflowPath: ".github/workflows/other.yml"),
            provenance, workflowDefinitionTrusted: true));

        var mismatchedCheckoutJson = CreateProvenance();
        var checkoutStart = mismatchedCheckoutJson.IndexOf("\"checkout\": {", StringComparison.Ordinal);
        var checkoutShaToken = "\"sha\": \"" + CheckoutSha + "\"";
        var checkoutShaStart = mismatchedCheckoutJson.IndexOf(checkoutShaToken, checkoutStart, StringComparison.Ordinal);
        mismatchedCheckoutJson = mismatchedCheckoutJson.Remove(checkoutShaStart, checkoutShaToken.Length)
            .Insert(checkoutShaStart, "\"sha\": \"cccccccccccccccccccccccccccccccccccccccc\"");
        var mismatchedCheckoutBytes = Encoding.UTF8.GetBytes(mismatchedCheckoutJson);
        var mismatchedCheckout = CiWorkflowProvenanceRecord.ParseAndValidate(
            mismatchedCheckoutBytes, "TrentBest/CiAi", 42, 2,
            Convert.ToHexString(SHA256.HashData(mismatchedCheckoutBytes)));
        var mismatchedCheckoutPacket = CiWorkflowEvidencePacket.FromValidatedProvenance(
            CreateObservedRun(), mismatchedCheckout, workflowDefinitionTrusted: true);
        Assert(!mismatchedCheckoutPacket.CheckoutVerified && !mismatchedCheckoutPacket.IsSuccessful,
            "mismatched PR checkout SHA was not retained as non-actionable evidence");

        Console.WriteLine("PASS: 12 CI workflow evidence packet V1 contract checks.");
        return 16;
    }



    private static CiWorkflowRunEvidenceObservation CreateDispatchObservedRun(
        CiWorkflowCandidateCheckoutEvidence candidateEvidence)
    {
        var steps = new[]
        {
            new CiWorkflowStepObservation(1, "Resolve optional branch target to an immutable commit",
                "completed", "success", "2026-10-31T01:00:10Z"),
            new CiWorkflowStepObservation(2, "Verify checkout provenance",
                "completed", "success", "2026-10-31T01:00:20Z")
        };
        var job = new CiWorkflowJobObservation(
            100, 42, 2, "contract", "completed", "success",
            new Uri("https://github.com/TrentBest/CiAi/actions/runs/42/job/100"),
            Array.AsReadOnly(steps));
        return new CiWorkflowRunEvidenceObservation(
            "TrentBest/CiAi", ".github/workflows/ci.yml", 42, 2,
            "refs/heads/development", EventSha, "workflow_dispatch", "CI",
            CiRunStatus.Completed, CiRunConclusion.Success,
            new Uri("https://github.com/TrentBest/CiAi/actions/runs/42"),
            DateTimeOffset.Parse("2026-10-31T01:01:00Z"),
            Array.AsReadOnly(new[] { job }), true, true,
            candidateCheckoutEvidence: candidateEvidence);
    }

    private static string CreateDispatchProvenance() => $$"""
    {
      "schema": "{{CiWorkflowProvenanceRecord.CurrentSchema}}",
      "repository": "TrentBest/CiAi",
      "runId": 42,
      "runAttempt": 2,
      "workflow": {
        "ref": "TrentBest/CiAi/.github/workflows/ci.yml@refs/heads/development",
        "sha": "{{WorkflowSha}}"
      },
      "event": {
        "name": "workflow_dispatch",
        "ref": "refs/heads/development",
        "sha": "{{EventSha}}",
        "pullRequest": null
      },
      "checkout": {
        "ref": "refs/heads/feature/candidate",
        "sha": "ffffffffffffffffffffffffffffffffffffffff"
      }
    }
    """;

    private static (CiWorkflowRunCollection Runs, CiWorkflowJobCollection Jobs) CreateCollections()
    {
        var snapshot = new CiRunSnapshot(
            "TrentBest/CiAi", 42, "CI", ProviderHeadSha,
            CiRunStatus.Completed, CiRunConclusion.Success,
            new Uri("https://github.com/TrentBest/CiAi/actions/runs/42"),
            DateTimeOffset.Parse("2026-10-31T01:00:00Z"));
        var observation = new CiWorkflowRunObservation(
            snapshot, 2, ".github/workflows/ci.yml", "pull_request",
            new[] { 17 })
        {
            WorkflowRef = "refs/heads/development",
            PullRequestIdentities = new[]
            {
                new CiProviderPullRequestObservation(17, "feature/fix",
                    ProviderHeadSha, "development", "dddddddddddddddddddddddddddddddddddddddd")
            }
        };
        var runs = new CiWorkflowRunCollection(
            "TrentBest/CiAi", ProviderHeadSha, new[] { observation }, 1, 1, false);
        var job = new CiWorkflowJobObservation(
            100, 42, 2, "build-and-test", "completed", "success",
            new Uri("https://github.com/TrentBest/CiAi/actions/runs/42/job/100"),
            Array.AsReadOnly(new[]
            {
                new CiWorkflowStepObservation(1, "Build and test", "completed", "success", "2026-10-31T01:00:30Z")
            }))
        {
            StartedAt = DateTimeOffset.Parse("2026-10-31T01:00:20Z"),
            CompletedAt = DateTimeOffset.Parse("2026-10-31T01:00:30Z")
        };
        var jobs = new CiWorkflowJobCollection("TrentBest/CiAi", 42, 2, new[] { job }, 1, 1, false);
        return (runs, jobs);
    }

    private static CiWorkflowRunEvidenceObservation CreateObservedRun(
        long runId = 42,
        string workflowPath = ".github/workflows/ci.yml")
    {
        var job = new CiWorkflowJobObservation(
            100, runId, 2, "build-and-test", "completed", "success",
            new Uri($"https://github.com/TrentBest/CiAi/actions/runs/{runId}/job/100"),
            Array.AsReadOnly(new[]
            {
                new CiWorkflowStepObservation(1, "Build and test", "completed", "success", "2026-10-31T01:00:00Z")
            }));
        return new CiWorkflowRunEvidenceObservation(
            "TrentBest/CiAi", workflowPath, runId, 2,
            "refs/heads/development", ProviderHeadSha, "pull_request", "CI",
            CiRunStatus.Completed, CiRunConclusion.Success,
            new Uri($"https://github.com/TrentBest/CiAi/actions/runs/{runId}"),
            DateTimeOffset.Parse("2026-10-31T01:01:00Z"),
            Array.AsReadOnly(new[] { job }), true, true)
        {
            ProviderPullRequestObservation = new CiProviderPullRequestObservation(
                17, "feature/fix", ProviderHeadSha,
                "development", "dddddddddddddddddddddddddddddddddddddddd"),
            ProviderPullRequestIdentity = new CiPullRequestProviderIdentity(
                17, "feature/fix", ProviderHeadSha,
                "development", "dddddddddddddddddddddddddddddddddddddddd",
                EventSha, new[] { ProviderHeadSha, "dddddddddddddddddddddddddddddddddddddddd" })
        };
    }

    private static string CreateProvenance() => $$"""
    {
      "schema": "{{CiWorkflowProvenanceRecord.CurrentSchema}}",
      "repository": "TrentBest/CiAi",
      "runId": 42,
      "runAttempt": 2,
      "workflow": {
        "ref": "TrentBest/CiAi/.github/workflows/ci.yml@refs/heads/development",
        "sha": "{{WorkflowSha}}"
      },
      "event": {
        "name": "pull_request",
        "ref": "refs/pull/17/merge",
        "sha": "{{EventSha}}",
        "pullRequest": {
          "number": 17,
          "head": { "ref": "feature/fix", "sha": "cccccccccccccccccccccccccccccccccccccccc" },
          "base": { "ref": "development", "sha": "dddddddddddddddddddddddddddddddddddddddd" }
        }
      },
      "checkout": {
        "ref": "refs/pull/17/merge",
        "sha": "{{CheckoutSha}}"
      }
    }
    """;

    private static void Assert(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    private static void Throws<TException>(Action action) where TException : Exception
    {
        try { action(); }
        catch (TException) { return; }
        throw new InvalidOperationException($"Expected {typeof(TException).Name}.");
    }
}
