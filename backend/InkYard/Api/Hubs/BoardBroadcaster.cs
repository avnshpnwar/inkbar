namespace InkYard.Api.Hubs;

public sealed class BoardBroadcaster(
    ILogger<BoardBroadcaster> logger,
    IHubContext<BoardHub> hubContext) : IBoardBroadcaster
{
    public Task AddConnectionAsync(Guid boardId, string connectionId)
    {
        return hubContext.Groups.AddToGroupAsync(connectionId, GroupName(boardId));
    }

    public Task SendElementsAsync(Guid boardId, ElementFrame elementFrame)
    {
        return Board(boardId).SendAsync(EVENT_ELEMENTS, ElementsResponse.FromFrame(elementFrame));
    }

    public Task SendSavedAsync(Guid boardId, Guid epoch, long savedSeq)
    {
        return Board(boardId).SendAsync(EVENT_SAVED, new SavedResponse { Epoch = epoch, Seq = savedSeq });
    }

    public Task SendPresenceAsync(Guid boardId, PresenceFrame presenceFrame)
    {
        List<Task> sends = [];

        if (presenceFrame.Users.Count > 0)
        {
            sends.Add(Board(boardId).SendAsync(EVENT_PRESENCE, PresenceResponse.FromUsers(presenceFrame.Users)));
        }

        if (presenceFrame.Presenting != null)
        {
            var presentingResponse = PresentingResponse.FromPresentation(presenceFrame.Presenting.Presentation);

            sends.Add(Board(boardId).SendAsync(EVENT_PRESENTING, presentingResponse));
        }

        foreach (var (viewport, viewerConnectionIds) in presenceFrame.Viewports)
        {
            var viewportResponse = UserPayloadResponse.FromMemberPayload(viewport);

            sends.Add(hubContext.Clients.Clients(viewerConnectionIds).SendAsync(EVENT_VIEWPORT, viewportResponse));
        }

        foreach (var (connectionId, followerUserIds) in presenceFrame.Followers)
        {
            FollowersResponse followersResponse = new() { UserIds = [.. followerUserIds] };

            sends.Add(hubContext.Clients.Client(connectionId).SendAsync(EVENT_FOLLOWERS, followersResponse));
        }

        return Task.WhenAll(sends);
    }

    public void SendCurrentPresence(string connectionId, IReadOnlyList<MemberPayload> users)
    {
        var client = hubContext.Clients.Client(connectionId);

        _ = LogFailureAsync(client.SendAsync(EVENT_PRESENCE, PresenceResponse.FromUsers(users)));
    }

    public void SendMemberJoined(Guid boardId, BoardMember member)
    {
        var others = BoardExcept(boardId, member.ConnectionId);

        _ = LogFailureAsync(others.SendAsync(EVENT_MEMBER_JOINED, MemberResponse.FromMember(member)));
    }

    public void SendMemberLeft(Guid boardId, string userId)
    {
        MemberLeftResponse memberLeftResponse = new() { UserId = userId };

        _ = LogFailureAsync(Board(boardId).SendAsync(EVENT_MEMBER_LEFT, memberLeftResponse));
    }

    public void SendSummoned(Guid boardId, BoardMember member, byte[] viewport)
    {
        var others = BoardExcept(boardId, member.ConnectionId);

        var viewportResponse = UserPayloadResponse.FromMemberPayload(new MemberPayload(member.UserId, viewport));

        _ = LogFailureAsync(others.SendAsync(EVENT_SUMMONED, viewportResponse));
    }

    public void SendBoardUpdated(Board board)
    {
        BoardUpdatedResponse boardUpdatedResponse = new()
        {
            Name = board.Name,
            IsSearchable = board.IsSearchable
        };

        _ = LogFailureAsync(Board(board.Id).SendAsync(EVENT_BOARD_UPDATED, boardUpdatedResponse));
    }

    public void SendBoardDeleted(Guid boardId)
    {
        _ = LogFailureAsync(Board(boardId).SendAsync(EVENT_BOARD_DELETED));
    }

    private IClientProxy Board(Guid boardId) => hubContext.Clients.Group(GroupName(boardId));

    private IClientProxy BoardExcept(Guid boardId, string connectionId)
    {
        return hubContext.Clients.GroupExcept(GroupName(boardId), [connectionId]);
    }

    private static string GroupName(Guid boardId) => boardId.ToString();

    private async Task LogFailureAsync(Task send)
    {
        try
        {
            await send;
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Sending a board event failed");
        }
    }
}
