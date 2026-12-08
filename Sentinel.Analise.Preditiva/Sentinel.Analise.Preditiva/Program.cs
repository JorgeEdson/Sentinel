using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;
using RabbitMQ.Client;
using Sentinel.Analise.Preditiva.Dados;
using Sentinel.Analise.Preditiva.Modelos;
using Sentinel.Analise.Preditiva.Saude;
using Sentinel.Analise.Preditiva.Services;
using Sentinel.Analise.Preditiva.Observabilidade;

var builder = WebApplication.CreateBuilder(args);

builder.AddObservabilidade();

builder.Services.ConfigureHttpJsonOptions(o => o.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));

builder.Services.AddDbContext<AnaliseDbContext>(o =>
    o.UseNpgsql(builder.Configuration.GetConnectionString("AnaliseDb")
        ?? throw new InvalidOperationException("ConnectionStrings:AnaliseDb não configurada.")));

builder.Services.AddSingleton<IConnection>(sp => RabbitMQConexao.Criar(
    builder.Configuration,
    sp.GetRequiredService<ILoggerFactory>().CreateLogger("RabbitMQ"),
    nomeCliente: "sentinel-analise-preditiva",
    consumidorAssincrono: true));
builder.Services.AddHostedService<ConsumidorDadosSensor>();

builder.Services.AddHealthChecks()
    .AddDbContextCheck<AnaliseDbContext>("postgres-analise", tags: [SaudeEndpoints.TagReady])
    .AddCheck<RabbitMQHealthCheck>("rabbitmq", tags: [SaudeEndpoints.TagReady]);

builder.Services.AddOpenApi();

var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    scope.ServiceProvider.GetRequiredService<AnaliseDbContext>().Database.EnsureCreated();
}

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.UseSwaggerUI(o => o.SwaggerEndpoint("/openapi/v1.json", "Sentinel.Analise.Preditiva"));
}

app.MapEndpointsDeSaude();

app.MapGet("/analises", async (string? idMaquina, Classificacao? classificacao, int? limite, AnaliseDbContext db, CancellationToken ct) =>
    await db.Analises.AsNoTracking()
        .Where(a => idMaquina == null || a.IdMaquina == idMaquina)
        .Where(a => classificacao == null || a.Classificacao == classificacao)
        .OrderByDescending(a => a.Horario)
        .Take(Math.Clamp(limite ?? 50, 1, 500))
        .ToListAsync(ct))
.WithName("ListarAnalises");

app.Run();
