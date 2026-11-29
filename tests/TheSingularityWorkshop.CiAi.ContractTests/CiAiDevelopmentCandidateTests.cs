using TheSingularityWorkshop.CiAi;

namespace TheSingularityWorkshop.CiAi.ContractTests;

internal static class CiAiDevelopmentCandidateTests
{
    public static void Run()
    {
        var files = new[]
        {
            new CiAiCandidateFile("src/Feature.cs", new string('A', 64)),
            new CiAiCandidateFile("tests/FeatureTests.cs", new string('b', 64))
        };
        var created = DateTimeOffset.Parse("2026-11-29T04:00:00Z");
        var candidate = CiAiDevelopmentCandidate.Create("TrentBest/Example",
            new string('c', 40), "task-113", "correlation-113", "invocation-7",
            new string('d', 64), files, created);

        Assert(candidate.CandidateId.StartsWith("candidate_", StringComparison.Ordinal),
            "candidate ID must be an opaque stable digest identity");
        Assert(candidate.HasValidIdentity(), "factory-produced candidate must validate");
        Assert(candidate.Files[0].Path == "src/Feature.cs",
            "manifest must be sorted deterministically");
        Assert(candidate.Files[0].ContentSha256 == new string('a', 64),
            "file digests must be normalized");
        Assert(candidate.CandidateId == CiAiDevelopmentCandidate.Create("TrentBest/Example",
            new string('c', 40), "task-113", "correlation-113", "invocation-7",
            new string('d', 64), files.Reverse(), created).CandidateId,
            "input ordering must not change candidate identity");

        var changedContent = files.Select(file => file with
        {
            ContentSha256 = file.Path == "src/Feature.cs" ? new string('e', 64) : file.ContentSha256
        });
        var changed = CiAiDevelopmentCandidate.Create("TrentBest/Example",
            new string('c', 40), "task-113", "correlation-113", "invocation-7",
            new string('d', 64), changedContent, created);
        Assert(candidate.CandidateId != changed.CandidateId,
            "changed file content must change candidate identity");

        var changedBase = CiAiDevelopmentCandidate.Create("TrentBest/Example",
            new string('f', 40), "task-113", "correlation-113", "invocation-7",
            new string('d', 64), files, created);
        Assert(candidate.CandidateId != changedBase.CandidateId,
            "changed base revision must change candidate identity");

        Throws<ArgumentException>(() => CiAiDevelopmentCandidate.Create("TrentBest/Example",
            new string('c', 40), "task-113", "correlation-113", "invocation-7",
            new string('d', 64), files.Append(files[0]), created));
        Throws<ArgumentException>(() => CiAiDevelopmentCandidate.Create("TrentBest/Example",
            new string('c', 40), "task-113", "correlation-113", "invocation-7",
            new string('d', 64), new[] { new CiAiCandidateFile("../escape.cs", new string('a', 64)) }, created));
        Throws<ArgumentException>(() => CiAiDevelopmentCandidate.Create("TrentBest/Example",
            new string('c', 40), "task-113", "correlation-113", "invocation-7",
            "not-a-digest", files, created));
        Throws<ArgumentException>(() => CiAiDevelopmentCandidate.Create("TrentBest/Example",
            new string('c', 40), "task-113", "correlation-113", "invocation-7",
            new string('d', 64), files, default));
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
