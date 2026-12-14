using Asp.Versioning;
using Microsoft.AspNetCore.Mvc;

namespace ControlSupport.Api.Common.Errores;

internal static class PaginasDeEstado
{
    private const string PrefijoApi = "/api/v";

    /// <summary>
    /// Respuestas de error sin cuerpo (404, 405...) → ProblemDetails. Con versionado por URL, una versión
    /// inexistente no encuentra ruta y llega como 404: aquí se informa como 400 VERSION_API_NO_SOPORTADA (design D3).
    /// </summary>
    public static WebApplication UsePaginasDeEstadoConProblemas(this WebApplication app)
    {
        // Se calcula en la primera petición, cuando ya están mapeados todos los endpoints.
        var versionesPublicadas = new Lazy<HashSet<ApiVersion>>(() =>
            app.DescribeApiVersions().Select(descripcion => descripcion.ApiVersion).ToHashSet());

        app.UseStatusCodePages(async contextoEstado =>
        {
            var contexto = contextoEstado.HttpContext;
            if (contexto.Response.StatusCode == StatusCodes.Status404NotFound
                && PideVersionNoPublicada(contexto.Request.Path, versionesPublicadas.Value))
            {
                await Problemas.EscribirAsync(contexto, StatusCodes.Status400BadRequest,
                    CodigosError.VersionApiNoSoportada, "La versión de la API solicitada no existe.");
                return;
            }

            await contexto.RequestServices.GetRequiredService<IProblemDetailsService>().WriteAsync(new ProblemDetailsContext
            {
                HttpContext = contexto,
                ProblemDetails = new ProblemDetails { Status = contexto.Response.StatusCode },
            });
        });
        return app;
    }

    private static bool PideVersionNoPublicada(PathString rutaPedida, HashSet<ApiVersion> versionesPublicadas)
    {
        var ruta = rutaPedida.Value ?? "";
        if (!ruta.StartsWith(PrefijoApi, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        var segmento = ruta[PrefijoApi.Length..].Split('/', 2)[0];
        if (!ApiVersionParser.Default.TryParse(segmento, out var versionPedida))
        {
            return false;
        }

        return !versionesPublicadas.Contains(versionPedida);
    }
}
