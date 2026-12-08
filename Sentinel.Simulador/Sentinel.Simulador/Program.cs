using Sentinel.Simulador.Observabilidade;
using Sentinel.Simulador.Servicos;

var builder = WebApplication.CreateBuilder(args);

builder.AddObservabilidade();
builder.Services.AddRazorPages();

builder.Services.AddHttpClient(GatewayClient.NomeCliente, c =>
{
    c.BaseAddress = new Uri(builder.Configuration["Gateway:Url"] ?? "http://localhost:8000");
    c.Timeout = TimeSpan.FromSeconds(15);
});
builder.Services.AddSingleton<GatewayClient>();

builder.Services.AddSingleton<EstadoSimulacao>();
builder.Services.AddSingleton<ServicoSimulacao>();
builder.Services.AddHostedService<SimulacaoWorker>();
builder.Services.AddHostedService<MonitorBackend>();

builder.Services.AddHealthChecks();

var app = builder.Build();

app.UseStaticFiles();
app.UseRouting();

app.MapHealthChecks("/health/live");
app.MapRazorPages();

app.Run();
