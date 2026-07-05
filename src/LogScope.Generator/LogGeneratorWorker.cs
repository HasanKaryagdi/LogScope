using Microsoft.Extensions.Options;

namespace LogScope.Generator;

public sealed class LogGeneratorWorker(
    FintechLogFactory factory,
    LogApiClient apiClient,
    PostgresLogWriter postgresWriter,
    IOptions<GeneratorOptions> options,
    ILogger<LogGeneratorWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (IsProductionEnvironment(options.Value.Environment))
        {
            throw new InvalidOperationException("LogScope generator is fake-data only and cannot target a production environment.");
        }

        logger.LogInformation(
            "Starting fake fintech log generation in {Mode} mode for {Environment}.",
            options.Value.Mode,
            options.Value.Environment);

        while (!stoppingToken.IsCancellationRequested)
        {
            for (var i = 0; i < Math.Max(1, options.Value.BatchSize); i++)
            {
                var log = factory.Create();
                await WriteAsync(log, stoppingToken);
                logger.LogInformation("Generated {Level} log for {Service} ({CorrelationId})", log.Level, log.Service, log.CorrelationId);
            }

            await Task.Delay(TimeSpan.FromSeconds(Math.Max(1, options.Value.IntervalSeconds)), stoppingToken);
        }
    }

    private Task WriteAsync(GeneratedLog log, CancellationToken cancellationToken)
    {
        return options.Value.Mode.Equals("Postgres", StringComparison.OrdinalIgnoreCase)
            ? postgresWriter.InsertAsync(log, cancellationToken)
            : apiClient.IngestAsync(log, cancellationToken);
    }

    private static bool IsProductionEnvironment(string environment)
    {
        return environment.Equals("prod", StringComparison.OrdinalIgnoreCase)
            || environment.Equals("production", StringComparison.OrdinalIgnoreCase);
    }
}
