using System.Security.Claims;

namespace ControlSupport.Api.Common.Seguridad;

/// <summary>Nombres de los claims del access token (ARQUITECTURA §4.1; design D3). Sin mapeo de nombres.</summary>
public static class ClaimsSesion
{
    public const string UsuarioId = "sub";
    public const string Email = "email";
    public const string EmpresaId = "empresa_id";
    public const string LocationId = "location_id";
    public const string Roles = "roles";
    public const string IdToken = "jti";

    /// <summary>Identificador del usuario autenticado, o null si la petición es anónima.</summary>
    public static string? ObtenerUsuarioId(this ClaimsPrincipal usuario) =>
        usuario.Identity?.IsAuthenticated == true ? usuario.FindFirstValue(UsuarioId) : null;
}
