using System.Text.Json;
using Dapper;
using LogScope.Api.Data;
using LogScope.Api.Models;
using Npgsql;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();
builder.Services.AddSingleton<DbConnectionFactory>();
builder.Services.AddHostedService<DatabaseInitializer>();

var allowedOrigins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [];
builder.Services.AddCors(options =>
{
    options.AddDefaultPolicy(policy =>
    {
        if (allowedOrigins.Length > 0)
        {
            policy.WithOrigins(allowedOrigins).AllowAnyHeader().AllowAnyMethod();
        }
        else
        {
            policy.AllowAnyOrigin().AllowAnyHeader().AllowAnyMethod();
        }
    });
});

var app = builder.Build();

app.UseSwagger();
app.UseSwaggerUI();
app.UseCors();

app.MapGet("/health", () => Results.Ok(new { status = "healthy", project = "LogScope" }));

app.MapPost("/api/logs/ingest", async (LogIngestRequest request, DbConnectionFactory dbFactory) =>
{
    if (string.IsNullOrWhiteSpace(request.Service) || string.IsNullOrWhiteSpace(request.Level))
    {
        return Results.BadRequest(new { error = "service and level are required" });
    }

    var environment = string.IsNullOrWhiteSpace(request.Environment) ? "sandbox" : request.Environment.Trim();
    if (IsProductionEnvironment(environment))
    {
        return Results.BadRequest(new { error = "LogScope accepts sandbox/test logs only; production environments are not allowed." });
    }

    var timestamp = request.Timestamp ?? DateTimeOffset.UtcNow;
    var rawJson = request.RawJson ?? JsonSerializer.Serialize(request);

    const string sql = """
        insert into logs
            (timestamp, level, service, message, transaction_id, user_id, correlation_id, environment, raw_json)
        values
            (@Timestamp, @Level, @Service, @Message, @TransactionId, @UserId, @CorrelationId, @Environment, cast(@RawJson as jsonb))
        returning id;
        """;

    await using var connection = await dbFactory.OpenConnectionAsync();
    var id = await connection.ExecuteScalarAsync<long>(sql, new
    {
        Timestamp = timestamp.UtcDateTime,
        request.Level,
        request.Service,
        request.Message,
        request.TransactionId,
        request.UserId,
        request.CorrelationId,
        Environment = environment,
        RawJson = rawJson
    });

    return Results.Created($"/api/logs/{id}", new { id });
});

app.MapGet("/api/logs", async (
    DbConnectionFactory dbFactory,
    string? service,
    string? level,
    string? environment,
    int? take) =>
{
    var limit = Math.Clamp(take ?? 100, 1, 500);
    const string sql = """
        select
            id as "Id",
            timestamp as "Timestamp",
            level as "Level",
            service as "Service",
            message as "Message",
            transaction_id as "TransactionId",
            user_id as "UserId",
            correlation_id as "CorrelationId",
            environment as "Environment",
            raw_json::text as "RawJson"
        from logs
        where (@Service is null or service = @Service)
          and (@Level is null or level = @Level)
          and (@Environment is null or environment = @Environment)
        order by timestamp desc, id desc
        limit @Limit;
        """;

    await using var connection = await dbFactory.OpenConnectionAsync();
    var logs = await connection.QueryAsync<LogEntryDto>(sql, new
    {
        Service = service,
        Level = level,
        Environment = environment,
        Limit = limit
    });

    return Results.Ok(logs);
});

app.MapGet("/api/logs/{id:long}", async (long id, DbConnectionFactory dbFactory) =>
{
    const string sql = """
        select
            id as "Id",
            timestamp as "Timestamp",
            level as "Level",
            service as "Service",
            message as "Message",
            transaction_id as "TransactionId",
            user_id as "UserId",
            correlation_id as "CorrelationId",
            environment as "Environment",
            raw_json::text as "RawJson"
        from logs
        where id = @Id;
        """;

    await using var connection = await dbFactory.OpenConnectionAsync();
    var log = await connection.QuerySingleOrDefaultAsync<LogEntryDto>(sql, new { Id = id });

    return log is null ? Results.NotFound() : Results.Ok(log);
});

