using ControlSupport.IntegrationTests.Infraestructura;

namespace ControlSupport.IntegrationTests.Plataforma;

public sealed class CorsTests(BaseDatosFixture baseDatos) : IDisposable
{
    private readonly ApiFactory _api = new(baseDatos);

    public void Dispose() => _api.Dispose();

    private Task<HttpResponseMessage> PreflightAsync(string origen)
    {
        var peticion = new HttpRequestMessage(HttpMethod.Options, "/api/v1/pruebas/operaciones");
        peticion.Headers.Add("Origin", origen);
        peticion.Headers.Add("Access-Control-Request-Method", "POST");
        peticion.Headers.Add("Access-Control-Request-Headers", "content-type,idempotency-key");
        return _api.CreateClient().SendAsync(peticion, TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task Un_origen_permitido_recibe_los_headers_de_cors_con_credenciales()
    {
        var respuesta = await PreflightAsync(ApiFactory.OrigenPermitido);

        respuesta.Headers.GetValues("Access-Control-Allow-Origin").ShouldBe([ApiFactory.OrigenPermitido]);
        respuesta.Headers.GetValues("Access-Control-Allow-Credentials").ShouldBe(["true"]);
        string.Join(",", respuesta.Headers.GetValues("Access-Control-Allow-Headers"))
            .ShouldContain("idempotency-key", Case.Insensitive);
    }

    [Fact]
    public async Task Un_origen_no_permitido_no_recibe_access_control_allow_origin()
    {
        var respuesta = await PreflightAsync("http://sitio-malicioso.test");

        respuesta.Headers.Contains("Access-Control-Allow-Origin").ShouldBeFalse();
    }

    [Fact]
    public async Task Una_peticion_simple_desde_un_origen_no_permitido_no_recibe_access_control_allow_origin()
    {
        var peticion = new HttpRequestMessage(HttpMethod.Get, "/api/v1/health");
        peticion.Headers.Add("Origin", "http://sitio-malicioso.test");

        var respuesta = await _api.CreateClient().SendAsync(peticion, TestContext.Current.CancellationToken);

        respuesta.Headers.Contains("Access-Control-Allow-Origin").ShouldBeFalse();
    }
}
