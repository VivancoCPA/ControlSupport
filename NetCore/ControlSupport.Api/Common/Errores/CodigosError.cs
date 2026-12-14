namespace ControlSupport.Api.Common.Errores;

/// <summary>
/// Códigos estables del campo "code" de ProblemDetails. Son parte del contrato de la API: cada cliente
/// traduce el mensaje a partir de ellos. No se renombran.
/// </summary>
public static class CodigosError
{
    public const string ValidacionFallida = "VALIDACION_FALLIDA";
    public const string RecursoNoEncontrado = "RECURSO_NO_ENCONTRADO";
    public const string ErrorInterno = "ERROR_INTERNO";
    public const string LimitePeticionesExcedido = "LIMITE_PETICIONES_EXCEDIDO";
    public const string VersionApiNoSoportada = "VERSION_API_NO_SOPORTADA";
    public const string ClaveIdempotenciaReutilizada = "CLAVE_IDEMPOTENCIA_REUTILIZADA";
    public const string OperacionEnProceso = "OPERACION_EN_PROCESO";

    /// <summary>Código por defecto cuando el error no trae uno propio.</summary>
    public static string SegunEstado(int estado, string? tipo)
    {
        if (tipo is not null && tipo.Contains("api-versioning", StringComparison.OrdinalIgnoreCase))
        {
            return VersionApiNoSoportada;
        }

        return estado switch
        {
            StatusCodes.Status400BadRequest => ValidacionFallida,
            StatusCodes.Status404NotFound => RecursoNoEncontrado,
            StatusCodes.Status429TooManyRequests => LimitePeticionesExcedido,
            >= 500 => ErrorInterno,
            _ => $"HTTP_{estado}",
        };
    }
}
