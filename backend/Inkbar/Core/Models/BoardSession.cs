namespace Inkbar.Core.Models;

// one board in memory (docs/architecture.md 5.3); the lock is held only for
// CPU work, and entries are immutable, so callers get references, not copies
public sealed class BoardSession(
    Guid boardId,
    IReadOnlyList<ElementEntry> storedElements,
    DateTimeOffset storedActivityAt,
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

    private readonly Dictionary<string, SessionMember> members = [with(StringComparer.Ordinal)];

    // the presenter with their latest viewport, for members who join later
    private MemberPayload? presentation;

    private bool isPresentingChanged;

    private bool isEvicted;

    private bool isDeleted;

    private int pendingSends;

    private long seq;

    // every change up to this frame is in the database
    private long savedSeq;

    private long announcedSavedSeq;

    private bool isSaveRequested;

    private long dataBytes = storedElements.Sum(e => (long)e.Data.Length);

    private DateTimeOffset? oldestUnsavedAt;

    private DateTimeOffset lastActivityAt = timeProvider.GetUtcNow();

    // the activity time in the database, as far as this session knows
    private DateTimeOffset activityWrittenAt = storedActivityAt;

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

    public bool IsSaveRequested
    {
        get
        {
            lock (sync)
            {
                return isSaveRequested;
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

    // someone deleted the board: nobody can join or change it, but it stays in
    // memory until its last changes are saved
    public bool IsDeleted
    {
        get
        {
            lock (sync)
            {
                return isDeleted;
            }
        }
    }

    // broadcasts handed to the transport that not every client has taken yet
    public int PendingSends => Volatile.Read(ref pendingSends);

    public void BeginSend() => Interlocked.Increment(ref pendingSends);

    public void EndSend() => Interlocked.Decrement(ref pendingSends);

    public void MarkDeleted()
    {
        lock (sync)
        {
            isDeleted = true;
        }
    }

    // checked under the same lock as eviction and deletion, so a member never joins
    // a board that is going away
    public MemberAdmission TryAddMember(BoardMember member)
    {
        lock (sync)
        {
            if (isEvicted || isDeleted)
                return MemberAdmission.Unavailable;

            if (members.Count >= collabOptions.MaxMembersPerBoard && !members.ContainsKey(member.UserId))
                return MemberAdmission.BoardFull;

            members.TryAdd(member.UserId, new SessionMember(member));

            lastActivityAt = timeProvider.GetUtcNow();

            return MemberAdmission.Added;
        }
    }

    // a join that has nothing to write does not wait for the lock of a save
    public bool IsActivityWriteDue(DateTimeOffset staleBefore)
    {
        lock (sync)
        {
            return activityWrittenAt < staleBefore;
        }
    }

    // only after the database confirmed it, so a failed write or a crash never
    // makes another join skip its own write
    public void MarkActivityWritten(DateTimeOffset writtenAt)
    {
        lock (sync)
        {
            activityWrittenAt = writtenAt;
        }
    }

    // a leave restarts the eviction grace period, so a page refresh finds the
    // board still in memory; false when the member had already left
    public bool RemoveMember(string userId)
    {
        lock (sync)
        {
            if (!members.Remove(userId, out var removed))
                return false;

            MarkFollowersChanged(removed.LeaderUserId);

            foreach (var follower in GetFollowers(userId))
            {
                follower.LeaderUserId = null;
            }

            EndPresentation(userId);

            lastActivityAt = timeProvider.GetUtcNow();

            return true;
        }
    }

    public IReadOnlyList<BoardMember> GetMembers()
    {
        lock (sync)
        {
            return [.. members.Values.Select(m => m.Member)];
        }
    }

    // only the latest presence of each member is kept
    public void UpdatePresence(string userId, byte[] presence)
    {
        lock (sync)
        {
            if (members.TryGetValue(userId, out var member))
            {
                member.Presence = presence;
                member.IsPresenceChanged = true;
            }
        }
    }

    public IReadOnlyList<MemberPayload> GetPresence()
    {
        lock (sync)
        {
            List<MemberPayload> presence = [];

            foreach (var member in members.Values)
            {
                if (member.Presence != null)
                {
                    presence.Add(new MemberPayload(member.Member.UserId, member.Presence));
                }
            }

            return presence;
        }
    }

    // a member follows one leader at a time; false for oneself or someone who is
    // not on this board
    public bool TryFollow(string userId, string leaderUserId)
    {
        lock (sync)
        {
            if (userId == leaderUserId
                || !members.TryGetValue(userId, out var follower)
                || !members.ContainsKey(leaderUserId))
            {
                return false;
            }

            SetLeader(follower, leaderUserId);

            return true;
        }
    }

    public void Unfollow(string userId)
    {
        lock (sync)
        {
            if (members.TryGetValue(userId, out var follower))
            {
                SetLeader(follower, null);
            }
        }
    }

    // one presenter at a time; false when someone else presents
    public bool TryStartPresenting(string userId, byte[] viewport)
    {
        lock (sync)
        {
            if (!members.ContainsKey(userId) || (presentation != null && presentation.UserId != userId))
                return false;

            presentation = new MemberPayload(userId, viewport);

            isPresentingChanged = true;

            return true;
        }
    }

    // anyone may stop a presentation; nothing happens when this presenter has
    // stopped already
    public void StopPresenting(string presenterUserId)
    {
        lock (sync)
        {
            EndPresentation(presenterUserId);
        }
    }

    public MemberPayload? GetPresentation()
    {
        lock (sync)
        {
            return presentation;
        }
    }

    // dropped when nobody follows the member and the member does not present
    public void UpdateViewport(string userId, byte[] viewport)
    {
        lock (sync)
        {
            if (presentation?.UserId == userId)
            {
                presentation = new MemberPayload(userId, viewport);

                members[userId].PendingViewport = viewport;
            }
            else if (members.TryGetValue(userId, out var leader) && GetFollowers(userId).Any())
            {
                leader.PendingViewport = viewport;
            }
        }
    }

    // null when nothing changed since the last presence tick
    public PresenceFrame? TakePresenceFrame()
    {
        lock (sync)
        {
            List<MemberPayload> users = [];
            List<ViewportUpdate> viewports = [];
            List<FollowersUpdate> followersUpdates = [];

            foreach (var member in members.Values)
            {
                var userId = member.Member.UserId;

                if (member.IsPresenceChanged && member.Presence != null)
                {
                    users.Add(new MemberPayload(userId, member.Presence));
                }

                if (member.PendingViewport != null)
                {
                    List<string> connectionIds = [.. GetViewers(userId).Select(v => v.Member.ConnectionId)];

                    if (connectionIds.Count > 0)
                    {
                        viewports.Add(new ViewportUpdate(new(userId, member.PendingViewport), connectionIds));
                    }
                }

                if (member.AreFollowersChanged)
                {
                    List<string> userIds = [.. GetFollowers(userId).Select(f => f.Member.UserId)];

                    followersUpdates.Add(new FollowersUpdate(member.Member.ConnectionId, userIds));
                }

                member.IsPresenceChanged = false;
                member.PendingViewport = null;
                member.AreFollowersChanged = false;
            }

            var presentingUpdate = isPresentingChanged ? new PresentingUpdate(presentation) : null;

            isPresentingChanged = false;

            if (users.Count == 0
                && viewports.Count == 0
                && followersUpdates.Count == 0
                && presentingUpdate == null)
            {
                return null;
            }

            return new PresenceFrame(users, viewports, followersUpdates, presentingUpdate);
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
        var newestSeq = 0L;

        lock (sync)
        {
            foreach (var entry in incoming)
            {
                var current = elements.TryGetValue(entry.ElementId, out var slot) ? slot.Entry : null;

                // an element sent twice may still wait for its save
                newestSeq = Math.Max(newestSeq, slot.ChangedSeq);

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

                newestSeq = seq + 1;
            }
        }

        return new ApplyResult(changedCount, rejectedCount, firstRejection, newestSeq);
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

            // the save was faster than this frame
            if (unsaved.Count == 0)
            {
                savedSeq = seq;
            }

            return new ElementFrame(Epoch, seq, frameElements);
        }
    }

    // null when nothing was saved since the last call
    public long? TakeSavedSeq()
    {
        lock (sync)
        {
            if (savedSeq == announcedSavedSeq)
                return null;

            announcedSavedSeq = savedSeq;

            return savedSeq;
        }
    }

    public DeltaOutcome GetChangesSince(Guid epoch, long lastSeq)
    {
        lock (sync)
        {
            if (epoch != Epoch || lastSeq < 0 || lastSeq > seq)
                return new FullLoadRequired(Epoch, seq, savedSeq);

            // also returns changes not yet broadcast; the next frame repeats
            // them, which the merge rule makes harmless
            List<ElementEntry> changes = [.. elements.Values
                .Where(e => e.ChangedSeq > lastSeq)
                .Select(e => e.Entry)];

            return new ElementDelta(Epoch, seq, savedSeq, changes);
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

    // the next check of the persistence worker saves, so any number of requests
    // costs at most one save per check
    public void RequestSave()
    {
        lock (sync)
        {
            isSaveRequested = unsaved.Count > 0;
        }
    }

    // step 1 of the save handshake: take references, then write without the lock
    public SaveBatch? TakeUnsaved()
    {
        lock (sync)
        {
            if (unsaved.Count == 0)
                return null;

            isSaveRequested = false;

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
            // a save writes the activity time as well
            activityWrittenAt = timeProvider.GetUtcNow();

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

            savedSeq = unsaved.Count == 0 ? seq : unsaved.Min(id => elements[id].ChangedSeq) - 1;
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

    private void SetLeader(SessionMember follower, string? leaderUserId)
    {
        if (follower.LeaderUserId == leaderUserId)
            return;

        MarkFollowersChanged(follower.LeaderUserId);

        follower.LeaderUserId = leaderUserId;

        MarkFollowersChanged(leaderUserId);
    }

    private void MarkFollowersChanged(string? leaderUserId)
    {
        if (leaderUserId != null && members.TryGetValue(leaderUserId, out var leader))
        {
            leader.AreFollowersChanged = true;
        }
    }

    private void EndPresentation(string presenterUserId)
    {
        if (presentation?.UserId != presenterUserId)
            return;

        presentation = null;

        isPresentingChanged = true;
    }

    private IEnumerable<SessionMember> GetViewers(string userId)
    {
        return presentation?.UserId == userId
            ? members.Values.Where(m => m.Member.UserId != userId)
            : GetFollowers(userId);
    }

    private IEnumerable<SessionMember> GetFollowers(string leaderUserId)
    {
        return members.Values.Where(m => m.LeaderUserId == leaderUserId);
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

    private sealed class SessionMember(BoardMember member)
    {
        public BoardMember Member => member;

        public byte[]? Presence { get; set; }

        public bool IsPresenceChanged { get; set; }

        public byte[]? PendingViewport { get; set; }

        public string? LeaderUserId { get; set; }

        public bool AreFollowersChanged { get; set; }
    }
}
