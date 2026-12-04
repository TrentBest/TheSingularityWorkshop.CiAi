namespace TheSingularityWorkshop.CiAi;

/// <summary>
/// One append-only conversation event in a host-persisted stream. Sequence allocation and durable
/// storage belong to the trusted host; constructing this value does not persist or deliver it.
/// </summary>
public sealed record CiAiHumanInteractionEvent
{
    public CiAiHumanInteractionEvent(
        string eventId,
        string sessionId,
        string conversationId,
        long sequence,
        DateTimeOffset occurredAt,
        CiAiHumanInteractionMessage message)
    {
        RequireBounded(eventId, nameof(eventId), 128);
        RequireBounded(sessionId, nameof(sessionId), 128);
        RequireBounded(conversationId, nameof(conversationId), 128);
        if (sequence <= 0)
            throw new ArgumentOutOfRangeException(nameof(sequence));
        if (occurredAt == default)
            throw new ArgumentException("Event occurrence time is required.", nameof(occurredAt));
        ArgumentNullException.ThrowIfNull(message);
        if (!string.Equals(message.SessionId, sessionId, StringComparison.Ordinal))
            throw new ArgumentException("Event and message must belong to the same session.", nameof(message));
        if (message.Intent is not (CiAiHumanInteractionIntent.DirectConversation or CiAiHumanInteractionIntent.WorkRequest))
            throw new ArgumentException("Conversation stream events must use a conversation or work-request intent.", nameof(message));

        EventId = eventId;
        SessionId = sessionId;
        ConversationId = conversationId;
        Sequence = sequence;
        OccurredAt = occurredAt;
        Message = message;
    }

    public string EventId { get; }
    public string SessionId { get; }
    public string ConversationId { get; }
    public long Sequence { get; }
    public DateTimeOffset OccurredAt { get; }
    public CiAiHumanInteractionMessage Message { get; }

    private static void RequireBounded(string value, string name, int maximum)
    {
        if (string.IsNullOrWhiteSpace(value) || value.Length > maximum || value.Any(char.IsControl))
            throw new ArgumentException($"{name} must be non-empty, bounded, and control-free.", name);
    }
}

/// <summary>
/// Acknowledges the highest contiguous event sequence durably processed by one client.
/// A cursor is scoped to one session and conversation and must not be advanced over a gap.
/// </summary>
public sealed record CiAiHumanInteractionAcknowledgement
{
    public CiAiHumanInteractionAcknowledgement(
        string sessionId,
        string conversationId,
        long highestContiguousSequence,
        DateTimeOffset acknowledgedAt)
    {
        RequireBounded(sessionId, nameof(sessionId), 128);
        RequireBounded(conversationId, nameof(conversationId), 128);
        if (highestContiguousSequence < 0)
            throw new ArgumentOutOfRangeException(nameof(highestContiguousSequence));
        if (acknowledgedAt == default)
            throw new ArgumentException("Acknowledgement time is required.", nameof(acknowledgedAt));

        SessionId = sessionId;
        ConversationId = conversationId;
        HighestContiguousSequence = highestContiguousSequence;
        AcknowledgedAt = acknowledgedAt;
    }

    public string SessionId { get; }
    public string ConversationId { get; }
    public long HighestContiguousSequence { get; }
    public DateTimeOffset AcknowledgedAt { get; }

    private static void RequireBounded(string value, string name, int maximum)
    {
        if (string.IsNullOrWhiteSpace(value) || value.Length > maximum || value.Any(char.IsControl))
            throw new ArgumentException($"{name} must be non-empty, bounded, and control-free.", name);
    }
}
