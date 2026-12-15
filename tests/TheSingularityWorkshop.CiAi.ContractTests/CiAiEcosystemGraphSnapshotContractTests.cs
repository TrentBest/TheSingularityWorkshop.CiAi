using System.Security.Cryptography;
using System.Text;
using System.Text.Json;\nusing System.Text.Json.Nodes;
using TheSingularityWorkshop.CiAi;

internal static class CiAiEcosystemGraphSnapshotContractTests
{
    private const string Focal = "TrentBest/TheSingularityWorkshop.CiAi";
    private const string Target = "TrentBest/TheSingularityWorkshop.GUI";
    private const string WorkflowSha = "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa";

    public static int Run()
    {
        var passed = 0;

        Check("accepted source manifests reject missing observation timestamps", () =>
        {
            Throws<ArgumentException>(() => new CiAiEcosystemGraphSourceManifestEntry(
                Focal, WorkflowSha, 1, Array.Empty<string>(), default));
        });

        Check("projection diagnostics are deterministic, public-safe, ordered, and included in semantic identity", () =>
        {
            var graph = CiAiEcosystemGraphSnapshot.FromLedgers(Focal,
                new[] { Ledger(Focal, 40, new string('b', 40), Target) });
            var policy = new CiAiEcosystemGraphFreshnessPolicy("atlas.diagnostics", TimeSpan.FromHours(1));
            var evaluatedAt = DateTimeOffset.Parse("2026-12-15T02:00:00Z");
            var projectedAt = DateTimeOffset.Parse("2026-12-15T02:01:00Z");
            var first = CiAiEcosystemGraphProjectionEnvelope.Create(graph, policy, evaluatedAt, projectedAt);
            var repeated = CiAiEcosystemGraphProjectionEnvelope.Create(graph, policy, evaluatedAt, projectedAt);
            Assert(first.ToJson() == repeated.ToJson() && first.SemanticSha256 == repeated.SemanticSha256,
                "identical graph and freshness inputs did not produce byte-stable JSON and digest");
            Assert(first.Diagnostics.Any(item => item.Code == "coverage.partial" &&
                    item.Severity == "Information" && item.Subject == Focal) &&
                first.Diagnostics.Any(item => item.Code == "source.freshness.stale" &&
                    item.Severity == "Warning" && item.Subject == Focal),
                "partial coverage or stale source diagnostic was not emitted");
            Assert(first.Diagnostics.SequenceEqual(first.Diagnostics
                    .OrderBy(item => item.Code, StringComparer.Ordinal)
                    .ThenBy(item => item.Subject, StringComparer.Ordinal)),
                "diagnostics were not canonically ordered");
            var restored = CiAiEcosystemGraphProjectionEnvelope.FromJson(first.ToJson());
            Assert(restored.Diagnostics.SequenceEqual(first.Diagnostics),
                "diagnostics did not round-trip through the projection envelope");
            var changedPolicy = CiAiEcosystemGraphProjectionEnvelope.Create(graph,
                new CiAiEcosystemGraphFreshnessPolicy("atlas.diagnostics", TimeSpan.FromMinutes(30)),
                evaluatedAt, projectedAt);
            Assert(changedPolicy.SemanticSha256 != first.SemanticSha256,
                "freshness-derived diagnostic changes did not affect semantic identity");
        });

        Check("source freshness policy is deterministic and fresh at the exact maximum-age boundary", () =>
        {
            var policy = new CiAiEcosystemGraphFreshnessPolicy("atlas.default", TimeSpan.FromHours(1));
            var evaluatedAt = DateTimeOffset.Parse("2026-12-15T01:00:00Z");
            var fact = policy.Evaluate(Focal, WorkflowSha, 41,
                DateTimeOffset.Parse("2026-12-15T00:00:00Z"), evaluatedAt);
            Assert(fact.Status == CiAiEcosystemGraphSourceFreshnessStatus.Fresh,
                "an observation exactly at the maximum-age boundary was not fresh");
            Assert(fact.PolicyId == "atlas.default" && fact.MaximumObservationAgeTicks == TimeSpan.FromHours(1).Ticks,
                "freshness policy identity or parameters were not retained");
            Assert(fact.SourceRepository == Focal && fact.SourceCommitSha == WorkflowSha && fact.SourceRevision == 41,
                "freshness fact was not bound to its exact source revision");
            var repeated = policy.Evaluate(Focal, WorkflowSha, 41,
                DateTimeOffset.Parse("2026-12-15T00:00:00Z"), evaluatedAt);
            Assert(fact == repeated, "identical policy inputs produced different freshness facts");
        });

        Check("source freshness policy distinguishes stale, unknown, and future-dated observations", () =>
        {
            var policy = new CiAiEcosystemGraphFreshnessPolicy("atlas.hourly", TimeSpan.FromHours(1));
            var evaluatedAt = DateTimeOffset.Parse("2026-12-15T02:00:00Z");
            Assert(policy.Evaluate(Focal, WorkflowSha, 42,
                DateTimeOffset.Parse("2026-12-14T23:59:59Z"), evaluatedAt).Status ==
                CiAiEcosystemGraphSourceFreshnessStatus.Stale, "old observation was not stale");
            Assert(policy.Evaluate(Focal, WorkflowSha, 43, null, evaluatedAt).Status ==
                CiAiEcosystemGraphSourceFreshnessStatus.Unknown, "missing observation time was not unknown");
            Assert(policy.Evaluate(Focal, WorkflowSha, 44,
                DateTimeOffset.Parse("2026-12-15T02:00:01Z"), evaluatedAt).Status ==
                CiAiEcosystemGraphSourceFreshnessStatus.FutureDated,
                "future-dated observation was not explicitly qualified");
        });

        Check("freshness policy rejects unstable identities, non-positive ages, and implicit evaluation time", () =>
        {
            Throws<ArgumentException>(() => new CiAiEcosystemGraphFreshnessPolicy("not a stable id", TimeSpan.FromMinutes(1)));
            Throws<ArgumentOutOfRangeException>(() => new CiAiEcosystemGraphFreshnessPolicy("atlas.invalid", TimeSpan.Zero));
            var policy = new CiAiEcosystemGraphFreshnessPolicy("atlas.valid", TimeSpan.FromMinutes(1));
            Throws<ArgumentException>(() => policy.Evaluate(Focal, WorkflowSha, 1,
                DateTimeOffset.Parse("2026-12-15T00:00:00Z"), default));
        });

        Check("graph without accepted source ledgers remains partial and does not invent outgoing dependencies", () =>
        {
            var graph = CiAiEcosystemGraphSnapshot.FromLedgers(Focal, Array.Empty<CiAiDependencyRegistrationLedger>());
            Assert(graph.Coverage == CiAiEcosystemGraphCoverage.Partial, "unobserved graph was not partial");
            Assert(graph.ObservedSourceRepositories.Count == 0, "unobserved source was reported as observed");
            Assert(graph.Nodes.Count == 1 && graph.Nodes[0].Repository == Focal, "graph invented repository territory");
            Assert(graph.Edges.Count == 0, "graph invented dependency edges");
        });

        Check("an accepted empty source snapshot is distinguishable from an unobserved source", () =>
        {
            var ledger = Ledger(Focal, 1, new string('a', 40));
            var graph = CiAiEcosystemGraphSnapshot.FromLedgers(Focal, new[] { ledger });
            Assert(graph.Coverage == CiAiEcosystemGraphCoverage.Partial, "one source incorrectly implied complete coverage");
            Assert(graph.ObservedSourceRepositories.SequenceEqual(new[] { Focal }),
                "accepted source was not recorded as observed");
            Assert(graph.Edges.Count == 0, "empty declaration set produced dependency edges");
        });

        Check("dependency edges retain exact source revision and commit provenance", () =>
        {
            var sha = new string('b', 40);
            var ledger = Ledger(Focal, 7, sha, Target);
            var graph = CiAiEcosystemGraphSnapshot.FromLedgers(Focal, new[] { ledger });
            Assert(graph.Edges.Count == 1, "expected exactly one declared dependency edge");
            Assert(graph.Edges[0].Kind == "required", "dependency kind was not preserved");
            Assert(graph.Edges[0].Details.Contains("source revision: 7", StringComparison.Ordinal),
                "trusted source revision was not represented");
            Assert(graph.Edges[0].Details.Contains("source SHA: " + sha, StringComparison.Ordinal),
                "exact source commit was not represented");
            Assert(graph.Nodes.Any(x => x.Repository == Target), "declared target was not represented");
            Assert(graph.SourceManifest.Count == 1, "exact source manifest entry was not retained");
            var manifest = graph.SourceManifest[0];
            Assert(manifest.SourceRepository == Focal && manifest.SourceCommitSha == sha &&
                manifest.SourceRevision == 7, "source manifest identity did not match the accepted ledger");
            Assert(manifest.AcceptedRegistrationIds.Count == 1 &&
                manifest.AcceptedRegistrationIds[0] == ledger.Registrations[0].RegistrationId,
                "accepted registration identity was not retained");
            Assert(manifest.ObservedAt != default, "source observation time was not retained");
        });

        Check("graph projection is deterministic regardless of ledger enumeration order", () =>
        {
            var first = Ledger(Focal, 2, new string('c', 40), Target);
            var secondSource = "TrentBest/TheSingularityWorkshop.ProtocolAi";
            var second = Ledger(secondSource, 3, new string('d', 40), Focal);
            var forward = CiAiEcosystemGraphSnapshot.FromLedgers(Focal, new[] { first, second });
            var reverse = CiAiEcosystemGraphSnapshot.FromLedgers(Focal, new[] { second, first });
            Assert(forward.Nodes.SequenceEqual(reverse.Nodes), "node ordering or identities depended on ledger order");
            Assert(forward.Edges.SequenceEqual(reverse.Edges), "edge ordering or identities depended on ledger order");
            Assert(forward.ObservedSourceRepositories.SequenceEqual(reverse.ObservedSourceRepositories),
                "observed-source ordering depended on ledger order");
        });

        Check("duplicate accepted source ledgers fail closed", () =>
        {
            var first = Ledger(Focal, 1, new string('e', 40));
            var second = Ledger(Focal, 2, new string('f', 40));
            Throws<ArgumentException>(() => CiAiEcosystemGraphSnapshot.FromLedgers(Focal, new[] { first, second }));
        });

        Check("complete installation inventory requires a verified source ledger for every repository and carries inventory provenance", () =>
        {
            var externalTarget = "TrentBest/ExternalDependency";
            var inventory = Inventory(Focal, Target);
            var graph = CiAiEcosystemGraphSnapshot.FromInventory(Focal, inventory,
                new[]
                {
                    Ledger(Focal, 11, new string('a', 40), externalTarget),
                    Ledger(Target, 12, new string('b', 40))
                },
                new[] { new CiAiAdpClusterDefinition("core", "Core", new[] { Focal }) });
            Assert(graph.Coverage == CiAiEcosystemGraphCoverage.CompleteForInventory,
                "inventory-backed graph did not report complete installation coverage");
            Assert(graph.InventoryProviderIdentity == inventory.ProviderIdentity &&
                graph.InventoryRevision == inventory.Revision &&
                graph.InventoryEvidencePayloadSha256 == inventory.EvidencePayloadSha256,
                "inventory provenance was not carried into the graph snapshot");
            Assert(graph.ObservedSourceRepositories.SequenceEqual(inventory.Repositories),
                "complete graph source coverage did not exactly match the inventory");
            Assert(graph.OutOfScopeSourceRepositories.Count == 0,
                "complete graph unexpectedly reported out-of-scope source ledgers");
            Assert(graph.Nodes.Any(node => node.Repository == externalTarget) &&
                !graph.ObservedSourceRepositories.Contains(externalTarget, StringComparer.OrdinalIgnoreCase),
                "external dependency endpoint was incorrectly treated as an observed source");
            Assert(graph.Edges.Any(edge => edge.Kind == "adp-membership"),
                "explicit ADP membership was not retained in inventory-backed graph");
        });

        Check("incomplete inventory, missing source ledger, and focal repository outside inventory fail closed", () =>
        {
            Throws<InvalidDataException>(() => CiAiEcosystemGraphSnapshot.FromInventory(Focal,
                Inventory(false, Focal), new[] { Ledger(Focal, 13, new string('c', 40)) }));
            Throws<InvalidDataException>(() => CiAiEcosystemGraphSnapshot.FromInventory(Focal,
                Inventory(Focal, Target), new[] { Ledger(Focal, 14, new string('d', 40)) }));
            Throws<InvalidDataException>(() => CiAiEcosystemGraphSnapshot.FromInventory(Focal,
                Inventory(Target), new[] { Ledger(Target, 15, new string('e', 40)) }));
        });

        Check("duplicate source ledgers fail while out-of-scope ledgers are explicitly excluded", () =>
        {
            var focal = Ledger(Focal, 16, new string('f', 40));
            var target = Ledger(Target, 17, new string('1', 40));
            var outside = Ledger("TrentBest/OtherInstallation", 18, new string('2', 40));
            Throws<ArgumentException>(() => CiAiEcosystemGraphSnapshot.FromInventory(Focal,
                Inventory(Focal, Target), new[] { focal, focal, target }));
            var graph = CiAiEcosystemGraphSnapshot.FromInventory(Focal,
                Inventory(Focal, Target), new[] { focal, target, outside });
            Assert(graph.OutOfScopeSourceRepositories.SequenceEqual(new[] { "TrentBest/OtherInstallation" }),
                "out-of-scope ledger was silently folded into installation coverage");
            Assert(graph.ObservedSourceRepositories.Count == 2,
                "out-of-scope source was counted toward installation coverage");
        });

        Check("source audit identity mismatches fail against repository, commit SHA, and run revision", () =>
        {
            var ledger = Ledger(Focal, 21, new string('5', 40));
            var audit = ledger.VerificationAudit!;
            Throws<InvalidDataException>(() => audit.ValidateFor("TrentBest/Other", ledger.SourceCommitSha, ledger.SourceRevision));
            Throws<InvalidDataException>(() => audit.ValidateFor(Focal, new string('6', 40), ledger.SourceRevision));
            Throws<InvalidDataException>(() => audit.ValidateFor(Focal, ledger.SourceCommitSha, ledger.SourceRevision + 1));
        });

        Check("reloaded and legacy source ledgers cannot establish complete inventory coverage", () =>
        {
            var reloaded = ReloadedLedger(Focal, 19, new string('3', 40));
            var legacy = LegacyLedger(Target, 20, new string('4', 40));
            Throws<InvalidDataException>(() => CiAiEcosystemGraphSnapshot.FromInventory(Focal,
                Inventory(Focal), new[] { reloaded }));
            Throws<InvalidDataException>(() => CiAiEcosystemGraphSnapshot.FromInventory(Target,
                Inventory(Target), new[] { legacy }));
        });


        Check("projection envelope round-trips and semantic identity ignores projection time", () =>
        {
            var graph = CiAiEcosystemGraphSnapshot.FromLedgers(Focal,
                new[] { Ledger(Focal, 31, new string('7', 40), Target) });
            var first = CiAiEcosystemGraphProjectionEnvelope.Create(graph,
                DateTimeOffset.Parse("2026-12-14T12:00:00Z"));
            var later = CiAiEcosystemGraphProjectionEnvelope.Create(graph,
                DateTimeOffset.Parse("2026-12-14T13:00:00Z"));
            Assert(first.SemanticSha256 == later.SemanticSha256,
                "projection timestamp changed semantic graph identity");
            var restored = CiAiEcosystemGraphProjectionEnvelope.FromJson(first.ToJson());
            Assert(restored.SemanticSha256 == first.SemanticSha256 &&
                restored.FocalRepository == Focal && restored.Sources.Count == 1,
                "projection envelope did not preserve graph identity and source facts");
        });

        Check("projection envelope binds explicit freshness policy and facts into semantic identity", () =>
        {
            var graph = CiAiEcosystemGraphSnapshot.FromLedgers(Focal,
                new[] { Ledger(Focal, 34, new string('a', 40), Target) });
            var policy = new CiAiEcosystemGraphFreshnessPolicy("atlas.contract-test", TimeSpan.FromDays(10_000_000));
            var evaluatedAt = DateTimeOffset.Parse("9998-01-01T00:00:00Z");
            var projectedAt = DateTimeOffset.Parse("2026-12-14T12:00:00Z");
            var first = CiAiEcosystemGraphProjectionEnvelope.Create(graph, policy, evaluatedAt, projectedAt);
            var later = CiAiEcosystemGraphProjectionEnvelope.Create(graph, policy, evaluatedAt,
                projectedAt.AddHours(1));
            Assert(first.CurrentObservationReadiness == "Fresh" && first.FreshnessFacts.Count == 1,
                "freshness assessment did not classify and retain the observed source");
            Assert(first.FreshnessPolicyId == policy.PolicyId &&
                first.MaximumObservationAgeTicks == policy.MaximumObservationAgeTicks &&
                first.FreshnessEvaluatedAt == evaluatedAt,
                "freshness policy identity and explicit evaluation time were not retained");
            Assert(first.SemanticSha256 == later.SemanticSha256,
                "projection timestamp changed freshness-aware semantic identity");
            var restored = CiAiEcosystemGraphProjectionEnvelope.FromJson(first.ToJson());
            Assert(restored.FreshnessFacts.SequenceEqual(first.FreshnessFacts) &&
                restored.CurrentObservationReadiness == "Fresh",
                "freshness policy facts did not round-trip through the envelope");
            var changedPolicy = CiAiEcosystemGraphProjectionEnvelope.Create(graph,
                new CiAiEcosystemGraphFreshnessPolicy("atlas.contract-test", TimeSpan.FromDays(9_000_000)),
                evaluatedAt, projectedAt);
            Assert(changedPolicy.SemanticSha256 != first.SemanticSha256,
                "changing freshness policy did not change semantic identity");
        });

        Check("projection envelope rejects a freshness status that contradicts its source and policy even when the digest is recomputed", () =>
        {
            var graph = CiAiEcosystemGraphSnapshot.FromLedgers(Focal,
                new[] { Ledger(Focal, 35, new string('b', 40), Target) });
            var policy = new CiAiEcosystemGraphFreshnessPolicy("atlas.tamper-test", TimeSpan.FromDays(10_000_000));
            var evaluatedAt = DateTimeOffset.Parse("9998-01-01T00:00:00Z");
            var envelope = CiAiEcosystemGraphProjectionEnvelope.Create(graph, policy, evaluatedAt,
                DateTimeOffset.Parse("2026-12-15T02:00:00Z"));
            var root = JsonNode.Parse(envelope.ToJson())!;
            var payload = root["payload"]!;
            payload["freshnessFacts"]![0]!["status"] = (int)CiAiEcosystemGraphSourceFreshnessStatus.Stale;
            payload["currentObservationReadiness"] = "Qualified";
            payload["diagnostics"]!.AsArray().Add(new JsonObject
            {
                ["code"] = "source.freshness.stale",
                ["severity"] = "Warning",
                ["subject"] = Focal,
                ["message"] = "Source observation exceeds the configured maximum age."
            });
            var payloadBytes = JsonSerializer.SerializeToUtf8Bytes(payload);
            root["semanticSha256"] = Convert.ToHexString(SHA256.HashData(payloadBytes)).ToLowerInvariant();
            Throws<InvalidDataException>(() => CiAiEcosystemGraphProjectionEnvelope.FromJson(root.ToJsonString()));
        });

        Check("projection envelope keeps inventory coverage separate from unevaluated observation readiness", () =>
        {
            var graph = CiAiEcosystemGraphSnapshot.FromLedgers(Focal,
                Array.Empty<CiAiDependencyRegistrationLedger>());
            var envelope = CiAiEcosystemGraphProjectionEnvelope.Create(graph,
                DateTimeOffset.Parse("2026-12-14T12:00:00Z"));
            Assert(envelope.Coverage == nameof(CiAiEcosystemGraphCoverage.Partial) &&
                envelope.CurrentObservationReadiness == "NotEvaluated" &&
                envelope.FreshnessFacts.Count == 0,
                "structural coverage was conflated with an unevaluated freshness assessment");
            Assert(envelope.Diagnostics.Any(item => item.Code == "coverage.partial") &&
                envelope.Diagnostics.Any(item => item.Code == "freshness.not-evaluated"),
                "partial coverage and unevaluated freshness diagnostics were not emitted");
            var evaluated = CiAiEcosystemGraphProjectionEnvelope.Create(graph,
                new CiAiEcosystemGraphFreshnessPolicy("atlas.empty-test", TimeSpan.FromDays(1)),
                DateTimeOffset.Parse("2026-12-14T12:00:00Z"),
                DateTimeOffset.Parse("2026-12-14T12:00:00Z"));
            Assert(evaluated.CurrentObservationReadiness == "NoObservedSources",
                "empty source set was incorrectly presented as fresh");
        });

        Check("projection envelope rejects duplicate properties, unsupported schema, and payload tampering", () =>
        {
            var graph = CiAiEcosystemGraphSnapshot.FromLedgers(Focal, Array.Empty<CiAiDependencyRegistrationLedger>());
            var json = CiAiEcosystemGraphProjectionEnvelope.Create(graph,
                DateTimeOffset.Parse("2026-12-14T12:00:00Z")).ToJson();
            Throws<InvalidDataException>(() => CiAiEcosystemGraphProjectionEnvelope.FromJson(
                json.Replace("{", """{"schema":"duplicate",""", StringComparison.Ordinal)));
            Throws<InvalidDataException>(() => CiAiEcosystemGraphProjectionEnvelope.FromJson(
                json.Replace(CiAiEcosystemGraphProjectionEnvelope.CurrentSchema, "unsupported.schema", StringComparison.Ordinal)));
            Throws<InvalidDataException>(() => CiAiEcosystemGraphProjectionEnvelope.FromJson(
                json.Replace(Focal, "TrentBest/Changed", StringComparison.Ordinal)));
        });


        Check("complete inventory projection retains scoped inventory provenance without claiming global completeness", () =>
        {
            var inventory = Inventory(Focal, Target);
            var graph = CiAiEcosystemGraphSnapshot.FromInventory(Focal, inventory,
                new[]
                {
                    Ledger(Focal, 32, new string('8', 40), Target),
                    Ledger(Target, 33, new string('9', 40))
                });
            var envelope = CiAiEcosystemGraphProjectionEnvelope.Create(graph,
                DateTimeOffset.Parse("2026-12-14T14:00:00Z"));
            Assert(envelope.Coverage == nameof(CiAiEcosystemGraphCoverage.CompleteForInventory),
                "inventory-backed envelope lost its scoped coverage state");
            Assert(envelope.InventoryProviderIdentity == inventory.ProviderIdentity &&
                envelope.InventoryRevision == inventory.Revision &&
                envelope.InventoryEvidencePayloadSha256 == inventory.EvidencePayloadSha256,
                "inventory provenance was not projected");
            Assert(envelope.CoverageExplanation.Contains("not global GitHub coverage", StringComparison.Ordinal),
                "coverage explanation implied global completeness");
        });

        return passed;

        void Check(string _, Action action)
        {
            action();
            passed++;
        }
    }

