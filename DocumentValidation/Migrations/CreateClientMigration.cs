using DocumentValidation.Models;
using Npgsql;

namespace DocumentValidation.Migrations;

public sealed class CreateClientMigration : IDatabaseMigration
{
    public int Version => 2;

    public async Task ApplyAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        CancellationToken cancellationToken)
    {
        var sql = $"""
            CREATE TABLE IF NOT EXISTS client (
                client_tenant text NOT NULL,
                client_password text NOT NULL,
                client_id bigint NOT NULL PRIMARY KEY,
                client_name text NOT NULL,
                client_policies vector({Client.EmbeddingDimensions}) NULL
            );
            """;

        await using var command = new NpgsqlCommand(sql, connection, transaction);
        await command.ExecuteNonQueryAsync(cancellationToken);
    }
}
