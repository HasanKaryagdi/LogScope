namespace LogScope.Generator;

public sealed record GeneratedLog(
    DateTimeOffset Timestamp,
    string Level,
    string Service,
    string Message,
    string? TransactionId,
    string? UserId,
    string CorrelationId,
    string Environment,
    string RawJson);
