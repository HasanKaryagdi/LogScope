using LogScope.Generator;

var builder = Host.CreateApplicationBuilder(args);

builder.Services.Configure<GeneratorOptions>(builder.Configuration.GetSection("Generator"));
builder.Services.AddHttpClient<LogApiClient>();
builder.Services.AddSingleton<FintechLogFactory>();
builder.Services.AddSingleton<PostgresLogWriter>();
builder.Services.AddHostedService<LogGeneratorWorker>();

var host = builder.Build();
await host.RunAsync();
