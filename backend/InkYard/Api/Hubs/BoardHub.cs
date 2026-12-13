namespace InkYard.Api.Hubs;

// one connection belongs to one board; BoardConnectionMiddleware has checked
// the boardId of the URL before the hub sees the connection
public sealed class BoardHub(CollabService collabService) : Hub
{
    private static readonly object connectionKey = new();

    [HubMethodName(HUB_JOIN)]
    public async Task<JoinResponse?> JoinAsync(JoinRequest joinRequest)
    {
        if (GetConnection() is { Session.IsDeleted: true })
            return await RefuseUnknownBoardAsync();

        if (GetConnection() is { } current)
            return JoinResponse.FromJoined(CollabService.Rejoin(current, joinRequest.Epoch, joinRequest.LastSeq));

        var outcome = await collabService.JoinAsync(
            BoardConnectionMiddleware.GetBoardId(Context.GetHttpContext()!.Request),
            Context.ConnectionId,
            joinRequest.Name,
            joinRequest.Epoch,
            joinRequest.LastSeq,
            Context.ConnectionAborted);

        return outcome switch
        {
            Joined joined => Accept(joined),
            InvalidMemberName => await RefuseAsync(
                ERROR_INVALID_NAME,
                $"name must be 1 to {CollabService.MAX_MEMBER_NAME_LENGTH} characters."),
            BoardNotFound => await RefuseUnknownBoardAsync(),
            ServerBusy => await RefuseAsync(ERROR_SERVER_BUSY, "The server has no memory left for this board."),
            BoardFull => await RefuseAsync(ERROR_BOARD_FULL, "The board has reached its member limit.")
        };
    }

    [HubMethodName(HUB_PUSH_ELEMENTS)]
    public async Task<PushResponse?> PushElementsAsync(List<RawJson> elements)
    {
        var connection = await RequireConnectionAsync();

        if (connection == null)
            return null;

        var result = collabService.PushElements(connection, elements.Select(e => e.Data));

        if (result.RejectedCount > 0)
        {
            await SendErrorAsync(
                ERROR_ELEMENTS_REJECTED,
                $"{result.RejectedCount} elements were rejected. First reason: {result.FirstRejection}.");
        }

        return new PushResponse { Seq = result.Seq };
    }

    [HubMethodName(HUB_UPDATE_PRESENCE)]
    public async Task UpdatePresenceAsync(RawJson presence)
    {
        var connection = await RequireConnectionAsync();

        if (connection != null && !collabService.UpdatePresence(connection, presence.Data))
        {
            await SendErrorAsync(ERROR_PAYLOAD_TOO_LARGE, "The presence payload is too large.");
        }
    }

    [HubMethodName(HUB_FOLLOW)]
    public async Task FollowAsync(FollowRequest followRequest)
    {
        var connection = await RequireConnectionAsync();

        if (connection != null && !connection.Session.TryFollow(connection.Member.UserId, followRequest.UserId))
        {
            await SendErrorAsync(ERROR_INVALID_FOLLOW, "Only another member of the same board can be followed.");
        }
    }

    [HubMethodName(HUB_UNFOLLOW)]
    public async Task UnfollowAsync()
    {
        var connection = await RequireConnectionAsync();

        connection?.Session.Unfollow(connection.Member.UserId);
    }

    [HubMethodName(HUB_UPDATE_VIEWPORT)]
    public async Task UpdateViewportAsync(RawJson viewport)
    {
        var connection = await RequireConnectionAsync();

        if (connection != null && !CollabService.UpdateViewport(connection, viewport.Data))
        {
            await SendErrorAsync(ERROR_PAYLOAD_TOO_LARGE, "The viewport payload is too large.");
        }
    }

    [HubMethodName(HUB_SUMMON)]
    public async Task SummonAsync(RawJson viewport)
    {
        var connection = await RequireConnectionAsync();

        if (connection != null && !collabService.Summon(connection, viewport.Data))
        {
            await SendErrorAsync(ERROR_PAYLOAD_TOO_LARGE, "The viewport payload is too large.");
        }
    }

    [HubMethodName(HUB_START_PRESENTING)]
    public async Task StartPresentingAsync(RawJson viewport)
    {
        var connection = await RequireConnectionAsync();

        if (connection == null)
            return;

        switch (CollabService.StartPresenting(connection, viewport.Data))
        {
            case PresentingStart.ViewportTooLarge:
                await SendErrorAsync(ERROR_PAYLOAD_TOO_LARGE, "The viewport payload is too large.");
                break;
            case PresentingStart.OtherPresenter:
                await SendErrorAsync(ERROR_ALREADY_PRESENTING, "Someone else is presenting on this board.");
                break;
        }
    }

    [HubMethodName(HUB_STOP_PRESENTING)]
    public async Task StopPresentingAsync(StopPresentingRequest stopPresentingRequest)
    {
        var connection = await RequireConnectionAsync();

        connection?.Session.StopPresenting(stopPresentingRequest.UserId);
    }

    [HubMethodName(HUB_SAVE_NOW)]
    public async Task SaveNowAsync()
    {
        var connection = await RequireConnectionAsync();

        connection?.Session.RequestSave();
    }

    public override async Task OnDisconnectedAsync(Exception? exception)
    {
        if (GetConnection() is { } connection)
        {
            collabService.Leave(connection);
        }

        await base.OnDisconnectedAsync(exception);
    }

    private JoinResponse Accept(Joined joined)
    {
        Context.Items[connectionKey] = joined.Connection;

        // a client that went away during the join may have passed
        // OnDisconnectedAsync already; leaving twice is harmless
        if (Context.ConnectionAborted.IsCancellationRequested)
        {
            collabService.Leave(joined.Connection);
        }

        return JoinResponse.FromJoined(joined);
    }

    private BoardConnection? GetConnection()
    {
        return Context.Items.TryGetValue(connectionKey, out var connection) ? connection as BoardConnection : null;
    }

    private async Task<BoardConnection?> RequireConnectionAsync()
    {
        var connection = GetConnection();

        if (connection == null)
        {
            await RefuseAsync(ERROR_NOT_JOINED, "Join must be the first call.");
        }
        else if (connection.Session.IsDeleted)
        {
            await RefuseUnknownBoardAsync();

            return null;
        }

        return connection;
    }

    private Task<JoinResponse?> RefuseUnknownBoardAsync()
    {
        return RefuseAsync(ERROR_NOT_FOUND, "Unable to find the board.");
    }

    // the client gets the error, then the connection is closed
    private async Task<JoinResponse?> RefuseAsync(string code, string message)
    {
        await SendErrorAsync(code, message);

        Context.Abort();

        return null;
    }

    private Task SendErrorAsync(string code, string message)
    {
        return Clients.Caller.SendAsync(EVENT_ERROR, new ErrorResponse { Code = code, Message = message });
    }
}
