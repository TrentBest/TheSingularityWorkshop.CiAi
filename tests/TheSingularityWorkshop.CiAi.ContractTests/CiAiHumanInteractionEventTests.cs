using TheSingularityWorkshop.CiAi;

namespace TheSingularityWorkshop.CiAi.ContractTests;

internal static class CiAiHumanInteractionEventTests
{
    public static void Run()
    {
        var now = DateTimeOffset.UtcNow;
        var message = new CiAiHumanInteractionMessage(
            "message-1", "session-1", CiAiHumanInteractionIntent.DirectConversation,
            CiAiHumanMessageSpeaker.Human, "Inspect the latest failure.", now);

        var first = new CiAiHumanInteractionEvent(
            "event-1", "session-1", "conversation-1", 1, now, message);
        var secondMessage = new CiAiHumanInteractionMessage(
            "message-2", "session-1", CiAiHumanInteractionIntent.DirectConversation,
            CiAiHumanMessageSpeaker.RepositoryAgent, "The latest run failed during verification.", now);
        var second = new CiAiHumanInteractionEvent(
            "event-2", "session-1", "conversation-1", 2, now, secondMessage);
        Assert(first.Sequence == 1 && second.Sequence == 2,
            "events retain their host-assigned stream order");
        Assert(first.Message.MessageId == message.MessageId,
            "event retains the immutable attributed message");

        Throws<ArgumentOutOfRangeException>(() => new CiAiHumanInteractionEvent(
            "event-0", "session-1", "conversation-1", 0, now, message),
            "event rejects non-positive sequence");
        Throws<ArgumentException>(() => new CiAiHumanInteractionEvent(
            "event-other-session", "session-2", "conversation-1", 3, now, message),
            "event rejects a message from another session");
        Throws<ArgumentException>(() => new CiAiHumanInteractionEvent(
            "event-review", "session-1", "conversation-1", 3, now,
            new CiAiHumanInteractionMessage(
                "message-review", "session-1", CiAiHumanInteractionIntent.DecisionReview,
                CiAiHumanMessageSpeaker.Human, "Approve this.", now)),
            "conversation stream rejects decision-review intent");

        var initial = new CiAiHumanInteractionAcknowledgement(
            "session-1", "conversation-1", 0, now);
        var acknowledged = new CiAiHumanInteractionAcknowledgement(
            "session-1", "conversation-1", 2, now);
        Assert(initial.HighestContiguousSequence == 0 &&
               acknowledged.HighestContiguousSequence == 2,
            "acknowledgement supports initial and advanced contiguous cursors");
        Throws<ArgumentOutOfRangeException>(() => new CiAiHumanInteractionAcknowledgement(
            "session-1", "conversation-1", -1, now),
            "acknowledgement rejects negative cursors");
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
