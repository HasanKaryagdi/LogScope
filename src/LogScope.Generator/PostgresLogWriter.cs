using Dapper;
using Microsoft.Extensions.Configuration;
using Npgsql;

namespace LogScope.Generator;

public sealed class PostgresLogWriter(IConfiguration configuration)
{
    private readonly string _connectionString = configuration.GetConnectionString("Postgres")
        ?? throw new InvalidOperationException("Connection string 'Postgres' is missing.");

    public async Task InsertAsync(GeneratedLog log, CancellationToken cancellationToken)
    {
        const string sql = """
            insert into logs
                (timestamp, level, service, message, transaction_id, user_id, correlation_id, environment, raw_json)
            values
                (@Timestamp, @Level, @Service, @Message, @TransactionId, @UserId, @CorrelationId, @Environment, cast(@RawJson as jsonb));
            """;

        await using var connection = new NpgsqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        await connection.ExecuteAsync(new CommandDefinition(sql, log, cancellationToken: cancellationToken));
    }
}
