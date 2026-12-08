using Npgsql;

namespace DocumentValidation.Migrations;

public sealed class ConvertClientPoliciesToJsonMigration : IDatabaseMigration
{
    public int Version => 3;

    public async Task ApplyAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        CancellationToken cancellationToken)
    {
        const string sql = """
            ALTER TABLE client
                ADD COLUMN client_policies_json jsonb NOT NULL DEFAULT '[]'::jsonb;

            UPDATE client
            SET client_policies_json = CASE
                WHEN client_policies IS NULL THEN '[]'::jsonb
                ELSE jsonb_build_array(
                    jsonb_build_object(
                        'policy', NULL,
                        'embedding', client_policies::text::jsonb))
            END;

            ALTER TABLE client DROP COLUMN client_policies;
            ALTER TABLE client RENAME COLUMN client_policies_json TO client_policies;
            """;

        await using var command = new NpgsqlCommand(sql, connection, transaction);
        await command.ExecuteNonQueryAsync(cancellationToken);
    }
}
