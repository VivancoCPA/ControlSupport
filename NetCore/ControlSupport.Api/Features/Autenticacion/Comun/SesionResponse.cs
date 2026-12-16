using ControlSupport.Api.Common.Seguridad;

namespace ControlSupport.Api.Features.Autenticacion.Comun;

/// <summary>Respuesta de login, refresh y cambio de contexto (design D13).</summary>
public sealed record SesionResponse(
    string AccessToken,
    DateTimeOffset ExpiraEn,
    UsuarioSesion Usuario,
    ContextoSesion Contexto,
    IReadOnlyList<ContextoSesion> Contextos,
    bool RequiereSeleccionContexto,
    PreferenciasSesion Preferencias);

public sealed record UsuarioSesion(Guid Id, string NombreCompleto, string Email);

/// <summary>
/// Una empresa y sede en la que el usuario puede operar, con sus roles en esa empresa y los permisos que esos
/// roles dan según la matriz vigente (design D2).
/// </summary>
public sealed record ContextoSesion(Guid EmpresaId, string EmpresaNombre, Guid LocationId, string LocationNombre, IReadOnlyList<string> Roles)
{
    public IReadOnlyList<string> Permisos => MatrizPermisos.PermisosDe(Roles);
}

public sealed record PreferenciasSesion(string Tema, string Idioma);
