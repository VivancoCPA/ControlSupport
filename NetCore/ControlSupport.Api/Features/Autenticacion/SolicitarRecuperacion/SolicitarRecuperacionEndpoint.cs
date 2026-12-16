using ControlSupport.Api.Common.Configuracion;
using ControlSupport.Api.Common.Correo;
using ControlSupport.Api.Common.Plataforma;
using ControlSupport.Api.Common.Seguridad;
using ControlSupport.Api.Common.Tiempo;
using ControlSupport.Api.Common.Validacion;
using ControlSupport.Api.Infrastructure.Persistencia;
using ControlSupport.Api.Infrastructure.Persistencia.Identidad;
using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace ControlSupport.Api.Features.Autenticacion.SolicitarRecuperacion;

public sealed record SolicitarRecuperacionRequest(string? Email);

public sealed class SolicitarRecuperacionValidator : AbstractValidator<SolicitarRecuperacionRequest>
{
    public SolicitarRecuperacionValidator() =>
        RuleFor(request => request.Email).NotEmpty().MaximumLength(254).EmailAddress();
}

/// <summary>
/// POST /api/v1/auth/recuperar-contrasena: siempre 202, exista o no el correo (HU-SEG-02 CA2). Si es de un
/// usuario activo, invalida sus tokens pendientes, crea uno nuevo (solo su hash) y encola el correo (design D9).
/// </summary>
public static class SolicitarRecuperacionEndpoint
{
    public static void Mapear(RouteGroupBuilder auth) =>
        auth.MapPost("/recuperar-contrasena", ManejarAsync)
            .WithName("SolicitarRecuperacion")
            .WithSummary("Envía un enlace de restablecimiento si el correo es de un usuario activo.")
            .AllowAnonymous()
            .RequireRateLimiting(PlataformaApi.PoliticaLimiteAutenticacion)
            .ConValidacion<SolicitarRecuperacionRequest>()
            .Produces(StatusCodes.Status202Accepted);

    private static async Task<IResult> ManejarAsync(
        SolicitarRecuperacionRequest request,
        ControlSupportDbContext baseDatos,
        ColaCorreo colaCorreo,
        IClock reloj,
        IOptions<OpcionesAutenticacion> opciones,
        IOptions<OpcionesWeb> web,
        CancellationToken cancellationToken)
    {
        var email = Usuario.NormalizarEmail(request.Email!);
        var usuarioId = await baseDatos.Usuarios
            .Where(usuario => usuario.Email == email && usuario.Estado == EstadoRegistro.Activo)
            .Select(usuario => (Guid?)usuario.Id)
            .SingleOrDefaultAsync(cancellationToken);
        if (usuarioId is null)
        {
            return TypedResults.StatusCode(StatusCodes.Status202Accepted);
        }

        var ahora = reloj.UtcNow;
        var minutos = opciones.Value.MinutosTokenRecuperacion;
        var token = TokensOpacos.Generar();
        await using (var transaccion = await baseDatos.Database.BeginTransactionAsync(cancellationToken))
        {
            await baseDatos.TokensRecuperacion
                .Where(fila => fila.UsuarioId == usuarioId && fila.UsadoEn == null)
                .ExecuteUpdateAsync(fila => fila.SetProperty(pendiente => pendiente.UsadoEn, ahora), cancellationToken);
            baseDatos.TokensRecuperacion.Add(new TokenRecuperacion
            {
                Id = Guid.CreateVersion7(),
                UsuarioId = usuarioId.Value,
                TokenHash = TokensOpacos.Hash(token),
                CreadoEn = ahora,
                ExpiraEn = ahora.AddMinutes(minutos),
            });
            await baseDatos.SaveChangesAsync(cancellationToken);
            await transaccion.CommitAsync(cancellationToken);
        }

        // Después del commit: el enlace solo se envía si el token quedó guardado.
        var enlace = $"{web.Value.UrlBase}/restablecer-contrasena?token={Uri.EscapeDataString(token)}";
        colaCorreo.Encolar(new CorreoPendiente(
            email,
            "Restablecer contraseña",
            $"""
            Recibimos un pedido para restablecer su contraseña.

            Para elegir una nueva, abra este enlace (vence en {minutos} minutos y se puede usar una sola vez):
            {enlace}

            Si no fue usted, ignore este correo: su contraseña no cambiará.
            """));
        return TypedResults.StatusCode(StatusCodes.Status202Accepted);
    }
}
