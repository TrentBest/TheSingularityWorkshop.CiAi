using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;
using TheSingularityWorkshop.CiAi;

internal static class AtomicFileAdpRepositoryAddressBookStoreTests
{
    private static readonly DateTimeOffset Now = DateTimeOffset.Parse("2026-12-03T08:00:00Z");

    public static async Task<int> RunAsync()
    {
        var root = Path.Combine(Path.GetTempPath(), "ciai-address-book-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            var verifier = new FixedEntitlementVerifier(new CiAiRepositoryEntitlement(
                "licensee-1", "free-5", 5, Now.AddDays(-1), Now.AddDays(30),
                CiAiEntitlementVerificationStatus.Verified));
            var time = new FixedTimeProvider(Now);
            var store = new AtomicFileAdpRepositoryAddressBookStore(root, verifier, time);
            var proof = new byte[] { 1, 2, 3 };

            for (var index = 1; index <= 5; index++)
            {
                var result = await store.TryEnrollAsync(Enrollment(index, "Owner", $"Repo{index}", "adp-a"), proof);
                Assert(result.Outcome == AdpRepositoryEnrollmentOutcome.Enrolled && result.MayStartWork,
                    $"repository {index} should be atomically enrolled");
            }

            var sixth = await store.TryEnrollAsync(Enrollment(6, "Owner", "Repo6", "adp-b"), proof);
            Assert(sixth.Outcome == AdpRepositoryEnrollmentOutcome.UpgradeRequired &&
                !sixth.MayStartWork && sixth.ResultCode == "CIAI_LICENSE_REPOSITORY_LIMIT_EXCEEDED",
                "sixth repository across a second ADP must fail closed");

            var duplicate = await store.TryEnrollAsync(Enrollment(1, "Owner", "Repo1", "adp-a"), proof);
            Assert(duplicate.Outcome == AdpRepositoryEnrollmentOutcome.AlreadyEnrolled && duplicate.MayStartWork,
                "same repository enrollment must be idempotent");

            var conflict = await store.TryEnrollAsync(Enrollment(1, "Owner", "Repo1", "adp-b"), proof);
            Assert(conflict.Outcome == AdpRepositoryEnrollmentOutcome.RepositoryConflict && !conflict.MayStartWork,
                "one GitHub repository ID must not be enrolled into two ADPs");

            var renameCollision = await store.TryEnrollAsync(Enrollment(1, "Owner", "Repo2", "adp-a"), proof);
            Assert(renameCollision.Outcome == AdpRepositoryEnrollmentOutcome.RepositoryConflict,
                "repository rename must not collide with another active canonical name");

            var renamed = await store.TryEnrollAsync(Enrollment(1, "RenamedOwner", "RenamedRepo", "adp-a"), proof);
            Assert(renamed.Outcome == AdpRepositoryEnrollmentOutcome.Enrolled &&
                renamed.Enrollment?.Version == 2 &&
                renamed.Enrollment.CanonicalRepository == "RenamedOwner/RenamedRepo",
                "repository rename must preserve immutable GitHub ID and advance membership version");

            var nameConflict = await store.TryEnrollAsync(Enrollment(7, "RenamedOwner", "RenamedRepo", "adp-b"), proof);
            Assert(nameConflict.Outcome == AdpRepositoryEnrollmentOutcome.RepositoryConflict,
                "a canonical repository name cannot be claimed by a different immutable repository ID");

            var mismatchVerifier = new FixedEntitlementVerifier(new CiAiRepositoryEntitlement(
                "different-licensee", "wrong-owner", 50, Now.AddDays(-1), Now.AddDays(30),
                CiAiEntitlementVerificationStatus.Verified));
            var mismatchStore = new AtomicFileAdpRepositoryAddressBookStore(root, mismatchVerifier, time);
            var mismatch = await mismatchStore.TryEnrollAsync(Enrollment(8, "Owner", "Repo8", "adp-a"), proof);
            Assert(mismatch.Outcome == AdpRepositoryEnrollmentOutcome.EntitlementUnavailable,
                "entitlement bound to another licensee must be rejected");

            var unavailableStore = new AtomicFileAdpRepositoryAddressBookStore(root,
                new FixedEntitlementVerifier(null), time);
            var unavailable = await unavailableStore.TryEnrollAsync(Enrollment(8, "Owner", "Repo8", "adp-a"), proof);
            Assert(unavailable.Outcome == AdpRepositoryEnrollmentOutcome.EntitlementUnavailable,
                "unverifiable entitlement must fail closed");

            var expiredStore = new AtomicFileAdpRepositoryAddressBookStore(root,
                new FixedEntitlementVerifier(new CiAiRepositoryEntitlement(
                    "licensee-1", "expired", 50, Now.AddDays(-10), Now,
                    CiAiEntitlementVerificationStatus.Verified)), time);
            var expired = await expiredStore.TryEnrollAsync(Enrollment(8, "Owner", "Repo8", "adp-a"), proof);
            Assert(expired.Outcome == AdpRepositoryEnrollmentOutcome.EntitlementUnavailable,
                "expired entitlement must be rejected");

            var restarted = new AtomicFileAdpRepositoryAddressBookStore(root, verifier, time);
            var loaded = await restarted.FindByGitHubRepositoryIdAsync(1);
            Assert(loaded?.CanonicalRepository == "RenamedOwner/RenamedRepo" && loaded.Version == 2,
                "durable restart must preserve the repository rename and version");
            var adpEntries = await restarted.ListByAdpAsync(new AdpId("adp-a"));
            Assert(adpEntries.Count == 5 &&
                adpEntries.Select(item => item.GitHubRepositoryId).Distinct().Count() == 5,
                "ADP projection must return only its unique persisted memberships");

