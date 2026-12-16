using System.Net;
using ControlSupport.Api.Common.Seguridad;
using ControlSupport.Api.Common.Tiempo;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using NSubstitute;

namespace ControlSupport.UnitTests.Common.Seguridad;

public class EventosSeguridadEnLogTests
{
    [Fact]
    public void Escribe_el_evento_con_tipo_correo_ip_y_fecha_del_reloj()
    {
        var fecha = new DateTimeOffset(2026, 12, 15, 14, 0, 0, TimeSpan.Zero);
        var reloj = Substitute.For<IClock>();
        reloj.UtcNow.Returns(fecha);
        var contexto = new DefaultHttpContext();
        contexto.Connection.RemoteIpAddress = IPAddress.Parse("203.0.113.7");
        var logger = new LoggerQueCaptura();

        var evento = EventoSeguridad.Crear(TipoEventoSeguridad.CuentaBloqueada, contexto, reloj, Guid.CreateVersion7(), "ana@prueba.pe");
        new EventosSeguridadEnLog(logger).Registrar(evento);

        var mensaje = logger.Mensajes.ShouldHaveSingleItem();
        mensaje.ShouldContain("CuentaBloqueada");
        mensaje.ShouldContain("ana@prueba.pe");
        mensaje.ShouldContain("203.0.113.7");
        mensaje.ShouldContain("2026-12-15T14:00:00.0000000+00:00");
    }

    private sealed class LoggerQueCaptura : ILogger<EventosSeguridadEnLog>
    {
        public List<string> Mensajes { get; } = [];

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
            Mensajes.Add(formatter(state, exception));
    }
}
