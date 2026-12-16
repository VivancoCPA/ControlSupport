using ControlSupport.Api.Common.Seguridad;

namespace ControlSupport.Api.Infrastructure.Persistencia.Identidad;

/// <summary>Sede (location) de una empresa.</summary>
public sealed class Location : IPerteneceEmpresa, IConCamposAuditoria
{
    public Guid Id { get; set; }
    public Guid EmpresaId { get; set; }
    public required string Codigo { get; set; }
    public required string Nombre { get; set; }
    public required string TipoSede { get; set; }
    public string? Direccion { get; set; }
    public string Estado { get; set; } = EstadoRegistro.Activo;
    public DateTimeOffset CreadoEn { get; set; }
    public Guid? CreadoPor { get; set; }
    public DateTimeOffset? ActualizadoEn { get; set; }
    public Guid? ActualizadoPor { get; set; }

    public Empresa? Empresa { get; set; }
}
