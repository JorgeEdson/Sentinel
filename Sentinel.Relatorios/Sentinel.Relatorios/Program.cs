using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Http.Resilience;
using RabbitMQ.Client;
using Sentinel.Relatorios.Assincrono;
using Sentinel.Relatorios.Infra;
using Sentinel.Relatorios.Saude;
using Sentinel.Relatorios.Sincrono;
using Sentinel.Relatorios.Observabilidade;

var builder = WebApplication.CreateBuilder(args);

builder.AddObservabilidade();

builder.Services
    .AddHttpClient<MonitoramentoClient>(c =>
        c.BaseAddress = new Uri(builder.Configuration["Servicos:Monitoramento"] ?? "http://localhost:5000"))
    .AddStandardResilienceHandler(ConfigurarResiliencia);

builder.Services
    .AddHttpClient<AnaliseClient>(c =>
        c.BaseAddress = new Uri(builder.Configuration["Servicos:Analise"] ?? "http://localhost:5002"))
    .AddStandardResilienceHandler(ConfigurarResiliencia);

builder.Services.AddDbContext<RelatoriosDbContext>(o =>
    o.UseNpgsql(builder.Configuration.GetConnectionString("RelatoriosDb")
        ?? throw new InvalidOperationException("ConnectionStrings:RelatoriosDb não configurada.")));

builder.Services.AddSingleton<IConnection>(sp => RabbitMQConexao.Criar(
    builder.Configuration,
    sp.GetRequiredService<ILoggerFactory>().CreateLogger("RabbitMQ"),
    nomeCliente: "sentinel-relatorios",
    consumidorAssincrono: true));
builder.Services.AddHostedService<ConsumidorEventos>();

builder.Services.AddHttpClient(ServicoHttpHealthCheck.NomeCliente, c => c.Timeout = TimeSpan.FromSeconds(2));

builder.Services.AddHealthChecks()
    .AddDbContextCheck<RelatoriosDbContext>("postgres-relatorios", tags: [SaudeEndpoints.TagReady])
    .AddCheck<RabbitMQHealthCheck>("rabbitmq", failureStatus: HealthStatus.Degraded, tags: [SaudeEndpoints.TagReady])
    .AddTypeActivatedCheck<ServicoHttpHealthCheck>("monitoramento-sensores", HealthStatus.Degraded, ["dependencias"],
        builder.Configuration["Servicos:Monitoramento"] ?? "http://localhost:5000")
    .AddTypeActivatedCheck<ServicoHttpHealthCheck>("analise-preditiva", HealthStatus.Degraded, ["dependencias"],
        builder.Configuration["Servicos:Analise"] ?? "http://localhost:5002");

builder.Services.AddRateLimiter(o =>
{
    o.RejectionStatusCode = StatusCodes.Status503ServiceUnavailable;
    o.AddConcurrencyLimiter(RelatorioSincronoEndpoints.PoliticaBulkhead, c =>
    {
        c.PermitLimit = builder.Configuration.GetValue("Bulkhead:Sincrono:Simultaneas", 5);
        c.QueueLimit = builder.Configuration.GetValue("Bulkhead:Sincrono:Fila", 5);
        c.QueueProcessingOrder = QueueProcessingOrder.OldestFirst;
    });
});

builder.Services.AddOpenApi();

var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    scope.ServiceProvider.GetRequiredService<RelatoriosDbContext>().Database.EnsureCreated();
}

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.UseSwaggerUI(o => o.SwaggerEndpoint("/openapi/v1.json", "Sentinel.Relatorios"));
}

app.UseRateLimiter();

app.MapEndpointsDeSaude();
app.MapHealthChecks("/health/dependencias", new HealthCheckOptions
{
    Predicate = check => check.Tags.Contains("dependencias"),
    ResponseWriter = SaudeEndpoints.EscreverJsonAsync
});

app.MapRelatoriosSincronos();
app.MapRelatoriosAssincronos();

app.Run();

static void ConfigurarResiliencia(HttpStandardResilienceOptions o)
{
    o.AttemptTimeout.Timeout = TimeSpan.FromSeconds(2);
    o.TotalRequestTimeout.Timeout = TimeSpan.FromSeconds(6);

    o.Retry.MaxRetryAttempts = 2;
    o.Retry.Delay = TimeSpan.FromMilliseconds(300);

    o.CircuitBreaker.SamplingDuration = TimeSpan.FromSeconds(10);
    o.CircuitBreaker.MinimumThroughput = 4;
    o.CircuitBreaker.FailureRatio = 0.5;
    o.CircuitBreaker.BreakDuration = TimeSpan.FromSeconds(15);
}
