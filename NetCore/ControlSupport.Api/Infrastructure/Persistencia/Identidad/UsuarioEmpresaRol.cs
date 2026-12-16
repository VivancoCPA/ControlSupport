namespace ControlSupport.Api.Infrastructure.Persistencia.Identidad;

/// <summary>Rol de un usuario en una empresa, con su sede por defecto (de esa misma empresa).</summary>
public sealed class UsuarioEmpresaRol
{
    public Guid Id { get; set; }
    public Guid UsuarioId { get; set; }
    public Guid EmpresaId { get; set; }
    public required string Rol { get; set; }
    public Guid? LocationDefaultId { get; set; }

    public Empresa? Empresa { get; set; }
}
