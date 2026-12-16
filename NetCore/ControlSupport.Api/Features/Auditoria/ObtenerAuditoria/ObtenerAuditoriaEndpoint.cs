using System.Text.Json;
using ControlSupport.Api.Common.Errores;
using ControlSupport.Api.Common.Seguridad;
using ControlSupport.Api.Features.Auditoria.Comun;
using ControlSupport.Api.Infrastructure.Persistencia;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace ControlSupport.Api.Features.Auditoria.ObtenerAuditoria;

/// <summary>Detalle de un registro: los valores antes y después de cada campo cambiado o los datos del evento.</summary>
public sealed record AuditoriaDetalle(
    Guid Id,
    DateTimeOffset FechaHora,
    Guid? EmpresaId,
    Guid? UsuarioId,
    string? UsuarioNombre,
    string? UsuarioEmail,
    string Accion,
    string EntidadTipo,
    Guid? EntidadId,
    string? Ip,
    string Origen,
    JsonElement? DatosAntes,
    JsonElement? DatosDespues);

/// <summary>GET /api/v1/auditoria/{id} (permiso AUDITORIA_LEER; design D9). Un registro no visible responde 404.</summary>
public static class ObtenerAuditoriaEndpoint
{
    public static void Mapear(RouteGroupBuilder auditoria) =>
        auditoria.MapGet("/{id:guid}", ManejarAsync)
            .WithName("ObtenerAuditoria")
            .WithSummary("Detalle de un registro de auditoría visible en la empresa del contexto.")
            .RequierePermiso(Permisos.AuditoriaLeer)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound);

    private static async Task<Results<Ok<AuditoriaDetalle>, ProblemHttpResult>> ManejarAsync(
        Guid id,
        ControlSupportDbContext baseDatos,
        ContextoEmpresa contexto,
        CancellationToken cancellationToken)
    {
        var fila = await VisibilidadAuditoria.Visibles(baseDatos, contexto.EmpresaId!.Value).AsNoTracking()
            .Where(registro => registro.Id == id)
            .Select(registro => new
            {
                Registro = registro,
                Usuario = baseDatos.Usuarios
                    .Where(usuario => usuario.Id == registro.UsuarioId)
                    .Select(usuario => new { usuario.NombreCompleto, usuario.Email })
                    .FirstOrDefault(),
            })
            .SingleOrDefaultAsync(cancellationToken);
        if (fila is null)
        {
            return Problemas.Error(StatusCodes.Status404NotFound, CodigosError.RecursoNoEncontrado, "El registro de auditoría no existe.");
        }

        var registro = fila.Registro;
        var datosDespues = Leer(registro.DatosDespues);
        return TypedResults.Ok(new AuditoriaDetalle(
            registro.Id,
            registro.FechaHora,
            registro.EmpresaId,
            registro.UsuarioId,
            fila.Usuario?.NombreCompleto,
            fila.Usuario?.Email ?? LeerEmail(datosDespues),
            registro.Accion,
            registro.EntidadTipo,
            registro.EntidadId,
            registro.Ip,
            registro.Origen,
            Leer(registro.DatosAntes),
            datosDespues));
    }

    private static JsonElement? Leer(string? json)
    {
        if (json is null)
        {
            return null;
        }

        using var documento = JsonDocument.Parse(json);
        return documento.RootElement.Clone();
    }

    private static string? LeerEmail(JsonElement? datos) =>
        datos is { ValueKind: JsonValueKind.Object } objeto && objeto.TryGetProperty("email", out var email) && email.ValueKind == JsonValueKind.String
            ? email.GetString()
            : null;
}
