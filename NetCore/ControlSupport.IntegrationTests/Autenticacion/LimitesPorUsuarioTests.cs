using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using ControlSupport.Api.Infrastructure.Persistencia.Identidad;
using ControlSupport.IntegrationTests.Infraestructura;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;

namespace ControlSupport.IntegrationTests.Autenticacion;

/// <summary>
/// Spec plataforma-api modificada: límite general por usuario autenticado, límite de los endpoints públicos
/// de autenticación por IP e idempotencia con ámbito por usuario (design D11).
/// </summary>
public sealed class LimitesPorUsuarioTests(BaseDatosFixture baseDatos)
{
    private static CancellationToken Cancelacion => TestContext.Current.CancellationToken;

    [Fact]
    public async Task El_limite_general_es_por_usuario_aunque_compartan_la_ip()
    {
        using var api = new ApiFactory(baseDatos, configuracion: new Dictionary<string, string?>
        {
            ["RateLimiting:General:LimitePeticiones"] = "3",
            ["RateLimiting:General:VentanaSegundos"] = "60",
        });
        var tokenA = TokensDePrueba.Emitir(TokensDePrueba.Datos(Roles.AnalistaIt));
        var tokenB = TokensDePrueba.Emitir(TokensDePrueba.Datos(Roles.AnalistaIt));

        for (var i = 0; i < 3; i++)
        {
            (await PedirYoAsync(api, "203.0.113.10", tokenA)).Response.StatusCode.ShouldBe(StatusCodes.Status200OK);
        }

        (await PedirYoAsync(api, "203.0.113.10", tokenA)).Response.StatusCode.ShouldBe(StatusCodes.Status429TooManyRequests);
        (await PedirYoAsync(api, "203.0.113.10", tokenB)).Response.StatusCode.ShouldBe(StatusCodes.Status200OK);
    }

    [Fact]
    public async Task Los_logins_tienen_su_propio_limite_por_ip_y_no_consumen_el_general()
    {
        using var api = new ApiFactory(baseDatos, configuracion: new Dictionary<string, string?>
        {
            ["RateLimiting:General:LimitePeticiones"] = "2",
            ["RateLimiting:General:VentanaSegundos"] = "60",
            ["RateLimiting:Autenticacion:LimitePeticiones"] = "3",
            ["RateLimiting:Autenticacion:VentanaSegundos"] = "60",
        });

        for (var i = 0; i < 3; i++)
        {
            (await LoginDesdeAsync(api, "203.0.113.20")).Response.StatusCode.ShouldBe(StatusCodes.Status401Unauthorized);
        }

        var rechazado = await LoginDesdeAsync(api, "203.0.113.20");

        rechazado.Response.StatusCode.ShouldBe(StatusCodes.Status429TooManyRequests);
        int.Parse(rechazado.Response.Headers.RetryAfter.ToString(), CultureInfo.InvariantCulture).ShouldBeGreaterThan(0);
        (await new StreamReader(rechazado.Response.Body).ReadToEndAsync(Cancelacion)).ShouldContain("\"code\":\"LIMITE_PETICIONES_EXCEDIDO\"");
        var token = TokensDePrueba.Emitir(TokensDePrueba.Datos(Roles.AnalistaIt));
        (await PedirYoAsync(api, "203.0.113.21", token)).Response.StatusCode.ShouldBe(StatusCodes.Status200OK);
        // Sin sesión, la misma IP aún tiene su cupo general intacto: los logins no lo consumieron.
        (await api.EnviarDesdeAsync(IPAddress.Parse("203.0.113.20"), HttpMethods.Get, "/api/v1/no-existe"))
            .Response.StatusCode.ShouldBe(StatusCodes.Status404NotFound);
    }

    [Fact]
    public async Task La_misma_clave_de_idempotencia_de_dos_usuarios_son_dos_operaciones()
    {
        using var api = new ApiFactory(baseDatos);
        using var cliente = api.CreateClient();
        var clave = Guid.NewGuid().ToString();

        var primera = await OperarAsync(cliente, TokensDePrueba.Emitir(TokensDePrueba.Datos(Roles.AnalistaIt)), clave);
        var segunda = await OperarAsync(cliente, TokensDePrueba.Emitir(TokensDePrueba.Datos(Roles.AnalistaIt)), clave);

        primera.StatusCode.ShouldBe(HttpStatusCode.Created);
        segunda.StatusCode.ShouldBe(HttpStatusCode.Created);
        primera.Headers.Contains("Idempotent-Replayed").ShouldBeFalse();
        segunda.Headers.Contains("Idempotent-Replayed").ShouldBeFalse();
        (await primera.LeerJsonAsync()).GetProperty("ejecucion").GetInt32()
            .ShouldNotBe((await segunda.LeerJsonAsync()).GetProperty("ejecucion").GetInt32());
    }

    private static Task<HttpContext> PedirYoAsync(ApiFactory api, string ip, string token) =>
        api.EnviarDesdeAsync(IPAddress.Parse(ip), HttpMethods.Get, "/api/v1/pruebas-protegidas/yo",
            request => request.Headers.Authorization = $"Bearer {token}");

    private static Task<HttpContext> LoginDesdeAsync(ApiFactory api, string ip) =>
        api.EnviarDesdeAsync(IPAddress.Parse(ip), HttpMethods.Post, "/api/v1/auth/login", request =>
        {
            var cuerpo = Encoding.UTF8.GetBytes($$"""{"email":"nadie{{Guid.NewGuid():N}}@prueba.pe","contrasena":"OtraClave2026"}""");
            request.ContentType = "application/json";
            request.ContentLength = cuerpo.Length;
            request.Body = new MemoryStream(cuerpo);
            // TestServer creó la petición sin cuerpo: se vuelve a enlazar el lector y se indica que hay cuerpo.
            request.HttpContext.Features.Set<IRequestBodyPipeFeature>(new RequestBodyPipeFeature(request.HttpContext));
            request.HttpContext.Features.Set<IHttpRequestBodyDetectionFeature>(new ConCuerpo());
        });

    private static Task<HttpResponseMessage> OperarAsync(HttpClient cliente, string token, string clave)
    {
        var peticion = new HttpRequestMessage(HttpMethod.Post, "/api/v1/pruebas-protegidas/operaciones")
        {
            Content = JsonContent.Create(new { valor = "x" }),
        };
        peticion.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        peticion.Headers.Add("Idempotency-Key", clave);
        return cliente.SendAsync(peticion, Cancelacion);
    }

    private sealed class ConCuerpo : IHttpRequestBodyDetectionFeature
    {
        public bool CanHaveBody => true;
    }
}
