using TheSingularityWorkshop.CiAi;

internal static class FileCiAiHumanInteractionEventStoreTests
{
    public static int Run()
    {
        var passed = 0;
        var root = Path.Combine(Path.GetTempPath(), "ciai-human-interaction-store-" + Guid.NewGuid().ToString("N"));
        try
        {
            var store = new FileCiAiHumanInteractionEventStore(Path.Combine(root, "events"));
            var first = CreateEvent("event-1", 1, "message-1", "Human", "Hello");
            var second = CreateEvent("event-2", 2, "message-2", "RepositoryAgent", "Ready");

            Check("event store durably appends and reloads an immutable event", () =>
            {
                Assert(store.Append(first) == CiAiHumanInteractionStoreOutcome.Saved, "first append failed");
                var reopened = new FileCiAiHumanInteractionEventStore(Path.Combine(root, "events"));
                var loaded = reopened.Load("event-1");
                Assert(loaded is not null && loaded.PayloadDigest == first.PayloadDigest &&
                    loaded.Message.Content == "Hello", "reloaded event changed");
            });

            Check("event store treats identical event retries as idempotent", () =>
            {
                Assert(store.Append(first) == CiAiHumanInteractionStoreOutcome.AlreadyExists,
                    "identical retry was not recognized");
            });

            Check("event store rejects conflicting event ID reuse", () =>
            {
                var changed = CreateEvent("event-1", 1, "message-1", "Human", "Changed");
                Assert(store.Append(changed) == CiAiHumanInteractionStoreOutcome.Conflict,
                    "conflicting event ID reuse was accepted");
            });

            Check("event store rejects duplicate sequence in one conversation", () =>
            {
                var duplicateSequence = CreateEvent("event-3", 1, "message-3", "Human", "Duplicate sequence");
                Assert(store.Append(duplicateSequence) == CiAiHumanInteractionStoreOutcome.Conflict,
                    "duplicate stream sequence was accepted");
            });

            Check("event store replays after cursor in sequence order", () =>
            {
                Assert(store.Append(second) == CiAiHumanInteractionStoreOutcome.Saved, "second append failed");
                var replay = store.ReadAfter("session-1", "conversation-1", 0);
                Assert(replay.Count == 2 && replay[0].Sequence == 1 && replay[1].Sequence == 2,
                    "replay was not ordered");
                Assert(store.ReadAfter("session-1", "conversation-1", 1).Single().EventId == "event-2",
                    "cursor replay returned the wrong event");
            });

            Check("event store isolates streams and proves contiguous cursors", () =>
            {
                Assert(!store.HasContiguousSequenceThrough("session-1", "conversation-1", 3),
                    "missing sequence was treated as contiguous");
                Assert(store.HasContiguousSequenceThrough("session-1", "conversation-1", 2),
                    "complete sequence was not recognized");
                Assert(store.ReadAfter("session-2", "conversation-1", 0).Count == 0,
                    "another session's events leaked into the stream");
            });

            Check("acknowledgement store persists only contiguous monotonic cursors", () =>
            {
                var acknowledgements = new FileCiAiHumanInteractionAcknowledgementStore(Path.Combine(root, "acks"));
                var gap = new CiAiHumanInteractionAcknowledgement("session-1", "conversation-1", 3, DateTimeOffset.UtcNow);
                Assert(acknowledgements.Save(gap, store) == CiAiHumanInteractionStoreOutcome.Conflict,
                    "acknowledgement advanced over a gap");
                var initial = new CiAiHumanInteractionAcknowledgement("session-1", "conversation-1", 0, DateTimeOffset.UtcNow);
                Assert(acknowledgements.Save(initial, store) == CiAiHumanInteractionStoreOutcome.Saved,
                    "initial cursor was not persisted");
                var cursor = new CiAiHumanInteractionAcknowledgement("session-1", "conversation-1", 2, DateTimeOffset.UtcNow);
                Assert(acknowledgements.Save(cursor, store) == CiAiHumanInteractionStoreOutcome.Saved,
                    "contiguous cursor was not persisted");
                var reopened = new FileCiAiHumanInteractionAcknowledgementStore(Path.Combine(root, "acks"));
                Assert(reopened.Load("session-1", "conversation-1")?.HighestContiguousSequence == 2,
                    "persisted cursor was not restored");
                Assert(reopened.Save(initial, store) == CiAiHumanInteractionStoreOutcome.Conflict,
                    "cursor was allowed to move backwards");
                Assert(reopened.Save(cursor, store) == CiAiHumanInteractionStoreOutcome.AlreadyExists,
                    "identical cursor was not idempotent");
            });

            return passed;

            void Check(string name, Action action)
            {
                try { action(); passed++; }
                catch (Exception exception) { throw new InvalidOperationException(name + ": " + exception.Message, exception); }
            }

            static void Assert(bool condition, string message)
            {
                if (!condition) throw new InvalidOperationException(message);
            }
        }
        finally
        {
            if (Directory.Exists(root)) Directory.Delete(root, recursive: true);
        }
    }

    private static CiAiHumanInteractionEvent CreateEvent(
        string eventId, long sequence, string messageId, string speaker, string content)
    {
        var message = new CiAiHumanInteractionMessage(messageId, "session-1",
            CiAiHumanInteractionIntent.DirectConversation,
            Enum.Parse<CiAiHumanMessageSpeaker>(speaker), content,
            DateTimeOffset.Parse("2026-12-04T05:00:00Z"));
        return new CiAiHumanInteractionEvent(eventId, "session-1", "conversation-1",
            sequence, DateTimeOffset.Parse("2026-12-04T05:00:00Z"), message);
    }
}