    private static CiAiRepositoryInventorySnapshot Inventory(params string[] repositories)
        => Inventory(true, repositories);

    private static CiAiRepositoryInventorySnapshot Inventory(bool isComplete, params string[] repositories)
        => CiAiRepositoryInventorySnapshot.CreateFromTrustedProvider(
            "github-app-installation:test", 77, repositories, isComplete, new string('a', 64));

    private static CiAiDependencyRegistrationSnapshot Snapshot(
        string source, string sha, params string[] targets)
    {
        var registrations = targets.Select((target, index) => new
        {
            registrationId = RegistrationId(source, target, index),
            sourceRepository = source,
            targetRepository = target,
            capability = (string?)null,
            dependencyKind = "required",
            declarationIndex = index,
            candidateIndex = 0
        }).ToArray();
        var json = JsonSerializer.Serialize(new
        {
            schema = CiAiDependencyRegistrationSnapshot.CurrentSchema,
            sourceRepository = source,
            sourceCommitSha = sha,
            registrations
        });
        return CiAiDependencyRegistrationSnapshot.FromJson(json);
    }

    private static CiAiDependencyRegistrationLedger Ledger(
        string source, long revision, string sha, params string[] targets)
    {
        var snapshot = Snapshot(source, sha, targets);
        var directory = Path.Combine(Path.GetTempPath(), "ciai-graph-ledger-" + Guid.NewGuid().ToString("N"));
        try
        {
            var store = new FileCiAiDependencyRegistrationLedgerStore(directory);
            var applied = store.ApplyVerifiedSnapshot(CreateVerification(snapshot, revision));
            Assert(applied.Status == CiAiDependencyRegistrationApplyStatus.Applied && applied.Ledger is not null &&
                applied.Ledger.VerificationStatus == CiAiDependencyRegistrationVerificationStatus.VerifiedInCurrentProcess,
                "valid exact-source snapshot did not apply with current-process verification");
            return applied.Ledger!;
        }
        finally
        {
            if (Directory.Exists(directory)) Directory.Delete(directory, recursive: true);
        }
    }

