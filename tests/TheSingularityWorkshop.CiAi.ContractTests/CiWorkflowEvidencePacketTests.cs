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

        var requiredCheckBindings = new[]
        {
            new CiWorkflowRequiredCheckBinding("build-and-test", "build-and-test")
        };
        var trusted = CiWorkflowEvidencePacket.FromValidatedProvenance(
            CreateObservedRun(), provenance, workflowDefinitionTrusted: true, requiredCheckBindings);
        Assert(trusted.Schema == CiWorkflowEvidencePacket.CurrentSchema,
            "initial contract identity was not emitted");
        Assert(trusted.Provenance.WorkflowSha == WorkflowSha &&
            trusted.Provenance.EventSha == EventSha &&
            trusted.Provenance.CheckoutSha == CheckoutSha &&
            trusted.CandidateSha == CheckoutSha && trusted.CheckoutVerified && trusted.IsSuccessful &&
            trusted.RequiredChecks.Single().State == "observed",
            "initial did not preserve independent workflow, event, checkout, and required-check identities");

        var serialized = trusted.ToJson();
        using (var document = System.Text.Json.JsonDocument.Parse(serialized))
        {
            Assert(!document.RootElement.TryGetProperty("contractVersion", out _) &&
                document.RootElement.GetProperty("schema").GetString() == CiWorkflowEvidencePacket.CurrentSchema,
                "initial envelope emitted a numbered contract marker or wrong schema identity");
            var observedRun = document.RootElement.GetProperty("observedRun");
            Assert(!observedRun.TryGetProperty("schema", out _) &&
                !observedRun.TryGetProperty("contractVersion", out _),
                "raw run/job observations exposed a second independently versioned contract");
            Assert(observedRun.TryGetProperty("jobs", out _) &&
                observedRun.TryGetProperty("runId", out _) &&
                document.RootElement.TryGetProperty("requiredChecks", out _),
                "canonical initial envelope omitted raw observations or registered required checks");
        }
        var serializedBytes = Encoding.UTF8.GetBytes(serialized);
        var packetDigest = Convert.ToHexString(SHA256.HashData(serializedBytes));
        var trustPolicy = new CiWorkflowDefinitionTrustPolicy(
            "TrentBest/CiAi", ".github/workflows/ci.yml",
            "refs/heads/development", "dddddddddddddddddddddddddddddddddddddddd");
        var approvedWorkflow = Encoding.UTF8.GetBytes("name: CI\\non: [push]\\n");
        var trustDecision = trustPolicy.Evaluate(provenance, approvedWorkflow, approvedWorkflow);
        var wrongWorkflowRefJson = CreateProvenance().Replace(
            "TrentBest/CiAi/.github/workflows/ci.yml@refs/heads/development",
            "TrentBest/CiAi/.github/workflows/ci.yml@refs/heads/feature/untrusted",
            StringComparison.Ordinal);
        var wrongWorkflowRefBytes = Encoding.UTF8.GetBytes(wrongWorkflowRefJson);
        var wrongWorkflowRefProvenance = CiWorkflowProvenanceRecord.ParseAndValidate(
            wrongWorkflowRefBytes, "TrentBest/CiAi", 42, 2,
            Convert.ToHexString(SHA256.HashData(wrongWorkflowRefBytes)));
        var wrongWorkflowRefDecision = trustPolicy.Evaluate(
            wrongWorkflowRefProvenance, approvedWorkflow, approvedWorkflow);
        Assert(!wrongWorkflowRefDecision.IsTrusted &&
            wrongWorkflowRefDecision.ReasonCode == "workflow-definition.identity-mismatch",
            "identical workflow content on an unapproved feature ref was trusted");
        var roundTrip = CiWorkflowEvidencePacket.FromJson(
            serialized, "TrentBest/CiAi", 42, 2, packetDigest, requiredCheckBindings, trustDecision,
            new CiPullRequestProviderIdentity(
                17, "feature/fix", ProviderHeadSha,
                "development", "dddddddddddddddddddddddddddddddddddddddd",
                EventSha, new[] { ProviderHeadSha, "dddddddddddddddddddddddddddddddddddddddd" }));
        Assert(roundTrip.IsSuccessful && roundTrip.Provenance.WorkflowSha == WorkflowSha &&
            roundTrip.CandidateSha == CheckoutSha && roundTrip.PullRequestIdentityVerified &&
            roundTrip.RequiredChecks.SequenceEqual(trusted.RequiredChecks),
            "initial durable round-trip lost host-issued trust, PR identity, or required-check observations");

        var (runCollection, jobCollection) = CreateCollections();
        var factoryPacket = CiWorkflowEvidencePacket.FromCollections(
            runCollection, jobCollection, 42, 2, DateTimeOffset.Parse("2026-10-31T01:02:00Z"),
            provenance, trustDecision, requiredCheckBindings,
            pullRequestIdentity: new CiPullRequestProviderIdentity(
                17, "feature/fix", ProviderHeadSha,
                "development", "dddddddddddddddddddddddddddddddddddddddd",
                EventSha, new[] { ProviderHeadSha, "dddddddddddddddddddddddddddddddddddddddd" }));
        Assert(factoryPacket.IsSuccessful && factoryPacket.Provenance.WorkflowSha == WorkflowSha &&
            factoryPacket.RequiredChecks.Single().State == "observed",
            "initial collection factory did not preserve workflow provenance and registered required checks");

        var reloadedWithoutTrust = CiWorkflowEvidencePacket.FromJson(
            factoryPacket.ToJson(indented: false), "TrentBest/CiAi", 42, 2,
            factoryPacket.PayloadSha256, requiredCheckBindings, workflowDefinitionTrusted: false);
        Assert(!reloadedWithoutTrust.IsSuccessful &&
            !reloadedWithoutTrust.WorkflowDefinitionTrusted &&
            reloadedWithoutTrust.RequiredChecks.SequenceEqual(factoryPacket.RequiredChecks),
            "durable initial reload restored workflow trust or changed required-check observations");

        var missingRequiredCheck = CiWorkflowEvidencePacket.FromValidatedProvenance(
            CreateObservedRun(), provenance, workflowDefinitionTrusted: false,
            new[] { new CiWorkflowRequiredCheckBinding("required-build", "required-build") });
        Assert(!missingRequiredCheck.EvidenceComplete && !missingRequiredCheck.IsSuccessful &&
            missingRequiredCheck.RequiredChecks.Single().State == "missing" &&
            missingRequiredCheck.BlockingReasons.Contains("required-check.missing"),
            "initial missing required-check evidence did not fail closed");

        var actionableFailure = CiWorkflowEvidencePacket.FromValidatedProvenance(
            CreateObservedRun(runConclusion: CiRunConclusion.Failure, jobConclusion: "failure"),
            provenance, workflowDefinitionTrusted: true, requiredCheckBindings);
        Assert(actionableFailure.EvidenceComplete && !actionableFailure.IsSuccessful &&
            actionableFailure.HasActionableDiagnostics &&
            actionableFailure.DiagnosticsFingerprint is { Length: 64 },
            "complete trusted failed required check did not produce a stable actionable diagnostic fingerprint");
        var nonActionableFailure = CiWorkflowEvidencePacket.FromValidatedProvenance(
            CreateObservedRun(runConclusion: CiRunConclusion.Failure, jobConclusion: "timed_out"),
            provenance, workflowDefinitionTrusted: true, requiredCheckBindings);
        Assert(nonActionableFailure.EvidenceComplete && !nonActionableFailure.IsSuccessful &&
            !nonActionableFailure.HasActionableDiagnostics &&
            nonActionableFailure.BlockingReasons.Contains("required-check.non-success"),
            "non-test infrastructure failure was incorrectly classified as actionable diagnostics");

        var outboxDirectory = Path.Combine(Path.GetTempPath(), "ciai-initial-outbox-" + Guid.NewGuid().ToString("N"));
        try
        {
            var outbox = new FileCiWorkflowEvidenceOutbox(Path.Combine(outboxDirectory, "evidence.jsonl"));
            var delivery = new CiWorkflowEvidenceDelivery(
                new CiAiArtifactDeliveryIdentity(
                    "run-42-attempt-2", "operation-run-42-attempt-2", "dispatch-run-42-attempt-2"),
                factoryPacket);
            Assert(outbox.Enqueue(delivery) == CiWorkflowEvidenceEnqueueOutcome.Enqueued &&
                outbox.Enqueue(delivery) == CiWorkflowEvidenceEnqueueOutcome.Duplicate,
                "initial outbox did not durably deduplicate the exact delivery");
            var pending = outbox.ReadPending(requiredCheckBindings);
            Assert(pending.Count == 1 && !pending[0].Packet.WorkflowDefinitionTrusted &&
                pending[0].Packet.RequiredChecks.SequenceEqual(factoryPacket.RequiredChecks) &&
                outbox.ReadPending(requiredCheckBindings, new HashSet<string>(StringComparer.Ordinal) { delivery.DeliveryId }).Count == 0,
                "initial outbox reload restored trust, lost required checks, or ignored acknowledgement filtering");
        }
        finally
        {
            if (Directory.Exists(outboxDirectory)) Directory.Delete(outboxDirectory, recursive: true);
        }
        var structuralFactoryPacket = CiWorkflowEvidencePacket.FromCollections(
            runCollection, jobCollection, 42, 2, DateTimeOffset.Parse("2026-10-31T01:02:00Z"),
            provenance, workflowDefinitionTrusted: false, requiredCheckBindings);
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
            provenance, workflowDefinitionTrusted: true, requiredCheckBindings));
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
            provenance, workflowDefinitionTrusted: true, requiredCheckBindings));

        var dispatchBytes = Encoding.UTF8.GetBytes(CreateDispatchProvenance());
        var dispatchProvenance = CiWorkflowProvenanceRecord.ParseAndValidate(
            dispatchBytes, "TrentBest/CiAi", 42, 2,
            Convert.ToHexString(SHA256.HashData(dispatchBytes)));
        var candidateEvidence = new CiWorkflowCandidateCheckoutEvidence(
            "refs/heads/feature/candidate", "ffffffffffffffffffffffffffffffffffffffff",
            "contract", "Resolve optional branch target to an immutable commit",
            "Verify checkout provenance");
        var dispatchRequiredCheckBindings = new[]
        {
            new CiWorkflowRequiredCheckBinding("contract", "contract")
        };
        var dispatchPacket = CiWorkflowEvidencePacket.FromValidatedProvenance(
            CreateDispatchObservedRun(candidateEvidence), dispatchProvenance,
            workflowDefinitionTrusted: true, dispatchRequiredCheckBindings, candidateEvidence);
        Assert(dispatchPacket.IsSuccessful &&
            dispatchPacket.CandidateRef == "refs/heads/feature/candidate" &&
            dispatchPacket.CandidateSha == "ffffffffffffffffffffffffffffffffffffffff",
            "trusted dispatch candidate checkout was not independently retained");
        Throws<InvalidDataException>(() => CiWorkflowEvidencePacket.FromJson(
            serialized, "TrentBest/CiAi", 42, 2, new string('0', 64), requiredCheckBindings,
            workflowDefinitionTrusted: true));

        var unexpectedPropertyJson = serialized.Replace(
            "\"schema\":", "\"unexpected\":true,\"schema\":", StringComparison.Ordinal);
        var unexpectedPropertyDigest = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(unexpectedPropertyJson)));
        Throws<InvalidDataException>(() => CiWorkflowEvidencePacket.FromJson(
            unexpectedPropertyJson, "TrentBest/CiAi", 42, 2, unexpectedPropertyDigest,
            requiredCheckBindings, workflowDefinitionTrusted: false));
        Throws<InvalidDataException>(() => CiWorkflowEvidencePacket.FromJson(
            serialized, "TrentBest/CiAi", 42, 2, packetDigest,
            new[] { new CiWorkflowRequiredCheckBinding("wrong", "wrong") }, workflowDefinitionTrusted: false));

        var untrusted = CiWorkflowEvidencePacket.FromValidatedProvenance(
            CreateObservedRun(), provenance, workflowDefinitionTrusted: false, requiredCheckBindings);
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
            CreateObservedRun(), wrongEventShaProvenance, workflowDefinitionTrusted: true, requiredCheckBindings);
        Assert(!wrongEventShaPacket.CheckoutVerified && !wrongEventShaPacket.IsSuccessful &&
            wrongEventShaPacket.BlockingReasons.Contains("pull-request.provider-identity-unverified"),
            "a mismatched PR merge/event SHA was not retained as structurally observed but non-actionable");

        Throws<InvalidDataException>(() => CiWorkflowEvidencePacket.FromValidatedProvenance(
            CreateObservedRun(runId: 43), provenance, workflowDefinitionTrusted: true, requiredCheckBindings));
        Throws<InvalidDataException>(() => CiWorkflowEvidencePacket.FromValidatedProvenance(
            CreateObservedRun(workflowPath: ".github/workflows/other.yml"),
            provenance, workflowDefinitionTrusted: true, requiredCheckBindings));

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
            CreateObservedRun(), mismatchedCheckout, workflowDefinitionTrusted: true, requiredCheckBindings);
        Assert(!mismatchedCheckoutPacket.CheckoutVerified && !mismatchedCheckoutPacket.IsSuccessful,
            "mismatched PR checkout SHA was not retained as non-actionable evidence");

        Console.WriteLine("PASS: 24 CI workflow evidence packet initial contract checks.");
        return 24;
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
            Array.AsReadOnly(steps))
        {
            StartedAt = DateTimeOffset.Parse("2026-10-31T01:00:00Z"),
            CompletedAt = DateTimeOffset.Parse("2026-10-31T01:00:30Z")
        };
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
            StartedAt = DateTimeOffset.Parse("2026-10-31T01:00:15Z"),
            CompletedAt = DateTimeOffset.Parse("2026-10-31T01:00:45Z")
        };
        var jobs = new CiWorkflowJobCollection("TrentBest/CiAi", 42, 2, new[] { job }, 1, 1, false);
        return (runs, jobs);
    }

    private static CiWorkflowRunEvidenceObservation CreateObservedRun(
        long runId = 42,
        string workflowPath = ".github/workflows/ci.yml",
        CiRunConclusion runConclusion = CiRunConclusion.Success,
        string jobConclusion = "success")
    {
        var job = new CiWorkflowJobObservation(
            100, runId, 2, "build-and-test", "completed", jobConclusion,
            new Uri($"https://github.com/TrentBest/CiAi/actions/runs/{runId}/job/100"),
            Array.AsReadOnly(new[]
            {
                new CiWorkflowStepObservation(1, "Build and test", "completed", jobConclusion, "2026-10-31T01:00:00Z")
            }))
        {
            StartedAt = DateTimeOffset.Parse("2026-10-31T01:00:00Z"),
            CompletedAt = DateTimeOffset.Parse("2026-10-31T01:00:30Z")
        };
        return new CiWorkflowRunEvidenceObservation(
            "TrentBest/CiAi", workflowPath, runId, 2,
            "refs/heads/development", ProviderHeadSha, "pull_request", "CI",
            CiRunStatus.Completed, runConclusion,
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
