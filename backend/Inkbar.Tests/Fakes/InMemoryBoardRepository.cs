namespace Inkbar.Tests.Fakes;

public sealed class InMemoryBoardRepository : IBoardRepository
{
    private readonly Lock sync = new();

    private readonly Dictionary<Guid, Board> boards = [];

    private readonly Dictionary<Guid, Dictionary<string, ElementEntry>> elements = [];

    private readonly HashSet<Guid> deletedBoardIds = [];

    private readonly List<IReadOnlyList<ElementEntry>> savedBatches = [];

    private int loadCount;

    private int saveAttempts;

    private int touchCount;

    // when set, element loads wait until the test completes it
    public TaskCompletionSource? LoadGate { get; set; }

    // when set, activity writes wait until the test completes it
    public TaskCompletionSource? TouchGate { get; set; }

    public int FailingLoads { get; set; }

    public int FailingSaves { get; set; }

    public int FailingTouches { get; set; }

    // runs inside a save, after the batch was handed over and before it is stored
    public Action? DuringSave { get; set; }

    public int LoadCount => Volatile.Read(ref loadCount);

    public int SaveAttempts => Volatile.Read(ref saveAttempts);

    public int TouchCount => Volatile.Read(ref touchCount);

    public IReadOnlyList<IReadOnlyList<ElementEntry>> SavedBatches
    {
        get
        {
            lock (sync)
            {
                return [.. savedBatches];
            }
        }
    }

    public Guid AddBoard(params ElementEntry[] storedElements)
    {
        var board = NewBoard("Board");

        lock (sync)
        {
            boards[board.Id] = board;

            elements[board.Id] = storedElements.ToDictionary(e => e.ElementId, StringComparer.Ordinal);
        }

        return board.Id;
    }

    public Task CreateBoardAsync(Board board, CancellationToken cancellationToken)
    {
        lock (sync)
        {
            boards[board.Id] = board;

            elements[board.Id] = [with(StringComparer.Ordinal)];
        }

        return Task.CompletedTask;
    }

    // copying is tested on SQLite
    public Task CopyBoardAsync(
        Guid boardId,
        Board newBoard,
        IReadOnlyList<ElementEntry> elementsToCopy,
        CancellationToken cancellationToken)
    {
        throw new NotSupportedException();
    }

    public Task<Board?> GetBoardAsync(Guid boardId, CancellationToken cancellationToken)
    {
        lock (sync)
        {
            return Task.FromResult(deletedBoardIds.Contains(boardId) ? null : boards.GetValueOrDefault(boardId));
        }
    }

    public Task<bool> UpdateBoardAsync(
        Guid boardId,
        string name,
        bool isSearchable,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        throw new NotSupportedException();
    }

    public Task<bool> MarkDeletedAsync(
        Guid boardId,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        lock (sync)
        {
            return Task.FromResult(boards.ContainsKey(boardId) && deletedBoardIds.Add(boardId));
        }
    }

    public async Task<bool> TouchActivityAsync(
        Guid boardId,
        DateTimeOffset now,
        DateTimeOffset staleBefore,
        CancellationToken cancellationToken)
    {
        Interlocked.Increment(ref touchCount);

        if (TouchGate != null)
        {
            await TouchGate.Task;
        }

        lock (sync)
        {
            if (FailingTouches > 0)
            {
                FailingTouches--;

                throw new InvalidOperationException("Touch failed.");
            }

            if (!boards.TryGetValue(boardId, out var board) || board.LastActivityAt >= staleBefore)
                return false;

            board.LastActivityAt = now;

            return true;
        }
    }

    public Task<IReadOnlyList<Board>> SearchBoardsAsync(
        IReadOnlyList<string> words,
        int offset,
        int limit,
        CancellationToken cancellationToken)
    {
        throw new NotSupportedException();
    }

    public async Task<IReadOnlyList<ElementEntry>> GetElementsAsync(
        Guid boardId,
        CancellationToken cancellationToken)
    {
        Interlocked.Increment(ref loadCount);

        if (LoadGate != null)
        {
            await LoadGate.Task;
        }

        lock (sync)
        {
            if (FailingLoads > 0)
            {
                FailingLoads--;

                throw new InvalidOperationException("Load failed.");
            }

            return [.. elements[boardId].Values];
        }
    }

    public Task SaveElementsAsync(
        Guid boardId,
        IReadOnlyList<ElementEntry> elementsToSave,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        Interlocked.Increment(ref saveAttempts);

        DuringSave?.Invoke();

        lock (sync)
        {
            if (FailingSaves > 0)
            {
                FailingSaves--;

                throw new InvalidOperationException("Save failed.");
            }

            var stored = elements[boardId];

            foreach (var entry in elementsToSave)
            {
                if (ElementMerge.Replaces(entry, stored.GetValueOrDefault(entry.ElementId)))
                {
                    stored[entry.ElementId] = entry;
                }
            }

            savedBatches.Add(elementsToSave);
        }

        return Task.CompletedTask;
    }

    // maintenance is tested on SQLite
    public Task<IReadOnlyList<Guid>> GetBoardIdsAsync(
        Guid? afterId,
        int limit,
        CancellationToken cancellationToken)
    {
        throw new NotSupportedException();
    }

    public Task<IReadOnlyList<Guid>> GetStaleBoardIdsAsync(
        DateTimeOffset unusedSince,
        DateTimeOffset deletedBefore,
        Guid? afterId,
        int limit,
        CancellationToken cancellationToken)
    {
        throw new NotSupportedException();
    }

    public Task<int> DeleteTombstonesAsync(
        Guid boardId,
        DateTimeOffset cutoff,
        int limit,
        CancellationToken cancellationToken)
    {
        throw new NotSupportedException();
    }

    public Task<bool> DeleteStaleBoardAsync(
        Guid boardId,
        DateTimeOffset unusedSince,
        DateTimeOffset deletedBefore,
        CancellationToken cancellationToken)
    {
        throw new NotSupportedException();
    }
}
