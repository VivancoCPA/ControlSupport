using ControlSupport.Api.Common.Configuracion;
using ControlSupport.Api.Infrastructure.Persistencia.Identidad;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi;

namespace ControlSupport.Api.Common.Seguridad;

/// <summary>JWT Bearer, autorización (todo protegido por defecto) y esquema Bearer en OpenAPI (design D3).</summary>
internal static class ConfiguracionAutenticacion
{
    public const string PoliticaSoloAdminSistema = "SoloAdminSistema";
    private const string EsquemaOpenApi = "Bearer";

    public static IServiceCollection AddAutenticacionJwt(this IServiceCollection services)
    {
        services.AddHttpContextAccessor();
        services.AddScoped<UsuarioActual>();
        services.AddSingleton<EmisorAccessToken>();
        services.AddSingleton<IEventosSeguridad, EventosSeguridadEnLog>();

        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer();
        services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
            .Configure<IOptions<OpcionesJwt>>((bearer, opciones) =>
            {
                var jwt = opciones.Value;
                bearer.MapInboundClaims = false;
                bearer.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidIssuer = jwt.Emisor,
                    ValidAudience = jwt.Audiencia,
                    IssuerSigningKey = EmisorAccessToken.CrearClave(jwt.ClaveFirma),
                    ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
                    ValidateIssuerSigningKey = true,
                    ClockSkew = TimeSpan.Zero,
                    NameClaimType = ClaimsSesion.UsuarioId,
                    RoleClaimType = ClaimsSesion.Roles,
                };
            });

        // El grupo /api/v1 exige un usuario autenticado (ProtegerPorDefecto); los públicos llevan AllowAnonymous.
        services.AddAuthorizationBuilder()
            .AddPolicy(PoliticaSoloAdminSistema, politica => politica.RequireRole(Roles.AdminSistema));

        services.ConfigureAll<OpenApiOptions>(opciones =>
        {
            opciones.AddDocumentTransformer((documento, _, _) =>
            {
                documento.Components ??= new OpenApiComponents();
                documento.Components.SecuritySchemes ??= new Dictionary<string, IOpenApiSecurityScheme>();
                documento.Components.SecuritySchemes[EsquemaOpenApi] = new OpenApiSecurityScheme
                {
                    Type = SecuritySchemeType.Http,
                    Scheme = "bearer",
                    BearerFormat = "JWT",
                    Description = "Access token obtenido con POST /api/v1/auth/login.",
                };
                return Task.CompletedTask;
            });
            opciones.AddOperationTransformer((operacion, contexto, _) =>
            {
                var esAnonimo = contexto.Description.ActionDescriptor.EndpointMetadata.OfType<IAllowAnonymous>().Any();
                if (!esAnonimo)
                {
                    operacion.Security ??= [];
                    operacion.Security.Add(new OpenApiSecurityRequirement
                    {
                        [new OpenApiSecuritySchemeReference(EsquemaOpenApi, contexto.Document)] = [],
                    });
                }

                return Task.CompletedTask;
            });
        });
        return services;
    }

    /// <summary>
    /// Todo endpoint del grupo exige autenticación salvo los marcados con AllowAnonymous. Se aplica al grupo y no
    /// como FallbackPolicy para que una ruta inexistente siga respondiendo 404 y no 401.
    /// </summary>
    public static RouteGroupBuilder ProtegerPorDefecto(this RouteGroupBuilder grupo) => grupo.RequireAuthorization();
}
