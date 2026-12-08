using Npgsql;

namespace DocumentValidation.Migrations;

public interface IDatabaseMigration
{
    int Version { get; }

    Task ApplyAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        CancellationToken cancellationToken);
}
