namespace InkYard.Infra.Repositories;

public interface IBoardSql
{
    string InsertBoard { get; }

    string SelectBoard { get; }

    string UpdateBoard { get; }

    string UpdateDeletedAt { get; }

    string UpdateLastActivity { get; }

    string UpdateContentTime { get; }

    string SelectSearch { get; }

    string SelectElements { get; }

    string UpsertElement { get; }

    string CopyFiles { get; }

    string SelectBoardIds { get; }

    string SelectStaleBoardIds { get; }

    string DeleteTombstones { get; }

    string DeleteStaleBoard { get; }
}
