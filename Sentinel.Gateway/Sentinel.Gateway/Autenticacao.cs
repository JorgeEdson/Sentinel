using System.Security.Claims;
using System.Text;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace Sentinel.Gateway
{
    public static class Autenticacao
    {
        public const string PoliticaDispositivo = "dispositivo";
        public const string PoliticaOperador = "operador";

        public static IServiceCollection AddAutenticacaoJwt(this IServiceCollection services, IConfiguration configuration)
        {
            var jwt = configuration.GetSection("Jwt");

            services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
                .AddJwtBearer(o =>
                {
                    o.RequireHttpsMetadata = false;
                    o.MapInboundClaims = false;
                    o.TokenValidationParameters = new TokenValidationParameters
                    {
                        ValidIssuer = jwt["Emissor"],
                        ValidAudience = jwt["Audiencia"],
                        IssuerSigningKey = ChaveDeAssinatura(configuration),
                        NameClaimType = "name",
                        RoleClaimType = "role",
                        ClockSkew = TimeSpan.FromSeconds(30)
                    };
                });

            services.AddAuthorizationBuilder()
                .AddPolicy(PoliticaDispositivo, p => p.RequireRole("dispositivo"))
                .AddPolicy(PoliticaOperador, p => p.RequireRole("operador"));

            return services;
        }

        public static IEndpointRouteBuilder MapTokenDeDemonstracao(this IEndpointRouteBuilder app)
        {
            app.MapPost("/auth/token", (SolicitacaoToken solicitacao, IConfiguration configuration) =>
            {
                if (solicitacao.Perfil is not ("operador" or "dispositivo"))
                    return Results.BadRequest(new { Erro = "Perfil deve ser 'operador' ou 'dispositivo'." });

                var jwt = configuration.GetSection("Jwt");
                var expiraEm = DateTime.UtcNow.AddHours(1);

                var token = new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
                {
                    Issuer = jwt["Emissor"],
                    Audience = jwt["Audiencia"],
                    Expires = expiraEm,
                    Subject = new ClaimsIdentity(new[]
                    {
                        new Claim(JwtRegisteredClaimNames.Sub, solicitacao.Usuario),
                        new Claim("name", solicitacao.Usuario),
                        new Claim("role", solicitacao.Perfil)
                    }),
                    SigningCredentials = new SigningCredentials(ChaveDeAssinatura(configuration), SecurityAlgorithms.HmacSha256)
                });

                return Results.Ok(new { Token = token, ExpiraEm = expiraEm, solicitacao.Perfil });
            })
            .AllowAnonymous();

            return app;
        }

        private static SymmetricSecurityKey ChaveDeAssinatura(IConfiguration configuration) =>
            new(Encoding.UTF8.GetBytes(configuration["Jwt:Chave"]
                ?? throw new InvalidOperationException("Jwt:Chave não configurada.")));
    }

    public record SolicitacaoToken(string Usuario, string Perfil);
}
