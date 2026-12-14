namespace ControlSupport.Api.Common.Tiempo;

/// <summary>
/// Hora actual en UTC. Todo el backend la obtiene de aquí (nunca de DateTime.Now) para que las pruebas
/// puedan controlar el tiempo.
/// </summary>
public interface IClock
{
    DateTimeOffset UtcNow { get; }
}
