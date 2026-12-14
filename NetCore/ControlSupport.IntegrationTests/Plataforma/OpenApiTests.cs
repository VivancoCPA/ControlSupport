using System.Net;
using ControlSupport.IntegrationTests.Infraestructura;

namespace ControlSupport.IntegrationTests.Plataforma;

public class OpenApiTests(BaseDatosFixture baseDatos)
{
    [Fact]
    public async Task El_documento_v1_es_openapi_3_1_e_incluye_health_con_200_y_503()
    {
        using var api = new ApiFactory(baseDatos);

        var respuesta = await api.CreateClient().GetAsync("/openapi/v1.json", TestContext.Current.CancellationToken);

        respuesta.StatusCode.ShouldBe(HttpStatusCode.OK);
        var documento = await respuesta.LeerJsonAsync();
        documento.GetProperty("openapi").GetString().ShouldStartWith("3.1.");
        var respuestasHealth = documento.GetProperty("paths").GetProperty("/api/v1/health").GetProperty("get").GetProperty("responses");
        respuestasHealth.TryGetProperty("200", out _).ShouldBeTrue();
        respuestasHealth.TryGetProperty("503", out _).ShouldBeTrue();
    }

    [Fact]
    public async Task La_interfaz_de_referencia_se_publica_si_esta_habilitada()
    {
        using var api = new ApiFactory(baseDatos);

        var respuesta = await api.CreateClient().GetAsync("/scalar", TestContext.Current.CancellationToken);

        respuesta.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task La_interfaz_de_referencia_desactivada_devuelve_404()
    {
        using var api = new ApiFactory(baseDatos, configuracion: new Dictionary<string, string?> { ["Documentacion:HabilitarInterfaz"] = "false" });

        var respuesta = await api.CreateClient().GetAsync("/scalar", TestContext.Current.CancellationToken);

        respuesta.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }
}
