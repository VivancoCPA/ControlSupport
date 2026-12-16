using ControlSupport.Api.Common.Tiempo;

namespace ControlSupport.Api.Common.Seguridad;

public enum TipoEventoSeguridad
{
    LoginFallido,
    CuentaBloqueada,
    ReutilizacionRefreshToken,
    SesionCerrada,
    SesionesRevocadas,
    ContrasenaRestablecida,
}

/// <summary>Hecho de seguridad: quién (usuario afectado y actor), desde dónde y cuándo (UTC).</summary>
public sealed record EventoSeguridad(
    TipoEventoSeguridad Tipo,
    Guid? UsuarioId,
    string? Email,
    Guid? ActorId,
    string? Ip,
    string? UserAgent,
    DateTimeOffset FechaHora)
{
    public static EventoSeguridad Crear(
        TipoEventoSeguridad tipo, HttpContext contexto, IClock reloj, Guid? usuarioId, string? email, Guid? actorId = null) =>
        new(tipo, usuarioId, email, actorId,
            contexto.Connection.RemoteIpAddress?.ToString(),
            contexto.Request.Headers.UserAgent.ToString(),
            reloj.UtcNow);
}

/// <summary>
/// Registro de eventos de seguridad (design D10). TODO(F0-4): la implementación pasa a insertar en la
/// tabla auditoria dentro de la misma transacción.
/// </summary>
public interface IEventosSeguridad
{
    void Registrar(EventoSeguridad evento);
}

/// <summary>Hasta F0-4: un log estructurado de Serilog por evento.</summary>
public sealed partial class EventosSeguridadEnLog(ILogger<EventosSeguridadEnLog> logger) : IEventosSeguridad
{
    public void Registrar(EventoSeguridad evento) =>
        Escribir(logger, evento.Tipo, evento.UsuarioId, evento.Email, evento.ActorId, evento.Ip, evento.UserAgent, evento.FechaHora);

    [LoggerMessage(EventId = 1000, Level = LogLevel.Warning,
        Message = "Evento de seguridad {Tipo}: usuario {UsuarioId}, correo {Email}, actor {ActorId}, IP {Ip}, agente {UserAgent}, fecha {FechaHora:O}")]
    private static partial void Escribir(
        ILogger logger, TipoEventoSeguridad tipo, Guid? usuarioId, string? email, Guid? actorId, string? ip, string? userAgent, DateTimeOffset fechaHora);
}
