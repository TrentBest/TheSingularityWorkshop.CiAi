using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using TheSingularityWorkshop.CiAi;

internal static class CiAiEcosystemGraphSnapshotContractTests
{
    private const string Focal = "TrentBest/TheSingularityWorkshop.CiAi";
    private const string Target = "TrentBest/TheSingularityWorkshop.GUI";

    public static int Run()
    {
        var passed = 0;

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

        return passed;

        void Check(string _, Action action)
        {
            action();
            passed++;
        }
    }

    private static CiAiDependencyRegistrationLedger Ledger(
        string source, long revision, string sha, params string[] targets)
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

        var snapshot = CiAiDependencyRegistrationSnapshot.FromJson(json);
        var applied = CiAiDependencyRegistrationLedger.ApplyVerifiedSnapshot(null, snapshot, revision);
        Assert(applied.Status == CiAiDependencyRegistrationApplyStatus.Applied && applied.Ledger is not null,
            "valid exact-source snapshot did not apply");
        return applied.Ledger!;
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
