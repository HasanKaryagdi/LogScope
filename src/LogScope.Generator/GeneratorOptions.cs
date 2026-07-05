namespace LogScope.Generator;

public sealed class GeneratorOptions
{
    public string Mode { get; set; } = "Api";
    public string ApiBaseUrl { get; set; } = "http://localhost:5080";
    public int IntervalSeconds { get; set; } = 2;
    public int BatchSize { get; set; } = 3;
    public string Environment { get; set; } = "sandbox";
}
