namespace ExCollab.Infra.Repositories;

public interface IBoardSnapshotSql
{
    string SelectBoardIdsToSnapshot { get; }

    string SelectBoardIdsWithMoreSnapshots { get; }

    string InsertSnapshot { get; }

    string InsertSnapshotFile { get; }

    string SelectSnapshots { get; }

    string SelectSnapshot { get; }

    string DeleteSnapshot { get; }

    string CopySnapshotFiles { get; }
}
