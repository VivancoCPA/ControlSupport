namespace ControlSupport.Api.Common.Idempotencia;

/// <summary>
/// Registro de una petición POST recibida con Idempotency-Key (design D7). Permite devolver la misma
/// respuesta si el consumidor reenvía la operación, sin ejecutarla dos veces.
/// </summary>
public sealed class RegistroIdempotencia
{
    public Guid Id { get; set; }

    /// <summary>Consumidor dueño de la clave: "anonimo" hasta F0-3; luego usuario o cliente de API.</summary>
    public required string Ambito { get; set; }

    public required string Metodo { get; set; }
    public required string Ruta { get; set; }
    public required string Clave { get; set; }

    /// <summary>SHA-256 (hex) del cuerpo de la petición.</summary>
    public required string HashPeticion { get; set; }

    public required string Estado { get; set; }
    public int? CodigoEstado { get; set; }
    public string? TipoContenido { get; set; }
    public byte[]? CuerpoRespuesta { get; set; }
    public DateTimeOffset CreadoEn { get; set; }
    public DateTimeOffset ExpiraEn { get; set; }
}

public static class EstadoRegistroIdempotencia
{
    public const string EnProceso = "EN_PROCESO";
    public const string Completada = "COMPLETADA";
}
