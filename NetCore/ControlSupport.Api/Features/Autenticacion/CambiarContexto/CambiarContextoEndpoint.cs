using ControlSupport.Api.Common.Errores;
using ControlSupport.Api.Common.Seguridad;
using ControlSupport.Api.Common.Tiempo;
using ControlSupport.Api.Common.Validacion;
using ControlSupport.Api.Features.Autenticacion.Comun;
using ControlSupport.Api.Infrastructure.Persistencia;
using FluentValidation;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace ControlSupport.Api.Features.Autenticacion.CambiarContexto;

public sealed record CambiarContextoRequest(Guid EmpresaId, Guid LocationId);

public sealed class CambiarContextoValidator : AbstractValidator<CambiarContextoRequest>
{
    public CambiarContextoValidator()
    {
        RuleFor(request => request.EmpresaId).NotEmpty();
        RuleFor(request => request.LocationId).NotEmpty();
    }
}

/// <summary>
/// POST /api/v1/auth/contexto: elige una empresa y sede de los contextos disponibles y emite un access token
/// nuevo. Si llega la cookie, la sesión recuerda el contexto para las renovaciones (RF-SEG-03; design D7).
/// </summary>
public static class CambiarContextoEndpoint
{
    public static void Mapear(RouteGroupBuilder auth) =>
        auth.MapPost("/contexto", ManejarAsync)
            .WithName("CambiarContexto")
            .WithSummary("Cambia la empresa y sede activas de la sesión.")
            .ConValidacion<CambiarContextoRequest>()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden);

    private static async Task<Results<Ok<SesionResponse>, ProblemHttpResult>> ManejarAsync(
        CambiarContextoRequest request,
        HttpContext http,
        UsuarioActual usuarioActual,
        ControlSupportDbContext baseDatos,
        ServicioSesion sesiones,
        IEventosSeguridad eventos,
        IClock reloj,
        CancellationToken cancellationToken)
    {
        var usuarioId = usuarioActual.Id;
        var contextos = await sesiones.ObtenerContextosAsync(usuarioId, cancellationToken);
        var elegido = ServicioSesion.Buscar(contextos, request.EmpresaId, request.LocationId);
        if (elegido is null)
        {
            return Problemas.Error(StatusCodes.Status403Forbidden, CodigosError.ContextoNoPermitido,
                "La empresa o la sede elegida no está entre sus contextos disponibles.");
        }

        await using var transaccion = await baseDatos.Database.BeginTransactionAsync(cancellationToken);
        if (CookieRefresh.Leer(http.Request) is { } refresh)
        {
            var hash = TokensOpacos.Hash(refresh);
            await baseDatos.RefreshTokens
                .Where(fila => fila.TokenHash == hash && fila.UsuarioId == usuarioId && fila.RevocadoEn == null)
                .ExecuteUpdateAsync(fila => fila
                    .SetProperty(token => token.EmpresaId, elegido.EmpresaId)
                    .SetProperty(token => token.LocationId, elegido.LocationId), cancellationToken);
        }

        var usuario = await baseDatos.Usuarios.AsNoTracking().SingleAsync(fila => fila.Id == usuarioId, cancellationToken);
        eventos.Registrar(EventoSeguridad.Crear(
            TipoEventoSeguridad.ContextoCambiado, http, reloj, usuarioId, usuario.Email, empresaId: elegido.EmpresaId,
            datosAntes: new Dictionary<string, object?>
            {
                ["empresa_id"] = usuarioActual.EmpresaId,
                ["location_id"] = usuarioActual.LocationId,
            },
            datos: new Dictionary<string, object?>
            {
                ["empresa_id"] = elegido.EmpresaId,
                ["location_id"] = elegido.LocationId,
            }));
        await baseDatos.SaveChangesAsync(cancellationToken);
        await transaccion.CommitAsync(cancellationToken);
        return TypedResults.Ok(await sesiones.ConstruirRespuestaAsync(
            usuario, elegido, contextos, requiereSeleccionContexto: false, cancellationToken));
    }
}
