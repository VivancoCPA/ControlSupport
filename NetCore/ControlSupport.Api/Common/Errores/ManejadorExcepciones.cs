using ControlSupport.Api.Common.Auditoria;
using Microsoft.AspNetCore.Diagnostics;

namespace ControlSupport.Api.Common.Errores;

/// <summary>
/// Convierte cualquier excepción en ProblemDetails. Nunca envía el mensaje ni la traza al cliente:
/// el detalle queda solo en el log, enlazado por traceId.
/// </summary>
internal sealed class ManejadorExcepciones(ILogger<ManejadorExcepciones> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext contexto, Exception excepcion, CancellationToken cancellationToken)
    {
        if (excepcion is BadHttpRequestException)
        {
            logger.LogInformation(excepcion, "Petición con formato inválido");
            await Problemas.EscribirAsync(contexto, StatusCodes.Status400BadRequest,
                CodigosError.ValidacionFallida, "La petición no tiene un formato válido.");
            return true;
        }

        if (excepcion is AccesoOtraEmpresaException)
        {
            // Última defensa del aislamiento por empresa (design D4): no se guardó nada.
            logger.LogWarning(excepcion, "Escritura de otra empresa rechazada en {Metodo} {Ruta}", contexto.Request.Method, contexto.Request.Path);
            await Problemas.EscribirAsync(contexto, StatusCodes.Status403Forbidden,
                CodigosError.AccesoDenegado, "No tiene acceso a datos de otra empresa.");
            return true;
        }

        logger.LogError(excepcion, "Error no controlado en {Metodo} {Ruta}", contexto.Request.Method, contexto.Request.Path);
        await Problemas.EscribirAsync(contexto, StatusCodes.Status500InternalServerError,
            CodigosError.ErrorInterno, "Ocurrió un error interno.");
        return true;
    }
}
