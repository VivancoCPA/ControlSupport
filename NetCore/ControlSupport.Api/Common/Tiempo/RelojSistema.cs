namespace ControlSupport.Api.Common.Tiempo;

public sealed class RelojSistema : IClock
{
    public DateTimeOffset UtcNow => DateTimeOffset.UtcNow;
}
