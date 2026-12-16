using System.Diagnostics;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;

namespace ControlSupport.Api.Common.Errores;

internal static class Problemas
{
    public const string ClaveCodigo = "code";
    public const string ClaveTraceId = "traceId";

    /// <summary>Formato único de errores: agrega traceId y, si falta, un code según el status.</summary>
    public static IServiceCollection AddProblemasConCodigo(this IServiceCollection services) =>
        services.AddProblemDetails(opciones => opciones.CustomizeProblemDetails = contexto =>
        {
            var problema = contexto.ProblemDetails;
            problema.Extensions[ClaveTraceId] = Activity.Current?.Id ?? contexto.HttpContext.TraceIdentifier;
            if (!problema.Extensions.ContainsKey(ClaveCodigo))
            {
                var estado = problema.Status ?? contexto.HttpContext.Response.StatusCode;
                problema.Extensions[ClaveCodigo] = CodigosError.SegunEstado(estado, problema.Type);
            }
        });

    /// <summary>Escribe un ProblemDetails con un code explícito (fuera de los endpoints: middleware, rate limiter).</summary>
    public static async Task EscribirAsync(HttpContext contexto, int estado, string codigo, string titulo)
    {
        contexto.Response.StatusCode = estado;
        var servicio = contexto.RequestServices.GetRequiredService<IProblemDetailsService>();
        await servicio.WriteAsync(new ProblemDetailsContext
        {
            HttpContext = contexto,
            ProblemDetails = new ProblemDetails
            {
                Status = estado,
                Title = titulo,
                Extensions = { [ClaveCodigo] = codigo },
            },
        });
    }

    /// <summary>Error de negocio o de seguridad con un code estable (lo traduce cada cliente).</summary>
    public static ProblemHttpResult Error(int estado, string codigo, string titulo) =>
        TypedResults.Problem(
            statusCode: estado,
            title: titulo,
            extensions: new Dictionary<string, object?> { [ClaveCodigo] = codigo });

    /// <summary>400 con errores por campo (para que el cliente los muestre junto a cada campo).</summary>
    public static IResult Validacion(IDictionary<string, string[]> errores) =>
        TypedResults.ValidationProblem(
            errores,
            title: "La petición tiene datos inválidos.",
            extensions: new Dictionary<string, object?> { [ClaveCodigo] = CodigosError.ValidacionFallida });
}
