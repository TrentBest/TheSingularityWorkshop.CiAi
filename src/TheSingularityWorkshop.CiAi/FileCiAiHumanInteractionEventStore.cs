using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace TheSingularityWorkshop.CiAi;

/// <summary>
/// File-backed append-only interaction stream. The host assigns event IDs and sequence numbers;
/// this store enforces uniqueness, durable append, and replay ordering but does not deliver events.
/// </summary>
public sealed class FileCiAiHumanInteractionEventStore
{
    private const int CurrentSchemaVersion = 1;
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };
    private readonly string _directory;

    public FileCiAiHumanInteractionEventStore(string directory)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(directory);
        _directory = Path.GetFullPath(directory);
    }

    public CiAiHumanInteractionStoreOutcome Append(CiAiHumanInteractionEvent item)
    {
        ArgumentNullException.ThrowIfNull(item);
        Directory.CreateDirectory(_directory);
        using var streamLock = AcquireStreamLock();

        var path = GetEventPath(item.EventId);
        if (File.Exists(path))
        {
            var existing = Read(path);
            return string.Equals(existing.PayloadDigest, item.PayloadDigest, StringComparison.Ordinal)
                ? CiAiHumanInteractionStoreOutcome.AlreadyExists
                : CiAiHumanInteractionStoreOutcome.Conflict;
        }

        var events = ReadAllUnlocked();
        if (events.Any(existing =>
            string.Equals(existing.SessionId, item.SessionId, StringComparison.Ordinal) &&
            string.Equals(existing.ConversationId, item.ConversationId, StringComparison.Ordinal) &&
            existing.Sequence == item.Sequence))
            return CiAiHumanInteractionStoreOutcome.Conflict;

        WriteAtomically(path, StoredEvent.From(item));
        return CiAiHumanInteractionStoreOutcome.Saved;
    }

    public CiAiHumanInteractionEvent? Load(string eventId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(eventId);
        var path = GetEventPath(eventId);
        if (!File.Exists(path)) return null;
        using var streamLock = AcquireStreamLock();
        return File.Exists(path) ? Read(path) : null;
    }

    /// <summary>Returns durable events after a cursor in ascending sequence order.</summary>
    public IReadOnlyList<CiAiHumanInteractionEvent> ReadAfter(
        string sessionId, string conversationId, long afterSequence)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sessionId);
        ArgumentException.ThrowIfNullOrWhiteSpace(conversationId);
        if (afterSequence < 0) throw new ArgumentOutOfRangeException(nameof(afterSequence));

        using var streamLock = AcquireStreamLock();
        var events = ReadAllUnlocked()
            .Where(item => string.Equals(item.SessionId, sessionId, StringComparison.Ordinal) &&
                string.Equals(item.ConversationId, conversationId, StringComparison.Ordinal) &&
                item.Sequence > afterSequence)
            .OrderBy(item => item.Sequence)
            .ToArray();
        return Array.AsReadOnly(events);
    }

    /// <summary>Checks whether the stream contains every sequence from one through the supplied cursor.</summary>
    public bool HasContiguousSequenceThrough(string sessionId, string conversationId, long sequence)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sessionId);
        ArgumentException.ThrowIfNullOrWhiteSpace(conversationId);
        if (sequence < 0) throw new ArgumentOutOfRangeException(nameof(sequence));
        if (sequence == 0) return true;

        using var streamLock = AcquireStreamLock();
        var actual = ReadAllUnlocked()
            .Where(item => string.Equals(item.SessionId, sessionId, StringComparison.Ordinal) &&
                string.Equals(item.ConversationId, conversationId, StringComparison.Ordinal) &&
                item.Sequence <= sequence)
            .Select(item => item.Sequence)
            .OrderBy(value => value)
            .ToArray();
        if (actual.Length != sequence) return false;
        for (var index = 0; index < actual.Length; index++)
            if (actual[index] != index + 1L) return false;
        return true;
    }

    private FileStream AcquireStreamLock()
    {
        Directory.CreateDirectory(_directory);
        return new FileStream(Path.Combine(_directory, ".stream.lock"), FileMode.OpenOrCreate,
            FileAccess.ReadWrite, FileShare.None);
    }

    private string GetEventPath(string eventId) =>
        Path.Combine(_directory,
            Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(eventId))) + ".json");

    private IReadOnlyList<CiAiHumanInteractionEvent> ReadAllUnlocked()
    {
        if (!Directory.Exists(_directory)) return Array.Empty<CiAiHumanInteractionEvent>();
        return Array.AsReadOnly(Directory.EnumerateFiles(_directory, "*.json")
            .OrderBy(path => path, StringComparer.Ordinal)
            .Select(Read)
            .ToArray());
    }

    private static CiAiHumanInteractionEvent Read(string path)
    {
        using var input = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
        var stored = JsonSerializer.Deserialize<StoredEvent>(input)
            ?? throw new InvalidDataException("Human interaction event snapshot is empty.");
        if (stored.SchemaVersion != CurrentSchemaVersion || stored.Message is null)
            throw new InvalidDataException("Human interaction event snapshot is incomplete or unsupported.");

        CiAiHumanInteractionEvent restored;
        try
        {
            var message = new CiAiHumanInteractionMessage(stored.Message.MessageId, stored.Message.SessionId,
                stored.Message.Intent, stored.Message.Speaker, stored.Message.Content,
                stored.Message.OccurredAt, stored.Message.ProvenanceReference);
            restored = new CiAiHumanInteractionEvent(stored.EventId, stored.SessionId,
                stored.ConversationId, stored.Sequence, stored.OccurredAt, message);
        }
        catch (ArgumentException exception)
        {
            throw new InvalidDataException("Stored human interaction event violates its contract.", exception);
        }

        if (!string.Equals(restored.PayloadDigest, stored.PayloadDigest, StringComparison.Ordinal))
            throw new InvalidDataException("Human interaction event digest does not match its contents.");
        return restored;
    }

    private static void WriteAtomically(string path, StoredEvent stored)
    {
        var temporaryPath = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            using (var output = new FileStream(temporaryPath, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                JsonSerializer.Serialize(output, stored, JsonOptions);
                output.Flush(flushToDisk: true);
            }
            File.Move(temporaryPath, path);
        }
        finally
        {
            if (File.Exists(temporaryPath)) File.Delete(temporaryPath);
        }
    }

    private sealed record StoredEvent(int SchemaVersion, string EventId, string SessionId,
        string ConversationId, long Sequence, DateTimeOffset OccurredAt, StoredMessage Message,
        string PayloadDigest)
    {
        public static StoredEvent From(CiAiHumanInteractionEvent item) => new(1, item.EventId,
            item.SessionId, item.ConversationId, item.Sequence, item.OccurredAt,
            new StoredMessage(item.Message.MessageId, item.Message.SessionId, item.Message.Intent,
                item.Message.Speaker, item.Message.Content, item.Message.OccurredAt,
                item.Message.ProvenanceReference), item.PayloadDigest);
    }

    private sealed record StoredMessage(string MessageId, string SessionId,
        CiAiHumanInteractionIntent Intent, CiAiHumanMessageSpeaker Speaker, string Content,
        DateTimeOffset OccurredAt, string? ProvenanceReference);
}

