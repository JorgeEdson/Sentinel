using Sentinel.Gateway;

var builder = WebApplication.CreateBuilder(args);

builder.AddObservabilidade();

builder.Services.AddAutenticacaoJwt(builder.Configuration);
builder.Services.AddLimitesDeRequisicao(builder.Configuration);
builder.Services.AddHealthChecks();

builder.Services.AddReverseProxy()
    .LoadFromConfig(builder.Configuration.GetSection("ReverseProxy"))
    .AddTransformacoesDoGateway();

var app = builder.Build();

app.UseMiddleware<CorrelationIdMiddleware>();
app.UseAuthentication();
app.UseAuthorization();
app.UseRateLimiter();

app.MapGet("/", () => Results.Ok(new
{
    Servico = "Sentinel.Gateway",
    Rotas = new[]
    {
        "POST /auth/token                   (demo: emite um token)",
        "POST /api/leituras                 -> Monitoramento  (perfil: dispositivo)",
        "GET  /api/leituras                 -> Monitoramento  (perfil: operador)",
        "GET  /api/analises                 -> Análise        (perfil: operador)",
        "GET  /api/relatorios/{**caminho}   -> Relatórios     (perfil: operador)",
        "GET  /health/live | /health/ready  (saúde do gateway)",
        "GET  /health/destinos              (saúde dos serviços, na visão do gateway)"
    }
})).AllowAnonymous();

app.MapEndpointsDeSaude();
app.MapTokenDeDemonstracao();

app.MapReverseProxy();

app.Run();
