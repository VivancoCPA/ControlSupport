using ControlSupport.Api.Common.Configuracion;
using ControlSupport.Api.Common.Errores;
using ControlSupport.Api.Common.Plataforma;
using ControlSupport.Api.Common.Seguridad;
using ControlSupport.Api.Common.Tiempo;
using ControlSupport.Api.Features.Autenticacion.Comun;
using ControlSupport.Api.Infrastructure.Persistencia;
using ControlSupport.Api.Infrastructure.Persistencia.Identidad;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace ControlSupport.Api.Features.Autenticacion.RenovarSesion;

/// <summary>
/// POST /api/v1/auth/refresh: rota el refresh token de la cookie y emite un access token nuevo con el mismo
/// contexto. Un token ya rotado o revocado revoca toda su familia, salvo dentro de la ventana de gracia
/// (design D5; DIAGRAMAS §11).
/// </summary>
public static class RenovarSesionEndpoint
{
    public static void Mapear(RouteGroupBuilder auth) =>
        auth.MapPost("/refresh", ManejarAsync)
            .WithName("RenovarSesion")
            .WithSummary("Renueva la sesión con la cookie de refresh (rotación).")
            .AllowAnonymous()
            .RequireRateLimiting(PlataformaApi.PoliticaLimiteAutenticacion)
            .ProducesProblem(StatusCodes.Status401Unauthorized);

    private static async Task<Results<Ok<SesionResponse>, ProblemHttpResult>> ManejarAsync(
        HttpContext http,
        ControlSupportDbContext baseDatos,
        ServicioSesion sesiones,
        IEventosSeguridad eventos,
        IClock reloj,
        IOptions<OpcionesAutenticacion> opciones,
        CancellationToken cancellationToken)
    {
        var valor = CookieRefresh.Leer(http.Request);
        if (valor is null)
        {
            return SesionInvalida(http, borrarCookie: true);
        }

        var hash = TokensOpacos.Hash(valor);
        var ahora = reloj.UtcNow;
        await using var transaccion = await baseDatos.Database.BeginTransactionAsync(cancellationToken);

        // Bloqueo de la fila: dos renovaciones simultáneas del mismo token se atienden de a una.
        var token = (await baseDatos.RefreshTokens
            .FromSql($"SELECT * FROM refresh_token WHERE token_hash = {hash} FOR UPDATE")
            .ToListAsync(cancellationToken)).SingleOrDefault();
        if (token is null)
        {
            return SesionInvalida(http, borrarCookie: true);
        }

        if (token.RevocadoEn is not null)
        {
            var rotadoHaceSegundos = (ahora - token.RevocadoEn.Value).TotalSeconds;
            if (token.MotivoRevocacion == MotivosRevocacion.Rotado && rotadoHaceSegundos < opciones.Value.SegundosGraciaRotacion)
            {
                // Otra pestaña acaba de rotarlo: se rechaza sin revocar la familia ni tocar la cookie,
                // que el navegador ya puede haber reemplazado por la nueva.
                return SesionInvalida(http, borrarCookie: false);
            }

            var revocadas = await RevocarFamiliaAsync(baseDatos, token.FamiliaId, ahora, cancellationToken);
            eventos.Registrar(EventoSeguridad.Crear(
                TipoEventoSeguridad.ReutilizacionRefreshToken, http, reloj, token.UsuarioId, null, empresaId: token.EmpresaId,
                datos: new Dictionary<string, object?> { ["familia_id"] = token.FamiliaId, ["sesiones_revocadas"] = revocadas }));
            await baseDatos.SaveChangesAsync(cancellationToken);
            await transaccion.CommitAsync(cancellationToken);
            return SesionInvalida(http, borrarCookie: true);
        }

        if (token.ExpiraEn <= ahora)
        {
            return SesionInvalida(http, borrarCookie: true);
        }

        var usuario = await baseDatos.Usuarios.SingleAsync(fila => fila.Id == token.UsuarioId, cancellationToken);
        var contextos = usuario.Estado == EstadoRegistro.Activo
            ? await sesiones.ObtenerContextosAsync(usuario.Id, cancellationToken)
            : [];
        if (contextos.Count == 0)
        {
            return SesionInvalida(http, borrarCookie: true);
        }

        // El contexto elegido se conserva; si ya no está disponible, se usa el de por defecto.
        var contexto = ServicioSesion.Buscar(contextos, token.EmpresaId, token.LocationId)
            ?? await sesiones.ObtenerContextoPorDefectoAsync(usuario.Id, contextos, cancellationToken);
        var nuevo = sesiones.AgregarRefreshToken(usuario.Id, token.FamiliaId, contexto, http);
        token.RevocadoEn = ahora;
        token.MotivoRevocacion = MotivosRevocacion.Rotado;
        token.ReemplazadoPorId = nuevo.Entidad.Id;
        await baseDatos.SaveChangesAsync(cancellationToken);
        await transaccion.CommitAsync(cancellationToken);

        CookieRefresh.Escribir(http.Response, nuevo.Valor, nuevo.Entidad.ExpiraEn);
        return TypedResults.Ok(await sesiones.ConstruirRespuestaAsync(
            usuario, contexto, contextos, requiereSeleccionContexto: false, cancellationToken));
    }

    private static Task<int> RevocarFamiliaAsync(ControlSupportDbContext baseDatos, Guid familiaId, DateTimeOffset ahora, CancellationToken cancellationToken) =>
        baseDatos.RefreshTokens
            .Where(fila => fila.FamiliaId == familiaId && fila.RevocadoEn == null)
            .ExecuteUpdateAsync(fila => fila
                .SetProperty(token => token.RevocadoEn, ahora)
                .SetProperty(token => token.MotivoRevocacion, MotivosRevocacion.Reutilizacion), cancellationToken);

    private static ProblemHttpResult SesionInvalida(HttpContext http, bool borrarCookie)
    {
        if (borrarCookie)
        {
            CookieRefresh.Borrar(http.Response);
        }

        return Problemas.Error(StatusCodes.Status401Unauthorized, CodigosError.SesionInvalida,
            "La sesión no es válida o expiró. Inicie sesión nuevamente.");
    }
}
