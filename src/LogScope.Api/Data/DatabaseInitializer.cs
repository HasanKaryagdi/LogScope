using Dapper;

namespace LogScope.Api.Data;

public sealed class DatabaseInitializer(DbConnectionFactory dbFactory, ILogger<DatabaseInitializer> logger) : IHostedService
{
    public async Task StartAsync(CancellationToken cancellationToken)
    {
        const string sql = """
            create table if not exists logs (
                id bigserial primary key,
                timestamp timestamptz not null,
                level text not null,
                service text not null,
                message text not null,
                transaction_id text null,
                user_id text null,
                correlation_id text not null,
                environment text not null,
                raw_json jsonb not null,
                created_at timestamptz not null default now()
            );

            create index if not exists ix_logs_timestamp on logs (timestamp desc);
            create index if not exists ix_logs_service on logs (service);
            create index if not exists ix_logs_level on logs (level);
            create index if not exists ix_logs_correlation_id on logs (correlation_id);
            """;

        await using var connection = await dbFactory.OpenConnectionAsync(cancellationToken);
        await connection.ExecuteAsync(new CommandDefinition(sql, cancellationToken: cancellationToken));
        logger.LogInformation("LogScope database schema is ready.");
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
