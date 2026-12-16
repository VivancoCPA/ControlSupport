using ControlSupport.Api.Common.Configuracion;
using ControlSupport.Api.Common.Errores;
using ControlSupport.Api.Common.Plataforma;
using ControlSupport.Api.Common.Seguridad;
using ControlSupport.Api.Common.Tiempo;
using ControlSupport.Api.Common.Validacion;
using ControlSupport.Api.Infrastructure.Persistencia;
using ControlSupport.Api.Infrastructure.Persistencia.Identidad;
using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace ControlSupport.Api.Features.Autenticacion.RestablecerContrasena;

public sealed record RestablecerContrasenaRequest(string? Token, string? NuevaContrasena);

public sealed class RestablecerContrasenaValidator : AbstractValidator<RestablecerContrasenaRequest>
{
    public RestablecerContrasenaValidator(IOptions<OpcionesAutenticacion> opciones)
    {
        RuleFor(request => request.Token).NotEmpty().MaximumLength(100);
        RuleFor(request => request.NuevaContrasena).CumplePolitica(opciones.Value.PoliticaContrasena);
    }
}

/// <summary>
/// POST /api/v1/auth/restablecer-contrasena: con un token vigente y sin usar, cambia la contraseña, desbloquea
/// la cuenta y cierra todas sus sesiones (RF-SEG-02; HU-SEG-02; design D9).
/// </summary>
public static class RestablecerContrasenaEndpoint
{
    public static void Mapear(RouteGroupBuilder auth) =>
        auth.MapPost("/restablecer-contrasena", ManejarAsync)
            .WithName("RestablecerContrasena")
            .WithSummary("Restablece la contraseña con el token recibido por correo.")
            .AllowAnonymous()
            .RequireRateLimiting(PlataformaApi.PoliticaLimiteAutenticacion)
            .ConValidacion<RestablecerContrasenaRequest>()
            .Produces(StatusCodes.Status204NoContent)
            .ProducesProblem(StatusCodes.Status400BadRequest);

    private static async Task<IResult> ManejarAsync(
        RestablecerContrasenaRequest request,
        HttpContext http,
        ControlSupportDbContext baseDatos,
        IEventosSeguridad eventos,
        IClock reloj,
        CancellationToken cancellationToken)
    {
        var hash = TokensOpacos.Hash(request.Token!);
        var ahora = reloj.UtcNow;
        await using var transaccion = await baseDatos.Database.BeginTransactionAsync(cancellationToken);

        // Bloqueo de la fila: el mismo token no se puede usar dos veces en paralelo.
        var token = (await baseDatos.TokensRecuperacion
            .FromSql($"SELECT * FROM token_recuperacion WHERE token_hash = {hash} FOR UPDATE")
            .ToListAsync(cancellationToken)).SingleOrDefault();
        var usuario = token is null || token.UsadoEn is not null || token.ExpiraEn <= ahora
            ? null
            : await baseDatos.Usuarios.SingleOrDefaultAsync(
                fila => fila.Id == token.UsuarioId && fila.Estado == EstadoRegistro.Activo, cancellationToken);
        if (token is null || usuario is null)
        {
            return Problemas.Error(StatusCodes.Status400BadRequest, CodigosError.TokenRecuperacionInvalido,
                "El enlace de restablecimiento no es válido o ya venció.");
        }

        if (string.Equals(request.NuevaContrasena, usuario.Email, StringComparison.OrdinalIgnoreCase))
        {
            // Se valida aquí porque necesita al usuario; el token sigue vigente.
            return Problemas.Validacion(new Dictionary<string, string[]>
            {
                ["nuevaContrasena"] = ["La contraseña no puede ser igual al correo."],
            });
        }

        token.UsadoEn = ahora;
        usuario.PasswordHash = HashContrasena.Calcular(request.NuevaContrasena!);
        usuario.IntentosFallidos = 0;
        usuario.BloqueadoHasta = null;
        usuario.ActualizadoEn = ahora;
        await baseDatos.SaveChangesAsync(cancellationToken);
        await baseDatos.RefreshTokens
            .Where(fila => fila.UsuarioId == usuario.Id && fila.RevocadoEn == null)
            .ExecuteUpdateAsync(fila => fila
                .SetProperty(sesion => sesion.RevocadoEn, ahora)
                .SetProperty(sesion => sesion.MotivoRevocacion, MotivosRevocacion.Restablecimiento), cancellationToken);
        await transaccion.CommitAsync(cancellationToken);

        eventos.Registrar(EventoSeguridad.Crear(TipoEventoSeguridad.ContrasenaRestablecida, http, reloj, usuario.Id, usuario.Email));
        return TypedResults.NoContent();
    }
}
