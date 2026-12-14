using System.Net;
using ControlSupport.IntegrationTests.Infraestructura;

namespace ControlSupport.IntegrationTests.Plataforma;

public sealed class VersionadoTests(BaseDatosFixture baseDatos) : IDisposable
{
    private readonly ApiFactory _api = new(baseDatos);

    public void Dispose() => _api.Dispose();

    [Fact]
    public async Task La_version_1_responde()
    {
        var respuesta = await _api.CreateClient().GetAsync("/api/v1/health", TestContext.Current.CancellationToken);

        respuesta.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Una_ruta_inexistente_de_la_version_1_sigue_siendo_404()
    {
        var respuesta = await _api.CreateClient().GetAsync("/api/v1/no-existe", TestContext.Current.CancellationToken);

        respuesta.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Una_version_inexistente_devuelve_400_version_api_no_soportada()
    {
        var respuesta = await _api.CreateClient().GetAsync("/api/v9/health", TestContext.Current.CancellationToken);

        respuesta.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await respuesta.LeerCodigoAsync()).ShouldBe("VERSION_API_NO_SOPORTADA");
    }
}
