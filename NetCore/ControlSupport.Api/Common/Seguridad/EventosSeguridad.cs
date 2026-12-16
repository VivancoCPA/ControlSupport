using System.Text.Json;
using ControlSupport.Api.Common.Tiempo;
using ControlSupport.Api.Infrastructure.Persistencia;
using ControlSupport.Api.Infrastructure.Persistencia.Transversales;
using Registro = ControlSupport.Api.Infrastructure.Persistencia.Transversales.Auditoria;

namespace ControlSupport.Api.Common.Seguridad;

public enum TipoEventoSeguridad
{
    LoginExitoso,
    LoginFallido,
    CuentaBloqueada,
    ReutilizacionRefreshToken,
    SesionCerrada,
    SesionesRevocadas,
    ContrasenaRestablecida,
    ContextoCambiado,
}

/// <summary>
/// Hecho de seguridad: quién (usuario afectado y actor), en qué empresa (si hay contexto), desde dónde y cuándo
/// (UTC), con datos propios del evento (por ejemplo, cuántas sesiones se revocaron).
/// </summary>
public sealed record EventoSeguridad(
    TipoEventoSeguridad Tipo,
    Guid? UsuarioId,
    string? Email,
    Guid? ActorId,
    string? Ip,
    string? UserAgent,
    DateTimeOffset FechaHora,
    Guid? EmpresaId = null,
    IReadOnlyDictionary<string, object?>? DatosAntes = null,
    IReadOnlyDictionary<string, object?>? Datos = null)
{
    public static EventoSeguridad Crear(
        TipoEventoSeguridad tipo,
        HttpContext contexto,
        IClock reloj,
        Guid? usuarioId,
        string? email,
        Guid? actorId = null,
        Guid? empresaId = null,
        IReadOnlyDictionary<string, object?>? datosAntes = null,
        IReadOnlyDictionary<string, object?>? datos = null) =>
        new(tipo, usuarioId, email, actorId,
            contexto.Connection.RemoteIpAddress?.ToString(),
            contexto.Request.Headers.UserAgent.ToString(),
            reloj.UtcNow,
            empresaId,
            datosAntes,
            datos);
}

/// <summary>
/// Registro de eventos de seguridad en la auditoría (RNF-01; design D6). Solo agrega el registro al contexto de
/// EF: se guarda con el SaveChanges del handler, en su misma transacción.
/// </summary>
public interface IEventosSeguridad
{
    void Registrar(EventoSeguridad evento);
}

public sealed class EventosSeguridadEnAuditoria(ControlSupportDbContext baseDatos) : IEventosSeguridad
{
    private const int LargoMaximoUserAgent = 500;

    public void Registrar(EventoSeguridad evento)
    {
        var datos = new Dictionary<string, object?>
        {
            ["email"] = evento.Email,
            ["actor_id"] = evento.ActorId,
            ["user_agent"] = evento.UserAgent is { Length: > LargoMaximoUserAgent } largo ? largo[..LargoMaximoUserAgent] : evento.UserAgent,
        };
        foreach (var (clave, valor) in evento.Datos ?? new Dictionary<string, object?>())
        {
            datos[clave] = valor;
        }

        baseDatos.Auditorias.Add(new Registro
        {
            Id = Guid.CreateVersion7(),
            EmpresaId = evento.EmpresaId,
            // Autor del hecho: el actor si lo hay (revocación por el Admin); si no, el propio usuario afectado.
            UsuarioId = evento.ActorId ?? evento.UsuarioId,
            Accion = Accion(evento.Tipo),
            EntidadTipo = "usuario",
            EntidadId = evento.UsuarioId,
            DatosAntes = evento.DatosAntes is null ? null : JsonSerializer.Serialize(evento.DatosAntes),
            DatosDespues = JsonSerializer.Serialize(datos),
            Ip = evento.Ip,
            Origen = OrigenesAuditoria.Web,
            FechaHora = evento.FechaHora,
        });
    }

    private static string Accion(TipoEventoSeguridad tipo) => tipo switch
    {
        TipoEventoSeguridad.LoginExitoso => AccionesAuditoria.LoginExitoso,
        TipoEventoSeguridad.LoginFallido => AccionesAuditoria.LoginFallido,
        TipoEventoSeguridad.CuentaBloqueada => AccionesAuditoria.CuentaBloqueada,
        TipoEventoSeguridad.ReutilizacionRefreshToken => AccionesAuditoria.ReutilizacionRefreshToken,
        TipoEventoSeguridad.SesionCerrada => AccionesAuditoria.SesionCerrada,
        TipoEventoSeguridad.SesionesRevocadas => AccionesAuditoria.SesionesRevocadas,
        TipoEventoSeguridad.ContrasenaRestablecida => AccionesAuditoria.ContrasenaRestablecida,
        TipoEventoSeguridad.ContextoCambiado => AccionesAuditoria.ContextoCambiado,
        _ => throw new ArgumentOutOfRangeException(nameof(tipo), tipo, "Tipo de evento sin acción de auditoría."),
    };
}
