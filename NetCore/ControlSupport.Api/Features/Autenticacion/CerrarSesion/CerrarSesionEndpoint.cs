using ControlSupport.Api.Common.Plataforma;
using ControlSupport.Api.Common.Seguridad;
using ControlSupport.Api.Common.Tiempo;
using ControlSupport.Api.Infrastructure.Persistencia;
using ControlSupport.Api.Infrastructure.Persistencia.Identidad;
using Microsoft.EntityFrameworkCore;

namespace ControlSupport.Api.Features.Autenticacion.CerrarSesion;

/// <summary>
/// POST /api/v1/auth/logout: revoca el refresh token de la cookie y la borra (RF-SEG-09). Responde 204 aunque
/// no haya cookie o ya esté revocada, para que el cliente siempre pueda cerrar la sesión.
/// </summary>
public static class CerrarSesionEndpoint
{
    public static void Mapear(RouteGroupBuilder auth) =>
        auth.MapPost("/logout", ManejarAsync)
            .WithName("CerrarSesion")
            .WithSummary("Cierra la sesión: revoca el refresh token y borra la cookie.")
            .AllowAnonymous()
            .RequireRateLimiting(PlataformaApi.PoliticaLimiteAutenticacion)
            .Produces(StatusCodes.Status204NoContent);

    private static async Task<IResult> ManejarAsync(
        HttpContext http,
        ControlSupportDbContext baseDatos,
        IEventosSeguridad eventos,
        IClock reloj,
        CancellationToken cancellationToken)
    {
        var valor = CookieRefresh.Leer(http.Request);
        if (valor is not null)
        {
            var hash = TokensOpacos.Hash(valor);
            var ahora = reloj.UtcNow;
            var usuarioId = await baseDatos.RefreshTokens
                .Where(fila => fila.TokenHash == hash && fila.RevocadoEn == null)
                .Select(fila => (Guid?)fila.UsuarioId)
                .SingleOrDefaultAsync(cancellationToken);
            var revocados = await baseDatos.RefreshTokens
                .Where(fila => fila.TokenHash == hash && fila.RevocadoEn == null)
                .ExecuteUpdateAsync(fila => fila
                    .SetProperty(token => token.RevocadoEn, ahora)
                    .SetProperty(token => token.MotivoRevocacion, MotivosRevocacion.Logout), cancellationToken);
            if (revocados > 0)
            {
                eventos.Registrar(EventoSeguridad.Crear(TipoEventoSeguridad.SesionCerrada, http, reloj, usuarioId, null));
            }
        }

        CookieRefresh.Borrar(http.Response);
        return TypedResults.NoContent();
    }
}
