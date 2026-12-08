using Npgsql;

namespace DocumentValidation.Migrations;

public sealed class DatabaseMigrationRunner(
    IConfiguration configuration,
    IEnumerable<IDatabaseMigration> migrations)
{
    private readonly IReadOnlyList<IDatabaseMigration> _migrations = migrations
        .OrderBy(migration => migration.Version)
        .ToArray();

    public async Task RunAsync(CancellationToken cancellationToken = default)
    {
        var connectionString = configuration.GetConnectionString("DefaultConnection")
            ?? throw new InvalidOperationException("The DefaultConnection connection string is missing.");

        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync(cancellationToken);
        await EnsureSequenceTableAsync(connection, cancellationToken);

        foreach (var migration in _migrations)
        {
            await ApplyMigrationIfNeededAsync(connection, migration, cancellationToken);
        }
    }

    private static async Task EnsureSequenceTableAsync(
        NpgsqlConnection connection,
        CancellationToken cancellationToken)
    {
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        await using (var lockCommand = new NpgsqlCommand(
            "SELECT pg_advisory_xact_lock(2147483000);",
            connection,
            transaction))
        {
            await lockCommand.ExecuteNonQueryAsync(cancellationToken);
        }

        await using (var createCommand = new NpgsqlCommand(
            "CREATE TABLE IF NOT EXISTS db_sequence (db_sequence integer NOT NULL);",
            connection,
            transaction))
        {
            await createCommand.ExecuteNonQueryAsync(cancellationToken);
        }

        await using (var insertCommand = new NpgsqlCommand(
            "INSERT INTO db_sequence (db_sequence) SELECT 0 WHERE NOT EXISTS (SELECT 1 FROM db_sequence);",
            connection,
            transaction))
        {
            await insertCommand.ExecuteNonQueryAsync(cancellationToken);
        }

        await transaction.CommitAsync(cancellationToken);
    }

    private static async Task ApplyMigrationIfNeededAsync(
        NpgsqlConnection connection,
        IDatabaseMigration migration,
        CancellationToken cancellationToken)
    {
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        await using (var lockCommand = new NpgsqlCommand(
            "SELECT pg_advisory_xact_lock(2147483000);",
            connection,
            transaction))
        {
            await lockCommand.ExecuteNonQueryAsync(cancellationToken);
        }

        var currentVersion = await GetCurrentVersionAsync(connection, transaction, cancellationToken);

        if (migration.Version <= currentVersion)
        {
            await transaction.CommitAsync(cancellationToken);
            return;
        }

        if (migration.Version != currentVersion + 1)
        {
            throw new InvalidOperationException(
                $"Cannot apply migration {migration.Version}; expected migration {currentVersion + 1}.");
        }

        await migration.ApplyAsync(connection, transaction, cancellationToken);

        await using var updateCommand = new NpgsqlCommand(
            "UPDATE db_sequence SET db_sequence = @version;",
            connection,
            transaction);
        updateCommand.Parameters.AddWithValue("version", migration.Version);
        await updateCommand.ExecuteNonQueryAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    private static async Task<int> GetCurrentVersionAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        CancellationToken cancellationToken)
    {
        await using var command = new NpgsqlCommand(
            "SELECT db_sequence FROM db_sequence LIMIT 1 FOR UPDATE;",
            connection,
            transaction);
        return (int)(await command.ExecuteScalarAsync(cancellationToken)
            ?? throw new InvalidOperationException("The db_sequence row is missing."));
    }
}
