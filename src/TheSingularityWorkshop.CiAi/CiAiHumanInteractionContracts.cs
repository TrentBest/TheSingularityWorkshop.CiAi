namespace TheSingularityWorkshop.CiAi;

/// <summary>Identifies a resumable human interaction session without carrying credentials.</summary>
public sealed record CiAiHumanSessionReference
{
    public CiAiHumanSessionReference(
        string sessionId,
        string ownerSubject,
        string repository,
        string? conversationId,
        string? workItemId,
        long lastAcknowledgedEventSequence,
        DateTimeOffset updatedAt)
    {
        RequireBounded(sessionId, nameof(sessionId), 128);
        RequireBounded(ownerSubject, nameof(ownerSubject), 256);
        if (!RepositoryIdentity.IsValid(repository))
            throw new ArgumentException("Repository must use canonical owner/repository identity.", nameof(repository));
        RequireOptionalBounded(conversationId, nameof(conversationId), 128);
        RequireOptionalBounded(workItemId, nameof(workItemId), 128);
        if (lastAcknowledgedEventSequence < 0)
            throw new ArgumentOutOfRangeException(nameof(lastAcknowledgedEventSequence));
        if (updatedAt == default)
            throw new ArgumentException("Session update time is required.", nameof(updatedAt));

        SessionId = sessionId;
        OwnerSubject = ownerSubject;
        Repository = repository;
        ConversationId = conversationId;
        WorkItemId = workItemId;
        LastAcknowledgedEventSequence = lastAcknowledgedEventSequence;
        UpdatedAt = updatedAt;
    }

    public string SessionId { get; }
    public string OwnerSubject { get; }
    public string Repository { get; }
    public string? ConversationId { get; }
    public string? WorkItemId { get; }
    public long LastAcknowledgedEventSequence { get; }
    public DateTimeOffset UpdatedAt { get; }

    private static void RequireBounded(string value, string name, int maximum)
    {
        if (string.IsNullOrWhiteSpace(value) || value.Length > maximum || value.Any(char.IsControl))
            throw new ArgumentException($"{name} must be non-empty, bounded, and control-free.", name);
    }

    private static void RequireOptionalBounded(string? value, string name, int maximum)
    {
        if (value is not null)
            RequireBounded(value, name, maximum);
    }
}

public enum CiAiHumanInteractionIntent
{
    DirectConversation,
    WorkRequest,
    DecisionReview,
    EvidenceInspection,
    ResumeSession
}

public enum CiAiHumanMessageSpeaker
{
    Human,
    RepositoryAgent,
    System,
    Provider
}

/// <summary>
/// One immutable, attributable interaction item. Provider facts and agent interpretations remain distinct.
/// </summary>
public sealed record CiAiHumanInteractionMessage
{
    public CiAiHumanInteractionMessage(
        string messageId,
        string sessionId,
        CiAiHumanInteractionIntent intent,
        CiAiHumanMessageSpeaker speaker,
        string content,
        DateTimeOffset occurredAt,
        string? provenanceReference = null)
    {
        RequireBounded(messageId, nameof(messageId), 128);
        RequireBounded(sessionId, nameof(sessionId), 128);
        if (!Enum.IsDefined(intent))
            throw new ArgumentOutOfRangeException(nameof(intent));
        if (!Enum.IsDefined(speaker))
            throw new ArgumentOutOfRangeException(nameof(speaker));
        RequireContent(content, nameof(content), 16_384);
        if (occurredAt == default)
            throw new ArgumentException("Message occurrence time is required.", nameof(occurredAt));
        if (provenanceReference is not null)
            RequireBounded(provenanceReference, nameof(provenanceReference), 2048);

        MessageId = messageId;
        SessionId = sessionId;
        Intent = intent;
        Speaker = speaker;
        Content = content;
        OccurredAt = occurredAt;
        ProvenanceReference = provenanceReference;
    }

    public string MessageId { get; }
    public string SessionId { get; }
    public CiAiHumanInteractionIntent Intent { get; }
    public CiAiHumanMessageSpeaker Speaker { get; }
    public string Content { get; }
    public DateTimeOffset OccurredAt { get; }
    public string? ProvenanceReference { get; }

    private static void RequireBounded(string value, string name, int maximum)
    {
        if (string.IsNullOrWhiteSpace(value) || value.Length > maximum || value.Any(char.IsControl))
            throw new ArgumentException($"{name} must be non-empty, bounded, and control-free.", name);
    }

    private static void RequireContent(string value, string name, int maximum)
    {
        if (string.IsNullOrWhiteSpace(value) || value.Length > maximum ||
            value.Any(character => char.IsControl(character) &&
                character != '\r' && character != '\n' && character != '\t'))
            throw new ArgumentException($"{name} must be non-empty, bounded, and free of unsupported control characters.", name);
    }
}

public enum CiAiHumanRepositoryHealth
{
    Unknown,
    Healthy,
    AttentionRequired,
    Failed
}

/// <summary>A presentation snapshot. Null or unknown observations must never be interpreted as success.</summary>
public sealed record CiAiHumanRepositorySnapshot
{
    public CiAiHumanRepositorySnapshot(
        string repository,
        CiAiHumanRepositoryHealth health,
        DateTimeOffset observedAt,
        string source,
        string? buildEvidenceReference,
        string? testEvidenceReference,
        string? errorEvidenceReference,
        int pendingHumanDecisions)
    {
        if (!RepositoryIdentity.IsValid(repository))
            throw new ArgumentException("Repository must use canonical owner/repository identity.", nameof(repository));
        if (!Enum.IsDefined(health))
            throw new ArgumentOutOfRangeException(nameof(health));
        if (observedAt == default)
            throw new ArgumentException("Observation time is required.", nameof(observedAt));
        RequireBounded(source, nameof(source), 256);
        RequireOptionalBounded(buildEvidenceReference, nameof(buildEvidenceReference), 2048);
        RequireOptionalBounded(testEvidenceReference, nameof(testEvidenceReference), 2048);
        RequireOptionalBounded(errorEvidenceReference, nameof(errorEvidenceReference), 2048);
        if (pendingHumanDecisions < 0)
            throw new ArgumentOutOfRangeException(nameof(pendingHumanDecisions));

        Repository = repository;
        Health = health;
        ObservedAt = observedAt;
        Source = source;
        BuildEvidenceReference = buildEvidenceReference;
        TestEvidenceReference = testEvidenceReference;
        ErrorEvidenceReference = errorEvidenceReference;
        PendingHumanDecisions = pendingHumanDecisions;
    }

    public string Repository { get; }
    public CiAiHumanRepositoryHealth Health { get; }
    public DateTimeOffset ObservedAt { get; }
    public string Source { get; }
    public string? BuildEvidenceReference { get; }
    public string? TestEvidenceReference { get; }
    public string? ErrorEvidenceReference { get; }
    public int PendingHumanDecisions { get; }

    private static void RequireBounded(string value, string name, int maximum)
    {
        if (string.IsNullOrWhiteSpace(value) || value.Length > maximum || value.Any(char.IsControl))
            throw new ArgumentException($"{name} must be non-empty, bounded, and control-free.", name);
    }

    private static void RequireOptionalBounded(string? value, string name, int maximum)
    {
        if (value is not null)
            RequireBounded(value, name, maximum);
    }
}
