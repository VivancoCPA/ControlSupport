using ControlSupport.Api.Common.Configuracion;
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
    private const string EsquemaOpenApi = "Bearer";

    public static IServiceCollection AddAutenticacionJwt(this IServiceCollection services)
    {
        services.AddHttpContextAccessor();
        services.AddScoped<UsuarioActual>();
        services.AddScoped<ContextoEmpresa>();
        services.AddSingleton<EmisorAccessToken>();
        services.AddScoped<IEventosSeguridad, EventosSeguridadEnAuditoria>();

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
        // Una política por permiso, con el mismo nombre (design D1). El token solo trae los roles de la empresa del
        // contexto activo, así que un rol de otra empresa nunca cuenta.
        var autorizacion = services.AddAuthorizationBuilder();
        foreach (var (permiso, roles) in MatrizPermisos.RolesPorPermiso)
        {
            autorizacion.AddPolicy(permiso, politica => politica.RequireRole(roles));
        }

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

    /// <summary>Exige un permiso de la matriz (design D1). Sin él, 403 ACCESO_DENEGADO sin ejecutar el endpoint.</summary>
    public static TBuilder RequierePermiso<TBuilder>(this TBuilder endpoint, string permiso)
        where TBuilder : IEndpointConventionBuilder =>
        endpoint.RequireAuthorization(permiso);
}
