using System.Collections.Concurrent;
using ControlSupport.Api.Common.Seguridad;

namespace ControlSupport.IntegrationTests.Infraestructura;

/// <summary>Guarda los eventos de seguridad para que las pruebas comprueben qué se registró.</summary>
public sealed class EventosSeguridadEnMemoria : IEventosSeguridad
{
    private readonly ConcurrentQueue<EventoSeguridad> _eventos = new();

    public IReadOnlyList<EventoSeguridad> Todos => [.. _eventos];

    public void Registrar(EventoSeguridad evento) => _eventos.Enqueue(evento);
}
