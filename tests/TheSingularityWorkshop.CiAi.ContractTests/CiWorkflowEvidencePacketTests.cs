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
            "v1 contract identity was not emitted");
        Assert(trusted.Provenance.WorkflowSha == WorkflowSha &&
            trusted.Provenance.EventSha == EventSha &&
            trusted.Provenance.CheckoutSha == CheckoutSha &&
            trusted.CandidateSha == CheckoutSha && trusted.CheckoutVerified && trusted.IsSuccessful,
            "v1 did not preserve independent workflow, event, and checkout identities");

        var serialized = trusted.ToJson();
        using (var document = System.Text.Json.JsonDocument.Parse(serialized))
        {
            var observedRun = document.RootElement.GetProperty("observedRun");
            Assert(!observedRun.TryGetProperty("schema", out _) &&
                !observedRun.TryGetProperty("contractVersion", out _),
                "raw run/job observations exposed a second independently versioned contract");
            Assert(observedRun.TryGetProperty("jobs", out _) &&
                observedRun.TryGetProperty("runId", out _),
                "canonical v1 envelope omitted raw run/job observation facts");
        }
        var serializedBytes = Encoding.UTF8.GetBytes(serialized);
        var packetDigest = Convert.ToHexString(SHA256.HashData(serializedBytes));
        var trustPolicy = new CiWorkflowDefinitionTrustPolicy(
            "TrentBest/CiAi", ".github/workflows/ci.yml",
            "refs/heads/development", "dddddddddddddddddddddddddddddddddddddddd");
        var approvedWorkflow = Encoding.UTF8.GetBytes("name: CI\\non: [push]\\n");
        var trustDecision = trustPolicy.Evaluate(provenance, approvedWorkflow, approvedWorkflow);
        var roundTrip = CiWorkflowEvidencePacket.FromJson(
            serialized, "TrentBest/CiAi", 42, 2, packetDigest, trustDecision,
            new CiPullRequestProviderIdentity(
                17, "feature/fix", ProviderHeadSha,
                "development", "dddddddddddddddddddddddddddddddddddddddd",
                EventSha, new[] { ProviderHeadSha, "dddddddddddddddddddddddddddddddddddddddd" }));
        Assert(roundTrip.IsSuccessful && roundTrip.Provenance.WorkflowSha == WorkflowSha &&
            roundTrip.CandidateSha == CheckoutSha && roundTrip.PullRequestIdentityVerified,
            "v1 durable round-trip lost host-issued trust or independently verified PR identity");

        var (runCollection, jobCollection) = CreateCollections();
        var factoryPacket = CiWorkflowEvidencePacket.FromCollections(
            runCollection, jobCollection, 42, 2, DateTimeOffset.Parse("2026-10-31T01:02:00Z"),
            provenance, trustDecision,
            pullRequestIdentity: new CiPullRequestProviderIdentity(
                17, "feature/fix", ProviderHeadSha,
                "development", "dddddddddddddddddddddddddddddddddddddddd",
                EventSha, new[] { ProviderHeadSha, "dddddddddddddddddddddddddddddddddddddddd" }));
        Assert(factoryPacket.IsSuccessful && factoryPacket.Provenance.WorkflowSha == WorkflowSha,
            "v1 collection factory did not preserve the independently observed workflow ref");

        // The exact source run remains fully provable when an unrelated same-SHA observer
        // is still running and the optional inventory is truncated.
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
        Assert(exactRunPacket.EvidenceComplete && exactRunPacket.IsSuccessful,
            "an unrelated in-progress observer run must not invalidate complete exact source-run evidence");
        var requiredCheckBindings = new[]
        {
            new CiWorkflowRequiredCheckBinding("build-and-test", "build-and-test")
        };
        var v2Packet = CiWorkflowEvidencePacketV2.FromPacket(factoryPacket, requiredCheckBindings);
        Assert(v2Packet.Schema == CiWorkflowEvidencePacketV2.CurrentSchema &&
            v2Packet.EvidenceComplete && v2Packet.IsSuccessful &&
            v2Packet.RequiredChecks.Single().State == "observed",
            "v2 did not bind the registered required check to exact provider-observed job evidence");

        var v2Json = v2Packet.ToJson(indented: false);
        var v2Reloaded = CiWorkflowEvidencePacketV2.FromJson(
            v2Json, "TrentBest/CiAi", 42, 2, v2Packet.PayloadSha256,
            requiredCheckBindings, workflowDefinitionTrusted: false);
        Assert(v2Reloaded.RequiredChecks.SequenceEqual(v2Packet.RequiredChecks) &&
            !v2Reloaded.WorkflowEvidence.WorkflowDefinitionTrusted && !v2Reloaded.IsSuccessful,
            "v2 durable round-trip restored workflow trust or changed required-check observations");

        var missingRequiredCheck = CiWorkflowEvidencePacketV2.FromPacket(
            factoryPacket,
            new[] { new CiWorkflowRequiredCheckBinding("required-build", "required-build") });
        Assert(!missingRequiredCheck.EvidenceComplete && !missingRequiredCheck.IsSuccessful &&
            missingRequiredCheck.RequiredChecks.Single().State == "missing",
            "v2 missing required-check evidence did not fail closed");

        var outboxDirectory = Path.Combine(Path.GetTempPath(), "ciai-v2-outbox-" + Guid.NewGuid().ToString("N"));
        try
        {
            var outbox = new FileCiWorkflowEvidenceV2Outbox(Path.Combine(outboxDirectory, "evidence.jsonl"));
            var delivery = new CiWorkflowEvidenceV2Delivery("run-42-attempt-2", v2Packet);
            Assert(outbox.Enqueue(delivery) == CiWorkflowEvidenceV2EnqueueOutcome.Enqueued &&
                outbox.Enqueue(delivery) == CiWorkflowEvidenceV2EnqueueOutcome.Duplicate,
                "v2 outbox did not durably deduplicate the exact delivery");
            var pending = outbox.ReadPending(requiredCheckBindings);
            Assert(pending.Count == 1 && !pending[0].Packet.WorkflowEvidence.WorkflowDefinitionTrusted &&
                outbox.ReadPending(requiredCheckBindings, new HashSet<string>(StringComparer.Ordinal) { delivery.DeliveryId }).Count == 0,
                "v2 outbox reload restored trust or ignored the acknowledged-delivery filter");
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

        Console.WriteLine("PASS: 12 CI workflow evidence packet v1 contract checks.");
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
