using System.Diagnostics;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using RabbitMQ.Client;
using Sentinel.Monitoramento.Sensores.Dados;
using Sentinel.Monitoramento.Sensores.Modelos;
using Sentinel.Monitoramento.Sensores.Saude;
using Sentinel.Monitoramento.Sensores.Services;
using Sentinel.Monitoramento.Sensores.Observabilidade;

var builder = WebApplication.CreateBuilder(args);

builder.AddObservabilidade();

builder.Services.ConfigureHttpJsonOptions(o => o.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));

builder.Services.AddDbContext<SensoresDbContext>(o =>
    o.UseNpgsql(builder.Configuration.GetConnectionString("SensoresDb")
        ?? throw new InvalidOperationException("ConnectionStrings:SensoresDb não configurada.")));

builder.Services.AddSingleton<IConnection>(sp => RabbitMQConexao.Criar(
    builder.Configuration,
    sp.GetRequiredService<ILoggerFactory>().CreateLogger("RabbitMQ"),
    nomeCliente: "sentinel-monitoramento-sensores"));
builder.Services.AddSingleton<RabbitMQService>();

builder.Services.AddHostedService<PublicadorOutbox>();

builder.Services.AddHealthChecks()
    .AddDbContextCheck<SensoresDbContext>("postgres-sensores", tags: [SaudeEndpoints.TagReady])
    .AddCheck<RabbitMQHealthCheck>("rabbitmq", failureStatus: HealthStatus.Degraded, tags: [SaudeEndpoints.TagReady]);

builder.Services.AddOpenApi();

var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    scope.ServiceProvider.GetRequiredService<SensoresDbContext>().Database.EnsureCreated();
}

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.UseSwaggerUI(o => o.SwaggerEndpoint("/openapi/v1.json", "Sentinel.Monitoramento.Sensores"));
}

app.MapEndpointsDeSaude();

app.MapPost("/registrar-dadosSensor", async (DadosSensor dadosSensor, SensoresDbContext db, IConfiguration configuration, CancellationToken ct) =>
{
    dadosSensor.Id = Guid.CreateVersion7();
    dadosSensor.Horario = NormalizarParaUtc(dadosSensor.Horario);

    db.DadosSensores.Add(dadosSensor);
    db.Outbox.Add(new MensagemOutbox
    {
        Id = dadosSensor.Id,
        Tipo = "DadosSensorRegistrado",
        Exchange = configuration["RabbitMQ:Exchange"] ?? "dados-sensor-exchange",
        RoutingKey = configuration["RabbitMQ:RoutingKey"] ?? "dados-sensor-key",
        Conteudo = JsonSerializer.Serialize(dadosSensor, ContratoJson),
        TraceParent = Activity.Current?.Id,
        CriadaEm = DateTime.UtcNow
    });
    await db.SaveChangesAsync(ct);

    LeiturasRegistradas.Add(1, new KeyValuePair<string, object?>("tipo_sensor", dadosSensor.TipoSensor.ToString()));

    return Results.Accepted($"/leituras?idMaquina={Uri.EscapeDataString(dadosSensor.IdMaquina)}",
        new { dadosSensor.Id, Mensagem = "Leitura registrada. O evento será publicado pelo outbox." });
})
.WithName("RegistrarDadosSensor");

app.MapGet("/leituras", async (string? idMaquina, int? limite, SensoresDbContext db, CancellationToken ct) =>
    await db.DadosSensores.AsNoTracking()
        .Where(d => idMaquina == null || d.IdMaquina == idMaquina)
        .OrderByDescending(d => d.Horario)
        .Take(Math.Clamp(limite ?? 50, 1, 500))
        .ToListAsync(ct))
.WithName("ListarLeituras");

app.Run();

static DateTime NormalizarParaUtc(DateTime horario)
{
    var utc = horario == default
        ? DateTime.UtcNow
        : horario.Kind switch
        {
            DateTimeKind.Utc => horario,
            DateTimeKind.Local => horario.ToUniversalTime(),
            _ => DateTime.SpecifyKind(horario, DateTimeKind.Utc)
        };
    return new DateTime(utc.Ticks - utc.Ticks % TimeSpan.TicksPerMicrosecond, DateTimeKind.Utc);
}

public partial class Program
{
    private static readonly JsonSerializerOptions ContratoJson = new() { Converters = { new JsonStringEnumConverter() } };

    private static readonly System.Diagnostics.Metrics.Counter<long> LeiturasRegistradas =
        Telemetria.Medidor.CreateCounter<long>("sentinel.leituras.registradas", description: "Leituras de sensores recebidas pela API");
}
