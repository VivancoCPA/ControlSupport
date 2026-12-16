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
    public const string NoAutenticado = "NO_AUTENTICADO";
    public const string AccesoDenegado = "ACCESO_DENEGADO";
    public const string CredencialesInvalidas = "CREDENCIALES_INVALIDAS";
    public const string SesionInvalida = "SESION_INVALIDA";
    public const string ContextoNoPermitido = "CONTEXTO_NO_PERMITIDO";
    public const string TokenRecuperacionInvalido = "TOKEN_RECUPERACION_INVALIDO";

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
            StatusCodes.Status401Unauthorized => NoAutenticado,
            StatusCodes.Status403Forbidden => AccesoDenegado,
            StatusCodes.Status404NotFound => RecursoNoEncontrado,
            StatusCodes.Status429TooManyRequests => LimitePeticionesExcedido,
            >= 500 => ErrorInterno,
            _ => $"HTTP_{estado}",
        };
    }
}
