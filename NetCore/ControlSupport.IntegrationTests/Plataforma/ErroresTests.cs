using System.Net;
using System.Text;
using ControlSupport.IntegrationTests.Infraestructura;

namespace ControlSupport.IntegrationTests.Plataforma;

public sealed class ErroresTests(BaseDatosFixture baseDatos) : IDisposable
{
    private readonly ApiFactory _api = new(baseDatos);

    public void Dispose() => _api.Dispose();

    [Fact]
    public async Task Ruta_inexistente_devuelve_404_recurso_no_encontrado()
    {
        var respuesta = await _api.CreateClient().GetAsync("/api/v1/no-existe", TestContext.Current.CancellationToken);

        respuesta.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await respuesta.LeerCodigoAsync()).ShouldBe("RECURSO_NO_ENCONTRADO");
    }

    [Fact]
    public async Task Error_no_controlado_devuelve_500_sin_detalles_internos()
    {
        var respuesta = await _api.CreateClient().GetAsync("/api/v1/pruebas/error", TestContext.Current.CancellationToken);

        respuesta.StatusCode.ShouldBe(HttpStatusCode.InternalServerError);
        (await respuesta.LeerCodigoAsync()).ShouldBe("ERROR_INTERNO");
        var cuerpo = await respuesta.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        (await respuesta.LeerJsonAsync()).GetProperty("traceId").GetString().ShouldNotBeNullOrWhiteSpace();
        cuerpo.ShouldNotContain("Password");
        cuerpo.ShouldNotContain("InvalidOperationException");
        cuerpo.ShouldNotContain("EndpointsDePrueba");
        cuerpo.ShouldNotContain(baseDatos.CadenaApp);
    }

    [Fact]
    public async Task Json_mal_formado_devuelve_400_validacion_fallida()
    {
        var contenido = new StringContent("{ \"nombre\": ", Encoding.UTF8, "application/json");

        var respuesta = await _api.CreateClient().PostAsync("/api/v1/pruebas/validacion", contenido, TestContext.Current.CancellationToken);

        respuesta.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await respuesta.LeerCodigoAsync()).ShouldBe("VALIDACION_FALLIDA");
        _api.Contador.Total.ShouldBe(0);
    }
}
