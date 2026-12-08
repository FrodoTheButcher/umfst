using Npgsql;

namespace DocumentValidation.Migrations;

public sealed class EnableVectorExtensionMigration : IDatabaseMigration
{
    public int Version => 1;

    public async Task ApplyAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        CancellationToken cancellationToken)
    {
        await using var command = new NpgsqlCommand(
            "CREATE EXTENSION IF NOT EXISTS vector;",
            connection,
            transaction);
        await command.ExecuteNonQueryAsync(cancellationToken);
    }
}
