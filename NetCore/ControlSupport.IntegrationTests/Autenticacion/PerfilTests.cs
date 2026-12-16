using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using ControlSupport.IntegrationTests.Infraestructura;

namespace ControlSupport.IntegrationTests.Autenticacion;

/// <summary>Spec autenticacion: perfil y preferencias de tema e idioma por usuario (RF-UX-01; design D14).</summary>
public sealed class PerfilTests : IDisposable
{
    private readonly ApiFactory _api;
    private readonly HttpClient _cliente;
    private readonly EscenarioIdentidad _escenario;

    public PerfilTests(BaseDatosFixture baseDatos)
    {
        _api = new ApiFactory(baseDatos);
        _cliente = _api.CreateClient();
        _escenario = new EscenarioIdentidad(baseDatos);
    }

    private static CancellationToken Cancelacion => TestContext.Current.CancellationToken;

    public void Dispose()
    {
        _cliente.Dispose();
        _api.Dispose();
    }

    [Fact]
    public async Task Sin_preferencias_guardadas_devuelve_los_valores_por_defecto()
    {
        var (email, token) = await IniciarSesionAsync();

        var respuesta = await EnviarAsync(HttpMethod.Get, "/api/v1/perfil", token);

        respuesta.StatusCode.ShouldBe(HttpStatusCode.OK);
        var perfil = await respuesta.LeerJsonAsync();
        perfil.GetProperty("email").GetString().ShouldBe(email);
        perfil.GetProperty("preferencias").GetProperty("tema").GetString().ShouldBe("SYSTEM");
        perfil.GetProperty("preferencias").GetProperty("idioma").GetString().ShouldBe("es");
    }

    [Fact]
    public async Task Las_preferencias_guardadas_se_ven_desde_otra_sesion()
    {
        var (email, token) = await IniciarSesionAsync();

        var guardar = await EnviarAsync(HttpMethod.Put, "/api/v1/perfil/preferencias", token, new { tema = "DARK", idioma = "en" });

        guardar.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        var otraSesion = await _cliente.LoginAsync(email);
        var cuerpoLogin = await otraSesion.LeerJsonAsync();
        cuerpoLogin.GetProperty("preferencias").GetProperty("tema").GetString().ShouldBe("DARK");
        var perfil = await (await EnviarAsync(HttpMethod.Get, "/api/v1/perfil", cuerpoLogin.GetProperty("accessToken").GetString()!)).LeerJsonAsync();
        perfil.GetProperty("preferencias").GetProperty("tema").GetString().ShouldBe("DARK");
        perfil.GetProperty("preferencias").GetProperty("idioma").GetString().ShouldBe("en");
    }

    [Theory]
    [InlineData("SYSTEM", "fr", "idioma")]
    [InlineData("AZUL", "es", "tema")]
    public async Task Valores_fuera_de_la_lista_responden_400_en_el_campo(string tema, string idioma, string campo)
    {
        var (_, token) = await IniciarSesionAsync();

        var respuesta = await EnviarAsync(HttpMethod.Put, "/api/v1/perfil/preferencias", token, new { tema, idioma });

        respuesta.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await respuesta.LeerCodigoAsync()).ShouldBe("VALIDACION_FALLIDA");
        (await respuesta.LeerJsonAsync()).GetProperty("errors").TryGetProperty(campo, out _).ShouldBeTrue();
    }

    [Fact]
    public async Task Sin_token_responde_401()
    {
        var respuesta = await _cliente.GetAsync(new Uri("/api/v1/perfil", UriKind.Relative), Cancelacion);

        respuesta.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await respuesta.LeerCodigoAsync()).ShouldBe("NO_AUTENTICADO");
    }

    private async Task<(string Email, string Token)> IniciarSesionAsync()
    {
        var (usuario, _, _) = await _escenario.CrearUsuarioConUnContextoAsync();
        var login = await _cliente.LoginAsync(usuario.Email);
        return (usuario.Email, (await login.LeerJsonAsync()).GetProperty("accessToken").GetString()!);
    }

    private Task<HttpResponseMessage> EnviarAsync(HttpMethod metodo, string ruta, string token, object? cuerpo = null)
    {
        var peticion = new HttpRequestMessage(metodo, ruta) { Content = cuerpo is null ? null : JsonContent.Create(cuerpo) };
        peticion.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return _cliente.SendAsync(peticion, Cancelacion);
    }
}
