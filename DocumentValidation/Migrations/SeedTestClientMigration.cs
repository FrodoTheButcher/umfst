using Npgsql;

namespace DocumentValidation.Migrations;

public sealed class SeedTestClientMigration : IDatabaseMigration
{
    public int Version => 4;

    public async Task ApplyAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        CancellationToken cancellationToken)
    {
        const string sql = """
            INSERT INTO client (
                client_tenant,
                client_password,
                client_id,
                client_name,
                client_policies)
            VALUES (
                'test-tenant',
                'REPLACE_WITH_TEST_CLIENT_PASSWORD',
                1001,
                'Test Client',
                '[]'::jsonb)
            ON CONFLICT (client_id) DO NOTHING;
            """;

        await using var command = new NpgsqlCommand(sql, connection, transaction);
        await command.ExecuteNonQueryAsync(cancellationToken);
    }
}
