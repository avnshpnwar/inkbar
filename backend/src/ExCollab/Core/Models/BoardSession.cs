namespace ExCollab.Core.Models;

// one board in memory (docs/architecture.md 5.3); the lock is held only for
// CPU work, and entries are immutable, so callers get references, not copies
public sealed class BoardSession(
    Guid boardId,
    IReadOnlyList<ElementEntry> storedElements,
    CollabOptions collabOptions,
    TimeProvider timeProvider)
{
    // estimated memory per element beyond its JSON bytes: the entry, its
    // strings and the dictionary and set slots
    private const int ENTRY_OVERHEAD_BYTES = 256;

    private readonly Lock sync = new();

    // stored elements start at seq 0: no client needs them in a delta, because
    // every client of this epoch loaded them with the scene
    private readonly Dictionary<string, SessionElement> elements = Index(storedElements);

    private readonly HashSet<string> unsaved = [with(StringComparer.Ordinal)];

    private readonly HashSet<string> pendingFrame = [with(StringComparer.Ordinal)];

    private readonly HashSet<string> members = [with(StringComparer.Ordinal)];

    private bool isEvicted;

    private long seq;

    private long dataBytes = storedElements.Sum(e => (long)e.Data.Length);

    private DateTimeOffset? oldestUnsavedAt;

    private DateTimeOffset lastActivityAt = timeProvider.GetUtcNow();

    public Guid BoardId => boardId;

    // new on every load, so a client of an earlier load gets a full scene
    public Guid Epoch { get; } = Guid.CreateVersion7(timeProvider.GetUtcNow());

    public int ElementCount
    {
        get
        {
            lock (sync)
            {
                return elements.Count;
            }
        }
    }

    public long ResidentBytes
    {
        get
        {
            lock (sync)
            {
                return dataBytes + (long)elements.Count * ENTRY_OVERHEAD_BYTES;
            }
        }
    }

    public DateTimeOffset LastActivityAt
    {
        get
        {
            lock (sync)
            {
                return lastActivityAt;
            }
        }
    }

    public DateTimeOffset? OldestUnsavedAt
    {
        get
        {
            lock (sync)
            {
                return oldestUnsavedAt;
            }
        }
    }

    public int MemberCount
    {
        get
        {
            lock (sync)
            {
                return members.Count;
            }
        }
    }

    public bool IsEvicted
    {
        get
        {
            lock (sync)
            {
                return isEvicted;
            }
        }
    }

    // checked under the same lock as eviction, so a member never joins a board
    // that is being dropped from memory
    public MemberAdmission TryAddMember(string userId)
    {
        lock (sync)
        {
            if (isEvicted)
                return MemberAdmission.Evicted;

            if (members.Count >= collabOptions.MaxMembersPerBoard && !members.Contains(userId))
                return MemberAdmission.BoardFull;

            members.Add(userId);

            lastActivityAt = timeProvider.GetUtcNow();

            return MemberAdmission.Added;
        }
    }

    // a leave restarts the eviction grace period, so a page refresh finds the
    // board still in memory
    public void RemoveMember(string userId)
    {
        lock (sync)
        {
            if (members.Remove(userId))
            {
                lastActivityAt = timeProvider.GetUtcNow();
            }
        }
    }

    // succeeds only for a board with no members, nothing unsaved and no activity
    // after idleBefore; an evicted session never takes members again
    public bool TryMarkEvicted(DateTimeOffset idleBefore)
    {
        lock (sync)
        {
            if (isEvicted || members.Count > 0 || unsaved.Count > 0 || lastActivityAt > idleBefore)
                return false;

            isEvicted = true;

            return true;
        }
    }

    public ApplyResult ApplyElements(IReadOnlyList<ElementEntry> incoming)
    {
        var changedCount = 0;
        var rejectedCount = 0;
        ElementRejection? firstRejection = null;

        lock (sync)
        {
            foreach (var entry in incoming)
            {
                var current = elements.TryGetValue(entry.ElementId, out var slot) ? slot.Entry : null;

                if (!ElementMerge.Replaces(entry, current))
                    continue;

                var rejection = CheckLimits(entry, current);

                if (rejection != null)
                {
                    rejectedCount++;
                    firstRejection ??= rejection;
                    continue;
                }

                // seq + 1 is the frame that will carry this version
                elements[entry.ElementId] = new SessionElement(entry, seq + 1);

                dataBytes += entry.Data.Length - (current?.Data.Length ?? 0);

                unsaved.Add(entry.ElementId);

                pendingFrame.Add(entry.ElementId);

                changedCount++;
            }

            if (changedCount > 0)
            {
                var now = timeProvider.GetUtcNow();

                oldestUnsavedAt ??= now;

                lastActivityAt = now;
            }
        }

        return new ApplyResult(changedCount, rejectedCount, firstRejection);
    }

    // null when nothing changed since the last frame, so idle ticks send nothing
    public ElementFrame? TakeFrame()
    {
        lock (sync)
        {
            if (pendingFrame.Count == 0)
                return null;

            seq++;

            List<ElementEntry> frameElements = [.. pendingFrame.Select(id => elements[id].Entry)];

            pendingFrame.Clear();

            return new ElementFrame(Epoch, seq, frameElements);
        }
    }

    public DeltaOutcome GetChangesSince(Guid epoch, long lastSeq)
    {
        lock (sync)
        {
            if (epoch != Epoch || lastSeq < 0 || lastSeq > seq)
                return new FullLoadRequired(Epoch, seq);

            // also returns changes not yet broadcast; the next frame repeats
            // them, which the merge rule makes harmless
            List<ElementEntry> changes = [.. elements.Values
                .Where(e => e.ChangedSeq > lastSeq)
                .Select(e => e.Entry)];

            return new ElementDelta(Epoch, seq, changes);
        }
    }

    public BoardScene GetScene()
    {
        lock (sync)
        {
            List<ElementEntry> sceneElements = [.. elements.Values.Select(e => e.Entry)];

            return new BoardScene(Epoch, seq, sceneElements);
        }
    }

    // step 1 of the save handshake: take references, then write without the lock
    public SaveBatch? TakeUnsaved()
    {
        lock (sync)
        {
            if (unsaved.Count == 0)
                return null;

            List<ElementEntry> unsavedElements = [.. unsaved.Select(id => elements[id].Entry)];

            return new SaveBatch(unsavedElements, timeProvider.GetUtcNow());
        }
    }

    // step 2, after a successful write: an element changed during the save keeps
    // its unsaved mark, so the edit is written by the next save
    public void MarkSaved(SaveBatch saveBatch)
    {
        lock (sync)
        {
            foreach (var saved in saveBatch.Elements)
            {
                var current = elements[saved.ElementId].Entry;

                if (current.Version == saved.Version && current.VersionNonce == saved.VersionNonce)
                {
                    unsaved.Remove(saved.ElementId);
                }
            }

            // what is left changed after the batch was taken
            oldestUnsavedAt = unsaved.Count == 0 ? null : saveBatch.TakenAt;
        }
    }

    private ElementRejection? CheckLimits(ElementEntry entry, ElementEntry? current)
    {
        if (current == null && elements.Count >= collabOptions.MaxElementsPerBoard)
            return ElementRejection.ElementLimitReached;

        var newDataBytes = dataBytes + entry.Data.Length - (current?.Data.Length ?? 0);

        if (newDataBytes > collabOptions.MaxBoardBytes)
            return ElementRejection.BoardBytesLimitReached;

        return null;
    }

    private static Dictionary<string, SessionElement> Index(IReadOnlyList<ElementEntry> storedElements)
    {
        Dictionary<string, SessionElement> index = [with(StringComparer.Ordinal)];

        foreach (var entry in storedElements)
        {
            index[entry.ElementId] = new SessionElement(entry, 0);
        }

        return index;
    }

    // ChangedSeq: the frame that broadcasts this version (0 for stored elements)
    private readonly record struct SessionElement(ElementEntry Entry, long ChangedSeq);
}
