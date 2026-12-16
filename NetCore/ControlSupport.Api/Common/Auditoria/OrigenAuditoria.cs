using ControlSupport.Api.Common.Seguridad;
using ControlSupport.Api.Infrastructure.Persistencia.Transversales;

namespace ControlSupport.Api.Common.Auditoria;

/// <summary>Quién y desde dónde, para cada registro de auditoría (design D7).</summary>
public sealed record OrigenRegistro(Guid? UsuarioId, string? Ip, string Origen);

public static class OrigenAuditoria
{
    /// <summary>
    /// Usuario del token (null si es anónimo), IP del cliente (ya corregida por los forwarded headers de
    /// confianza) y origen: SISTEMA sin petición HTTP o en modo sistema; WEB en cualquier otra petición.
    /// </summary>
    public static OrigenRegistro Resolver(HttpContext? http, ContextoEmpresa contextoEmpresa)
    {
        if (http is null || contextoEmpresa.EsSistema)
        {
            return new OrigenRegistro(null, null, OrigenesAuditoria.Sistema);
        }

        var usuarioId = Guid.TryParse(http.User.ObtenerUsuarioId(), out var id) ? id : (Guid?)null;
        return new OrigenRegistro(usuarioId, http.Connection.RemoteIpAddress?.ToString(), OrigenesAuditoria.Web);
    }
}
