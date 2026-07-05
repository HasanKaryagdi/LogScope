namespace LogScope.Api.Models;

public sealed record LogIngestRequest(
    DateTimeOffset? Timestamp,
    string Level,
    string Service,
    string Message,
    string? TransactionId,
    string? UserId,
    string CorrelationId,
    string Environment,
    string? RawJson);
