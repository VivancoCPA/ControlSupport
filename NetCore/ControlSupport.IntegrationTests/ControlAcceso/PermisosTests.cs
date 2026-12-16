using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using ControlSupport.Api.Common.Seguridad;
using ControlSupport.Api.Infrastructure.Persistencia.Identidad;
using ControlSupport.IntegrationTests.Infraestructura;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.DependencyInjection;

namespace ControlSupport.IntegrationTests.ControlAcceso;

/// <summary>Spec control-acceso: permisos por rol del contexto activo y permisos efectivos (design D1, D2).</summary>
public sealed class PermisosTests : IDisposable
{
    private readonly ApiFactory _api;
    private readonly HttpClient _cliente;
    private readonly EscenarioIdentidad _escenario;

    public PermisosTests(BaseDatosFixture baseDatos)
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
    public async Task Un_rol_con_el_permiso_ejecuta_la_operacion()
    {
        var respuesta = await LlamarConPermisoAsync(Permisos.IncidenciasGestionar, Roles.AnalistaIt);

        respuesta.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        _api.Contador.Total.ShouldBe(1);
    }

    [Fact]
    public async Task Un_rol_sin_el_permiso_recibe_403_y_no_se_ejecuta()
    {
        var respuesta = await LlamarConPermisoAsync(Permisos.IncidenciasGestionar, Roles.Solicitante);

        respuesta.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await respuesta.LeerCodigoAsync()).ShouldBe("ACCESO_DENEGADO");
        _api.Contador.Total.ShouldBe(0);
    }

    [Fact]
    public async Task Los_roles_de_la_misma_empresa_se_suman()
    {
        var respuesta = await LlamarConPermisoAsync(Permisos.AjustesAprobar, Roles.AnalistaIt, Roles.JefaturaIt);

        respuesta.StatusCode.ShouldBe(HttpStatusCode.NoContent);
    }

    [Fact]
    public async Task Un_rol_de_otra_empresa_no_cuenta()
    {
        var empresaA = await _escenario.CrearEmpresaAsync("A");
        var sedeA = await _escenario.CrearSedeAsync(empresaA, "A1");
        var empresaB = await _escenario.CrearEmpresaAsync("B");
        var sedeB = await _escenario.CrearSedeAsync(empresaB, "B1");
        var usuario = await _escenario.CrearUsuarioAsync();
        await _escenario.AsignarRolAsync(usuario, empresaA, Roles.AdminSistema, sedeA);
        await _escenario.AsignarRolAsync(usuario, empresaB, Roles.Solicitante);
        var login = await _cliente.LoginAsync(usuario.Email);
        var refresh = login.LeerCookieRefresh();
        var tokenA = (await login.LeerJsonAsync()).GetProperty("accessToken").GetString()!;
        var cambio = await _cliente.PostConCookieAsync("/api/v1/auth/contexto", refresh, new { empresaId = empresaB.Id, locationId = sedeB.Id }, tokenA);
        var tokenB = (await cambio.LeerJsonAsync()).GetProperty("accessToken").GetString()!;

        var respuesta = await PostAsync($"/api/v1/pruebas-protegidas/permisos/{Permisos.AuditoriaLeer}", tokenB);

        respuesta.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await respuesta.LeerCodigoAsync()).ShouldBe("ACCESO_DENEGADO");
    }

    [Fact]
    public async Task La_Jefatura_no_puede_revocar_sesiones()
    {
        var otro = await _escenario.CrearUsuarioAsync();
        var token = TokensDePrueba.Emitir(TokensDePrueba.Datos(Roles.JefaturaIt));

        var respuesta = await PostAsync($"/api/v1/auth/usuarios/{otro.Id}/revocar-sesiones", token);

        respuesta.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await respuesta.LeerCodigoAsync()).ShouldBe("ACCESO_DENEGADO");
    }

    [Fact]
    public async Task El_login_informa_los_permisos_del_contexto()
    {
        var (usuario, _, _) = await _escenario.CrearUsuarioConUnContextoAsync(Roles.Solicitante);

        var login = await _cliente.LoginAsync(usuario.Email);

        var permisos = LeerPermisos((await login.LeerJsonAsync()).GetProperty("contexto"));
        permisos.ShouldBe(MatrizPermisos.PermisosDe([Roles.Solicitante]));
        permisos.ShouldContain(Permisos.CatalogoLeer);
        permisos.ShouldContain(Permisos.SolicitudesCrear);
        permisos.ShouldNotContain(Permisos.AuditoriaLeer);
    }

    [Fact]
    public async Task El_cambio_de_contexto_trae_los_permisos_de_la_nueva_empresa()
    {
        var empresaA = await _escenario.CrearEmpresaAsync("A");
        var sedeA = await _escenario.CrearSedeAsync(empresaA, "A1");
        var empresaB = await _escenario.CrearEmpresaAsync("B");
        var sedeB = await _escenario.CrearSedeAsync(empresaB, "B1");
        var usuario = await _escenario.CrearUsuarioAsync();
        await _escenario.AsignarRolAsync(usuario, empresaA, Roles.AdminSistema, sedeA);
        await _escenario.AsignarRolAsync(usuario, empresaB, Roles.AnalistaIt);
        var login = await _cliente.LoginAsync(usuario.Email);
        var sesion = await login.LeerJsonAsync();
        LeerPermisos(sesion.GetProperty("contexto")).ShouldContain(Permisos.AuditoriaLeer);

        var cambio = await _cliente.PostConCookieAsync("/api/v1/auth/contexto", login.LeerCookieRefresh(),
            new { empresaId = empresaB.Id, locationId = sedeB.Id }, sesion.GetProperty("accessToken").GetString());

        var permisos = LeerPermisos((await cambio.LeerJsonAsync()).GetProperty("contexto"));
        permisos.ShouldBe(MatrizPermisos.PermisosDe([Roles.AnalistaIt]));
        permisos.ShouldNotContain(Permisos.AuditoriaLeer);
    }

    [Fact]
    public async Task El_perfil_trae_los_permisos_del_contexto()
    {
        var (usuario, _, _) = await _escenario.CrearUsuarioConUnContextoAsync(Roles.JefaturaIt);
        var token = (await (await _cliente.LoginAsync(usuario.Email)).LeerJsonAsync()).GetProperty("accessToken").GetString()!;
        using var peticion = new HttpRequestMessage(HttpMethod.Get, "/api/v1/perfil");
        peticion.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var perfil = await (await _cliente.SendAsync(peticion, Cancelacion)).LeerJsonAsync();

        LeerPermisos(perfil).ShouldBe(MatrizPermisos.PermisosDe([Roles.JefaturaIt]));
    }

    [Fact]
    public async Task Cada_permiso_de_la_matriz_tiene_su_politica()
    {
        var proveedor = _api.Services.GetRequiredService<IAuthorizationPolicyProvider>();

        foreach (var (permiso, roles) in MatrizPermisos.RolesPorPermiso)
        {
            var politica = (await proveedor.GetPolicyAsync(permiso)).ShouldNotBeNull($"Falta la política {permiso}");
            politica.Requirements.OfType<Microsoft.AspNetCore.Authorization.Infrastructure.RolesAuthorizationRequirement>()
                .Single().AllowedRoles.Order().ShouldBe(roles.Order());
        }
    }

    private Task<HttpResponseMessage> LlamarConPermisoAsync(string permiso, params string[] roles) =>
        PostAsync($"/api/v1/pruebas-protegidas/permisos/{permiso}", TokensDePrueba.Emitir(TokensDePrueba.Datos(roles)));

    private Task<HttpResponseMessage> PostAsync(string ruta, string token)
    {
        var peticion = new HttpRequestMessage(HttpMethod.Post, ruta);
        peticion.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return _cliente.SendAsync(peticion, Cancelacion);
    }

    private static List<string> LeerPermisos(JsonElement elemento) =>
        elemento.GetProperty("permisos").EnumerateArray().Select(permiso => permiso.GetString()!).ToList();
}
