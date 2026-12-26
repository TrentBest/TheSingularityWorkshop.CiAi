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
            Assert(observation.ExperiencesExperienceId == 42 && observation.AnyAppExperienceId == 42,
                "independent Experience IDs were not preserved");
            Assert(observation.ExperiencesVersion == "1.0.0" && observation.AnyAppVersion == "1.0.0",
                "independent versions were not preserved");
            Assert(observation.RuntimeId == 77, "AnyApp runtime identity was lost");
        });

        Check("candidate correspondence does not claim verification and retains unmatched fields", () =>
        {
            var observation = New();
            Assert(observation.EvidenceState == "candidate", "candidate was promoted");
            Assert(observation.FieldMappings.Any(mapping => mapping.SourceContract == "experiences" &&
                mapping.SourceField == "experienceKey" && mapping.TargetField is null &&
                mapping.State == "unmapped"), "Experiences-only identity field was dropped");
            Assert(observation.FieldMappings.Any(mapping => mapping.SourceContract == "experiences" &&
                mapping.SourceField == "requirements" && mapping.TargetField is null &&
                mapping.State == "unmapped"), "semantic requirements were dropped");
            Assert(observation.FieldMappings.Any(mapping => mapping.SourceContract == "anyapp" &&
                mapping.SourceField == "runtimeId" && mapping.TargetField is null &&
                mapping.State == "unmapped"), "AnyApp runtime identity was dropped");
            Assert(observation.FieldMappings.Any(mapping => mapping.SourceContract == "anyapp" &&
                mapping.SourceField == "configurations" && mapping.TargetField is null &&
                mapping.State == "unmapped"), "AnyApp configuration snapshots were dropped");
        });

        Check("mismatched source identities remain independently representable", () =>
        {
            var observation = New(anyAppExperienceId: 99, anyAppVersion: "2.0.0", identityState: "unmatched");
            Assert(observation.ExperiencesExperienceId == 42 && observation.AnyAppExperienceId == 99,
                "mismatched Experience IDs were collapsed");
            Assert(observation.ExperiencesVersion == "1.0.0" && observation.AnyAppVersion == "2.0.0",
                "mismatched versions were collapsed");
            Assert(observation.IdentityState == "unmatched", "mismatched identity was upgraded");
        });

        Check("verified correspondence requires equal identity values and explicit evidence", () =>
        {
            Throws<ArgumentException>(() => New(identityState: "verified"));
            Throws<ArgumentException>(() => New(identityState: "verified", anyAppExperienceId: 99));
            var mappings = new[]
            {
                new CiAiManifestFieldMapping("experiences", "experienceId", "experienceId", "verified"),
                new CiAiManifestFieldMapping("experiences", "version", "version", "verified")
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
            Throws<ArgumentOutOfRangeException>(() => New(experiencesExperienceId: 0));
            Throws<ArgumentOutOfRangeException>(() => New(anyAppExperienceId: 0));
            Throws<ArgumentOutOfRangeException>(() => New(runtimeId: 0));
            Throws<ArgumentException>(() => New(identityState: "authorized"));
            Throws<ArgumentException>(() => New(fieldMappings: new[]
            {
                new CiAiManifestFieldMapping("experiences", "experienceId", null, "candidate")
            }));
            Throws<ArgumentException>(() => New(fieldMappings: new[]
            {
                new CiAiManifestFieldMapping("unknown", "experienceId", null, "unmapped")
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
        ulong experiencesExperienceId = 42,
        string experiencesVersion = "1.0.0",
        ulong anyAppExperienceId = 42,
        string anyAppVersion = "1.0.0",
        ulong runtimeId = 77,
        string identityState = "candidate",
        IReadOnlyList<CiAiManifestFieldMapping>? fieldMappings = null,
        string? verificationEvidence = null) =>
        new(experiencesSourceCommitSha, experiencesSourcePath, experiencesSourceBlobSha,
            anyAppSourceCommitSha, anyAppSourcePath, anyAppSourceBlobSha,
            experiencesExperienceId, experiencesVersion, anyAppExperienceId, anyAppVersion,
            runtimeId, identityState,
            fieldMappings ?? new[]
            {
                new CiAiManifestFieldMapping("experiences", "experienceId", "experienceId", "candidate"),
                new CiAiManifestFieldMapping("experiences", "version", "version", "candidate"),
                new CiAiManifestFieldMapping("experiences", "experienceKey", null, "unmapped"),
                new CiAiManifestFieldMapping("experiences", "title", null, "unmapped"),
                new CiAiManifestFieldMapping("experiences", "artifacts", null, "unmapped"),
                new CiAiManifestFieldMapping("experiences", "requirements", null, "unmapped"),
                new CiAiManifestFieldMapping("anyapp", "experienceId", "experienceId", "candidate"),
                new CiAiManifestFieldMapping("anyapp", "version", "version", "candidate"),
                new CiAiManifestFieldMapping("anyapp", "runtimeId", null, "unmapped"),
                new CiAiManifestFieldMapping("anyapp", "roots", null, "unmapped"),
                new CiAiManifestFieldMapping("anyapp", "configurations", null, "unmapped")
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
