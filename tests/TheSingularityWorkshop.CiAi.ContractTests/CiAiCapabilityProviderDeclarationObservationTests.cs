using TheSingularityWorkshop.CiAi;

namespace TheSingularityWorkshop.CiAi.ContractTests;

public static class CiAiCapabilityProviderDeclarationObservationTests
{
    public static void Run()
    {
        Check("provider declaration observation preserves exact source provenance", () =>
        {
            var observation = New();
            Assert(observation.SourceRepository == "TrentBest/AnyApp", "source repository changed");
            Assert(observation.SourceCommitSha == new string('a', 40), "source commit was not normalized");
            Assert(observation.SourceBlobSha == new string('b', 40), "source blob was not normalized");
            Assert(observation.SourcePath == "ForgeMicroBundle.cs", "source path changed");
            Assert(observation.EvidenceState == "declared", "declaration was upgraded to another evidence state");
        });

        Check("legacy unversioned declarations remain visible but are not version-pinned", () =>
        {
            var observation = New();
            Assert(observation.ProviderId == "workshop-forge", "provider ID changed");
            Assert(observation.ProviderContractVersion is null && !observation.IsVersionPinned,
                "legacy declaration was treated as exact typed resolution evidence");
        });

        Check("versioned declarations retain exact provider contract version", () =>
        {
            var observation = New(providerContractVersion: "1.2.0");
            Assert(observation.ProviderContractVersion == "1.2.0" && observation.IsVersionPinned,
                "provider contract version was not preserved");
        });

        Check("provider declaration identity is deterministic and independent of source revision", () =>
        {
            var first = New();
            var second = New(sourceCommitSha: new string('c', 40), sourceBlobSha: new string('d', 40));
            Assert(first.Id == second.Id, "same declaration identity changed across source revisions");
        });

        Check("different provider contract versions produce distinct declaration identities", () =>
        {
            Assert(New(providerContractVersion: "1.0.0").Id != New(providerContractVersion: "2.0.0").Id,
                "contract version was omitted from declaration identity");
        });

        Check("provider declaration observation rejects malformed provenance and identity", () =>
        {
            Throws<ArgumentException>(() => New(sourceCommitSha: "abc"));
            Throws<ArgumentException>(() => New(sourceBlobSha: "abc"));
            Throws<ArgumentException>(() => New(sourcePath: "../ForgeMicroBundle.cs"));
            Throws<ArgumentException>(() => New(sourcePath: "/ForgeMicroBundle.cs"));
            Throws<ArgumentOutOfRangeException>(() => New(bundleId: 0));
            Throws<ArgumentException>(() => New(providerId: " "));
            Throws<ArgumentException>(() => New(providerContractVersion: " "));
            Throws<ArgumentException>(() => New(observedAtUtc: DateTimeOffset.MinValue));
        });
    }

    private static CiAiCapabilityProviderDeclarationObservation New(
        string sourceCommitSha = "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa",
        string sourceBlobSha = "bbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbb",
        string sourcePath = "ForgeMicroBundle.cs",
        ulong bundleId = 3201,
        string providerId = "workshop-forge",
        string? providerContractVersion = null,
        DateTimeOffset? observedAtUtc = null) =>
        new("TrentBest/AnyApp", sourceCommitSha, sourcePath, sourceBlobSha,
            bundleId, "1.0.0", providerId,
            observedAtUtc ?? DateTimeOffset.Parse("2026-12-20T18:00:00Z"),
            providerContractVersion);

    private static void Check(string name, Action action)
    {
        try { action(); }
        catch (Exception exception)
        {
            throw new InvalidOperationException($"Contract check failed: {name}.", exception);
        }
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
