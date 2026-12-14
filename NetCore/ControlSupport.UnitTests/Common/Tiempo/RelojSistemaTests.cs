using ControlSupport.Api.Common.Tiempo;

namespace ControlSupport.UnitTests.Common.Tiempo;

public class RelojSistemaTests
{
    [Fact]
    public void UtcNow_devuelve_hora_con_offset_cero()
    {
        var reloj = new RelojSistema();

        var ahora = reloj.UtcNow;

        ahora.Offset.ShouldBe(TimeSpan.Zero);
        ahora.ShouldBeInRange(DateTimeOffset.UtcNow.AddMinutes(-1), DateTimeOffset.UtcNow.AddMinutes(1));
    }
}
