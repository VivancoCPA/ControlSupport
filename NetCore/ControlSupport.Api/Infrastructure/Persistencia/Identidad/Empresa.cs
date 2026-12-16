using ControlSupport.Api.Common.Seguridad;

namespace ControlSupport.Api.Infrastructure.Persistencia.Identidad;

/// <summary>Empresa (tenant). Su administración llega en F0-5; aquí la necesita el contexto de la sesión.</summary>
public sealed class Empresa : IConCamposAuditoria
{
    public Guid Id { get; set; }
    public required string Ruc { get; set; }
    public required string RazonSocial { get; set; }
    public required string NombreCorto { get; set; }
    public string Estado { get; set; } = EstadoRegistro.Activo;
    public DateTimeOffset CreadoEn { get; set; }
    public Guid? CreadoPor { get; set; }
    public DateTimeOffset? ActualizadoEn { get; set; }
    public Guid? ActualizadoPor { get; set; }
}
