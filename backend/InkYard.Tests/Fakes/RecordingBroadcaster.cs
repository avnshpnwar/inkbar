namespace InkYard.Tests.Fakes;

public sealed class RecordingBroadcaster : IBoardBroadcaster
{
    // when set, tick sends stay unfinished until the test completes it
    public TaskCompletionSource? SendGate { get; set; }

    // every immediate call in order, for example "joined:Ann"
    public List<string> Events { get; } = [];

    public List<ElementFrame> ElementFrames { get; } = [];

    public List<long> SavedSeqs { get; } = [];

    public List<PresenceFrame> PresenceFrames { get; } = [];

    public List<MemberPayload> CurrentPresence { get; } = [];

    public Task AddConnectionAsync(Guid boardId, string connectionId)
    {
        Events.Add($"connection:{connectionId}");

        return Task.CompletedTask;
    }

    public Task SendElementsAsync(Guid boardId, ElementFrame elementFrame)
    {
        ElementFrames.Add(elementFrame);

        return SendGate?.Task ?? Task.CompletedTask;
    }

    public Task SendSavedAsync(Guid boardId, Guid epoch, long savedSeq)
    {
        SavedSeqs.Add(savedSeq);

        return SendGate?.Task ?? Task.CompletedTask;
    }

    public Task SendPresenceAsync(Guid boardId, PresenceFrame presenceFrame)
    {
        PresenceFrames.Add(presenceFrame);

        return SendGate?.Task ?? Task.CompletedTask;
    }

    public void SendCurrentPresence(string connectionId, IReadOnlyList<MemberPayload> users)
    {
        Events.Add($"presence:{connectionId}");

        CurrentPresence.AddRange(users);
    }

    public void SendMemberJoined(Guid boardId, BoardMember member) => Events.Add($"joined:{member.Name}");

    public void SendMemberLeft(Guid boardId, string userId) => Events.Add($"left:{userId}");

    public void SendSummoned(Guid boardId, BoardMember member, byte[] viewport) =>
        Events.Add($"summoned:{member.Name}");

    public void SendBoardUpdated(Board board) => Events.Add($"updated:{board.Name}");

    public void SendBoardDeleted(Guid boardId) => Events.Add("deleted");
}
