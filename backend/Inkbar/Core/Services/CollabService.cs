namespace Inkbar.Core.Services;

// what a connected member can do on a board (docs/architecture.md 7.2)
public sealed class CollabService(
    ILogger<CollabService> logger,
    IBoardRepository repository,
    BoardRegistry boardRegistry,
    IBoardBroadcaster boardBroadcaster,
    IOptions<CollabOptions> collabOptions,
    BoardMetrics boardMetrics,
    TimeProvider timeProvider)
{
    public const int MAX_MEMBER_NAME_LENGTH = 50;

    public const int MAX_VIEWPORT_BYTES = 1024;

    // a join writes LastActivityAt only when it is older than this, so a
    // reconnect storm is not a write storm
    private static readonly TimeSpan activityWriteInterval = TimeSpan.FromHours(1);

    public async Task<JoinOutcome> JoinAsync(
        Guid boardId,
        string connectionId,
        string? name,
        Guid? epoch,
        long? lastSeq,
        CancellationToken cancellationToken)
    {
        var memberName = name?.Trim() ?? "";

        if (memberName.Length is 0 or > MAX_MEMBER_NAME_LENGTH)
            return new InvalidMemberName();

        BoardMember member = new(Guid.NewGuid().ToString(), connectionId, memberName);

        var outcome = await boardRegistry.JoinAsync(boardId, member, cancellationToken);

        if (outcome.Value is ServerBusy or BoardFull)
        {
            boardMetrics.RecordRefusedJoin(outcome.Value is ServerBusy ? BoardMetrics.SERVER_BUSY : BoardMetrics.BOARD_FULL);
        }

        return outcome switch
        {
            BoardSession boardSession => await AcceptAsync(new BoardConnection(boardSession, member), epoch, lastSeq),
            BoardNotFound boardNotFound => boardNotFound,
            ServerBusy serverBusy => serverBusy,
            BoardFull boardFull => boardFull
        };
    }

    // a joined client that missed a frame joins again: same user, no
    // announcement, only the changes
    public static Joined Rejoin(BoardConnection connection, Guid? epoch, long? lastSeq)
    {
        // a session's epoch is never empty, so a missing one needs a full load
        var changes = connection.Session.GetChangesSince(epoch ?? Guid.Empty, lastSeq ?? 0);

        return new Joined(
            connection,
            changes,
            connection.Session.GetMembers(),
            connection.Session.GetPresentation());
    }

    public void Leave(BoardConnection connection)
    {
        if (connection.Session.RemoveMember(connection.Member.UserId))
        {
            boardBroadcaster.SendMemberLeft(connection.Session.BoardId, connection.Member.UserId);
        }
    }

    // invalid elements are skipped and the rest of the push is applied
    public ApplyResult PushElements(BoardConnection connection, IEnumerable<byte[]> rawElements)
    {
        List<ElementEntry> entries = [];

        var unreadableCount = 0;

        ElementRejection? firstUnreadable = null;

        foreach (var rawElement in rawElements)
        {
            switch (ElementReader.Read(rawElement, collabOptions.Value.MaxElementBytes))
            {
                case ElementEntry entry:
                    entries.Add(entry);
                    break;
                case ElementRejected rejected:
                    unreadableCount++;
                    firstUnreadable ??= rejected.Reason;
                    break;
            }
        }

        var applied = connection.Session.ApplyElements(entries);

        return new ApplyResult(
            applied.ChangedCount,
            applied.RejectedCount + unreadableCount,
            firstUnreadable ?? applied.FirstRejection,
            applied.Seq);
    }

    // false when the payload is too large
    public bool UpdatePresence(BoardConnection connection, byte[] presence)
    {
        if (presence.Length > collabOptions.Value.MaxPresenceBytes)
            return false;

        connection.Session.UpdatePresence(connection.Member.UserId, presence);

        return true;
    }

    // false when the payload is too large
    public static bool UpdateViewport(BoardConnection connection, byte[] viewport)
    {
        if (viewport.Length > MAX_VIEWPORT_BYTES)
            return false;

        connection.Session.UpdateViewport(connection.Member.UserId, viewport);

        return true;
    }

    // false when the payload is too large
    public bool Summon(BoardConnection connection, byte[] viewport)
    {
        if (viewport.Length > MAX_VIEWPORT_BYTES)
            return false;

        boardBroadcaster.SendSummoned(connection.Session.BoardId, connection.Member, viewport);

        return true;
    }

    public static PresentingStart StartPresenting(BoardConnection connection, byte[] viewport)
    {
        if (viewport.Length > MAX_VIEWPORT_BYTES)
            return PresentingStart.ViewportTooLarge;

        return connection.Session.TryStartPresenting(connection.Member.UserId, viewport)
            ? PresentingStart.Started
            : PresentingStart.OtherPresenter;
    }

    private async Task<JoinOutcome> AcceptAsync(
        BoardConnection connection,
        Guid? epoch,
        long? lastSeq)
    {
        var (boardSession, member) = connection;

        // before the changes are read, so no frame falls between the two
        await boardBroadcaster.AddConnectionAsync(boardSession.BoardId, member.ConnectionId);

        boardBroadcaster.SendMemberJoined(boardSession.BoardId, member);

        var presence = boardSession.GetPresence();

        if (presence.Count > 0)
        {
            boardBroadcaster.SendCurrentPresence(member.ConnectionId, presence);
        }

        await TouchActivityAsync(boardSession);

        return Rejoin(connection, epoch, lastSeq);
    }

    private async Task TouchActivityAsync(BoardSession boardSession)
    {
        var now = timeProvider.GetUtcNow();

        var staleBefore = now - activityWriteInterval;

        if (!boardSession.IsActivityWriteDue(staleBefore))
            return;

        try
        {
            await repository.TouchActivityAsync(boardSession.BoardId, now, staleBefore, CancellationToken.None);

            boardSession.MarkActivityWritten(now);
        }
        catch (Exception ex)
        {
            // only retention (years) uses this time, so the join goes on
            logger.LogWarning(ex, "Recording the activity of board {BoardId} failed", boardSession.BoardId);
        }
    }
}
