using System.Text.Json;
using Microsoft.Extensions.Options;

namespace LogScope.Generator;

public sealed class FintechLogFactory(IOptions<GeneratorOptions> options)
{
    private static readonly string[] Services =
    [
        "payment-service",
        "wallet-service",
        "auth-service",
        "card-service",
        "notification-service"
    ];

    private static readonly string[] Currencies = ["USD", "EUR", "GBP", "TRY"];
    private static readonly string[] Channels = ["mobile", "web", "partner-api", "backoffice"];
    private static readonly string[] Merchants = ["MRC-2048", "MRC-3187", "MRC-4721", "MRC-8840"];
    private static readonly string[] CardNetworks = ["VISA", "MASTERCARD", "AMEX"];
    private static readonly IncidentScenario[] IncidentScenarios =
    [
        new("issuer-timeout-spike", "payment-service", "Issuer gateway timeout spike", "INC-PAY-4421"),
        new("wallet-reconciliation-delay", "wallet-service", "Wallet ledger reconciliation is delayed", "INC-WAL-1830"),
        new("otp-failure-burst", "auth-service", "OTP validation failures are elevated", "INC-AUTH-7742"),
        new("card-tokenization-degradation", "card-service", "Network token provisioning is degraded", "INC-CARD-2094"),
        new("notification-provider-lag", "notification-service", "Notification provider delivery latency is elevated", "INC-NOTIF-5108")
    ];

    private readonly Random _random = new();

    public GeneratedLog Create()
    {
        var incident = PickIncident();
        var service = incident?.Service ?? Pick(Services);
        var level = PickWeighted(incident is not null);
        var transactionId = $"txn_{Guid.NewGuid():N}"[..20];
        var userId = $"usr_{_random.Next(100000, 999999)}";
        var correlationId = $"corr_{Guid.NewGuid():N}";
        var amount = Math.Round((decimal)(_random.NextDouble() * 900 + 1), 2);
        var currency = Pick(Currencies);
        var environment = options.Value.Environment;
        var timestamp = DateTimeOffset.UtcNow.AddMilliseconds(-_random.Next(0, 1500));

        var message = BuildMessage(service, level, amount, currency);
        if (incident is not null && level is "ERROR" or "CRITICAL")
        {
            message = $"{incident.Description}: {message}";
        }

        var latencyMs = incident is null ? _random.Next(18, 2400) : _random.Next(900, 6500);
        var httpStatus = HttpStatusFor(level);
        var raw = new
        {
            timestamp,
            level,
            service,
            message,
            transactionId,
            userId,
            correlationId,
            environment,
            channel = Pick(Channels),
            merchantId = Pick(Merchants),
            amount,
            currency,
            latencyMs,
            httpStatus,
            riskScore = Math.Round(_random.NextDouble(), 3),
            cardNetwork = service == "card-service" ? Pick(CardNetworks) : null,
            scenario = incident?.Name ?? "baseline-traffic",
            incidentId = incident?.IncidentId,
            retryAttempt = level is "WARN" or "ERROR" or "CRITICAL" ? _random.Next(1, 4) : 0,
            region = Pick(["eu-west-1", "eu-central-1", "us-east-1"]),
            synthetic = true,
            source = "LogScope fake log generator"
        };

        return new GeneratedLog(
            timestamp,
            level,
            service,
            message,
            transactionId,
            userId,
            correlationId,
            environment,
            JsonSerializer.Serialize(raw));
    }

    private string BuildMessage(string service, string level, decimal amount, string currency)
    {
        return (service, level) switch
        {
            ("payment-service", "ERROR") => $"Payment authorization failed after issuer timeout for {amount} {currency}.",
            ("payment-service", "WARN") => $"Payment authorization retried because acquirer response was delayed.",
            ("payment-service", _) => $"Payment authorized and settlement event queued for {amount} {currency}.",
            ("wallet-service", "ERROR") => "Wallet ledger write failed and compensating entry was scheduled.",
            ("wallet-service", "WARN") => "Wallet balance check detected a pending reconciliation window.",
            ("wallet-service", _) => $"Wallet debit completed for {amount} {currency}.",
            ("auth-service", "ERROR") => "Step-up authentication failed after invalid OTP attempt.",
            ("auth-service", "WARN") => "Login risk engine requested additional device verification.",
            ("auth-service", _) => "Customer session token issued successfully.",
            ("card-service", "ERROR") => "Card token provisioning failed at network gateway.",
            ("card-service", "WARN") => "Card velocity rule triggered a soft decline review.",
            ("card-service", _) => "Virtual card metadata refreshed successfully.",
            ("notification-service", "ERROR") => "Payment receipt notification could not be delivered.",
            ("notification-service", "WARN") => "Notification provider accepted message with delayed delivery.",
            _ => "Customer notification dispatched successfully."
        };
    }

    private string PickWeighted(bool incidentMode)
    {
        var roll = _random.NextDouble();
        if (incidentMode)
        {
            if (roll < 0.45) return "ERROR";
            if (roll < 0.75) return "WARN";
            if (roll < 0.92) return "CRITICAL";
            return "INFO";
        }

        if (roll < 0.68) return "INFO";
        if (roll < 0.86) return "WARN";
        if (roll < 0.98) return "ERROR";
        return "CRITICAL";
    }

    private int HttpStatusFor(string level)
    {
        return level switch
        {
            "ERROR" => Pick([400, 402, 409, 422, 500, 502, 504]),
            "CRITICAL" => Pick([500, 502, 503, 504]),
            "WARN" => Pick([202, 206, 409, 429]),
            _ => Pick([200, 201, 202])
        };
    }

    private T Pick<T>(IReadOnlyList<T> values) => values[_random.Next(values.Count)];

    private IncidentScenario? PickIncident()
    {
        return _random.NextDouble() < 0.16 ? Pick(IncidentScenarios) : null;
    }

    private sealed record IncidentScenario(string Name, string Service, string Description, string IncidentId);
}
