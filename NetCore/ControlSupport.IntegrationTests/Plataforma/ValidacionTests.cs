using System.Net;
using System.Net.Http.Json;
using ControlSupport.IntegrationTests.Infraestructura;

namespace ControlSupport.IntegrationTests.Plataforma;

public sealed class ValidacionTests(BaseDatosFixture baseDatos) : IDisposable
{
    private readonly ApiFactory _api = new(baseDatos);

    public void Dispose() => _api.Dispose();

    [Fact]
    public async Task Dos_campos_invalidos_devuelven_400_con_un_error_por_campo_sin_ejecutar()
    {
        var respuesta = await _api.CreateClient().PostAsJsonAsync("/api/v1/pruebas/validacion",
            new { nombre = "", cantidad = 0 }, TestContext.Current.CancellationToken);

        respuesta.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await respuesta.LeerCodigoAsync()).ShouldBe("VALIDACION_FALLIDA");
        var errores = (await respuesta.LeerJsonAsync()).GetProperty("errors");
        errores.EnumerateObject().Select(campo => campo.Name).ShouldBe(["nombre", "cantidad"], ignoreOrder: true);
        _api.Contador.Total.ShouldBe(0);
    }

    [Fact]
    public async Task Una_peticion_valida_se_ejecuta()
    {
        var respuesta = await _api.CreateClient().PostAsJsonAsync("/api/v1/pruebas/validacion",
            new { nombre = "monitor", cantidad = 2 }, TestContext.Current.CancellationToken);

        respuesta.StatusCode.ShouldBe(HttpStatusCode.OK);
        _api.Contador.Total.ShouldBe(1);
    }
}
