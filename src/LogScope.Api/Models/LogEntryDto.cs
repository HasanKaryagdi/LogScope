namespace LogScope.Api.Models;

public sealed class LogEntryDto
{
    public long Id { get; set; }
    public DateTimeOffset Timestamp { get; set; }
    public string Level { get; set; } = "";
    public string Service { get; set; } = "";
    public string Message { get; set; } = "";
    public string? TransactionId { get; set; }
    public string? UserId { get; set; }
    public string CorrelationId { get; set; } = "";
    public string Environment { get; set; } = "";
    public string RawJson { get; set; } = "";
}
