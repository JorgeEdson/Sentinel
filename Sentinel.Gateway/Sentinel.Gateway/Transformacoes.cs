using Yarp.ReverseProxy.Transforms;

namespace Sentinel.Gateway
{
    public static class Transformacoes
    {
        public const string HeaderCorrelationId = "X-Correlation-Id";

        public static IReverseProxyBuilder AddTransformacoesDoGateway(this IReverseProxyBuilder builder) =>
            builder.AddTransforms(contexto =>
            {
                contexto.AddRequestTransform(transformacao =>
                {
                    var http = transformacao.HttpContext;
                    var headers = transformacao.ProxyRequest.Headers;

                    headers.Remove(HeaderCorrelationId);
                    headers.TryAddWithoutValidation(HeaderCorrelationId, CorrelationIdMiddleware.Obter(http));

                    headers.Remove("X-Usuario");
                    headers.Remove("X-Perfil");
                    if (http.User.Identity?.IsAuthenticated == true)
                    {
                        headers.TryAddWithoutValidation("X-Usuario", http.User.Identity.Name);
                        headers.TryAddWithoutValidation("X-Perfil", http.User.FindFirst("role")?.Value);
                    }

                    headers.Authorization = null;

                    return ValueTask.CompletedTask;
                });
            });
    }

    public class CorrelationIdMiddleware(RequestDelegate next, ILogger<CorrelationIdMiddleware> logger)
    {
        private const string Chave = "CorrelationId";

        public async Task InvokeAsync(HttpContext http)
        {
            var correlationId = http.Request.Headers.TryGetValue(Transformacoes.HeaderCorrelationId, out var valor)
                                && !string.IsNullOrWhiteSpace(valor)
                ? valor.ToString()
                : Guid.NewGuid().ToString("N");

            http.Items[Chave] = correlationId;
            http.Response.Headers[Transformacoes.HeaderCorrelationId] = correlationId;

            System.Diagnostics.Activity.Current?.SetTag("sentinel.correlation_id", correlationId);

            using (logger.BeginScope(new Dictionary<string, object> { [Chave] = correlationId }))
            {
                await next(http);

                logger.LogInformation("{Metodo} {Caminho} -> {Status} [{CorrelationId}]",
                    http.Request.Method, http.Request.Path, http.Response.StatusCode, correlationId);
            }
        }

        public static string Obter(HttpContext http) =>
            http.Items.TryGetValue(Chave, out var id) && id is string texto ? texto : Guid.NewGuid().ToString("N");
    }
}
