namespace ExCollab.Infra.Repositories;

public interface IBoardFileSql
{
    string InsertFile { get; }

    string RenewFile { get; }

    string DeleteOrphanFiles { get; }

    string SelectTotalFileBytes { get; }

    string SelectFile { get; }
}
