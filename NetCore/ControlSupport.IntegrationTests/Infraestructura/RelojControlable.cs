using ControlSupport.Api.Common.Tiempo;

namespace ControlSupport.IntegrationTests.Infraestructura;

public sealed class RelojControlable : IClock
{
    public DateTimeOffset UtcNow { get; private set; } = DateTimeOffset.UtcNow;

    public void Avanzar(TimeSpan tiempo) => UtcNow += tiempo;

    public void Retroceder(TimeSpan tiempo) => UtcNow -= tiempo;
}
