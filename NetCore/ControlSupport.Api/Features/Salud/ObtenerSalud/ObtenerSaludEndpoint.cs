using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace ControlSupport.Api.Features.Salud.ObtenerSalud;

/// <summary>GET /api/v1/health: estado de la API y de la base de datos (sin autenticación).</summary>
public static class ObtenerSaludEndpoint
{
    public const string NombreCheckBaseDatos = "baseDatos";

    public static void Mapear(RouteGroupBuilder v1) =>
        v1.MapGet("/health", ManejarAsync)
            .WithName("ObtenerSalud")
            .WithTags("Salud")
            .WithSummary("Estado de la API y de sus dependencias.")
            .AllowAnonymous()
            .DisableRateLimiting()
            .Produces<ObtenerSaludResponse>(StatusCodes.Status200OK)
            .Produces<ObtenerSaludResponse>(StatusCodes.Status503ServiceUnavailable);

    private static async Task<IResult> ManejarAsync(HealthCheckService servicioSalud, CancellationToken cancellationToken)
    {
        var reporte = await servicioSalud.CheckHealthAsync(cancellationToken);
        var baseDatos = reporte.Entries.TryGetValue(NombreCheckBaseDatos, out var entrada) ? entrada.Status : HealthStatus.Unhealthy;
        var respuesta = new ObtenerSaludResponse(reporte.Status.ToString(), new DependenciasSalud(baseDatos.ToString()));

        return reporte.Status == HealthStatus.Healthy
            ? TypedResults.Ok(respuesta)
            : TypedResults.Json(respuesta, statusCode: StatusCodes.Status503ServiceUnavailable);
    }
}

public sealed record ObtenerSaludResponse(string Estado, DependenciasSalud Dependencias);

public sealed record DependenciasSalud(string BaseDatos);
