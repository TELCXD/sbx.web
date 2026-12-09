using Microsoft.Data.SqlClient;

namespace Sbx.Infrastructure.Data;

public sealed class DatabaseInitializer(string masterConnectionString)
{
    public async Task EnsureDatabaseAsync(string databaseName, CancellationToken cancellationToken)
    {
        await using var connection = new SqlConnection(masterConnectionString);
        await connection.OpenAsync(cancellationToken);

        using var commandBuilder = new SqlCommandBuilder();
        var quotedName = commandBuilder.QuoteIdentifier(databaseName);
        await using var command = connection.CreateCommand();
        command.CommandText = $"IF DB_ID(@databaseName) IS NULL EXEC(N'CREATE DATABASE {quotedName}');";
        command.Parameters.AddWithValue("@databaseName", databaseName);
        await command.ExecuteNonQueryAsync(cancellationToken);
    }
}
