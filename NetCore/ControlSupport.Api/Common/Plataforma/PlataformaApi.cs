using System.Net;
using System.Threading.RateLimiting;
using Asp.Versioning;
using ControlSupport.Api.Common.Auditoria;
using ControlSupport.Api.Common.Configuracion;
using ControlSupport.Api.Common.Endpoints;
using ControlSupport.Api.Common.Errores;
using ControlSupport.Api.Common.Idempotencia;
using ControlSupport.Api.Common.Seguridad;
using ControlSupport.Api.Common.Tiempo;
using ControlSupport.Api.Common.Validacion;
using ControlSupport.Api.Features.Auditoria;
using ControlSupport.Api.Features.Autenticacion;
using ControlSupport.Api.Features.Perfil;
using ControlSupport.Api.Features.Salud.ObtenerSalud;
using ControlSupport.Api.Infrastructure.Persistencia;
using Microsoft.AspNetCore.Cors.Infrastructure;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using Scalar.AspNetCore;
using Serilog;
using Serilog.Formatting.Compact;

namespace ControlSupport.Api.Common.Plataforma;

/// <summary>
/// Piezas transversales de la API (spec plataforma-api): servicios, orden del pipeline y mapeo de endpoints.
/// </summary>
internal static class PlataformaApi
{
    private const string PrefijoVersionado = "/api/v{version:apiVersion}";

    public static void ConfigurarLogs(WebApplicationBuilder builder) =>
        builder.Services.AddSerilog((servicios, configuracion) =>
        {
            configuracion
                .ReadFrom.Configuration(builder.Configuration)
                .ReadFrom.Services(servicios)
                .Enrich.FromLogContext();
            if (builder.Environment.IsDevelopment())
            {
                configuracion.WriteTo.Console(formatProvider: System.Globalization.CultureInfo.InvariantCulture);
            }
            else
            {
                configuracion.WriteTo.Console(new RenderedCompactJsonFormatter());
            }
        });

    public static IServiceCollection AddPersistencia(this IServiceCollection services)
    {
        // Fábrica con vida "scoped": el middleware de idempotencia crea su propio contexto, separado del
        // que usan los endpoints. La conexión se resuelve recién al crear el contexto (opciones validadas).
        // Cada contexto recibe el interceptor de auditoría y aislamiento por empresa (design D4, D5).
        services.AddSingleton<InterceptorAuditoria>();
        services.AddDbContextFactory<ControlSupportDbContext>(
            (servicios, opciones) =>
            {
                ControlSupportDbContextFactory.ConfigurarNpgsql(
                    opciones, servicios.GetRequiredService<IOptions<OpcionesBaseDatos>>().Value.Default);
                opciones.AddInterceptors(servicios.GetRequiredService<InterceptorAuditoria>());
            },
            ServiceLifetime.Scoped);

        // Los endpoints reciben el contexto por inyección (uno por petición), creado por la misma fábrica.
        services.TryAddScoped(servicios => servicios.GetRequiredService<IDbContextFactory<ControlSupportDbContext>>().CreateDbContext());

        services.AddHealthChecks().AddDbContextCheck<ControlSupportDbContext>(ObtenerSaludEndpoint.NombreCheckBaseDatos);
        return services;
    }

