namespace ExCollab.Core.Plugins;

public interface IBoardSnapshotRepository
{
    // boards that have elements and changed after their newest snapshot; pages
    // go by id, starting after afterId
    Task<IReadOnlyList<Guid>> GetBoardIdsToSnapshotAsync(
        Guid? afterId,
        int limit,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<Guid>> GetBoardIdsWithMoreSnapshotsAsync(
        int snapshotsToKeep,
        Guid? afterId,
        int limit,
        CancellationToken cancellationToken);

    Task InsertSnapshotAsync(
        BoardSnapshot boardSnapshot,
        IReadOnlyList<string> fileIds,
        CancellationToken cancellationToken);

    // newest first
    Task<IReadOnlyList<SnapshotSummary>> GetSnapshotsAsync(Guid boardId, CancellationToken cancellationToken);

    Task<BoardSnapshot?> GetSnapshotAsync(
        Guid boardId,
        Guid snapshotId,
        CancellationToken cancellationToken);

    Task DeleteSnapshotAsync(Guid snapshotId, CancellationToken cancellationToken);

    // creates newBoard with the elements and the snapshot's files, all or nothing
    Task RestoreSnapshotAsync(
        BoardSnapshot boardSnapshot,
        Board newBoard,
        IReadOnlyList<ElementEntry> elements,
        CancellationToken cancellationToken);
}