            var emptyProof = await store.TryEnrollAsync(Enrollment(9, "Owner", "Repo9", "adp-a"), ReadOnlyMemory<byte>.Empty);
            Assert(emptyProof.Outcome == AdpRepositoryEnrollmentOutcome.InvalidRequest,
                "empty signed entitlement proof must be rejected before verification");

            // Model a removed membership, then consume the newly freed slot with another
            // repository. Reactivation must be treated as a new active enrollment.
            var reactivationRoot = Path.Combine(root, "reactivation");
            var reactivationStore = new AtomicFileAdpRepositoryAddressBookStore(reactivationRoot, verifier, time);
            for (var index = 1; index <= 5; index++)
            {
                var enrolled = await reactivationStore.TryEnrollAsync(
                    Enrollment(index, "Owner", $"Repo{index}", "adp-a"), proof);
                if (enrolled.Outcome != AdpRepositoryEnrollmentOutcome.Enrolled)
                    throw new InvalidOperationException("Reactivation fixture must begin at the five-repository limit.");
            }

            MarkFirstEnrollmentRemoved(reactivationRoot);
            var replacement = await reactivationStore.TryEnrollAsync(
                Enrollment(6, "Other", "Repo6", "adp-b"), proof);
            Assert(replacement.Outcome == AdpRepositoryEnrollmentOutcome.Enrolled && replacement.MayStartWork,
                "a different repository must be able to consume the slot freed by removal");

            var reactivation = await reactivationStore.TryEnrollAsync(
                Enrollment(1, "Owner", "Repo1", "adp-a"), proof);
            Assert(reactivation.Outcome == AdpRepositoryEnrollmentOutcome.UpgradeRequired &&
                !reactivation.MayStartWork,
                "reactivating a removed repository must consume a slot and fail when the licensee is at capacity");

            var concurrentStore = new AtomicFileAdpRepositoryAddressBookStore(
                Path.Combine(root, "concurrent"), verifier, time);
            var concurrentResults = await Task.WhenAll(Enumerable.Range(1, 12).Select(index =>
                concurrentStore.TryEnrollAsync(
                    Enrollment(100 + index, "Concurrent", string.Concat("Repo", index),
                        index % 2 == 0 ? "adp-even" : "adp-odd"), proof).AsTask()));
            Assert(concurrentResults.Count(item => item.Outcome == AdpRepositoryEnrollmentOutcome.Enrolled) == 5 &&
                concurrentResults.Count(item => item.Outcome == AdpRepositoryEnrollmentOutcome.UpgradeRequired) == 7,
                "concurrent enrollment across ADPs must serialize at the licensee-wide five-repository boundary");

            var corruptRoot = Path.Combine(root, "corrupt");
            Directory.CreateDirectory(corruptRoot);
            var corruptSnapshot = Path.Combine(corruptRoot, "address-book.json");
            File.Copy(Path.Combine(root, "address-book.json"), corruptSnapshot);
            var corruptJson = File.ReadAllText(corruptSnapshot).Replace(
                "RenamedOwner", "TamperedOwner", StringComparison.Ordinal);
            File.WriteAllText(corruptSnapshot, corruptJson);
            var corruptStore = new AtomicFileAdpRepositoryAddressBookStore(corruptRoot, verifier, time);
            await ThrowsAsync<InvalidDataException>(() => corruptStore.FindByGitHubRepositoryIdAsync(1).AsTask());

            return 21;
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    private static void MarkFirstEnrollmentRemoved(string directory)
    {
        var path = Path.Combine(directory, "address-book.json");
        var envelope = JsonNode.Parse(File.ReadAllText(path))!.AsObject();
        var payload = envelope["payloadJson"]!.GetValue<string>();
        var entries = JsonNode.Parse(payload)!.AsArray();
        entries[0]!["state"] = (int)AdpRepositoryEnrollmentState.Removed;

        var updatedPayload = entries.ToJsonString();
        envelope["payloadJson"] = updatedPayload;
        envelope["payloadSha256"] = Convert.ToHexString(
            SHA256.HashData(Encoding.UTF8.GetBytes(updatedPayload))).ToLowerInvariant();
        File.WriteAllText(path, envelope.ToJsonString());
    }

    private static AdpRepositoryEnrollment Enrollment(long id, string owner, string repository, string adp) =>
        new(new AdpId(adp), "licensee-1", id, owner + "/" + repository,
            "actor-profile", AdpRepositoryEnrollmentState.Active, "github-permission-evidence:" + id,
            Now, 1);

    private static void Assert(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    private static async Task ThrowsAsync<T>(Func<Task> action) where T : Exception
    {
        try { await action(); }
        catch (T) { return; }
        throw new InvalidOperationException($"Expected {typeof(T).Name}.");
    }
    private sealed class FixedEntitlementVerifier(CiAiRepositoryEntitlement? entitlement)
        : ICiAiRepositoryEntitlementProofVerifier
    {
        public async ValueTask<CiAiRepositoryEntitlement?> VerifyAsync(
            ReadOnlyMemory<byte> signedEntitlementProof, CancellationToken cancellationToken = default)
        {
            await Task.Yield();
            cancellationToken.ThrowIfCancellationRequested();
            return entitlement;
        }
    }

    private sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
