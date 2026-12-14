using System.Net;
using ControlSupport.IntegrationTests.Infraestructura;
using Microsoft.AspNetCore.Http;

namespace ControlSupport.IntegrationTests.Plataforma;

public class LimitePeticionesYHttpsTests(BaseDatosFixture baseDatos)
{
    private const int Limite = 3;
    private static readonly IPAddress ProxyConfiable = IPAddress.Parse("10.0.0.5");

    private ApiFactory CrearApiConLimiteBajo() => new(baseDatos, configuracion: new Dictionary<string, string?>
    {
        ["RateLimiting:General:LimitePeticiones"] = Limite.ToString(System.Globalization.CultureInfo.InvariantCulture),
        ["RateLimiting:General:VentanaSegundos"] = "60",
    });

    private static Task<HttpContext> PedirDesdeAsync(ApiFactory api, string ipCliente, string ruta = "/api/v1/no-existe") =>
        api.EnviarDesdeAsync(ProxyConfiable, HttpMethods.Get, ruta, request => request.Headers["X-Forwarded-For"] = ipCliente);

    [Fact]
    public async Task Dentro_del_limite_todas_las_peticiones_se_procesan()
    {
        using var api = CrearApiConLimiteBajo();

        for (var i = 0; i < Limite; i++)
        {
            (await PedirDesdeAsync(api, "203.0.113.1")).Response.StatusCode.ShouldBe(StatusCodes.Status404NotFound);
        }
    }

    [Fact]
    public async Task La_peticion_que_supera_el_limite_devuelve_429_con_retry_after()
    {
        using var api = CrearApiConLimiteBajo();
        for (var i = 0; i < Limite; i++)
        {
            await PedirDesdeAsync(api, "203.0.113.2");
        }

        var rechazada = await PedirDesdeAsync(api, "203.0.113.2");

        rechazada.Response.StatusCode.ShouldBe(StatusCodes.Status429TooManyRequests);
        int.Parse(rechazada.Response.Headers.RetryAfter.ToString(), System.Globalization.CultureInfo.InvariantCulture).ShouldBeGreaterThan(0);
        rechazada.Response.ContentType.ShouldBe("application/problem+json");
        (await new StreamReader(rechazada.Response.Body).ReadToEndAsync(TestContext.Current.CancellationToken))
            .ShouldContain("\"code\":\"LIMITE_PETICIONES_EXCEDIDO\"");
    }

    [Fact]
    public async Task Otro_consumidor_no_se_ve_afectado()
    {
        using var api = CrearApiConLimiteBajo();
        for (var i = 0; i <= Limite; i++)
        {
            await PedirDesdeAsync(api, "203.0.113.3");
        }

        var otro = await PedirDesdeAsync(api, "203.0.113.4");

        otro.Response.StatusCode.ShouldBe(StatusCodes.Status404NotFound);
    }

    [Fact]
    public async Task El_endpoint_de_salud_esta_exento()
    {
        using var api = CrearApiConLimiteBajo();

        for (var i = 0; i < Limite * 3; i++)
        {
            (await PedirDesdeAsync(api, "203.0.113.5", "/api/v1/health")).Response.StatusCode.ShouldBe(StatusCodes.Status200OK);
        }
    }

    [Fact]
    public async Task En_produccion_una_peticion_https_informada_por_el_proxy_recibe_hsts()
    {
        using var api = new ApiFactory(baseDatos, entorno: "Production");

        var contexto = await api.EnviarDesdeAsync(ProxyConfiable, HttpMethods.Get, "/api/v1/health", request =>
        {
            request.Host = new HostString("inventario.example");
            request.Headers["X-Forwarded-Proto"] = "https";
        });

        contexto.Response.Headers.StrictTransportSecurity.ToString().ShouldStartWith("max-age=");
    }

    [Fact]
    public async Task Un_proxy_no_confiable_no_puede_falsear_el_esquema()
    {
        using var api = new ApiFactory(baseDatos, entorno: "Production");

        var contexto = await api.EnviarDesdeAsync(IPAddress.Parse("198.51.100.7"), HttpMethods.Get, "/api/v1/health", request =>
        {
            request.Host = new HostString("inventario.example");
            request.Headers["X-Forwarded-Proto"] = "https";
        });

        contexto.Response.Headers.ContainsKey("Strict-Transport-Security").ShouldBeFalse();
    }

    [Fact]
    public async Task En_development_no_hay_redireccion_a_https()
    {
        using var api = new ApiFactory(baseDatos, entorno: "Development");

        var respuesta = await api.CreateClient(new() { AllowAutoRedirect = false })
            .GetAsync("http://localhost:5043/api/v1/health", TestContext.Current.CancellationToken);

        respuesta.StatusCode.ShouldBe(HttpStatusCode.OK);
    }
}