    private static CiAiDependencyRegistrationLedger ReloadedLedger(string source, long revision, string sha)
    {
        var snapshot = Snapshot(source, sha);
        var directory = Path.Combine(Path.GetTempPath(), "ciai-graph-reloaded-" + Guid.NewGuid().ToString("N"));
        try
        {
            var store = new FileCiAiDependencyRegistrationLedgerStore(directory);
            store.ApplyVerifiedSnapshot(CreateVerification(snapshot, revision));
            return new FileCiAiDependencyRegistrationLedgerStore(directory).Load(source)!;
        }
        finally
        {
            if (Directory.Exists(directory)) Directory.Delete(directory, recursive: true);
        }
    }

    private static CiAiDependencyRegistrationLedger LegacyLedger(string source, long revision, string sha)
    {
        var snapshot = Snapshot(source, sha);
        var directory = Path.Combine(Path.GetTempPath(), "ciai-graph-legacy-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            var payload = snapshot.ToJson();
            var digest = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(payload))).ToLowerInvariant();
            var key = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(source.ToUpperInvariant())));
            var envelope = JsonSerializer.Serialize(new
            {
                SchemaVersion = 1,
                SourceRepository = source,
                SourceRevision = revision,
                SourceCommitSha = sha,
                SnapshotJson = payload,
                SnapshotSha256 = digest
            });
            File.WriteAllText(Path.Combine(directory, key + ".json"), envelope);
            return new FileCiAiDependencyRegistrationLedgerStore(directory).Load(source)!;
        }
        finally
        {
            if (Directory.Exists(directory)) Directory.Delete(directory, recursive: true);
        }
    }

    private static CiAiDependencyRegistrationSourceVerification CreateVerification(
        CiAiDependencyRegistrationSnapshot snapshot, long runId)
    {
        const string sourceRef = "refs/heads/development";
        var provenanceJson = $$"""
        {
          "schema": "{{CiWorkflowProvenanceRecord.CurrentSchema}}",
          "repository": "{{snapshot.SourceRepository}}",
          "runId": {{runId}},
          "runAttempt": 1,
          "workflow": {
            "ref": "{{snapshot.SourceRepository}}/.github/workflows/ci.yml@{{sourceRef}}",
            "sha": "{{WorkflowSha}}"
          },
          "event": {
            "name": "push",
            "ref": "{{sourceRef}}",
            "sha": "{{snapshot.SourceCommitSha}}",
            "pullRequest": null
          },
          "checkout": {
            "ref": "{{sourceRef}}",
            "sha": "{{snapshot.SourceCommitSha}}"
          }
        }
        """;
        var bytes = Encoding.UTF8.GetBytes(provenanceJson);
        var provenance = CiWorkflowProvenanceRecord.ParseAndValidate(bytes, snapshot.SourceRepository,
            runId, 1, Convert.ToHexString(SHA256.HashData(bytes)));
        var policy = new CiWorkflowDefinitionTrustPolicy(snapshot.SourceRepository,
            ".github/workflows/ci.yml", sourceRef, WorkflowSha);
        var workflowBytes = Encoding.UTF8.GetBytes("name: trusted source CI");
        var trustDecision = policy.Evaluate(provenance, workflowBytes, workflowBytes);
        var job = new CiWorkflowJobObservation(100, runId, 1, "build-and-test", "completed", "success",
            new Uri($"https://github.com/{snapshot.SourceRepository}/actions/runs/{runId}/job/100"),
            Array.AsReadOnly(new[]
            {
                new CiWorkflowStepObservation(1, "Build and test", "completed", "success",
                    "2026-11-28T00:00:00Z")
            }))
        {
            StartedAt = DateTimeOffset.Parse("2026-11-28T00:00:00Z"),
            CompletedAt = DateTimeOffset.Parse("2026-11-28T00:01:00Z")
        };
        var observedRun = new CiWorkflowRunEvidenceObservation(snapshot.SourceRepository,
            ".github/workflows/ci.yml", runId, 1, sourceRef, snapshot.SourceCommitSha,
            "push", "CI", CiRunStatus.Completed, CiRunConclusion.Success,
            new Uri($"https://github.com/{snapshot.SourceRepository}/actions/runs/{runId}"),
            DateTimeOffset.Parse("2026-11-28T00:02:00Z"),
            Array.AsReadOnly(new[] { job }), true, true);
        var packet = CiWorkflowEvidencePacket.FromValidatedProvenance(observedRun, provenance, trustDecision)
            .WithRequiredChecks(new[]
            {
                new CiWorkflowRequiredCheckBinding("build-and-test", "build-and-test")
            });
        return CiAiDependencyRegistrationSourceVerification.Verify(snapshot, packet, trustDecision,
            new[] { sourceRef });
    }

    private static string RegistrationId(string source, string target, int index)
    {
        var identity = string.Join("|", source.ToUpperInvariant(), target.ToUpperInvariant(), string.Empty,
            "required", index.ToString(System.Globalization.CultureInfo.InvariantCulture), "0");
        return "depreg-" + Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(identity))
            .AsSpan(0, 16)).ToLowerInvariant();
    }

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
