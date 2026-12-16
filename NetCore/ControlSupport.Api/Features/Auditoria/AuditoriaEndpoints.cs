using ControlSupport.Api.Features.Auditoria.ListarAuditoria;
using ControlSupport.Api.Features.Auditoria.ObtenerAuditoria;

namespace ControlSupport.Api.Features.Auditoria;

/// <summary>Grupo /api/v1/auditoria: solo consulta; la auditoría es inmutable (spec auditoria; design D9).</summary>
public static class AuditoriaEndpoints
{
    public static void Mapear(RouteGroupBuilder v1)
    {
        var auditoria = v1.MapGroup("/auditoria").WithTags("Auditoría");
        ListarAuditoriaEndpoint.Mapear(auditoria);
        ObtenerAuditoriaEndpoint.Mapear(auditoria);
    }
}
