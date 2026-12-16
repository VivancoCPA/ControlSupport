using System.Net;
using System.Net.Http.Headers;
using System.Text;
using ControlSupport.Api.Common.Seguridad;
using ControlSupport.IntegrationTests.Infraestructura;

namespace ControlSupport.IntegrationTests.Autenticacion;

/// <summary>Spec autenticacion: "API protegida por autenticación" (design D3).</summary>
public class ProteccionApiTests(BaseDatosFixture baseDatos)
{
    private static CancellationToken Cancelacion => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Sin_token_responde_401_no_autenticado()
    {
        using var api = new ApiFactory(baseDatos);

        var respuesta = await api.CreateClient().GetAsync(new Uri("/api/v1/pruebas-protegidas/yo", UriKind.Relative), Cancelacion);

        respuesta.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await respuesta.LeerCodigoAsync()).ShouldBe("NO_AUTENTICADO");
    }

    [Fact]
    public async Task Con_token_vencido_responde_401()
    {
        var token = TokensDePrueba.Emitir(TokensDePrueba.Datos("ANALISTA_IT"), emitidoHace: TimeSpan.FromMinutes(16));

        var respuesta = await PedirComoAsync(token, "/api/v1/pruebas-protegidas/yo");

        respuesta.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await respuesta.LeerCodigoAsync()).ShouldBe("NO_AUTENTICADO");
    }

    [Fact]
    public async Task Con_token_alterado_responde_401()
    {
        var token = TokensDePrueba.Emitir(TokensDePrueba.Datos("ANALISTA_IT"));
        var partes = token.Split('.');
        var cuerpo = Encoding.UTF8.GetString(Microsoft.IdentityModel.Tokens.Base64UrlEncoder.DecodeBytes(partes[1]));
        var empresaOriginal = System.Text.Json.JsonDocument.Parse(cuerpo).RootElement.GetProperty("empresa_id").GetString()!;
        var cuerpoAlterado = cuerpo.Replace(empresaOriginal, Guid.CreateVersion7().ToString(), StringComparison.Ordinal);
        var tokenAlterado = $"{partes[0]}.{Microsoft.IdentityModel.Tokens.Base64UrlEncoder.Encode(cuerpoAlterado)}.{partes[2]}";

        var respuesta = await PedirComoAsync(tokenAlterado, "/api/v1/pruebas-protegidas/yo");

        respuesta.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Con_token_de_otro_emisor_responde_401()
    {
        var token = TokensDePrueba.Emitir(TokensDePrueba.Datos("ANALISTA_IT"), opciones: TokensDePrueba.OpcionesPorDefecto(emisor: "otro-emisor"));

        var respuesta = await PedirComoAsync(token, "/api/v1/pruebas-protegidas/yo");

        respuesta.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Con_token_valido_expone_el_usuario_y_su_contexto()
    {
        var datos = new DatosAccessToken(Guid.CreateVersion7(), "ana@prueba.pe", Guid.CreateVersion7(), Guid.CreateVersion7(), ["JEFATURA_IT", "ANALISTA_IT"]);

        var respuesta = await PedirComoAsync(TokensDePrueba.Emitir(datos), "/api/v1/pruebas-protegidas/yo");

        respuesta.StatusCode.ShouldBe(HttpStatusCode.OK);
        var cuerpo = await respuesta.LeerJsonAsync();
        cuerpo.GetProperty("id").GetGuid().ShouldBe(datos.UsuarioId);
        cuerpo.GetProperty("email").GetString().ShouldBe("ana@prueba.pe");
        cuerpo.GetProperty("empresaId").GetGuid().ShouldBe(datos.EmpresaId);
        cuerpo.GetProperty("locationId").GetGuid().ShouldBe(datos.LocationId);
        cuerpo.GetProperty("roles").EnumerateArray().Select(rol => rol.GetString()).ShouldBe(["JEFATURA_IT", "ANALISTA_IT"], ignoreOrder: true);
    }

    [Fact]
    public async Task Sin_el_rol_exigido_responde_403_acceso_denegado()
    {
        var token = TokensDePrueba.Emitir(TokensDePrueba.Datos("JEFATURA_IT"));

        var respuesta = await PedirComoAsync(token, "/api/v1/pruebas-protegidas/solo-admin");

        respuesta.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await respuesta.LeerCodigoAsync()).ShouldBe("ACCESO_DENEGADO");
    }

    [Fact]
    public async Task Con_el_rol_exigido_se_procesa()
    {
        var token = TokensDePrueba.Emitir(TokensDePrueba.Datos("ADMIN_SISTEMA"));

        var respuesta = await PedirComoAsync(token, "/api/v1/pruebas-protegidas/solo-admin");

        respuesta.StatusCode.ShouldBe(HttpStatusCode.NoContent);
    }

    [Fact]
    public async Task El_estado_de_salud_no_exige_token()
    {
        using var api = new ApiFactory(baseDatos);

        var respuesta = await api.CreateClient().GetAsync(new Uri("/api/v1/health", UriKind.Relative), Cancelacion);

        respuesta.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task El_documento_openapi_declara_el_esquema_bearer()
    {
        using var api = new ApiFactory(baseDatos);

        var documento = await api.CreateClient().GetStringAsync(new Uri("/openapi/v1.json", UriKind.Relative), Cancelacion);

        var raiz = System.Text.Json.JsonDocument.Parse(documento).RootElement;
        var esquema = raiz.GetProperty("components").GetProperty("securitySchemes").GetProperty("Bearer");
        esquema.GetProperty("scheme").GetString().ShouldBe("bearer");
        raiz.GetProperty("paths").GetProperty("/api/v1/health").GetProperty("get").TryGetProperty("security", out _).ShouldBeFalse();
    }

    private async Task<HttpResponseMessage> PedirComoAsync(string token, string ruta)
    {
        using var api = new ApiFactory(baseDatos);
        using var cliente = api.CreateClient();
        cliente.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        var respuesta = await cliente.GetAsync(new Uri(ruta, UriKind.Relative), Cancelacion);
        await respuesta.Content.LoadIntoBufferAsync(Cancelacion);
        return respuesta;
    }
}
