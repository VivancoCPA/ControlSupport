using System.Net;
using System.Threading.RateLimiting;
using Asp.Versioning;
using ControlSupport.Api.Common.Configuracion;
using ControlSupport.Api.Common.Endpoints;
using ControlSupport.Api.Common.Errores;
using ControlSupport.Api.Common.Idempotencia;
using ControlSupport.Api.Common.Tiempo;
using ControlSupport.Api.Common.Validacion;
using ControlSupport.Api.Features.Salud.ObtenerSalud;
using ControlSupport.Api.Infrastructure.Persistencia;
using Microsoft.AspNetCore.Cors.Infrastructure;
using Microsoft.AspNetCore.HttpOverrides;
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
        services.AddDbContextFactory<ControlSupportDbContext>(
            (servicios, opciones) => ControlSupportDbContextFactory.ConfigurarNpgsql(
                opciones, servicios.GetRequiredService<IOptions<OpcionesBaseDatos>>().Value.Default),
            ServiceLifetime.Scoped);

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
            opciones.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(contexto =>
            {
                var limite = contexto.RequestServices.GetRequiredService<IOptions<OpcionesRateLimiting>>().Value.General;
                // TODO(F0-3): particionar por usuario autenticado; mientras tanto, por IP.
                var consumidor = contexto.Connection.RemoteIpAddress?.ToString() ?? "desconocido";
                return RateLimitPartition.GetFixedWindowLimiter(consumidor, _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = limite.LimitePeticiones,
                    Window = TimeSpan.FromSeconds(limite.VentanaSegundos),
                    QueueLimit = 0,
                });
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
        app.UseRateLimiter();             // después del routing: respeta DisableRateLimiting del endpoint
        app.UseMiddleware<MiddlewareIdempotencia>();
        return app;
    }

    public static WebApplication MapearEndpoints(this WebApplication app)
    {
        var v1 = app.NewVersionedApi("ControlSupport").MapGroup(PrefijoVersionado).HasApiVersion(1);

        ObtenerSaludEndpoint.Mapear(v1);

        foreach (var adicionales in app.Services.GetServices<IEndpointsAdicionales>())
        {
            adicionales.Mapear(v1);
        }

        app.MapOpenApi().WithDocumentPerVersion();
        if (app.Services.GetRequiredService<IOptions<OpcionesDocumentacion>>().Value.HabilitarInterfaz)
        {
            app.MapScalarApiReference();
        }

        return app;
    }
}
