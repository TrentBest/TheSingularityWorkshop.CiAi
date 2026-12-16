using TheSingularityWorkshop.CiAi;

internal static class AdpRepositoryAdmissionContractTests
{
    public static int Run()
    {
        var now = DateTimeOffset.Parse("2026-12-03T00:00:00Z");
        var free = new CiAiRepositoryEntitlement("profile-owner", "entitlement-free", 5,
            now.AddDays(-1), now.AddDays(30), CiAiEntitlementVerificationStatus.Verified);
        var four = Enumerable.Range(1, 4).Select(i => $"Owner/Repo{i}").ToArray();
        var five = Enumerable.Range(1, 5).Select(i => $"Owner/Repo{i}").ToArray();
        CiAiRepositoryAdmissionReport Evaluate(string candidate, IEnumerable<string> configured,
            CiAiRepositoryEntitlement? entitlement = null) =>
            CiAiRepositoryAdmissionEvaluator.Evaluate(
                new CiAiRepositoryAdmissionRequest(candidate, configured, now, "admission-test"), entitlement ?? free);

        Assert(Evaluate("Owner/Repo5", four).Outcome == CiAiRepositoryAdmissionOutcome.Admitted, "fifth repository should be eligible");
        var sixth = Evaluate("Owner/Repo6", five);
        Assert(sixth.Outcome == CiAiRepositoryAdmissionOutcome.UpgradeRequired &&
            sixth.ResultCode == "CIAI_LICENSE_REPOSITORY_LIMIT_EXCEEDED" && !sixth.MayProceedToReservation,
            "sixth repository must be refused before work");
        var duplicate = Evaluate("owner/repo1", five);
        Assert(duplicate.Outcome == CiAiRepositoryAdmissionOutcome.Admitted &&
            duplicate.ConfiguredRepositoryCount == 5 && duplicate.ProjectedConfiguredRepositoryCount == 5,
            "existing membership must be idempotent");
        var duplicates = Evaluate("Owner/New", new[] { "Owner/Repo1", "owner/repo1", "OWNER/REPO1" });
        Assert(duplicates.ConfiguredRepositoryCount == 1, "repository identities must be case-insensitively unique");
        var paid = new CiAiRepositoryEntitlement("profile-owner", "entitlement-paid", 50,
            now.AddDays(-1), now.AddDays(30), CiAiEntitlementVerificationStatus.Verified);
        Assert(Evaluate("Owner/Repo6", five, paid).Outcome == CiAiRepositoryAdmissionOutcome.Admitted,
            "paid entitlement must use its explicit limit");
        var expired = new CiAiRepositoryEntitlement("profile-owner", "entitlement-expired", 50,
            now.AddDays(-30), now, CiAiEntitlementVerificationStatus.Verified);
        Assert(Evaluate("Owner/Repo1", five, expired).Outcome == CiAiRepositoryAdmissionOutcome.EntitlementUnavailable,
            "an existing repository must not bypass an expired entitlement");
        var unavailable = new CiAiRepositoryEntitlement("profile-owner", "entitlement-missing", 50,
            now.AddDays(-1), now.AddDays(30), CiAiEntitlementVerificationStatus.Unavailable);
        Assert(Evaluate("Owner/New", four, unavailable).Outcome == CiAiRepositoryAdmissionOutcome.EntitlementUnavailable,
            "unverifiable entitlement must fail closed");
        Assert(Evaluate("Owner/New", four).MayProceedToReservation, "eligible admission should proceed to atomic reservation");
        var enrollment = new AdpRepositoryEnrollment(new AdpId("adp-1"), "profile-owner", 123456,
            "Owner/Repo1", "profile-actor", AdpRepositoryEnrollmentState.Active, "github-permission-check:abc",
            now, 1);
        Assert(enrollment.GitHubRepositoryId == 123456 && enrollment.State == AdpRepositoryEnrollmentState.Active,
            "address-book membership must retain immutable repository identity and state");
        Throws<ArgumentException>(() => new AdpRepositoryEnrollment(new AdpId("adp-1"), "profile-owner", 0,
            "Owner/Repo1", "profile-actor", AdpRepositoryEnrollmentState.Active, "evidence", now, 1));
        Throws<ArgumentException>(() => new AdpRepositoryEnrollment(default, "profile-owner", 123456,
            "Owner/Repo1", "profile-actor", AdpRepositoryEnrollmentState.Active, "evidence", now, 1));
        return 10;
    }
    private static void Assert(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); }
    private static void Throws<T>(Action action) where T : Exception { try { action(); } catch (T) { return; } throw new InvalidOperationException($"Expected {typeof(T).Name}."); }
}
