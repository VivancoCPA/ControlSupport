using ControlSupport.Api.Common.Errores;
using ControlSupport.Api.Common.Seguridad;
using ControlSupport.Api.Common.Tiempo;
using ControlSupport.Api.Infrastructure.Persistencia;
using ControlSupport.Api.Infrastructure.Persistencia.Identidad;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace ControlSupport.Api.Features.Autenticacion.RevocarSesionesUsuario;

/// <summary>
/// POST /api/v1/auth/usuarios/{id}/revocar-sesiones: el ADMIN_SISTEMA revoca todas las sesiones abiertas de
/// un usuario (RF-SEG-09). El botón en pantalla llega con la administración de usuarios (F0-6).
/// </summary>
public static class RevocarSesionesUsuarioEndpoint
{
    public static void Mapear(RouteGroupBuilder auth) =>
        auth.MapPost("/usuarios/{id:guid}/revocar-sesiones", ManejarAsync)
            .WithName("RevocarSesionesUsuario")
            .WithSummary("Revoca todas las sesiones abiertas de un usuario (permiso SESIONES_REVOCAR).")
            .RequierePermiso(Permisos.SesionesRevocar)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound);

    private static async Task<Results<NoContent, ProblemHttpResult>> ManejarAsync(
        Guid id,
        HttpContext http,
        UsuarioActual actor,
        ControlSupportDbContext baseDatos,
        IEventosSeguridad eventos,
        IClock reloj,
        CancellationToken cancellationToken)
    {
        var usuario = await baseDatos.Usuarios.AsNoTracking()
            .Where(fila => fila.Id == id)
            .Select(fila => new { fila.Id, fila.Email })
            .SingleOrDefaultAsync(cancellationToken);
        if (usuario is null)
        {
            return Problemas.Error(StatusCodes.Status404NotFound, CodigosError.RecursoNoEncontrado, "El usuario no existe.");
        }

        // Operación masiva (ExecuteUpdate no pasa por la auditoría automática): el evento explícito con la
        // cantidad se guarda en la misma transacción (design D6).
        var ahora = reloj.UtcNow;
        await using var transaccion = await baseDatos.Database.BeginTransactionAsync(cancellationToken);
        var revocadas = await baseDatos.RefreshTokens
            .Where(fila => fila.UsuarioId == id && fila.RevocadoEn == null)
            .ExecuteUpdateAsync(fila => fila
                .SetProperty(sesion => sesion.RevocadoEn, ahora)
                .SetProperty(sesion => sesion.MotivoRevocacion, MotivosRevocacion.RevocacionAdmin), cancellationToken);

        eventos.Registrar(EventoSeguridad.Crear(
            TipoEventoSeguridad.SesionesRevocadas, http, reloj, usuario.Id, usuario.Email, actor.Id, actor.EmpresaId,
            datos: new Dictionary<string, object?> { ["sesiones_revocadas"] = revocadas }));
        await baseDatos.SaveChangesAsync(cancellationToken);
        await transaccion.CommitAsync(cancellationToken);
        return TypedResults.NoContent();
    }
}
