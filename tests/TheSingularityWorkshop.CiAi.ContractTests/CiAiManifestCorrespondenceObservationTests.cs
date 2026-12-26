using TheSingularityWorkshop.CiAi;

namespace TheSingularityWorkshop.CiAi.ContractTests;

public static class CiAiManifestCorrespondenceObservationTests
{
    public static void Run()
    {
        Check("manifest correspondence preserves independent source provenance and schema identities", () =>
        {
            var observation = New();
            Assert(observation.ExperiencesRepository == "TrentBest/TheSingularityWorkshop.Experiences", "Experiences owner changed");
            Assert(observation.AnyAppRepository == "TrentBest/AnyApp", "AnyApp owner changed");
            Assert(observation.ExperiencesSchema == "workshop.experience-manifest.v1", "Experiences schema changed");
            Assert(observation.AnyAppSchema == "anyapp.portable-experience.v1", "AnyApp schema changed");
            Assert(observation.ExperiencesSourceCommitSha == new string('a', 40), "Experiences commit not normalized");
            Assert(observation.AnyAppSourceBlobSha == new string('d', 40), "AnyApp blob not normalized");
            Assert(observation.RuntimeId == 77, "AnyApp runtime identity was lost");
        });

        Check("candidate correspondence does not claim verification", () =>
        {
            var observation = New();
            Assert(observation.EvidenceState == "candidate", "candidate was promoted");
            Assert(observation.FieldMappings.Any(mapping => mapping.SourceField == "experienceKey" &&
                mapping.TargetField is null && mapping.State == "unmapped"), "Experiences-only identity field was dropped");
            Assert(observation.FieldMappings.Any(mapping => mapping.SourceField == "requirements" &&
                mapping.TargetField is null && mapping.State == "unmapped"), "semantic requirements were dropped");
            Assert(observation.FieldMappings.Any(mapping => mapping.SourceField == "runtimeId" &&
                mapping.TargetField is null && mapping.State == "unmapped"), "AnyApp runtime identity was dropped");
        });

        Check("only explicit verified field mappings can form a verified correspondence", () =>
        {
            Throws<ArgumentException>(() => New(identityState: "verified"));
            var mappings = new[]
            {
                new CiAiManifestFieldMapping("experienceId", "experienceId", "verified"),
                new CiAiManifestFieldMapping("version", "version", "verified")
            };
            Assert(New(identityState: "verified", fieldMappings: mappings,
                verificationEvidence: "https://github.com/TrentBest/TheSingularityWorkshop.CiAi/issues/140").IdentityState == "verified",
                "explicit evidence-backed verified mappings were rejected");
        });

        Check("manifest correspondence rejects malformed source provenance and identity", () =>
        {
            Throws<ArgumentException>(() => New(experiencesSourceCommitSha: "bad"));
            Throws<ArgumentException>(() => New(anyAppSourceBlobSha: "bad"));
            Throws<ArgumentException>(() => New(experiencesSourcePath: "../manifest.json"));
            Throws<ArgumentOutOfRangeException>(() => New(experienceId: 0));
            Throws<ArgumentOutOfRangeException>(() => New(runtimeId: 0));
            Throws<ArgumentException>(() => New(identityState: "authorized"));
            Throws<ArgumentException>(() => New(fieldMappings: new[]
            {
                new CiAiManifestFieldMapping("experienceId", null, "candidate")
            }));
        });
    }

    private static CiAiManifestCorrespondenceObservation New(
        string experiencesSourceCommitSha = "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa",
        string experiencesSourcePath = "docs/contracts/experience-manifest.schema.json",
        string experiencesSourceBlobSha = "bbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbb",
        string anyAppSourceCommitSha = "cccccccccccccccccccccccccccccccccccccccc",
        string anyAppSourcePath = "PortableExperienceManifest.cs",
        string anyAppSourceBlobSha = "dddddddddddddddddddddddddddddddddddddddd",
        ulong experienceId = 42,
        string experienceVersion = "1.0.0",
        ulong runtimeId = 77,
        string identityState = "candidate",
        IReadOnlyList<CiAiManifestFieldMapping>? fieldMappings = null,
        string? verificationEvidence = null) =>
        new(experiencesSourceCommitSha, experiencesSourcePath, experiencesSourceBlobSha,
            anyAppSourceCommitSha, anyAppSourcePath, anyAppSourceBlobSha,
            experienceId, experienceVersion, runtimeId, identityState,
            fieldMappings ?? new[]
            {
                new CiAiManifestFieldMapping("experienceId", "experienceId", "candidate"),
                new CiAiManifestFieldMapping("version", "version", "candidate"),
                new CiAiManifestFieldMapping("experienceKey", null, "unmapped"),
                new CiAiManifestFieldMapping("title", null, "unmapped"),
                new CiAiManifestFieldMapping("artifacts", null, "unmapped"),
                new CiAiManifestFieldMapping("requirements", null, "unmapped"),
                new CiAiManifestFieldMapping("runtimeId", null, "unmapped"),
                new CiAiManifestFieldMapping("roots", null, "unmapped"),
                new CiAiManifestFieldMapping("configurations", null, "unmapped")
            },
            DateTimeOffset.Parse("2026-12-26T21:00:00Z"), verificationEvidence);

    private static void Check(string name, Action action)
    {
        try { action(); }
        catch (Exception exception) { throw new InvalidOperationException($"Contract check failed: {name}.", exception); }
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
