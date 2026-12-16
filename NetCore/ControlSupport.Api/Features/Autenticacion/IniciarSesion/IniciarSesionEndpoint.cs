using ControlSupport.Api.Common.Configuracion;
using ControlSupport.Api.Common.Errores;
using ControlSupport.Api.Common.Plataforma;
using ControlSupport.Api.Common.Seguridad;
using ControlSupport.Api.Common.Tiempo;
using ControlSupport.Api.Common.Validacion;
using ControlSupport.Api.Features.Autenticacion.Comun;
using ControlSupport.Api.Infrastructure.Persistencia;
using ControlSupport.Api.Infrastructure.Persistencia.Identidad;
using FluentValidation;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Options;

namespace ControlSupport.Api.Features.Autenticacion.IniciarSesion;

public sealed record IniciarSesionRequest(string? Email, string? Contrasena);

public sealed class IniciarSesionValidator : AbstractValidator<IniciarSesionRequest>
{
    public IniciarSesionValidator()
    {
        RuleFor(request => request.Email).NotEmpty().MaximumLength(254).EmailAddress();
        // Tope de longitud: Argon2 no debe procesar entradas arbitrariamente grandes.
        RuleFor(request => request.Contrasena).NotEmpty().MaximumLength(256);
    }
}

/// <summary>
/// POST /api/v1/auth/login (RF-SEG-01, RF-SEG-02; HU-SEG-01; design D6). Todos los rechazos responden igual
/// (CREDENCIALES_INVALIDAS) para no revelar si la cuenta existe ni su estado.
/// </summary>
public static class IniciarSesionEndpoint
{
    public static void Mapear(RouteGroupBuilder auth) =>
        auth.MapPost("/login", ManejarAsync)
            .WithName("IniciarSesion")
            .WithSummary("Inicia sesión con correo y contraseña; entrega el access token y la cookie de refresh.")
            .AllowAnonymous()
            .RequireRateLimiting(PlataformaApi.PoliticaLimiteAutenticacion)
            .ConValidacion<IniciarSesionRequest>()
            .ProducesProblem(StatusCodes.Status401Unauthorized);

    private static async Task<Results<Ok<SesionResponse>, ProblemHttpResult>> ManejarAsync(
        IniciarSesionRequest request,
        HttpContext http,
        ControlSupportDbContext baseDatos,
        ServicioSesion sesiones,
        IEventosSeguridad eventos,
        IClock reloj,
        IOptions<OpcionesAutenticacion> opciones,
        CancellationToken cancellationToken)
    {
        var email = Usuario.NormalizarEmail(request.Email!);
        var ahora = reloj.UtcNow;
        await using var transaccion = await baseDatos.Database.BeginTransactionAsync(cancellationToken);

        // Bloqueo de la fila: los intentos simultáneos no pierden incrementos del contador.
        var usuario = (await baseDatos.Usuarios
            .FromSql($"SELECT * FROM usuario WHERE email = {email} FOR UPDATE")
            .ToListAsync(cancellationToken)).SingleOrDefault();

        if (usuario is null)
        {
            HashContrasena.VerificarContraSenuelo(request.Contrasena!);
            eventos.Registrar(EventoSeguridad.Crear(TipoEventoSeguridad.LoginFallido, http, reloj, null, email));
            await GuardarAsync(baseDatos, transaccion, cancellationToken);
            return CredencialesInvalidas();
        }

        if (usuario.BloqueadoHasta > ahora)
        {
            HashContrasena.VerificarContraSenuelo(request.Contrasena!);
            eventos.Registrar(EventoSeguridad.Crear(TipoEventoSeguridad.LoginFallido, http, reloj, usuario.Id, email));
            await GuardarAsync(baseDatos, transaccion, cancellationToken);
            return CredencialesInvalidas();
        }

        if (usuario.BloqueadoHasta is not null)
        {
            // El bloqueo venció: el contador vuelve a cero.
            usuario.BloqueadoHasta = null;
            usuario.IntentosFallidos = 0;
        }

        if (!HashContrasena.Verificar(usuario.PasswordHash, request.Contrasena!))
        {
            RegistrarFallo(usuario, opciones.Value, ahora, http, reloj, eventos);
            await baseDatos.SaveChangesAsync(cancellationToken);
            await transaccion.CommitAsync(cancellationToken);
            return CredencialesInvalidas();
        }

        var contextos = usuario.Estado == EstadoRegistro.Activo
            ? await sesiones.ObtenerContextosAsync(usuario.Id, cancellationToken)
            : [];
        if (contextos.Count == 0)
        {
            // Contraseña correcta pero usuario inactivo o sin empresa/sede activa: no cuenta como intento.
            await baseDatos.SaveChangesAsync(cancellationToken);
            await transaccion.CommitAsync(cancellationToken);
            return CredencialesInvalidas();
        }

        var contexto = await sesiones.ObtenerContextoPorDefectoAsync(usuario.Id, contextos, cancellationToken);
        usuario.IntentosFallidos = 0;
        usuario.UltimoAcceso = ahora;
        var refresh = sesiones.AgregarRefreshToken(usuario.Id, Guid.CreateVersion7(), contexto, http);
        eventos.Registrar(EventoSeguridad.Crear(
            TipoEventoSeguridad.LoginExitoso, http, reloj, usuario.Id, usuario.Email, empresaId: contexto.EmpresaId));
        await GuardarAsync(baseDatos, transaccion, cancellationToken);

        CookieRefresh.Escribir(http.Response, refresh.Valor, refresh.Entidad.ExpiraEn);
        var respuesta = await sesiones.ConstruirRespuestaAsync(
            usuario, contexto, contextos, requiereSeleccionContexto: contextos.Count > 1, cancellationToken);
        return TypedResults.Ok(respuesta);
    }

    private static void RegistrarFallo(
        Usuario usuario, OpcionesAutenticacion opciones, DateTimeOffset ahora, HttpContext http, IClock reloj, IEventosSeguridad eventos)
    {
        usuario.IntentosFallidos++;
        eventos.Registrar(EventoSeguridad.Crear(TipoEventoSeguridad.LoginFallido, http, reloj, usuario.Id, usuario.Email));
        if (usuario.IntentosFallidos >= opciones.IntentosLoginMax)
        {
            usuario.BloqueadoHasta = ahora.AddMinutes(opciones.MinutosBloqueoLogin);
            eventos.Registrar(EventoSeguridad.Crear(TipoEventoSeguridad.CuentaBloqueada, http, reloj, usuario.Id, usuario.Email));
        }
    }

    /// <summary>Confirma la transacción con los eventos registrados (design D6).</summary>
    private static async Task GuardarAsync(
        ControlSupportDbContext baseDatos, IDbContextTransaction transaccion, CancellationToken cancellationToken)
    {
        await baseDatos.SaveChangesAsync(cancellationToken);
        await transaccion.CommitAsync(cancellationToken);
    }

    private static ProblemHttpResult CredencialesInvalidas() =>
        Problemas.Error(StatusCodes.Status401Unauthorized, CodigosError.CredencialesInvalidas,
            "Credenciales inválidas o cuenta bloqueada temporalmente.");
}
