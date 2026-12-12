namespace ExCollab.Infra.Repositories;

public interface IBoardFileSql
{
    string InsertFile { get; }

    string CountFile { get; }

    string SelectTotalFileBytes { get; }

    string SelectFile { get; }
}
