using TheSingularityWorkshop.CiAi;

namespace TheSingularityWorkshop.CiAi.ContractTests;

internal static class CiAiHumanInteractionContractsTests
{
    public static void Run()
    {
        var now = DateTimeOffset.UtcNow;
        var session = new CiAiHumanSessionReference(
            "session-1", "user-subject-1", "owner/repository", "conversation-1", null, 12, now);
        Assert(session.Repository == "owner/repository", "session retains canonical repository identity");
        Assert(session.LastAcknowledgedEventSequence == 12, "session retains acknowledged event cursor");

        Throws<ArgumentException>(() => new CiAiHumanSessionReference(
            "session-2", "user", "owner/repo/extra", null, null, 0, now),
            "session rejects non-canonical repository identity");
        Throws<ArgumentOutOfRangeException>(() => new CiAiHumanSessionReference(
            "session-3", "user", "owner/repository", null, null, -1, now),
            "session rejects negative event cursor");

        var message = new CiAiHumanInteractionMessage(
            "message-1", session.SessionId, CiAiHumanInteractionIntent.DirectConversation,
            CiAiHumanMessageSpeaker.Human, "What failed?", now);
        Assert(message.Intent == CiAiHumanInteractionIntent.DirectConversation,
            "direct conversation intent is explicit");
        Assert(message.Speaker == CiAiHumanMessageSpeaker.Human,
            "message speaker provenance is explicit");

        var multiline = new CiAiHumanInteractionMessage(
            "message-multiline", session.SessionId, CiAiHumanInteractionIntent.DirectConversation,
            CiAiHumanMessageSpeaker.Human, "First line\r\nSecond line\twith detail", now);
        Assert(multiline.Content.Contains("\r\n", StringComparison.Ordinal) &&
               multiline.Content.Contains('\t'),
            "message content preserves normal multiline text and tabs");
        Throws<ArgumentException>(() => new CiAiHumanInteractionMessage(
            "message-2", session.SessionId, CiAiHumanInteractionIntent.WorkRequest,
            CiAiHumanMessageSpeaker.Human, "  ", now),
            "message rejects empty content");

        var unknown = new CiAiHumanRepositorySnapshot(
            "owner/repository", CiAiHumanRepositoryHealth.Unknown, now, "unavailable",
            null, null, null, 0);
        Assert(unknown.Health == CiAiHumanRepositoryHealth.Unknown && unknown.BuildEvidenceReference is null,
            "missing repository evidence remains explicitly unknown");
        Throws<ArgumentException>(() => new CiAiHumanRepositorySnapshot(
            "owner/repo/extra", CiAiHumanRepositoryHealth.Healthy, now, "provider",
            null, null, null, 0),
            "snapshot rejects non-canonical repository identity");
        Throws<ArgumentOutOfRangeException>(() => new CiAiHumanRepositorySnapshot(
            "owner/repository", CiAiHumanRepositoryHealth.Healthy, now, "provider",
            null, null, null, -1),
            "snapshot rejects negative pending decision count");
        Throws<ArgumentException>(() => new CiAiHumanRepositorySnapshot(
            "owner/repository", (CiAiHumanRepositoryHealth)999, now, "provider",
            null, null, null, 0),
            "snapshot rejects unknown health enum values");
        Throws<ArgumentException>(() => new CiAiHumanRepositorySnapshot(
            "owner/repository", CiAiHumanRepositoryHealth.Healthy, now, " ",
            null, null, null, 0),
            "snapshot requires an evidence source");
    }

    private static void Assert(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    private static void Throws<TException>(Action action, string message) where TException : Exception
    {
        try { action(); }
        catch (TException) { return; }
        throw new InvalidOperationException(message);
    }
}
