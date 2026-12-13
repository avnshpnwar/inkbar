namespace InkYard.Core.Plugins;

// the void methods never wait for slow clients; the tick methods return a task
// so that the caller can count unfinished sends
public interface IBoardBroadcaster
{
    Task AddConnectionAsync(Guid boardId, string connectionId);

    Task SendElementsAsync(Guid boardId, ElementFrame elementFrame);

    Task SendSavedAsync(Guid boardId, Guid epoch, long savedSeq);

    Task SendPresenceAsync(Guid boardId, PresenceFrame presenceFrame);

    void SendCurrentPresence(string connectionId, IReadOnlyList<MemberPayload> users);

    void SendMemberJoined(Guid boardId, BoardMember member);

    void SendMemberLeft(Guid boardId, string userId);

    void SendSummoned(Guid boardId, BoardMember member, byte[] viewport);

    void SendBoardUpdated(Board board);

    void SendBoardDeleted(Guid boardId);
}