    public static IServiceCollection AddPlataformaApi(this IServiceCollection services, IHostEnvironment entorno)
    {
        services.AddSingleton<IClock, RelojSistema>();

        // Errores (design D2). ThrowOnBadRequest: los errores de binding (JSON mal formado) llegan al manejador.
        services.AddProblemasConCodigo();
        services.AddExceptionHandler<ManejadorExcepciones>();
        services.Configure<RouteHandlerOptions>(opciones => opciones.ThrowOnBadRequest = true);

        services.AddValidacion();
        services.AddAutenticacionJwt();
        services.AddAutenticacion();

        // Versionado y OpenAPI (design D3, D4).
        services
            .AddApiVersioning(opciones =>
            {
                opciones.DefaultApiVersion = new ApiVersion(1);
                opciones.ApiVersionReader = new UrlSegmentApiVersionReader();
                opciones.ReportApiVersions = true;
                opciones.UnsupportedApiVersionStatusCode = StatusCodes.Status400BadRequest;
            })
            .AddApiExplorer(opciones =>
            {
                opciones.GroupNameFormat = "'v'VVV";
                opciones.SubstituteApiVersionInUrl = true;
            })
            .AddOpenApi();

        // CORS por lista blanca (design D9).
        services.AddCors();
        services.AddOptions<CorsOptions>().Configure<IOptions<OpcionesCors>>((cors, opciones) =>
            cors.AddDefaultPolicy(politica => politica
                .WithOrigins(opciones.Value.OrigenesPermitidos)
                .AllowCredentials()
                .WithMethods(HttpMethods.Get, HttpMethods.Post, HttpMethods.Put, HttpMethods.Patch, HttpMethods.Delete)
                .WithHeaders("Authorization", "Content-Type", "Accept-Language", IdempotenciaExtensiones.HeaderClave)
                .WithExposedHeaders("Retry-After", IdempotenciaExtensiones.HeaderRepetida)));

        // Reverse proxy de confianza: solo él puede informar la IP y el esquema originales (design D9).
        services.AddOptions<ForwardedHeadersOptions>().Configure<IOptions<OpcionesProxyConfiable>>((reenvio, opciones) =>
        {
            reenvio.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
            reenvio.KnownIPNetworks.Clear();
            reenvio.KnownProxies.Clear();
            foreach (var red in opciones.Value.Redes)
            {
                reenvio.KnownIPNetworks.Add(System.Net.IPNetwork.Parse(red));
            }

            foreach (var proxy in opciones.Value.Proxies)
            {
                reenvio.KnownProxies.Add(IPAddress.Parse(proxy));
            }
        });

        services.AddRateLimiter(opciones =>
        {
            // Límite general por usuario autenticado o, sin sesión, por IP (design D11). Los endpoints públicos
            // de autenticación quedan fuera: tienen su propia ventana por IP, más estricta.
            opciones.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(contexto =>
            {
                var politica = contexto.GetEndpoint()?.Metadata.GetMetadata<EnableRateLimitingAttribute>()?.PolicyName;
                if (politica == PoliticaLimiteAutenticacion)
                {
                    return RateLimitPartition.GetNoLimiter("autenticacion");
                }

                var limite = contexto.RequestServices.GetRequiredService<IOptions<OpcionesRateLimiting>>().Value.General;
                var usuarioId = contexto.User.FindFirst(ClaimsSesion.UsuarioId)?.Value;
                var consumidor = usuarioId is not null ? $"usuario:{usuarioId}" : $"ip:{IpCliente(contexto)}";
                return VentanaFija(consumidor, limite);
            });
            opciones.AddPolicy(PoliticaLimiteAutenticacion, contexto =>
            {
                var limite = contexto.RequestServices.GetRequiredService<IOptions<OpcionesRateLimiting>>().Value.Autenticacion;
                return VentanaFija($"ip:{IpCliente(contexto)}", limite);
            });
            opciones.OnRejected = async (rechazo, _) =>
            {
                var ventana = rechazo.HttpContext.RequestServices.GetRequiredService<IOptions<OpcionesRateLimiting>>().Value.General.VentanaSegundos;
                var segundos = rechazo.Lease.TryGetMetadata(MetadataName.RetryAfter, out var reintentar)
                    ? (int)Math.Ceiling(reintentar.TotalSeconds)
                    : ventana;
                rechazo.HttpContext.Response.Headers.RetryAfter = segundos.ToString(System.Globalization.CultureInfo.InvariantCulture);
                await Problemas.EscribirAsync(rechazo.HttpContext, StatusCodes.Status429TooManyRequests,
                    CodigosError.LimitePeticionesExcedido, "Se superó el límite de peticiones. Intente más tarde.");
            };
        });

        if (!entorno.IsDevelopment())
        {
            services.AddHsts(_ => { });
        }

        return services;
    }

    /// <summary>Ventana fija por IP de los endpoints públicos de /auth (login, refresh, recuperación).</summary>
    public const string PoliticaLimiteAutenticacion = "autenticacion";

    private static string IpCliente(HttpContext contexto) => contexto.Connection.RemoteIpAddress?.ToString() ?? "desconocido";

    private static RateLimitPartition<string> VentanaFija(string consumidor, OpcionesLimiteGeneral limite) =>
        RateLimitPartition.GetFixedWindowLimiter(consumidor, _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = limite.LimitePeticiones,
            Window = TimeSpan.FromSeconds(limite.VentanaSegundos),
            QueueLimit = 0,
        });

    /// <summary>Orden del pipeline: el de cada middleware importa (comentado línea a línea).</summary>
    public static WebApplication UsePlataformaApi(this WebApplication app)
    {
        app.UseForwardedHeaders();        // primero: IP y esquema reales para todo lo que sigue
        app.UseExceptionHandler();        // cualquier excepción → ProblemDetails
        if (!app.Environment.IsDevelopment())
        {
            app.UseHsts();                // solo HTTPS (informado por el proxy) fuera de Development
        }

        app.UsePaginasDeEstadoConProblemas(); // 404/405 sin cuerpo → ProblemDetails (y versión inexistente → 400)
        app.UseSerilogRequestLogging();
        app.UseRouting();
        app.UseCors();
        app.UseAuthentication();          // antes del limitador: particiona por usuario autenticado
        app.UseRateLimiter();             // después del routing: respeta DisableRateLimiting del endpoint
        app.UseAuthorization();           // antes de la idempotencia: una petición rechazada no reserva su clave
        app.UseMiddleware<MiddlewareIdempotencia>();
        return app;
    }

    public static WebApplication MapearEndpoints(this WebApplication app)
    {
        var v1 = app.NewVersionedApi("ControlSupport").MapGroup(PrefijoVersionado).HasApiVersion(1).ProtegerPorDefecto();

        ObtenerSaludEndpoint.Mapear(v1);
        AutenticacionEndpoints.Mapear(v1);
        PerfilEndpoints.Mapear(v1);
        AuditoriaEndpoints.Mapear(v1);

        foreach (var adicionales in app.Services.GetServices<IEndpointsAdicionales>())
        {
            adicionales.Mapear(v1);
        }

        app.MapOpenApi().WithDocumentPerVersion().AllowAnonymous();
        if (app.Services.GetRequiredService<IOptions<OpcionesDocumentacion>>().Value.HabilitarInterfaz)
        {
            app.MapScalarApiReference().AllowAnonymous();
        }

        return app;
    }
}
