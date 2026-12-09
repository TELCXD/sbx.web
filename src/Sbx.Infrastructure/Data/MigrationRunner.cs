using System.Text.RegularExpressions;
using Microsoft.Data.SqlClient;

namespace Sbx.Infrastructure.Data;

public sealed partial class MigrationRunner(
    string connectionString,
    string masterConnectionString,
    string scriptsDirectory,
    string databaseName)
{
    private readonly DatabaseInitializer _initializer = new(masterConnectionString);

    public async Task MigrateAsync(CancellationToken cancellationToken)
    {
        await _initializer.EnsureDatabaseAsync(databaseName, cancellationToken);

        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync(cancellationToken);

        await using (var createTable = connection.CreateCommand())
        {
            createTable.CommandText = """
                IF OBJECT_ID(N'dbo.__SbxMigrations') IS NULL
                BEGIN
                    CREATE TABLE dbo.__SbxMigrations
                    (
                        Name NVARCHAR(255) NOT NULL PRIMARY KEY,
                        AppliedAt DATETIME2(7) NOT NULL
                    );
                END
                """;
            await createTable.ExecuteNonQueryAsync(cancellationToken);
        }

        var applied = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        await using (var readApplied = connection.CreateCommand())
        {
            readApplied.CommandText = "SELECT Name FROM dbo.__SbxMigrations";
            await using var reader = await readApplied.ExecuteReaderAsync(cancellationToken);
            while (await reader.ReadAsync(cancellationToken))
            {
                applied.Add(reader.GetString(0));
            }
        }

        IEnumerable<string> scripts = Directory.Exists(scriptsDirectory)
            ? Directory.GetFiles(scriptsDirectory, "*.sql").OrderBy(path => path, StringComparer.OrdinalIgnoreCase)
            : Array.Empty<string>();

        foreach (var script in scripts)
        {
            var name = Path.GetFileName(script);
            if (applied.Contains(name))
            {
                continue;
            }

            var content = await File.ReadAllTextAsync(script, cancellationToken);
            var batches = GoSeparator().Split(content);

            await using var transaction = (SqlTransaction)await connection.BeginTransactionAsync(cancellationToken);
            try
            {
                foreach (var batch in batches)
                {
                    if (string.IsNullOrWhiteSpace(batch))
                    {
                        continue;
                    }

                    await using var command = connection.CreateCommand();
                    command.Transaction = transaction;
                    command.CommandText = batch;
                    command.CommandTimeout = 600;
                    await command.ExecuteNonQueryAsync(cancellationToken);
                }

                await using var record = connection.CreateCommand();
                record.Transaction = transaction;
                record.CommandText = "INSERT INTO dbo.__SbxMigrations (Name, AppliedAt) VALUES (@name, SYSUTCDATETIME());";
                record.Parameters.AddWithValue("@name", name);
                await record.ExecuteNonQueryAsync(cancellationToken);

                await transaction.CommitAsync(cancellationToken);
            }
            catch
            {
                await transaction.RollbackAsync(cancellationToken);
                throw;
            }
        }
    }

    [GeneratedRegex(@"^\s*GO\s*$", RegexOptions.Multiline | RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex GoSeparator();
}
