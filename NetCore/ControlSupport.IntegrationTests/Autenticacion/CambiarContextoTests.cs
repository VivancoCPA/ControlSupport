using System.Net;
using ControlSupport.Api.Infrastructure.Persistencia.Identidad;
using ControlSupport.IntegrationTests.Infraestructura;

namespace ControlSupport.IntegrationTests.Autenticacion;

/// <summary>Spec autenticacion: cambio de contexto empresa y sede (RF-SEG-03; HU-SEG-03; design D7).</summary>
public sealed class CambiarContextoTests : IDisposable
{
    private const string RutaContexto = "/api/v1/auth/contexto";

    private readonly ApiFactory _api;
    private readonly HttpClient _cliente;
    private readonly EscenarioIdentidad _escenario;

    public CambiarContextoTests(BaseDatosFixture baseDatos)
    {
        _api = new ApiFactory(baseDatos);
        _cliente = _api.CreateClient();
        _escenario = new EscenarioIdentidad(baseDatos);
    }

    public void Dispose()
    {
        _cliente.Dispose();
        _api.Dispose();
    }

    [Fact]
    public async Task Cambiar_a_otra_empresa_emite_un_token_con_sus_roles_y_sobrevive_a_la_renovacion()
    {
        var (usuario, _, empresaB, sedeB) = await CrearUsuarioEnDosEmpresasAsync();
        var (token, refresh) = await IniciarSesionAsync(usuario);

        var respuesta = await _cliente.PostConCookieAsync(RutaContexto, refresh, new { empresaId = empresaB.Id, locationId = sedeB.Id }, token);

        respuesta.StatusCode.ShouldBe(HttpStatusCode.OK);
        var claims = ClienteAutenticacion.LeerClaims((await respuesta.LeerJsonAsync()).GetProperty("accessToken").GetString()!);
        claims.GetProperty("empresa_id").GetString().ShouldBe(empresaB.Id.ToString());
        claims.GetProperty("location_id").GetString().ShouldBe(sedeB.Id.ToString());
        claims.GetProperty("roles").GetString().ShouldBe(Roles.AnalistaIt);

        var renovacion = await _cliente.PostConCookieAsync("/api/v1/auth/refresh", refresh);
        renovacion.StatusCode.ShouldBe(HttpStatusCode.OK);
        var claimsRenovados = ClienteAutenticacion.LeerClaims((await renovacion.LeerJsonAsync()).GetProperty("accessToken").GetString()!);
        claimsRenovados.GetProperty("empresa_id").GetString().ShouldBe(empresaB.Id.ToString());
        claimsRenovados.GetProperty("location_id").GetString().ShouldBe(sedeB.Id.ToString());
    }

    [Fact]
    public async Task Una_empresa_sin_rol_responde_403_y_el_contexto_no_cambia()
    {
        var (usuario, empresaA, _, _) = await CrearUsuarioEnDosEmpresasAsync();
        var ajena = await _escenario.CrearEmpresaAsync("Ajena");
        var sedeAjena = await _escenario.CrearSedeAsync(ajena, "X1");
        var (token, refresh) = await IniciarSesionAsync(usuario);

        var respuesta = await _cliente.PostConCookieAsync(RutaContexto, refresh, new { empresaId = ajena.Id, locationId = sedeAjena.Id }, token);

        respuesta.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await respuesta.LeerCodigoAsync()).ShouldBe("CONTEXTO_NO_PERMITIDO");
        var renovacion = await _cliente.PostConCookieAsync("/api/v1/auth/refresh", refresh);
        ClienteAutenticacion.LeerClaims((await renovacion.LeerJsonAsync()).GetProperty("accessToken").GetString()!)
            .GetProperty("empresa_id").GetString().ShouldBe(empresaA.Id.ToString());
    }

    [Fact]
    public async Task Una_sede_de_otra_empresa_responde_403()
    {
        var (usuario, empresaA, _, sedeB) = await CrearUsuarioEnDosEmpresasAsync();
        var (token, refresh) = await IniciarSesionAsync(usuario);

        var respuesta = await _cliente.PostConCookieAsync(RutaContexto, refresh, new { empresaId = empresaA.Id, locationId = sedeB.Id }, token);

        respuesta.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await respuesta.LeerCodigoAsync()).ShouldBe("CONTEXTO_NO_PERMITIDO");
    }

    [Fact]
    public async Task Sin_token_responde_401()
    {
        var respuesta = await _cliente.PostConCookieAsync(RutaContexto, null, new { empresaId = Guid.CreateVersion7(), locationId = Guid.CreateVersion7() });

        respuesta.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await respuesta.LeerCodigoAsync()).ShouldBe("NO_AUTENTICADO");
    }

    private async Task<(Usuario Usuario, Empresa EmpresaA, Empresa EmpresaB, Location SedeB)> CrearUsuarioEnDosEmpresasAsync()
    {
        var empresaA = await _escenario.CrearEmpresaAsync("A-Empresa");
        var sedeA = await _escenario.CrearSedeAsync(empresaA, "A1");
        var empresaB = await _escenario.CrearEmpresaAsync("B-Empresa");
        var sedeB = await _escenario.CrearSedeAsync(empresaB, "B1");
        var usuario = await _escenario.CrearUsuarioAsync();
        await _escenario.AsignarRolAsync(usuario, empresaA, Roles.JefaturaIt, sedeA);
        await _escenario.AsignarRolAsync(usuario, empresaB, Roles.AnalistaIt);
        return (usuario, empresaA, empresaB, sedeB);
    }

    private async Task<(string Token, string Refresh)> IniciarSesionAsync(Usuario usuario)
    {
        var login = await _cliente.LoginAsync(usuario.Email);
        login.StatusCode.ShouldBe(HttpStatusCode.OK);
        return ((await login.LeerJsonAsync()).GetProperty("accessToken").GetString()!, login.LeerCookieRefresh()!);
    }
}
