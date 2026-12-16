using ControlSupport.Api.Infrastructure.Persistencia;
using Registro = ControlSupport.Api.Infrastructure.Persistencia.Transversales.Auditoria;

namespace ControlSupport.Api.Features.Auditoria.Comun;

/// <summary>
/// Qué registros de auditoría ve un Admin (spec auditoria "Visibilidad de la auditoría por empresa"; design D9):
/// los de la empresa del contexto y, de los que no tienen empresa, los de un usuario con algún rol en esa empresa
/// y los que no tienen usuario conocido (por ejemplo, un login con un correo inexistente).
/// La tabla auditoria no tiene el filtro global por empresa: esta es su regla propia.
/// </summary>
public static class VisibilidadAuditoria
{
    public static IQueryable<Registro> Visibles(ControlSupportDbContext baseDatos, Guid empresaId) =>
        baseDatos.Auditorias.Where(registro =>
            registro.EmpresaId == empresaId
            || (registro.EmpresaId == null
                && (registro.UsuarioId == null
                    || baseDatos.UsuarioEmpresaRoles.Any(rol => rol.UsuarioId == registro.UsuarioId && rol.EmpresaId == empresaId))));
}