app.MapGet("/api/logs/correlation/{correlationId}", async (
    string correlationId,
    DbConnectionFactory dbFactory,
    int? take) =>
{
    var limit = Math.Clamp(take ?? 50, 1, 200);
    const string sql = """
        select
            id as "Id",
            timestamp as "Timestamp",
            level as "Level",
            service as "Service",
            message as "Message",
            transaction_id as "TransactionId",
            user_id as "UserId",
            correlation_id as "CorrelationId",
            environment as "Environment",
            raw_json::text as "RawJson"
        from logs
        where correlation_id = @CorrelationId
        order by timestamp asc, id asc
        limit @Limit;
        """;

    await using var connection = await dbFactory.OpenConnectionAsync();
    var logs = await connection.QueryAsync<LogEntryDto>(sql, new
    {
        CorrelationId = correlationId,
        Limit = limit
    });

    return Results.Ok(logs);
});

app.MapGet("/api/logs/summary", async (DbConnectionFactory dbFactory) =>
{
    await using var connection = await dbFactory.OpenConnectionAsync();

    var totals = await connection.QuerySingleAsync<LogSummaryTotals>("""
        select
            count(*) as "Total",
            count(*) filter (where timestamp >= now() - interval '5 minutes') as "LastFiveMinutes",
            count(*) filter (where level in ('ERROR', 'CRITICAL')) as "HighSeverity",
            count(*) filter (where level = 'CRITICAL') as "CriticalCount",
            count(*) filter (where level = 'WARN') as "WarningCount",
            count(distinct service) as "ActiveServices",
            coalesce(
                round(
                    100.0 * count(*) filter (where level in ('ERROR', 'CRITICAL')) / nullif(count(*), 0),
                    2
                ),
                0
            ) as "ErrorRatePercent"
        from logs;
        """);

    var byLevel = await connection.QueryAsync<LogSummaryBucket>("""
        select level as "Name", count(*) as "Count"
        from logs
        group by level
        order by count(*) desc;
        """);

    var byService = await connection.QueryAsync<LogSummaryBucket>("""
        select service as "Name", count(*) as "Count"
        from logs
        group by service
        order by count(*) desc;
        """);

    var byEnvironment = await connection.QueryAsync<LogSummaryBucket>("""
        select environment as "Name", count(*) as "Count"
        from logs
        group by environment
        order by count(*) desc;
        """);

    var serviceHealth = await connection.QueryAsync<ServiceHealthDto>("""
        with service_stats as (
            select
                service,
                count(*) as total,
                count(*) filter (where level = 'WARN') as warnings,
                count(*) filter (where level = 'ERROR') as errors,
                count(*) filter (where level = 'CRITICAL') as critical,
                coalesce(
                    round(
                        100.0 * count(*) filter (where level in ('ERROR', 'CRITICAL')) / nullif(count(*), 0),
                        2
                    ),
                    0
                ) as error_rate_percent
            from logs
            where timestamp >= now() - interval '15 minutes'
            group by service
        )
        select
            service as "Service",
            total as "Total",
            warnings as "Warnings",
            errors as "Errors",
            critical as "Critical",
            error_rate_percent as "ErrorRatePercent",
            case
                when critical > 0 then 'critical'
                when error_rate_percent >= 15 then 'degraded'
                when warnings >= 5 then 'watch'
                else 'healthy'
            end as "Status"
        from service_stats
        order by
            case
                when critical > 0 then 1
                when error_rate_percent >= 15 then 2
                when warnings >= 5 then 3
                else 4
            end,
            service;
        """);

    return Results.Ok(new LogSummaryResponse(totals, byLevel, byService, byEnvironment, serviceHealth));
});

app.Run();

static bool IsProductionEnvironment(string environment)
{
    return environment.Equals("prod", StringComparison.OrdinalIgnoreCase)
        || environment.Equals("production", StringComparison.OrdinalIgnoreCase);
}