/// <summary>Outcome of appending an immutable event or persisting an acknowledgement cursor.</summary>
public enum CiAiHumanInteractionStoreOutcome
{
    Saved = 0,
    AlreadyExists = 1,
    Conflict = 2
}

/// <summary>
/// Persists one monotonically advancing acknowledgement per session/conversation. The event store
/// must prove the cursor is contiguous before it can be committed.
/// </summary>
public sealed class FileCiAiHumanInteractionAcknowledgementStore
{
    private const int CurrentSchemaVersion = 1;
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };
    private readonly string _directory;

    public FileCiAiHumanInteractionAcknowledgementStore(string directory)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(directory);
        _directory = Path.GetFullPath(directory);
    }

    public CiAiHumanInteractionStoreOutcome Save(
        CiAiHumanInteractionAcknowledgement acknowledgement,
        FileCiAiHumanInteractionEventStore eventStore)
    {
        ArgumentNullException.ThrowIfNull(acknowledgement);
        ArgumentNullException.ThrowIfNull(eventStore);
        if (!eventStore.HasContiguousSequenceThrough(acknowledgement.SessionId,
            acknowledgement.ConversationId, acknowledgement.HighestContiguousSequence))
            return CiAiHumanInteractionStoreOutcome.Conflict;

        Directory.CreateDirectory(_directory);
        var path = GetPath(acknowledgement.SessionId, acknowledgement.ConversationId);
        using var fileLock = new FileStream(path + ".lock", FileMode.OpenOrCreate,
            FileAccess.ReadWrite, FileShare.None);

        if (File.Exists(path))
        {
            var existing = Read(path);
            if (acknowledgement.HighestContiguousSequence < existing.HighestContiguousSequence)
                return CiAiHumanInteractionStoreOutcome.Conflict;
            if (acknowledgement.HighestContiguousSequence == existing.HighestContiguousSequence)
                return CiAiHumanInteractionStoreOutcome.AlreadyExists;
        }

        var temporaryPath = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            using (var output = new FileStream(temporaryPath, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                JsonSerializer.Serialize(output,
                    new StoredAcknowledgement(CurrentSchemaVersion, acknowledgement), JsonOptions);
                output.Flush(flushToDisk: true);
            }
            File.Move(temporaryPath, path, overwrite: true);
            return CiAiHumanInteractionStoreOutcome.Saved;
        }
        finally
        {
            if (File.Exists(temporaryPath)) File.Delete(temporaryPath);
        }
    }

    public CiAiHumanInteractionAcknowledgement? Load(string sessionId, string conversationId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sessionId);
        ArgumentException.ThrowIfNullOrWhiteSpace(conversationId);
        var path = GetPath(sessionId, conversationId);
        if (!File.Exists(path)) return null;
        using var fileLock = new FileStream(path + ".lock", FileMode.OpenOrCreate,
            FileAccess.ReadWrite, FileShare.None);
        return File.Exists(path) ? Read(path) : null;
    }

    private string GetPath(string sessionId, string conversationId)
    {
        var identity = sessionId + "\n" + conversationId;
        return Path.Combine(_directory,
            Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(identity))) + ".json");
    }

    private static CiAiHumanInteractionAcknowledgement Read(string path)
    {
        using var input = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
        var stored = JsonSerializer.Deserialize<StoredAcknowledgement>(input)
            ?? throw new InvalidDataException("Human interaction acknowledgement snapshot is empty.");
        if (stored.SchemaVersion != CurrentSchemaVersion || stored.Acknowledgement is null)
            throw new InvalidDataException("Human interaction acknowledgement snapshot is incomplete or unsupported.");
        try
        {
            return new CiAiHumanInteractionAcknowledgement(stored.Acknowledgement.SessionId,
                stored.Acknowledgement.ConversationId, stored.Acknowledgement.HighestContiguousSequence,
                stored.Acknowledgement.AcknowledgedAt);
        }
        catch (ArgumentException exception)
        {
            throw new InvalidDataException("Stored human interaction acknowledgement violates its contract.", exception);
        }
    }

    private sealed record StoredAcknowledgement(int SchemaVersion,
        CiAiHumanInteractionAcknowledgement Acknowledgement);
}
