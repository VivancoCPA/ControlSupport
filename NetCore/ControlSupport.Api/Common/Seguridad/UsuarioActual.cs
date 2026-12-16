using System.Security.Claims;

namespace ControlSupport.Api.Common.Seguridad;

/// <summary>
/// Usuario y contexto de la petición, leídos solo del access token (design D3). Se usa en endpoints que
/// exigen autenticación; F0-4 lo usa para el global query filter por empresa.
/// </summary>
public sealed class UsuarioActual(IHttpContextAccessor accesoContexto)
{
    private ClaimsPrincipal Principal =>
        accesoContexto.HttpContext?.User ?? throw new InvalidOperationException("No hay una petición en curso.");

    public Guid Id => LeerGuid(ClaimsSesion.UsuarioId);
    public string Email => Leer(ClaimsSesion.Email);
    public Guid EmpresaId => LeerGuid(ClaimsSesion.EmpresaId);
    public Guid LocationId => LeerGuid(ClaimsSesion.LocationId);
    public IReadOnlyList<string> Roles => Principal.FindAll(ClaimsSesion.Roles).Select(claim => claim.Value).ToList();

    private string Leer(string claim) =>
        Principal.FindFirstValue(claim) ?? throw new InvalidOperationException($"El access token no tiene el claim '{claim}'.");

    private Guid LeerGuid(string claim) => Guid.Parse(Leer(claim));
}
