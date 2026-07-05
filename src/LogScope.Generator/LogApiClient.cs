using System.Net.Http.Json;
using Microsoft.Extensions.Options;

namespace LogScope.Generator;

public sealed class LogApiClient(HttpClient httpClient, IOptions<GeneratorOptions> options)
{
    public async Task IngestAsync(GeneratedLog log, CancellationToken cancellationToken)
    {
        httpClient.BaseAddress ??= new Uri(options.Value.ApiBaseUrl);
        using var response = await httpClient.PostAsJsonAsync("/api/logs/ingest", log, cancellationToken);
        response.EnsureSuccessStatusCode();
    }
}
