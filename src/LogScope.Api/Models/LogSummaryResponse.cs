namespace LogScope.Api.Models;

public sealed class LogSummaryTotals
{
    public long Total { get; set; }
    public long LastFiveMinutes { get; set; }
    public long HighSeverity { get; set; }
    public long CriticalCount { get; set; }
    public long WarningCount { get; set; }
    public long ActiveServices { get; set; }
    public decimal ErrorRatePercent { get; set; }
}

public sealed class LogSummaryBucket
{
    public string Name { get; set; } = "";
    public long Count { get; set; }
}

public sealed class ServiceHealthDto
{
    public string Service { get; set; } = "";
    public long Total { get; set; }
    public long Warnings { get; set; }
    public long Errors { get; set; }
    public long Critical { get; set; }
    public decimal ErrorRatePercent { get; set; }
    public string Status { get; set; } = "";
}

public sealed record LogSummaryResponse(
    LogSummaryTotals Totals,
    IEnumerable<LogSummaryBucket> ByLevel,
    IEnumerable<LogSummaryBucket> ByService,
    IEnumerable<LogSummaryBucket> ByEnvironment,
    IEnumerable<ServiceHealthDto> ServiceHealth);
