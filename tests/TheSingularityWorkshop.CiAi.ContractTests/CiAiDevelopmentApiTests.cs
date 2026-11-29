using TheSingularityWorkshop.CiAi;

internal static class CiAiDevelopmentApiTests
{
    public static void Run()
    {
        var now = DateTimeOffset.Parse("2026-11-29T04:00:00Z");
        var candidate = CiAiDevelopmentCandidate.Create("TrentBest/Example",
            new string('a', 40), "task-113", "correlation-113", "invocation-9",
            new string('b', 64),
            new[] { new CiAiCandidateFile("src/Feature.cs", new string('c', 64)) }, now);

        var host = new FakeHost(candidate);
        var api = new CiAiDevelopmentApi(host);

        var pending = api.SubmitCandidateAsync(candidate).GetAwaiter().GetResult();
        Assert(pending.CandidateId == candidate.CandidateId &&
            pending.State == CiAiCandidateApprovalState.AwaitingHumanApproval &&
            host.IntroductionCalls == 0,
            "candidate admission must persist a pending approval item without introducing source");

        var receipt = Receipt(candidate, now);
        var introduced = api.IntroduceApprovedCandidateAsync(candidate.CandidateId, receipt,
            now.AddMinutes(1)).GetAwaiter().GetResult();
        Assert(introduced.State == CiAiCandidateIntroductionState.IntroducedToIsolatedFeatureBranch &&
            introduced.Branch.StartsWith("feature/", StringComparison.Ordinal) &&
            host.IntroductionCalls == 1,
            "valid host receipt should reach the isolated-branch host boundary");

        var mismatched = Receipt(candidate, now) with
        {
            CandidateId = "candidate_" + new string('f', 64)
        };
        Throws<UnauthorizedAccessException>(() => api.IntroduceApprovedCandidateAsync(
            candidate.CandidateId, mismatched, now.AddMinutes(1)).GetAwaiter().GetResult());
        Assert(host.IntroductionCalls == 1,
            "mismatched approval must be rejected before host introduction");

        var expired = Receipt(candidate, now) with { ExpiresAt = now.AddMinutes(1) };
        Throws<UnauthorizedAccessException>(() => api.IntroduceApprovedCandidateAsync(
            candidate.CandidateId, expired, now.AddMinutes(2)).GetAwaiter().GetResult());
        Assert(host.IntroductionCalls == 1,
            "expired approval must not reach host introduction");
    }

    private static CiAiCandidateApprovalReceipt Receipt(CiAiDevelopmentCandidate candidate, DateTimeOffset now) =>
        new(CiAiCandidateApprovalReceipt.CurrentSchemaVersion, "approval-113", "trusted-host",
            "human-reviewer", candidate.CandidateId, candidate.Repository, candidate.BaseSha,
            candidate.ManifestSha256, CiAiCandidateApprovalOperation.IntroduceToIsolatedFeatureBranch,
            candidate.Files.Select(file => file.Path).ToArray(), now, now.AddMinutes(10), "host-signature");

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

    private sealed class FakeHost(CiAiDevelopmentCandidate candidate) : ICiAiDevelopmentHost
    {
        public int IntroductionCalls { get; private set; }

        public Task<CiAiCandidateApprovalRequest> StageCandidateForApprovalAsync(
            CiAiDevelopmentCandidate submitted, CancellationToken cancellationToken)
        {
            Assert(submitted.CandidateId == candidate.CandidateId, "unexpected candidate submitted");
            return Task.FromResult(new CiAiCandidateApprovalRequest(candidate.CandidateId,
                "approval-item-113", CiAiCandidateApprovalState.AwaitingHumanApproval,
                candidate.CreatedAt));
        }

        public Task<CiAiDevelopmentCandidate?> GetCandidateAsync(string candidateId,
            CancellationToken cancellationToken) =>
            Task.FromResult<CiAiDevelopmentCandidate?>(candidateId == candidate.CandidateId ? candidate : null);

        public Task<CiAiCandidateIntroductionResult> IntroduceApprovedCandidateAsync(
            CiAiDevelopmentCandidate submitted, CiAiCandidateApprovalReceipt approval,
            CancellationToken cancellationToken)
        {
            IntroductionCalls++;
            return Task.FromResult(new CiAiCandidateIntroductionResult(submitted.CandidateId,
                submitted.Repository, "feature/task-113", new string('d', 40),
                CiAiCandidateIntroductionState.IntroducedToIsolatedFeatureBranch,
                candidate.CreatedAt.AddMinutes(2)));
        }
    }
}
