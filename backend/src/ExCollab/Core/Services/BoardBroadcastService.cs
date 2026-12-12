namespace ExCollab.Core.Services;

// the server tick (docs/architecture.md D4); BroadcastWorker only owns the timers
public sealed class BoardBroadcastService(
    ILogger<BoardBroadcastService> logger,
    BoardRegistry boardRegistry,
    IBoardBroadcaster boardBroadcaster)
{
    // about 10 s of ticks at the default rates, the time after which SignalR
    // drops a client that stopped reading
    public const int MAX_PENDING_SENDS = 300;

    public void BroadcastElements()
    {
        foreach (var boardSession in boardRegistry.GetSessions())
        {
            // changes stay pending and go out combined in a later frame
            if (boardSession.PendingSends >= MAX_PENDING_SENDS)
                continue;

            var elementFrame = boardSession.TakeFrame();

            if (elementFrame != null)
            {
                _ = TrackAsync(boardSession, boardBroadcaster.SendElementsAsync(boardSession.BoardId, elementFrame));
            }

            var savedSeq = boardSession.TakeSavedSeq();

            if (savedSeq != null)
            {
                var send = boardBroadcaster.SendSavedAsync(boardSession.BoardId, boardSession.Epoch, savedSeq.Value);

                _ = TrackAsync(boardSession, send);
            }
        }
    }

    public void BroadcastPresence()
    {
        foreach (var boardSession in boardRegistry.GetSessions())
        {
            if (boardSession.PendingSends >= MAX_PENDING_SENDS)
                continue;

            var presenceFrame = boardSession.TakePresenceFrame();

            if (presenceFrame != null)
            {
                _ = TrackAsync(boardSession, boardBroadcaster.SendPresenceAsync(boardSession.BoardId, presenceFrame));
            }
        }
    }

    // not awaited by the tick: a send waits for the slowest client of its board,
    // and must not delay the others
    private async Task TrackAsync(BoardSession boardSession, Task send)
    {
        boardSession.BeginSend();

        try
        {
            await send;
        }
        catch (Exception ex)
        {
            // clients see the missing seq and join again for the changes
            logger.LogWarning(ex, "Broadcasting to board {BoardId} failed", boardSession.BoardId);
        }
        finally
        {
            boardSession.EndSend();
        }
    }
}
